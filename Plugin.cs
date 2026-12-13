using BepInEx;

namespace QuietGround
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.jcc913z.quietground";
        public const string PluginName = "Quiet Ground";
        public const string PluginVersion = "0.1.0";

        private void Awake()
        {
            Logger.LogInfo("Quiet Ground loaded.");
        }
    }
}
