using System;
using System.Collections.Generic;
using UnityEngine;

namespace QuietGround
{
    internal static class ProtectionAreas
    {
        internal const double DurationSeconds = 300.0;

        internal sealed class Area
        {
            internal readonly string DeathId;
            internal readonly Vector3 Center;
            internal readonly float Radius;
            internal readonly double ExpiresAt;

            internal Area(
                string deathId,
                Vector3 center,
                float radius,
                double expiresAt)
            {
                DeathId = deathId;
                Center = center;
                Radius = radius;
                ExpiresAt = expiresAt;
            }
        }

        private static readonly List<Area> Areas = new List<Area>();
        private static ZNet? _session;

        internal static bool IsSoloSession()
        {
            return TryGetTime(out _);
        }

        internal static Area? CaptureDeath(string deathId, Vector3 center)
        {
            var network = ZNet.instance;

            if (network == null || network.GetWorld() == null)
            {
                return null;
            }

            return new Area(
                deathId,
                center,
                Plugin.RadiusMeters,
                network.GetTimeSeconds() + DurationSeconds);
        }

        internal static void Add(Area area)
        {
            if (!TryGetTime(out var now) || now >= area.ExpiresAt)
            {
                return;
            }

            RemoveExpired(now);

            foreach (var existing in Areas)
            {
                if (existing.DeathId == area.DeathId)
                {
                    return;
                }
            }

            Areas.Add(area);

            Plugin.Log.LogInfo(
                $"Protection added: id={area.DeathId}; " +
                $"center=({area.Center.x:F1}, {area.Center.z:F1}); " +
                $"radius={area.Radius:F1}; " +
                $"expiresAt={area.ExpiresAt:F2}; activeAreas={Areas.Count}");
        }

        internal static bool TryGetProtection(
                Vector3 position,
                out double remainingSeconds)
        {
            remainingSeconds = 0.0;

            if (!TryGetTime(out var now))
            {
                return false;
            }

            RemoveExpired(now);

            foreach (var area in Areas)
            {
                double dx = (double)position.x - area.Center.x;
                double dz = (double)position.z - area.Center.z;
                double radiusSquared = (double)area.Radius * area.Radius;

                if (dx * dx + dz * dz <= radiusSquared)
                {
                    remainingSeconds = Math.Max(
                        remainingSeconds,
                        area.ExpiresAt - now);
                }
            }

            return remainingSeconds > 0.0;
        }

        internal static void Tick()
        {
            if (TryGetTime(out var now))
            {
                RemoveExpired(now);
            }
        }

        internal static void Clear()
        {
            Areas.Clear();
            _session = null;
        }

        private static bool TryGetTime(out double now)
        {
            now = 0.0;
            var network = ZNet.instance;

            if (network == null)
            {
                Clear();
                return false;
            }

            if (!ReferenceEquals(_session, network))
            {
                Areas.Clear();
                _session = network;
            }

            if (!network.IsServer() || Player.m_localPlayer == null)
            {
                return false;
            }

            // This prototype has no multiplayer synchronization yet.
            if (network.GetPlayerList().Count > 1)
            {
                Areas.Clear();
                return false;
            }

            now = network.GetTimeSeconds();
            return true;
        }

        private static void RemoveExpired(double now)
        {
            for (int i = Areas.Count - 1; i >= 0; i--)
            {
                if (now >= Areas[i].ExpiresAt)
                {
                    Plugin.Log.LogInfo(
                        $"Protection expired: id={Areas[i].DeathId}; " +
                        $"worldTime={now:F2}");

                    Areas.RemoveAt(i);
                }
            }
        }
    }
}
