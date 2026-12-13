using System;
using System.Collections.Generic;
using UnityEngine;

namespace QuietGround.Networking
{
    internal static class DeathReports
    {
        private const string ReportRpc =
            Plugin.PluginGuid + ".DeathReport";

        private static readonly Dictionary<
            string,
            (Vector3 Position, long Activation)> Pending =
            new Dictionary<string, (Vector3 Position, long Activation)>();

        private static readonly HashSet<string> Received =
            new HashSet<string>();

        private static ZNet? _session;
        private static long _worldId;

        internal static void RegisterPeer(ZRpc rpc)
        {
            rpc.Register<ZPackage>(ReportRpc, OnReport);
        }

        internal static void Submit(string deathId, Vector3 position)
        {
            var network = CurrentNetwork();

            if (network == null
                || network.IsServer()
                || !ProtectionAreas.Enabled
            )
            {
                return;
            }

            Pending[deathId] = (position, ProtectionAreas.Activation);
            Tick();
        }

        internal static void Tick()
        {
            var network = CurrentNetwork();

            if (network == null || network.IsServer() || Pending.Count == 0)
            {
                return;
            }

            if (!ProtectionAreas.Enabled)
            {
                Pending.Clear();
                return;
            }

            var server = network.GetServerRPC();

            if (server == null || !PeerHandshake.HasAccepted(server))
            {
                return;
            }

            try
            {
                foreach (var report in Pending)
                {
                    if (report.Value.Activation != ProtectionAreas.Activation)
                    {
                        continue;
                    }

                    var package = new ZPackage();
                    package.Write(_worldId);
                    package.Write(report.Key);
                    package.Write(report.Value.Position);
                    package.Write(report.Value.Activation);

                    server.Invoke(ReportRpc, package);

                    Plugin.DebugLog(
                        $"Death report sent: id={report.Key}; " +
                        $"world={_worldId}");
                }

                Pending.Clear();
            }
            catch (Exception exception)
            {
                // Retain pending reports for another attempt.
                Plugin.Log.LogError($"Death report sending failed: {exception}");
            }
        }

        private static void OnReport(ZRpc rpc, ZPackage package)
        {
            try
            {
                var network = CurrentNetwork();

                if (network == null || !network.IsServer()
                    || !PeerHandshake.HasAccepted(rpc))
                {
                    return;
                }

                ZNetPeer? sender = null;

                foreach (var peer in network.GetPeers())
                {
                    if (ReferenceEquals(peer.m_rpc, rpc) && peer.IsReady())
                    {
                        sender = peer;
                        break;
                    }
                }

                if (sender == null)
                {
                    return;
                }

                long worldId = package.ReadLong();
                string deathId = package.ReadString();
                Vector3 position = package.ReadVector3();
                long activation = package.ReadLong();

                if (worldId != _worldId
                    || string.IsNullOrEmpty(deathId)
                    || deathId.Length > 128
                    || !IsFinite(position.x)
                    || !IsFinite(position.y)
                    || !IsFinite(position.z))
                {
                    Plugin.Log.LogWarning("Invalid death report ignored.");
                    return;
                }

                if (!ProtectionAreas.Enabled || activation != ProtectionAreas.Activation)
                {
                    return;
                }

                if (!Received.Add(deathId))
                {
                    return;
                }

                ProtectionAreas.AcceptDeath(deathId, position, activation);

                Plugin.DebugLog(
                    $"Death report received: peer={sender.m_playerName}; " +
                    $"id={deathId}; world={worldId}; " +
                    $"position=({position.x:F1}, {position.y:F1}, {position.z:F1})");
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError($"Death report processing failed: {exception}");
            }
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        internal static void Reset()
        {
            Pending.Clear();
            Received.Clear();
            _session = null;
            _worldId = 0;
        }

        private static ZNet? CurrentNetwork()
        {
            var network = ZNet.instance;

            if (network == null || network.GetWorld() == null)
            {
                Reset();
                return null;
            }

            long worldId = network.GetWorldUID();

            if (!ReferenceEquals(_session, network) || _worldId != worldId)
            {
                Reset();
                _session = network;
                _worldId = worldId;
            }

            return network;
        }
    }
}
