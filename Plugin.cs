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
        public const string PluginVersion = "0.6.0";

        internal static ManualLogSource Log { get; private set; } = null!;
        internal static float RadiusMeters { get; private set; } = 100f;
        internal static int DurationSeconds { get; private set; } = 300;
        internal static ConfigEntry<bool> EnabledSetting { get; private set; } = null!;
        internal static string SpawnWhitelist { get; private set; } = "";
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

            DurationSeconds = Config.Bind(
                "Protection",
                "DurationSeconds",
                300,
                new ConfigDescription(
                    "Protection duration in world seconds. " +
                    "300 is about five minutes at normal speed. " +
                    "Sleep accelerates expiration.",
                    new AcceptableValueRange<int>(1, int.MaxValue))
            ).Value;

            EnabledSetting = Config.Bind(
                "Protection",
                "Enabled",
                true,
                "Enable protection. The host can change this in game with quietground on/off."
            );

            SpawnWhitelist = Config.Bind(
                "Protection",
                "SpawnWhitelist",
                "",
                "Comma-separated creature prefab names that may spawn inside protection areas. " +
                "Example: Greyling, Greydwarf_Shaman. Host setting; restart to apply."
            ).Value;

            Persistence.ProtectionPersistence.Initialize(Paths.ConfigPath);
            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(Plugin).Assembly);

            Logger.LogInfo(
                $"Quiet Ground {PluginVersion} loaded. " +
                $"Local radius setting={RadiusMeters:F1}m; " +
                $"duration={DurationSeconds} world seconds; verbose logging={VerboseLogging}."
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
