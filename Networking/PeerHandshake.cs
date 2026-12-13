using System;
using System.Collections.Generic;
using UnityEngine;

namespace QuietGround.Networking
{
    internal static class PeerHandshake
    {
        private const string HelloRpc =
            Plugin.PluginGuid + ".Hello";

        private const string ReplyRpc =
            Plugin.PluginGuid + ".HelloReply";

        private static readonly HashSet<ZRpc> Registered =
            new HashSet<ZRpc>();

        private static readonly HashSet<ZRpc> Accepted =
            new HashSet<ZRpc>();

        private static readonly HashSet<ZRpc> Rejected =
            new HashSet<ZRpc>();

        private static readonly Dictionary<ZRpc, float> DisconnectAt =
            new Dictionary<ZRpc, float>();

        private static ZNet? _session;
        private static ZRpc? _serverConnection;

        internal static void RegisterPeer(ZNetPeer peer)
        {
            var network = CurrentNetwork();

            if (network == null || Registered.Contains(peer.m_rpc))
            {
                return;
            }

            peer.m_rpc.Register<string>(HelloRpc, OnHello);
            peer.m_rpc.Register<bool, string>(ReplyRpc, OnReply);

            DeathReports.RegisterPeer(peer.m_rpc);
            ProtectionSync.RegisterPeer(peer.m_rpc);

            Registered.Add(peer.m_rpc);

            if (!network.IsServer())
            {
                _serverConnection = peer.m_rpc;
            }

            Plugin.Log.LogInfo("Network handlers registered.");
        }

        internal static void StartHandshake(ZNetPeer peer)
        {
            var network = CurrentNetwork();

            if (network == null
                || network.IsServer()
                || !Registered.Contains(peer.m_rpc)
                || Rejected.Contains(peer.m_rpc))
            {
                return;
            }

            peer.m_rpc.Invoke(HelloRpc, Plugin.PluginVersion);

            Plugin.Log.LogInfo(
                $"Network version sent: version={Plugin.PluginVersion}");
        }

        internal static bool AllowPeerInfo(ZRpc rpc)
        {
            var network = CurrentNetwork();

            if (network == null || FindPeer(network, rpc) == null)
            {
                return false;
            }

            if (HasAccepted(rpc))
            {
                return true;
            }

            Reject(
                rpc,
                "Matching Quiet Ground version handshake was not completed.");

            return false;
        }

        private static void OnHello(ZRpc rpc, string version)
        {
            var network = CurrentNetwork();

            if (network == null
                || !network.IsServer()
                || !Registered.Contains(rpc)
                || FindPeer(network, rpc) == null
                || Rejected.Contains(rpc))
            {
                return;
            }

            bool compatible = version == Plugin.PluginVersion;

            if (compatible)
            {
                Accepted.Add(rpc);

                Plugin.Log.LogInfo(
                    $"Network version accepted: clientVersion={version}");

                rpc.Invoke(ReplyRpc, true, Plugin.PluginVersion);
            }
            else
            {
                rpc.Invoke(ReplyRpc, false, Plugin.PluginVersion);

                Reject(
                    rpc,
                    $"Client version={version}; " +
                    $"host version={Plugin.PluginVersion}.");
            }
        }

        private static void OnReply(
            ZRpc rpc,
            bool accepted,
            string serverVersion)
        {
            var network = CurrentNetwork();

            if (network == null
                || network.IsServer()
                || !ReferenceEquals(_serverConnection, rpc)
                || FindPeer(network, rpc) == null
                || Rejected.Contains(rpc))
            {
                return;
            }

            if (!accepted || serverVersion != Plugin.PluginVersion)
            {
                Reject(
                    rpc,
                    $"Client version={Plugin.PluginVersion}; " +
                    $"host version={serverVersion}.");

                return;
            }

            Accepted.Add(rpc);

            Plugin.Log.LogInfo(
                $"Network version accepted: serverVersion={serverVersion}");
        }

