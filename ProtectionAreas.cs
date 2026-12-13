using System;
using System.Collections.Generic;
using UnityEngine;

namespace QuietGround
{
    internal static class ProtectionAreas
    {

        internal sealed class Area
        {
            internal readonly string DeathId;
            internal readonly Vector3 Center;
            internal readonly float Radius;
            internal readonly double ExpiresAt;

            internal Area(
                string deathId,
                Vector3 center,
                float radius,
                double expiresAt)
            {
                DeathId = deathId;
                Center = center;
                Radius = radius;
                ExpiresAt = expiresAt;
            }
        }

        private static readonly List<Area> Areas = new List<Area>();
        private static readonly HashSet<string> SeenDeaths =
            new HashSet<string>();

        private static ZNet? _session;
        private static long _worldId;
        private static long _revision;
        private static long _lastAppliedRevision = -1;
        private static ZRpc? _snapshotConnection;
        private static bool _enabled;
        private static string _spawnWhitelist = "";

        internal static long Activation { get; private set; }
        internal static bool Enabled => IsReady && _enabled;
        internal static string SpawnWhitelist => _spawnWhitelist;
        internal static bool NeedsBroadcast { get; private set; }
        internal static int Count => Areas.Count;

        internal static bool IsReady
        {
            get
            {
                if (!TryGetTime(out _))
                {
                    return false;
                }

                var network = ZNet.instance;

                return network.IsServer()
                    || (_snapshotConnection != null
                        && ReferenceEquals(
                            _snapshotConnection, network.GetServerRPC())
                        && Networking.PeerHandshake.HasAccepted(
                            _snapshotConnection));
            }
        }

        internal static Area? CaptureDeath(string deathId, Vector3 center)
        {
            if (!Enabled || !TryGetTime(out var now))
            {
                return null;
            }

            return new Area(
                deathId,
                center,
                Plugin.RadiusMeters,
                now + Plugin.DurationSeconds
            );
        }

        internal static void Add(Area observed)
        {
            AcceptDeath(observed.DeathId, observed.Center, Activation);
        }

        internal static bool AcceptDeath(string deathId, Vector3 center, long activation)
        {
            if (!TryGetTime(out var now) || !ZNet.instance.IsServer())
            {
                return false;
            }

            if (!_enabled || activation != Activation)
            {
                return false;
            }

            if (!SeenDeaths.Add(deathId))
            {
                return false;
            }

            RemoveExpired(now);

            var area = new Area(
                deathId,
                center,
                Plugin.RadiusMeters,
                now + Plugin.DurationSeconds);

            Areas.Add(area);
            _revision++;
            NeedsBroadcast = true;

            Plugin.DebugLog(
                $"Protection added: id={area.DeathId}; " +
                $"center=({center.x:F1}, {center.z:F1}); " +
                $"radius={area.Radius:F1}; worldTime={now:F2}; " +
                $"expiresAt={area.ExpiresAt:F2}; revision={_revision}; " +
                $"activeAreas={Areas.Count}");

            Networking.ProtectionSync.BroadcastSnapshot();
            return true;
        }

        internal static bool TryGetProtection(Vector3 position, out double remainingSeconds)
        {
            remainingSeconds = 0.0;

            if (!Enabled || !TryGetTime(out var now))
            {
                return false;
            }

            RemoveExpired(now);

            foreach (var area in Areas)
            {
                double dx = (double)position.x - area.Center.x;
                double dz = (double)position.z - area.Center.z;
                double radiusSquared = (double)area.Radius * area.Radius;

                if (dx * dx + dz * dz <= radiusSquared)
                {
                    remainingSeconds = Math.Max(
                        remainingSeconds,
                        area.ExpiresAt - now);
                }
            }

            return remainingSeconds > 0.0;
        }

        internal static List<Area> GetSnapshot(
            out long worldId,
            out long revision,
            out double worldTime)
        {
            if (!TryGetTime(out worldTime) || !ZNet.instance.IsServer())
            {
                throw new InvalidOperationException(
                    "Only the host can produce protection snapshots.");
            }

            RemoveExpired(worldTime);

            worldId = _worldId;
            revision = _revision;

            return new List<Area>(Areas);
        }

