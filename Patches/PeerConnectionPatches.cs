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
}
