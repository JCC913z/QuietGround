using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using Area = QuietGround.ProtectionAreas.Area;

namespace QuietGround.Persistence
{
    internal static class ProtectionPersistence
    {
        private const int Magic = 0x51475244;
        private const int FormatVersion = 1;
        private const int MaxAreas = 4096;
        private const int MaxFileBytes = 1024 * 1024;

        private sealed class SaveSnapshot
        {
            internal readonly ZNet Network;
            internal readonly World World;
            internal readonly long WorldId;
            internal readonly List<Area> Areas;

            internal SaveSnapshot(
                ZNet network,
                World world,
                long worldId,
                List<Area> areas)
            {
                Network = network;
                World = world;
                WorldId = worldId;
                Areas = areas;
            }
        }

        private static readonly object Gate = new object();
        private static string _directory = "";
        private static SaveSnapshot? _prepared;

        [ThreadStatic]
        private static SaveSnapshot? _active;

        internal static void Initialize(string configDirectory)
        {
            _directory = Path.Combine(configDirectory, "QuietGround");
        }

        internal static void PrepareSave(ZDOMan manager)
        {
            lock (Gate)
            {
                _prepared = null;
            }

            try
            {
                var network = ZNet.instance;

                if (network == null
                    || !network.IsServer()
                    || ZNet.m_loadError
                    || !ReferenceEquals(manager, ZDOMan.instance))
                {
                    return;
                }

                var world = network.GetWorld();

                if (world == null || world.m_menu)
                {
                    return;
                }

                var areas = ProtectionAreas.GetSnapshot(
                    out var worldId, out _, out _);

                var snapshot = new SaveSnapshot(
                    network, world, worldId, areas);

                lock (Gate)
                {
                    _prepared = snapshot;
                }

                Plugin.Log.LogInfo(
                    $"Protection save prepared: world={worldId}; " +
                    $"areas={areas.Count}");
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError(
                    $"Protection save preparation failed: {exception}");
            }
        }

        internal static void BeginWorker(ZNet network)
        {
            lock (Gate)
            {
                _active = _prepared;
                _prepared = null;
            }

            if (_active != null
                && !ReferenceEquals(_active.Network, network))
            {
                _active = null;
            }
        }

        internal static void EndWorker()
        {
            _active = null;
        }

        internal static void Commit(uint saveNumber)
        {
            var snapshot = _active;

            if (snapshot == null)
            {
                return;
            }

            try
            {
                double savedTime = ReadWorldSaveTime(
                    snapshot.World, saveNumber);

                var activeAreas = new List<Area>();

                foreach (var area in snapshot.Areas)
                {
                    if (area.ExpiresAt > savedTime)
                    {
                        activeAreas.Add(area);
                    }
                }

                WriteCheckpoint(
                    snapshot.WorldId,
                    saveNumber,
                    savedTime,
                    activeAreas);

                Plugin.Log.LogInfo(
                    $"Protection saved: world={snapshot.WorldId}; " +
                    $"save={saveNumber}; areas={activeAreas.Count}; " +
                    $"worldTime={savedTime:F2}");
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError(
                    $"Protection save failed: {exception}");
            }
        }

        internal static void Load(ZNet network)
        {
            Reset();

            if (!network.IsServer() || ZNet.m_loadError)
            {
                return;
            }

            var world = network.GetWorld();

            if (world == null || world.m_menu)
            {
                return;
            }

            try
            {
                long worldId = network.GetWorldUID();
                uint saveNumber = world.SaveNumber();
                string path = GetPath(worldId, saveNumber);

                if (!File.Exists(path) && !File.Exists(path + ".bak"))
                {
                    Plugin.Log.LogInfo(
                        $"Protection checkpoint absent: world={worldId}; " +
                        $"save={saveNumber}");
                    return;
                }

                double savedTime = ReadWorldSaveTime(world, saveNumber);

                foreach (string candidate in new[] { path, path + ".bak" })
                {
                    if (!File.Exists(candidate))
                    {
                        continue;
                    }

                    try
                    {
                        var areas = ReadCheckpoint(
                            candidate, worldId, saveNumber, savedTime);

                        int restored = ProtectionAreas.RestoreHostState(areas);

                        Plugin.Log.LogInfo(
                            $"Protection restored: world={worldId}; " +
                            $"save={saveNumber}; activeAreas={restored}; " +
                            $"worldTime={network.GetTimeSeconds():F2}; " +
                            $"backup={candidate != path}");

                        return;
                    }
                    catch (Exception exception)
                    {
                        Plugin.Log.LogWarning(
                            $"Protection checkpoint rejected: " +
                            $"{candidate}: {exception.Message}");
                    }
                }

                Plugin.Log.LogError(
                    "Protection restore failed: no valid matching checkpoint.");
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError(
                    $"Protection restore failed: {exception}");
            }
        }

        private static double ReadWorldSaveTime(
            World world,
            uint saveNumber)
        {
            string path =
                world.GetSaveDirectory(world.m_fileSource)
                + "_main."
                + saveNumber.ToString(CultureInfo.InvariantCulture)
                + ".db2";

            var reader = new FileReader(path, world.m_fileSource);

            try
            {
                // The installed game's DB2 header is version, then world time.
                reader.m_binary.ReadInt32();
                double savedTime = reader.m_binary.ReadDouble();

                if (!IsFinite(savedTime))
                {
                    throw new InvalidDataException(
                        "World save contains an invalid clock value.");
                }

                return savedTime;
            }
            finally
            {
                reader.Dispose();
            }
        }