        internal static bool ApplySnapshot(
            ZRpc connection,
            long worldId,
            long revision,
            bool enabled,
            long activation,
            string spawnWhitelist,
            List<Area> incoming
        )
        {
            if (!TryGetTime(out var now)
                || ZNet.instance.IsServer()
                || worldId != _worldId)
            {
                return false;
            }

            if (!ReferenceEquals(_snapshotConnection, connection))
            {
                _lastAppliedRevision = -1;
            }

            if (revision <= _lastAppliedRevision)
            {
                return false;
            }

            _enabled = enabled;
            Activation = activation;
            _spawnWhitelist = spawnWhitelist;

            Areas.Clear();

            foreach (var area in incoming)
            {
                if (area.ExpiresAt > now)
                {
                    Areas.Add(area);
                }
            }

            _snapshotConnection = connection;
            _lastAppliedRevision = revision;
            return true;
        }

        internal static void MarkBroadcastComplete(long revision)
        {
            if (_revision == revision)
            {
                NeedsBroadcast = false;
            }
        }

        internal static void InvalidateSnapshot()
        {
            _snapshotConnection = null;
            _lastAppliedRevision = -1;
        }

        internal static void Tick()
        {
            if (TryGetTime(out var now))
            {
                RemoveExpired(now);
            }
        }

        internal static void Clear()
        {
            Areas.Clear();
            SeenDeaths.Clear();
            _session = null;
            _worldId = 0;
            _revision = 0;
            _lastAppliedRevision = -1;
            _snapshotConnection = null;
            NeedsBroadcast = false;
            _enabled = false;
            _spawnWhitelist = "";
            Activation = 0;
        }

        private static bool TryGetTime(out double now)
        {
            now = 0.0;
            var network = ZNet.instance;

            if (network == null || network.GetWorld() == null)
            {
                Clear();
                return false;
            }

            long worldId = network.GetWorldUID();

            if (!ReferenceEquals(_session, network) || _worldId != worldId)
            {
                Clear();
                _session = network;
                _worldId = worldId;

                if (network.IsServer())
                {
                    _enabled = Plugin.EnabledSetting.Value;
                    _spawnWhitelist = Plugin.SpawnWhitelist;
                }
            }

            now = network.GetTimeSeconds();
            return true;
        }

        private static void RemoveExpired(double now)
        {
            bool removed = false;

            for (int i = Areas.Count - 1; i >= 0; i--)
            {
                if (now >= Areas[i].ExpiresAt)
                {
                    Plugin.DebugLog(
                        $"Protection expired: id={Areas[i].DeathId}; " +
                        $"worldTime={now:F2}");

                    Areas.RemoveAt(i);
                    removed = true;
                }
            }

            if (removed && ZNet.instance.IsServer())
            {
                _revision++;
                NeedsBroadcast = true;
            }
        }

        internal static int RestoreHostState(List<Area> incoming)
        {
            if (!TryGetTime(out var now) || !ZNet.instance.IsServer())
            {
                return 0;
            }

            Areas.Clear();
            SeenDeaths.Clear();

            if (!_enabled)
            {
                _revision++;
                NeedsBroadcast = true;
                return 0;
            }

            foreach (var area in incoming)
            {
                if (area.ExpiresAt > now && SeenDeaths.Add(area.DeathId))
                {
                    Areas.Add(area);

                    Plugin.DebugLog(
                        $"Protection restored area: id={area.DeathId}; " +
                        $"expiresAt={area.ExpiresAt:F2}; " +
                        $"remaining={area.ExpiresAt - now:F2}s");
                }
            }

            _revision++;
            NeedsBroadcast = true;

            return Areas.Count;
        }

        internal static bool SetEnabled(bool enabled)
        {
            if (!TryGetTime(out _) || !ZNet.instance.IsServer())
            {
                return false;
            }

            if (_enabled == enabled)
            {
                return true;
            }

            _enabled = enabled;
            Activation++;

            Areas.Clear();

            _revision++;
            NeedsBroadcast = true;

            Networking.ProtectionSync.BroadcastSnapshot();

            try
            {
                Plugin.EnabledSetting.Value = enabled;
            }
            catch (Exception exception)
            {
                Plugin.Log.LogWarning(
                    $"Protection changed, but saving the enabled setting failed: {exception}");
            }

            Plugin.Log.LogInfo(
                $"Protection {(enabled ? "enabled" : "disabled")}; " +
                $"activeAreas=0; activation={Activation}");

            return true;
        }
    }
}
