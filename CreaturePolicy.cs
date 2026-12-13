using System;
using UnityEngine;

namespace QuietGround
{
    internal static class CreaturePolicy
    {
        internal static bool IsEligibleDeath(
            Character creature,
            out string reason)
        {
            if (creature.IsPlayer())
            {
                reason = "player";
                return false;
            }

            if (creature.IsTamed())
            {
                reason = "tamed creature";
                return false;
            }

            return IsEligiblePrefab(creature.gameObject, out reason);
        }

        internal static bool IsEligiblePrefab(
            GameObject prefab,
            out string reason)
        {
            var creature = prefab.GetComponent<Character>();

            if (creature == null)
            {
                reason = "no Character component";
                return false;
            }

            var prefabName = prefab.name;
            const string cloneSuffix = "(Clone)";

            if (prefabName.EndsWith(cloneSuffix, StringComparison.Ordinal))
            {
                prefabName = prefabName.Substring(0, prefabName.Length - cloneSuffix.Length);
            }

            if (string.Equals(prefabName, "Boar", StringComparison.OrdinalIgnoreCase)
                || string.Equals(prefabName, "Deer", StringComparison.OrdinalIgnoreCase))
            {
                reason = "excluded wildlife";
                return false;
            }

            if (creature.m_boss)
            {
                reason = "boss";
                return false;
            }

            var monsterAI = prefab.GetComponent<MonsterAI>();

            if (monsterAI == null)
            {
                reason = "no monster AI";
                return false;
            }

            if (monsterAI.IsAggravatable())
            {
                reason = "neutral creature that can be aggravated";
                return false;
            }

            switch (creature.GetFaction())
            {
                case Character.Faction.ForestMonsters:
                case Character.Faction.Undead:
                case Character.Faction.Demon:
                case Character.Faction.MountainMonsters:
                case Character.Faction.SeaMonsters:
                case Character.Faction.PlainsMonsters:
                case Character.Faction.MistlandsMonsters:
                case Character.Faction.DeepNorth:
                    reason = "hostile monster";
                    return true;

                default:
                    reason = "excluded faction";
                    return false;
            }
        }
    }
}
