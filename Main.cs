using System;
using System.Diagnostics;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Util.Commands;

namespace StationeersBlueprints
{
    public class Timer : IDisposable
    {
        public Stopwatch stopwatch;
        public string name;

        public Timer(string name)
        {
            this.name = name;
            stopwatch = Stopwatch.StartNew();
        }

        public void Dispose()
        {
            stopwatch.Stop();
            L.Debug($"{name} took {stopwatch.ElapsedMilliseconds}ms");
        }
    }

    public static class L
    {
        private static ManualLogSource _logger;
#if DEBUG
        private static bool _debugEnabled = true;
#else
        private static bool _debugEnabled = false;
#endif

        public static string Timestamp => DateTime.Now.ToString("HH:mm:ss.fff - ");

        public static void Initialize(ManualLogSource logger)
        {
            _logger = logger;
        }

        public static bool ToggleDebug()
        {
            _debugEnabled = !_debugEnabled;
            return _debugEnabled;
        }

        public static void Log(string message)
        {
            _logger?.LogMessage(Timestamp + message?.ToString());
        }

        public static void Info(object msg)
        {
            _logger?.LogInfo(Timestamp + msg?.ToString());
        }

        public static void Error(object msg)
        {
            _logger?.LogError(Timestamp + msg?.ToString());
        }

        public static void Debug(object msg)
        {
            if (!_debugEnabled)
                return;
            _logger?.LogDebug(Timestamp + msg?.ToString());
        }
    }

    [BepInPlugin(pluginGuid, pluginName, pluginVersion)]
    public class StationeersBlueprintsPlugin : BaseUnityPlugin
    {
        public const string pluginGuid = "4e88e48a-7228-48dc-a9c2-567627ca2723";
        public const string pluginName = "StationeersBlueprints";
        public const string pluginVersion = VersionInfo.Version;

        private void Awake()
        {
            try
            {
                L.Initialize(Logger);
                L.Info(
                    $"Awake StationeersBlueprints {VersionInfo.VersionGit} build time {VersionInfo.BuildTime}"
                );

                var harmony = new Harmony(pluginGuid);
                harmony.PatchAll();

                CommandLine.AddCommand("blueprint", new BlueprintCommand());
            }
            catch (Exception ex)
            {
                L.Error($"Error during StationeersBlueprints {VersionInfo.VersionGit} init: {ex}");
            }
        }
    }

    class BlueprintCommand : CommandBase
    {
        public override string HelpText =>
            @"Usage: blueprint save <name> <radius> - Save a blueprint of all structures within given radius around player
";
        public override string[] Arguments { get; } = new string[] { };

        public override bool IsLaunchCmd { get; }

        public override string Execute(string[] args)
        {
            if (args.Length != 3 || args[0] == "help")
            {
                return HelpText;
            }

            switch (args[0].ToLowerInvariant())
            {
                case "save":
                    Blueprints.Save(args[1], float.Parse(args[2]));
                    return $"Blueprint {args[1]} saved.";
                default:
                    return HelpText;
            }
        }
    }
}
