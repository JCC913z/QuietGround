using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace QuietGround
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.jcc913z.quietground";
        public const string PluginName = "Quiet Ground";
        public const string PluginVersion = "0.1.1";

        internal static ManualLogSource Log { get; private set; } = null!;

        private Harmony? _harmony;

        private void Awake()
        {
            Log = Logger;

            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll(typeof(Plugin).Assembly);

            Logger.LogInfo("Quiet Ground loaded. Death logging enabled.");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }
    }
}
