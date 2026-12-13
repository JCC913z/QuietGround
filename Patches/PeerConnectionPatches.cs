using System;
using HarmonyLib;
using QuietGround.Networking;

namespace QuietGround.Patches
{
    [HarmonyPatch(typeof(ZNet), "OnNewConnection")]
    internal static class PeerRegistrationPatch
    {
        private static void Prefix(ZNetPeer peer)
        {
            try
            {
                PeerHandshake.RegisterPeer(peer);
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError(
                    $"Network registration failed: {exception}");
            }
        }

        private static void Postfix(
            ZNetPeer peer,
            bool __runOriginal)
        {
            if (!__runOriginal)
            {
                return;
            }

            try
            {
                PeerHandshake.StartHandshake(peer);
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError(
                    $"Network version sending failed: {exception}");
            }
        }
    }

    [HarmonyPatch(typeof(ZNet), "RPC_PeerInfo")]
    internal static class PeerInfoCompatibilityPatch
    {
        private static bool Prefix(ZRpc rpc)
        {
            try
            {
                return PeerHandshake.AllowPeerInfo(rpc);
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError(
                    $"Network compatibility check failed: {exception}");

                PeerHandshake.Reject(
                    rpc, "Quiet Ground compatibility check failed.");

                return false;
            }
        }
    }

    [HarmonyPatch(typeof(ZRoutedRpc), nameof(ZRoutedRpc.AddPeer))]
    internal static class PeerReadyPatch
    {
        private static void Postfix(ZNetPeer peer)
        {
            try
            {
                PeerHandshake.OnPeerReady(peer);
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError(
                    $"Network handshake failed: {exception}");
            }
        }
    }

    [HarmonyPatch(typeof(ZNet), nameof(ZNet.Disconnect))]
    internal static class PeerDisconnectPatch
    {
        private static void Prefix(ZNetPeer peer)
        {
            PeerHandshake.ForgetPeer(peer);
        }
    }
}