        private static void WriteCheckpoint(
            long worldId,
            uint saveNumber,
            double savedTime,
            List<Area> areas)
        {
            if (areas.Count > MaxAreas)
            {
                throw new InvalidDataException(
                    "Too many protection areas for the checkpoint format.");
            }

            var package = new ZPackage();
            package.Write(Magic);
            package.Write(FormatVersion);
            package.Write(worldId);
            package.Write((long)saveNumber);
            package.Write(savedTime);
            package.Write(areas.Count);

            foreach (var area in areas)
            {
                ValidateArea(
                    area.DeathId,
                    area.Center,
                    area.Radius,
                    area.ExpiresAt);

                package.Write(area.DeathId);
                package.Write(area.Center);
                package.Write((double)area.Radius);
                package.Write(area.ExpiresAt);
            }

            byte[] payload = package.GetArray();

            if (payload.Length > MaxFileBytes - 32)
            {
                throw new InvalidDataException(
                    "Protection checkpoint exceeds the size limit.");
            }

            byte[] checksum;

            using (var hash = SHA256.Create())
            {
                checksum = hash.ComputeHash(payload);
            }

            string path = GetPath(worldId, saveNumber);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            string temporary =
                path + "." + Guid.NewGuid().ToString("N") + ".tmp";

            try
            {
                using (var stream = new FileStream(
                    temporary,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None))
                {
                    stream.Write(payload, 0, payload.Length);
                    stream.Write(checksum, 0, checksum.Length);
                    stream.Flush(true);
                }

                if (File.Exists(path))
                {
                    File.Replace(temporary, path, path + ".bak");
                }
                else
                {
                    File.Move(temporary, path);
                }
            }
            finally
            {
                if (File.Exists(temporary))
                {
                    File.Delete(temporary);
                }
            }
        }

        private static List<Area> ReadCheckpoint(
            string path,
            long worldId,
            uint saveNumber,
            double savedTime)
        {
            long length = new FileInfo(path).Length;

            if (length < 68 || length > MaxFileBytes)
            {
                throw new InvalidDataException("Invalid checkpoint size.");
            }

            byte[] file = File.ReadAllBytes(path);

            if (file.Length < 68 || file.Length > MaxFileBytes)
            {
                throw new InvalidDataException("Invalid checkpoint size.");
            }

            int payloadLength = file.Length - 32;
            byte[] checksum;

            using (var hash = SHA256.Create())
            {
                checksum = hash.ComputeHash(file, 0, payloadLength);
            }

            for (int i = 0; i < checksum.Length; i++)
            {
                if (checksum[i] != file[payloadLength + i])
                {
                    throw new InvalidDataException(
                        "Checkpoint checksum does not match.");
                }
            }

            var payload = new byte[payloadLength];
            Buffer.BlockCopy(file, 0, payload, 0, payloadLength);

            var package = new ZPackage(payload);

            if (package.ReadInt() != Magic
                || package.ReadInt() != FormatVersion
                || package.ReadLong() != worldId
                || package.ReadLong() != saveNumber)
            {
                throw new InvalidDataException(
                    "Checkpoint does not match this world save.");
            }

            double storedTime = package.ReadDouble();

            if (!IsFinite(storedTime)
                || BitConverter.DoubleToInt64Bits(storedTime)
                    != BitConverter.DoubleToInt64Bits(savedTime))
            {
                throw new InvalidDataException(
                    "Checkpoint clock does not match the saved world.");
            }

            int count = package.ReadInt();

            if (count < 0 || count > MaxAreas)
            {
                throw new InvalidDataException(
                    "Invalid checkpoint area count.");
            }

            var areas = new List<Area>(count);
            var identities = new HashSet<string>();

            for (int i = 0; i < count; i++)
            {
                string deathId = package.ReadString();
                Vector3 center = package.ReadVector3();
                double radius = package.ReadDouble();
                double expiresAt = package.ReadDouble();

                ValidateArea(deathId, center, radius, expiresAt);

                if (!identities.Add(deathId))
                {
                    throw new InvalidDataException(
                        "Checkpoint contains a duplicate death ID.");
                }

                areas.Add(new Area(
                    deathId, center, (float)radius, expiresAt));
            }

            return areas;
        }

        private static void ValidateArea(
            string deathId,
            Vector3 center,
            double radius,
            double expiresAt)
        {
            if (string.IsNullOrEmpty(deathId)
                || deathId.Length > 128
                || !IsFinite(center.x)
                || !IsFinite(center.y)
                || !IsFinite(center.z)
                || !IsFinite(radius)
                || radius < 1.0
                || radius > 500.0
                || !IsFinite(expiresAt))
            {
                throw new InvalidDataException(
                    "Checkpoint contains an invalid protection area.");
            }
        }

        private static string GetPath(long worldId, uint saveNumber)
        {
            if (string.IsNullOrEmpty(_directory))
            {
                throw new InvalidOperationException(
                    "Protection persistence has not been initialized.");
            }

            return Path.Combine(
                _directory,
                worldId.ToString(CultureInfo.InvariantCulture),
                "save-" + saveNumber.ToString(CultureInfo.InvariantCulture)
                    + ".qg");
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        internal static void Reset()
        {
            lock (Gate)
            {
                _prepared = null;
            }

            _active = null;
        }
    }
}
