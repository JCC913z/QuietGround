using System;
using HarmonyLib;

namespace QuietGround.Patches
{
    [HarmonyPatch(typeof(Character), nameof(Character.OnDeath))]
    internal static class CharacterDeathPatch
    {
        private static void Prefix(
            Character __instance,
            out ProtectionAreas.Area? __state)
        {
            __state = null;

            try
            {
                if (__instance.IsPlayer() || !__instance.IsOwner())
                {
                    return;
                }

                var network = ZNet.instance;

                if (network == null)
                {
                    return;
                }

                var eligible = CreaturePolicy.IsEligibleDeath(
                    __instance, out var reason);

                var position = __instance.transform.position;
                var deathId = __instance.GetZDOID().ToString();

                Plugin.Log.LogInfo(
                    $"Death observed: creature={__instance.gameObject.name}; " +
                    $"eligible={eligible}; reason={reason}; id={deathId}; " +
                    $"worldTime={network.GetTimeSeconds():F2}");

                if (eligible)
                {
                    __state = ProtectionAreas.CaptureDeath(
                        deathId, position);
                }
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError($"Death observation failed: {exception}");
            }
        }

        private static void Postfix(
            ProtectionAreas.Area? __state,
            bool __runOriginal)
        {
            if (!__runOriginal || __state == null)
            {
                return;
            }

            try
            {
                ProtectionAreas.Add(__state);
                QuietGround.Networking.DeathReports.Submit(__state.DeathId, __state.Center);
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError($"Protection creation failed: {exception}");
            }
        }
    }
}
