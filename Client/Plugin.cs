using System.Reflection;
using System.Text.Json;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Comfort.Common;
using EFT;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Common.Http;
using UnityEngine;

namespace TarkovLoaner.Client;

[BepInPlugin("com.youyangzhou.tarkovloaner", "Tarkov Loaner", "0.3.0")]
[BepInDependency("com.sora.visitapi", "1.4.0")]
public sealed class Plugin : BasePlugin
{
    public override void Load()
    {
        // VisitAPI 1.4 exposes its event dispatcher on an internal managed type.
        // Use the already loaded BepInEx dependency, including when it came from a custom assembly load context.
        var api = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "VisitAPI.Client")
            .GetType("VisitAPI.Client.StorySpawns", true)!;
        Hunt.Ready = api.GetMethod("ReadySpawner", BindingFlags.NonPublic | BindingFlags.Static)!
            .CreateDelegate<Func<BotSpawner?>>();
        Hunt.Fire = api.GetMethod("Fire", BindingFlags.Public | BindingFlags.Static)!
            .CreateDelegate<Action<GameWorld, string, Vector3, Player, GameObject?>>();
        Hunt.EntryOf = api.GetMethod("EntryOf", BindingFlags.NonPublic | BindingFlags.Static)!
            .CreateDelegate<Func<string, string?>>();
        Hunt.FindEvent = api.GetMethod("Find", BindingFlags.NonPublic | BindingFlags.Static)!
            .CreateDelegate<Func<GameWorld, string, object?>>();
        Hunt.TestNextRaid = Config.Bind("Debug", "Hunt next PMC raid", false,
            "Send four collectors on the next supported PMC raid, even before unlocking Kassa. " +
            "Resets on dispatch. Test kills do not affect loans or credit. Normal raid loot and losses apply.");
        Hunt.Logger = Log;
        LoanServices.Install();
        var folder = Path.GetDirectoryName(typeof(Plugin).Assembly.Location)!;
        HuntDisplay.Load(folder);
        ShoulderPatches.Load(folder);
        ClassInjector.RegisterTypeInIl2Cpp<Hunt>();
        var root = new GameObject("TarkovLoaner") { hideFlags = HideFlags.HideAndDontSave };
        UnityEngine.Object.DontDestroyOnLoad(root);
        root.AddComponent<Hunt>();
    }
}

public sealed class Hunt(IntPtr pointer) : MonoBehaviour(pointer)
{
    internal static Action<GameWorld, string, Vector3, Player, GameObject?> Fire = null!;
    internal static Func<string, string?> EntryOf = null!;
    internal static Func<BotSpawner?> Ready = null!;
    internal static Func<GameWorld, string, object?> FindEvent = null!;
    internal static ConfigEntry<bool> TestNextRaid = null!;
    internal static ManualLogSource Logger = null!;
    private static IntPtr worldId;
    private static Task<int>? pending;
    private static string? entry;
    private static string? warning;
    private static float checkAt;
    private static float lastDistance;
    private static bool seen;
    private static bool testRaid;

    private static int Dispatch(bool test)
    {
        using var reply = JsonDocument.Parse(RequestHandler.GetJson(test ? "/loaner/debug/dispatch" : "/loaner/dispatch"));
        var root = reply.RootElement;
        return (root.TryGetProperty("data", out var data) ? data : root).GetProperty("count").GetInt32();
    }

    public void Update()
    {
        LoanServices.Tick();
        if (Time.unscaledTime < checkAt) return;
        checkAt = Time.unscaledTime + 0.5f;
        var world = Singleton<GameWorld>.Instantiated ? Singleton<GameWorld>.Instance : null;
        if (world?.MainPlayer is not { } player || string.IsNullOrEmpty(world.LocationId) ||
            world.LocationId.Equals("hideout", StringComparison.OrdinalIgnoreCase))
        {
            if (worldId != IntPtr.Zero) ShoulderPatches.Clear();
            worldId = IntPtr.Zero;
            pending = null;
            entry = warning = null;
            return;
        }
        if (worldId != world.Pointer)
        {
            // Keep the server's short-lived generation ticket out of preload and deployment countdowns.
            if (Ready() == null) return;
            ShoulderPatches.Clear();
            worldId = world.Pointer;
            entry = warning = null;
            seen = false;
            lastDistance = 0;
            bool test = TestNextRaid.Value && FindEvent(world, $"loaner-{world.LocationId.ToLowerInvariant()}-4") != null;
            testRaid = test;
            pending = Task.Run(() => Dispatch(test));
            return;
        }
        if (pending is { IsCompleted: true } request)
        {
            pending = null;
            if (!request.IsCompletedSuccessfully)
            {
                Logger.LogError($"Could not read the collection order. {request.Exception?.GetBaseException().Message}");
                return;
            }
            if (request.Result is < 1 or > 4) return;
            entry = $"loaner-{world.LocationId.ToLowerInvariant()}-{request.Result}";
            Fire(world, entry, player.Position, player, null);
            if (testRaid)
            {
                TestNextRaid.Value = false;
                Logger.LogInfo($"Debug hunt dispatched on {world.LocationId}. One-shot option reset.");
            }
        }
        if (entry == null) return;
        // VisitAPI records the event per profile, including when several waves share a bot type.
        float distance = float.PositiveInfinity;
        var alive = world.AllAlivePlayersList;
        if (alive != null)
        {
            foreach (var bot in alive)
            {
                if (bot == null || !bot.IsAI || bot.HealthController?.IsAlive != true || EntryOf(bot.ProfileId) != entry) continue;
                distance = Math.Min(distance, Vector3.Distance(bot.Position, player.Position));
                ShoulderPatches.Attach(bot, testRaid);
            }
        }
        if (float.IsPositiveInfinity(distance))
        {
            warning = seen ? null : "DISPATCHED";
            return;
        }
        seen = true;
        string band = distance > 150 ? "DISTANT" : distance <= 50 ? "CONTACT" :
            distance < lastDistance ? "CLOSING" : "NEARBY";
        lastDistance = distance;
        warning = $"{band}    {Math.Max(1, (int)Math.Round(distance))} m";
    }

    public void OnGUI()
    {
        if (warning != null && Event.current.type == EventType.Repaint)
            HuntDisplay.Draw(warning, seen ? lastDistance : null);
    }
}
