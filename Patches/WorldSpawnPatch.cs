using System;
using HarmonyLib;
using UnityEngine;

namespace QuietGround.Patches
{
    [HarmonyPatch(typeof(SpawnSystem), "Spawn")]
    internal static class WorldSpawnPatch
    {
        private static bool Prefix(
            SpawnSystem.SpawnData critter,
            Vector3 spawnPoint,
            bool eventSpawner)
        {
            try
            {
                if (eventSpawner || SpawnSystem.m_nospawn)
                {
                    return true;
                }

                if (!CreaturePolicy.IsEligiblePrefab(
                    critter.m_prefab, out _))
                {
                    return true;
                }

                if (!ProtectionAreas.IsReady)
                {
                    return false;
                }

                if (!ProtectionAreas.Enabled)
                {
                    return true;
                }

                if (CreaturePolicy.IsSpawnWhitelisted(critter.m_prefab))
                {
                    Plugin.DebugLog(
                        $"Spawn allowed by whitelist: prefab={critter.m_prefab.name}");

                    return true;
                }

                if (ProtectionAreas.TryGetProtection(
                    spawnPoint, out var remaining))
                {
                    Plugin.DebugLog(
                        $"Spawn blocked: prefab={critter.m_prefab.name}; " +
                        $"position=({spawnPoint.x:F1}, {spawnPoint.z:F1}); " +
                        $"remaining={remaining:F2}s");

                    return false;
                }

                Plugin.DebugLog(
                    $"Spawn allowed: prefab={critter.m_prefab.name}; " +
                    $"position=({spawnPoint.x:F1}, {spawnPoint.z:F1})");

                return true;
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError($"Spawn check failed: {exception}");
                return true;
            }
        }
    }
}
