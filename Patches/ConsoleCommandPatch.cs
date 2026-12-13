using System;
using HarmonyLib;

namespace QuietGround.Patches
{
    [HarmonyPatch(typeof(Terminal), "InitTerminal")]
    internal static class ConsoleCommandPatch
    {
        private static void Postfix()
        {
            new Terminal.ConsoleCommand(
                "quietground",
                "quietground on | off | status",
                HandleCommand);
        }

        private static void HandleCommand(Terminal.ConsoleEventArgs args)
        {
            try
            {
                if (args.Length != 2)
                {
                    args.Context.AddString(
                        "Usage: quietground on | off | status");
                    return;
                }

                string action = args.Args[1].ToLowerInvariant();

                if (action != "on"
                    && action != "off"
                    && action != "status")
                {
                    args.Context.AddString(
                        "Usage: quietground on | off | status");
                    return;
                }

                var network = ZNet.instance;

                if (network == null
                    || network.GetWorld() == null
                    || network.GetWorld().m_menu)
                {
                    args.Context.AddString("Enter a world first.");
                    return;
                }

                if (!ProtectionAreas.IsReady)
                {
                    args.Context.AddString(
                        "Waiting for protection settings from the host.");
                    return;
                }

                if (action != "status")
                {
                    if (!network.IsServer())
                    {
                        args.Context.AddString(
                            "Only the host can turn protection on or off.");
                        return;
                    }

                    if (!ProtectionAreas.SetEnabled(action == "on"))
                    {
                        args.Context.AddString(
                            "Protection could not be changed.");
                        return;
                    }
                }

                ProtectionAreas.Tick();

                string whitelist = ProtectionAreas.SpawnWhitelist;

                args.Context.AddString(
                    $"Quiet Ground: " +
                    $"{(ProtectionAreas.Enabled ? "ON" : "OFF")}; " +
                    $"active areas={ProtectionAreas.Count}");

                args.Context.AddString(
                    "Spawn whitelist: " +
                    (string.IsNullOrWhiteSpace(whitelist)
                        ? "(empty)"
                        : whitelist));
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError(
                    $"Quiet Ground command failed: {exception}");

                args.Context.AddString(
                    "Command failed; check BepInEx/LogOutput.log.");
            }
        }
    }
}
