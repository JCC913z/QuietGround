using System;
using HarmonyLib;
using QuietGround.Persistence;

namespace QuietGround.Patches
{
    [HarmonyPatch(typeof(ZDOMan), "PrepareSave", new Type[] { })]
    internal static class ProtectionSavePreparationPatch
    {
        private static void Postfix(
            ZDOMan __instance,
            bool __runOriginal)
        {
            if (__runOriginal)
            {
                ProtectionPersistence.PrepareSave(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(ZNet), "SaveWorldThread")]
    internal static class ProtectionSaveWorkerPatch
    {
        private static void Prefix(ZNet __instance)
        {
            ProtectionPersistence.BeginWorker(__instance);
        }

        private static Exception? Finalizer(Exception? __exception)
        {
            ProtectionPersistence.EndWorker();
            return __exception;
        }
    }

    [HarmonyPatch(typeof(SaveSystem), nameof(SaveSystem.EndSave))]
    internal static class ProtectionSaveCommitPatch
    {
        private static void Prefix(out uint __state)
        {
            __state = SaveSystem.GetSaveNumber();
        }

        private static void Postfix(
            bool writeOK,
            uint __state,
            bool __runOriginal)
        {
            if (__runOriginal && writeOK)
            {
                ProtectionPersistence.Commit(__state);
            }
        }
    }

    [HarmonyPatch(typeof(ZNet), "ServerLoadWorld")]
    internal static class ProtectionWorldLoadPatch
    {
        private static void Postfix(
            ZNet __instance,
            bool __runOriginal)
        {
            if (__runOriginal)
            {
                ProtectionPersistence.Load(__instance);
            }
        }
    }
}
