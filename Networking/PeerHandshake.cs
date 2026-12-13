using System.Collections.Generic;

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

        private static ZNet? _session;

        internal static void RegisterPeer(ZNetPeer peer)
        {
            if (CurrentNetwork() == null || Registered.Contains(peer.m_rpc))
            {
                return;
            }

            peer.m_rpc.Register<string>(HelloRpc, OnHello);
            peer.m_rpc.Register<bool, string>(ReplyRpc, OnReply);

            DeathReports.RegisterPeer(peer.m_rpc);
            ProtectionSync.RegisterPeer(peer.m_rpc);

            Registered.Add(peer.m_rpc);
            Plugin.Log.LogInfo("Network handlers registered.");
        }

        internal static void OnPeerReady(ZNetPeer peer)
        {
            var network = CurrentNetwork();

            if (network == null || network.IsServer() || !peer.IsReady())
            {
                return;
            }

            Plugin.Log.LogInfo(
                $"Sending network handshake: version={Plugin.PluginVersion}");

            peer.m_rpc.Invoke(HelloRpc, Plugin.PluginVersion);
        }

        private static void OnHello(ZRpc rpc, string version)
        {
            var network = CurrentNetwork();

            if (network == null || !network.IsServer())
            {
                return;
            }

            ZNetPeer? sender = null;

            foreach (var peer in network.GetPeers())
            {
                if (ReferenceEquals(peer.m_rpc, rpc))
                {
                    sender = peer;
                    break;
                }
            }

            if (sender == null || !sender.IsReady())
            {
                return;
            }

            bool compatible = version == Plugin.PluginVersion;

            if (compatible)
            {
                if (Accepted.Add(rpc))
                {
                    Plugin.Log.LogInfo(
                        $"Network handshake accepted: " +
                        $"peer={sender.m_playerName}; version={version}; " +
                        $"world={network.GetWorldUID()}");
                }
            }
            else
            {
                Plugin.Log.LogError(
                    $"Network version mismatch: peer={version}; " +
                    $"server={Plugin.PluginVersion}");
            }

            rpc.Invoke(ReplyRpc, compatible, Plugin.PluginVersion);
        }

        private static void OnReply(
            ZRpc rpc,
            bool accepted,
            string serverVersion)
        {
            var network = CurrentNetwork();

            if (network == null || network.IsServer()
                || !ReferenceEquals(network.GetServerRPC(), rpc))
            {
                return;
            }

            if (!accepted || serverVersion != Plugin.PluginVersion)
            {
                Plugin.Log.LogError(
                    $"Network handshake rejected: " +
                    $"local={Plugin.PluginVersion}; server={serverVersion}");
                return;
            }

            if (Accepted.Add(rpc))
            {
                Plugin.Log.LogInfo(
                    $"Network handshake complete: " +
                    $"serverVersion={serverVersion}; " +
                    $"world={network.GetWorldUID()}");
            }
        }

        internal static void Reset()
        {
            Registered.Clear();
            Accepted.Clear();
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

        internal static bool HasAccepted(ZRpc rpc)
        {
            CurrentNetwork();
            return Accepted.Contains(rpc);
        }
    }
}
