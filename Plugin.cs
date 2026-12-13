using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace QuietGround
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.jcc913z.quietground";
        public const string PluginName = "Quiet Ground";
        public const string PluginVersion = "0.5.1";

        internal static ManualLogSource Log { get; private set; } = null!;
        internal static float RadiusMeters { get; private set; } = 100f;
        internal static bool VerboseLogging { get; private set; }

        private Harmony? _harmony;
        private float _nextCleanup;

        private void Awake()
        {
            Log = Logger;

            VerboseLogging = Config.Bind(
                "Logging",
                "VerboseLogging",
                false,
                "Enable detailed death, protection, spawn, network and save diagnostics. Restart to apply."
            ).Value;

            RadiusMeters = Config.Bind(
                "Protection",
                "RadiusMeters",
                100f,
                new ConfigDescription(
                    "Horizontal protection radius around each qualifying death.",
                    new AcceptableValueRange<float>(1f, 500f))
            ).Value;

            Persistence.ProtectionPersistence.Initialize(Paths.ConfigPath);
            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(Plugin).Assembly);

            Logger.LogInfo(
                $"Quiet Ground {PluginVersion} loaded. " +
                $"Local radius setting={RadiusMeters:F1}m; " +
                $"duration=300 world seconds; verbose logging={VerboseLogging}."
            );
        }

        internal static void DebugLog(object message)
        {
            if (VerboseLogging)
            {
                Log.LogInfo(message);
            }
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextCleanup)
            {
                return;
            }

            _nextCleanup = Time.unscaledTime + 1f;

            Networking.PeerHandshake.Tick();
            ProtectionAreas.Tick();
            Networking.DeathReports.Tick();
            Networking.ProtectionSync.Tick();
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
            ProtectionAreas.Clear();
            Networking.PeerHandshake.Reset();
            Networking.DeathReports.Reset();
            Networking.ProtectionSync.Reset();
            Persistence.ProtectionPersistence.Reset();
        }
    }
}