        internal static void OnPeerReady(ZNetPeer peer)
        {
            var network = CurrentNetwork();

            if (network == null || !peer.IsReady())
            {
                return;
            }

            if (!HasAccepted(peer.m_rpc))
            {
                Reject(
                    peer.m_rpc,
                    "Peer became ready without Quiet Ground approval.");

                return;
            }

            if (network.IsServer())
            {
                Plugin.Log.LogInfo(
                    $"Network handshake accepted: " +
                    $"peer={peer.m_playerName}; " +
                    $"version={Plugin.PluginVersion}; " +
                    $"world={network.GetWorldUID()}");
            }
            else
            {
                Plugin.Log.LogInfo(
                    $"Network handshake complete: " +
                    $"serverVersion={Plugin.PluginVersion}; " +
                    $"world={network.GetWorldUID()}");
            }
        }

        internal static bool HasAccepted(ZRpc rpc)
        {
            CurrentNetwork();

            return Accepted.Contains(rpc) && !Rejected.Contains(rpc);
        }

        internal static void Reject(ZRpc rpc, string reason)
        {
            var network = CurrentNetwork();

            if (network == null || !Rejected.Add(rpc))
            {
                return;
            }

            Accepted.Remove(rpc);

            Plugin.Log.LogError(
                $"Network connection rejected: " +
                $"Quiet Ground {Plugin.PluginVersion} required. {reason}");

            if (network.IsServer())
            {
                // Allow time for the remote game to receive the error.
                DisconnectAt[rpc] = Time.unscaledTime + 10f;

                try
                {
                    rpc.Invoke(
                        "Error",
                        (int)ZNet.ConnectionStatus.ErrorVersion);
                }
                catch (Exception exception)
                {
                    Plugin.Log.LogError(
                        $"Network rejection response failed: {exception}");
                }
            }
            else
            {
                ZNet.SetExternalError(
                    ZNet.ConnectionStatus.ErrorVersion);

                DisconnectAt[rpc] = Time.unscaledTime;
            }
        }

        internal static void Tick()
        {
            var network = CurrentNetwork();

            if (network == null || DisconnectAt.Count == 0)
            {
                return;
            }

            var pending =
                new List<KeyValuePair<ZRpc, float>>(DisconnectAt);

            foreach (var entry in pending)
            {
                if (Time.unscaledTime < entry.Value)
                {
                    continue;
                }

                var peer = FindPeer(network, entry.Key);

                if (peer == null)
                {
                    ForgetRpc(entry.Key);
                    continue;
                }

                try
                {
                    network.Disconnect(peer);
                }
                catch (Exception exception)
                {
                    Plugin.Log.LogError(
                        $"Network disconnection failed: {exception}");
                }
            }
        }

        internal static void ForgetPeer(ZNetPeer peer)
        {
            CurrentNetwork();
            ForgetRpc(peer.m_rpc);
        }

        private static void ForgetRpc(ZRpc rpc)
        {
            Registered.Remove(rpc);
            Accepted.Remove(rpc);
            Rejected.Remove(rpc);
            DisconnectAt.Remove(rpc);

            if (ReferenceEquals(_serverConnection, rpc))
            {
                _serverConnection = null;
            }
        }

        private static ZNetPeer? FindPeer(ZNet network, ZRpc rpc)
        {
            foreach (var peer in network.GetPeers())
            {
                if (ReferenceEquals(peer.m_rpc, rpc))
                {
                    return peer;
                }
            }

            return null;
        }

        internal static void Reset()
        {
            Registered.Clear();
            Accepted.Clear();
            Rejected.Clear();
            DisconnectAt.Clear();
            _serverConnection = null;
            _session = null;
        }

        private static ZNet? CurrentNetwork()
        {
            var network = ZNet.instance;

            if (!ReferenceEquals(_session, network))
            {
                Reset();
                _session = network;
            }

            return network;
        }
    }
}