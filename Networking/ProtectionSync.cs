using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace QuietGround.Networking
{
    internal static class ProtectionSync
    {
        private const int ProtocolVersion = 2;
        private const int MaxSnapshotAreas = 4096;

        private const string RequestRpc =
            Plugin.PluginGuid + ".RequestProtection";

        private const string SnapshotRpc =
            Plugin.PluginGuid + ".ProtectionSnapshot";

        private static ZRpc? _server;
        private static float _nextRequest;

        internal static void RegisterPeer(ZRpc rpc)
        {
            rpc.Register(RequestRpc, OnRequest);
            rpc.Register<ZPackage>(SnapshotRpc, OnSnapshot);
        }

        internal static void Tick()
        {
            var network = ZNet.instance;

            if (network == null || network.GetWorld() == null)
            {
                Reset();
                return;
            }

            if (network.IsServer())
            {
                if (ProtectionAreas.NeedsBroadcast)
                {
                    BroadcastSnapshot();
                }

                return;
            }

            var server = network.GetServerRPC();

            if (!ReferenceEquals(_server, server))
            {
                _server = server;
                _nextRequest = 0f;
            }

            if (server == null
                || !PeerHandshake.HasAccepted(server)
                || ProtectionAreas.IsReady
                || Time.unscaledTime < _nextRequest)
            {
                return;
            }

            _nextRequest = Time.unscaledTime + 2f;

            try
            {
                server.Invoke(RequestRpc);
                Plugin.DebugLog("Protection snapshot requested.");
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError(
                    $"Protection request failed: {exception}");
            }
        }

        internal static void BroadcastSnapshot()
        {
            var network = ZNet.instance;

            if (network == null || !network.IsServer())
            {
                return;
            }

            try
            {
                var areas = ProtectionAreas.GetSnapshot(
                    out var worldId,
                    out var revision,
                    out var worldTime);

                bool allSent = true;

                foreach (var peer in network.GetPeers())
                {
                    if (!peer.IsReady()
                        || !PeerHandshake.HasAccepted(peer.m_rpc))
                    {
                        continue;
                    }

                    try
                    {
                        SendSnapshot(
                            peer.m_rpc, worldId, revision, worldTime, areas);
                    }
                    catch (Exception exception)
                    {
                        allSent = false;

                        Plugin.Log.LogError(
                            $"Protection snapshot sending failed: {exception}");
                    }
                }

                if (allSent)
                {
                    ProtectionAreas.MarkBroadcastComplete(revision);
                }
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError(
                    $"Protection broadcast failed: {exception}");
            }
        }

        private static void OnRequest(ZRpc rpc)
        {
            var network = ZNet.instance;

            if (network == null || !network.IsServer()
                || !IsAcceptedPeer(network, rpc))
            {
                return;
            }

            try
            {
                var areas = ProtectionAreas.GetSnapshot(
                    out var worldId,
                    out var revision,
                    out var worldTime);

                SendSnapshot(rpc, worldId, revision, worldTime, areas);
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError(
                    $"Protection snapshot reply failed: {exception}");
            }
        }

        private static void SendSnapshot(
            ZRpc rpc,
            long worldId,
            long revision,
            double worldTime,
            List<ProtectionAreas.Area> areas)
        {
            if (areas.Count > MaxSnapshotAreas)
            {
                throw new InvalidDataException(
                    "Protection snapshot exceeds the protocol limit.");
            }

            var package = new ZPackage();
            package.Write(ProtocolVersion);
            package.Write(worldId);
            package.Write(revision);
            package.Write(worldTime);
            package.Write(ProtectionAreas.Enabled);
            package.Write(ProtectionAreas.Activation);
            package.Write(ProtectionAreas.SpawnWhitelist);
            package.Write(areas.Count);

            foreach (var area in areas)
            {
                package.Write(area.DeathId);
                package.Write(area.Center);
                package.Write((double)area.Radius);
                package.Write(area.ExpiresAt);
            }

            rpc.Invoke(SnapshotRpc, package);

            Plugin.DebugLog(
                $"Protection snapshot sent: revision={revision}; " +
                $"areas={areas.Count}; world={worldId}");
        }

        private static void OnSnapshot(ZRpc rpc, ZPackage package)
        {
            var network = ZNet.instance;

            if (network == null || network.GetWorld() == null
                || network.IsServer()
                || !ReferenceEquals(network.GetServerRPC(), rpc)
                || !PeerHandshake.HasAccepted(rpc))
            {
                return;
            }

            try
            {
                int protocol = package.ReadInt();
                long worldId = package.ReadLong();
                long revision = package.ReadLong();
                double hostTime = package.ReadDouble();
                bool enabled = package.ReadBool();
                long activation = package.ReadLong();
                string spawnWhitelist = package.ReadString();
                int count = package.ReadInt();

                if (protocol != ProtocolVersion
                    || worldId != network.GetWorldUID()
                    || revision < 0
                    || !IsFinite(hostTime)
                    || activation < 0
                    || (!enabled && count != 0)
                    || count < 0
                    || count > MaxSnapshotAreas
                )
                {
                    throw new InvalidDataException(
                        "Invalid protection snapshot header.");
                }

                var incoming = new List<ProtectionAreas.Area>(count);
                var identities = new HashSet<string>();

                for (int i = 0; i < count; i++)
                {
                    string deathId = package.ReadString();
                    Vector3 center = package.ReadVector3();
                    double radius = package.ReadDouble();
                    double expiresAt = package.ReadDouble();

                    if (string.IsNullOrEmpty(deathId)
                        || deathId.Length > 128
                        || !identities.Add(deathId)
                        || !IsFinite(center.x)
                        || !IsFinite(center.y)
                        || !IsFinite(center.z)
                        || !IsFinite(radius)
                        || radius < 1.0
                        || radius > 500.0
                        || !IsFinite(expiresAt))
                    {
                        throw new InvalidDataException(
                            "Invalid protection area in snapshot.");
                    }

                    incoming.Add(new ProtectionAreas.Area(
                        deathId, center, (float)radius, expiresAt));
                }

                if (ProtectionAreas.ApplySnapshot(
                    rpc,
                    worldId,
                    revision,
                    enabled,
                    activation,
                    spawnWhitelist,
                    incoming))
                {
                    _server = rpc;

                    Plugin.DebugLog(
                        $"Protection snapshot applied: revision={revision}; " +
                        $"areas={ProtectionAreas.Count}; world={worldId}; " +
                        $"hostTime={hostTime:F2}");
                }
            }
            catch (Exception exception)
            {
                ProtectionAreas.InvalidateSnapshot();

                Plugin.Log.LogError(
                    $"Protection snapshot processing failed: {exception}");
            }
        }

        private static bool IsAcceptedPeer(ZNet network, ZRpc rpc)
        {
            if (!PeerHandshake.HasAccepted(rpc))
            {
                return false;
            }

            foreach (var peer in network.GetPeers())
            {
                if (peer.IsReady() && ReferenceEquals(peer.m_rpc, rpc))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        internal static void Reset()
        {
            _server = null;
            _nextRequest = 0f;
        }
    }
}
