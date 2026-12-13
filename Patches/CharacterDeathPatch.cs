using System;
using HarmonyLib;

namespace QuietGround.Patches
{
    [HarmonyPatch(typeof(Character), nameof(Character.OnDeath))]
    internal static class CharacterDeathPatch
    {
        private static void Prefix(Character __instance)
        {
            try
            {
                if (__instance.IsPlayer())
                {
                    return;
                }

                var view = __instance.GetComponent<ZNetView>();

                if (view == null || !view.IsValid() || !view.IsOwner())
                {
                    return;
                }

                var network = ZNet.instance;

                if (network == null)
                {
                    return;
                }

                var position = __instance.transform.position;

                Plugin.Log.LogInfo(
                    $"Death observed: creature={__instance.gameObject.name}; " +
                    $"id={view.GetZDO().m_uid}; " +
                    $"faction={__instance.GetFaction()}; " +
                    $"tamed={__instance.IsTamed()}; " +
                    $"position=({position.x:F1}, {position.y:F1}, {position.z:F1}); " +
                    $"worldTime={network.GetTimeSeconds():F2}; " +
                    $"observer={(network.IsServer() ? "host" : "client")}");
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError($"Death observation failed: {exception}");
            }
        }
    }
}
