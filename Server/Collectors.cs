using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using HarmonyLib;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Generators.Bot;
using SPTarkov.Server.Core.Generators.Loot;
using SPTarkov.Server.Core.Helpers.Bot;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Bot;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Bots;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace TarkovLoaner;

[Injectable]
public sealed class Collectors(BotTable bots, BotGeneratorHelper inventory)
{
    private sealed class Dispatch(int hunters, int carrier)
    {
        public int[] Roles { get; set; } = Enumerable.Range(0, 4).Where(i => (hunters & (1 << i)) != 0).ToArray();
        public int Carrier { get; set; } = carrier;
        public bool IsTest { get; set; }
        public ConcurrentDictionary<MongoId, int> Members { get; } = new();
        public long ArmedUntil;
    }

    private record Assignment(Dispatch Squad, int Role);
    private static readonly ConcurrentDictionary<MongoId, Dispatch> Raids = new();
    private static readonly ConditionalWeakTable<BotGenerationDetails, Dispatch> Waves = new();
    private static readonly string[] Names = ["Klin", "Shov", "Igla", "Sled"];
    private static Collectors current = null!;
    private readonly BotTable templates = bots;
    private readonly BotGeneratorHelper helper = inventory;
    [ThreadStatic] private static Assignment? generating;

    internal void Install(Harmony harmony)
    {
        current = this;
        // SPT generates each member on its own worker. Mark just the requested wave, as VisitAPI does for companions.
        harmony.Patch(AccessTools.Method(typeof(BotController), "GenerateBotWave"),
            prefix: new HarmonyMethod(typeof(Collectors), nameof(Wave)));
        harmony.Patch(AccessTools.Method(typeof(BotController), "TryGenerateSingleBot"),
            prefix: new HarmonyMethod(typeof(Collectors), nameof(Begin)),
            postfix: new HarmonyMethod(typeof(Collectors), nameof(Finish)));
        harmony.Patch(AccessTools.Method(typeof(BotGenerator), "GenerateBot"),
            prefix: new HarmonyMethod(typeof(Collectors), nameof(Equip)));
        // Put the contract loot in before random loot fills the grids and SPT releases the container cache.
        harmony.Patch(AccessTools.Method(typeof(BotLootGenerator), nameof(BotLootGenerator.GenerateLoot)),
            prefix: new HarmonyMethod(typeof(Collectors), nameof(Stock)));
    }

    internal static bool BeginRaid(MongoId id, string? side)
    {
        Raids.TryRemove(id, out _);
        if (!string.Equals(side, "pmc", StringComparison.OrdinalIgnoreCase)) return false;
        // A test can be requested even if this PMC has never visited the office.
        Raids[id] = new Dispatch(0, -1);
        return true;
    }

    internal static void Prepare(MongoId id, Ledger loan) => Raids[id] = new Dispatch(loan.Hunters, loan.CoinCarrier);

    internal static int Arm(MongoId id, bool test = false)
    {
        if (!Raids.TryGetValue(id, out var raid) ||
            Interlocked.CompareExchange(ref raid.ArmedUntil, -1, 0) != 0) return 0;
        if (test)
        {
            // Only the raid copy changes. Real survivors and credit stay on the account.
            raid.IsTest = true;
            raid.Roles = [0, 1, 2, 3];
            int roll = Random.Shared.Next(16);
            raid.Carrier = roll < 4 ? roll : -1;
        }
        if (raid.Roles.Length > 0)
            Interlocked.Exchange(ref raid.ArmedUntil, Environment.TickCount64 + 45000);
        return raid.Roles.Length;
    }

    private static void Wave(MongoId sessionId, GenerateCondition generateRequest, BotGenerationDetails botGenerationDetails)
    {
        if (!string.Equals(generateRequest.Role, "blackDivision", StringComparison.OrdinalIgnoreCase) ||
            !Raids.TryGetValue(sessionId, out var squad) || squad.ArmedUntil <= Environment.TickCount64 ||
            Interlocked.Exchange(ref squad.ArmedUntil, -1) <= 0) return;
        botGenerationDetails.BotCountToGenerate = squad.Roles.Length;
        Waves.Add(botGenerationDetails, squad);
    }

    private static void Begin(BotGenerationDetails generationDetails, int botIndex)
    {
        generating = Waves.TryGetValue(generationDetails, out var squad) && botIndex < squad.Roles.Length
            ? new Assignment(squad, squad.Roles[botIndex]) : null;
    }

    private static void Equip(BotType botJsonTemplate)
    {
        if (generating is not { } member) return;
        var gear = botJsonTemplate.BotInventory;
        // Recorded weapon builds are shared even when SPT clones the bot. Replace the dictionary on this copy.
        gear.WeaponBuilds = new(gear.WeaponBuilds!);
        void Weapon(EquipmentSlots slot, string source, MongoId tpl)
        {
            gear.WeaponBuilds[tpl] = current.templates.Types[source]!.BotInventory.WeaponBuilds![tpl];
            gear.Equipment[slot] = new() { [tpl] = 1 };
            botJsonTemplate.BotChances.EquipmentChances[slot.ToString()] = 100;
        }
        gear.Ammo["Caliber762x51"] = new() { ["5efb0c1bd79ff02a1f5e68d9"] = 1 };
        gear.Ammo["Caliber556x45NATO"] = new() { ["601949593ae8f707c4608daa"] = 1 };
        switch (member.Role)
        {
            case 0:
                Weapon(EquipmentSlots.FirstPrimaryWeapon, "bosskolontay", "65fb023261d5829b2d090755");
                if (Random.Shared.Next(3) == 0)
                {
                    gear.Ammo["Caliber40x46"] = new() { ["5ede474b0c226a66f5402622"] = 1 };
                    Weapon(EquipmentSlots.SecondPrimaryWeapon, "followerbigpipe", "5e81ebcd8e146c7080625e15");
                }
                break;
            case 1: Weapon(EquipmentSlots.FirstPrimaryWeapon, "blackdivision", "5bb2475ed4351e00853264e3"); break;
            case 2: Weapon(EquipmentSlots.FirstPrimaryWeapon, "followerbirdeye", "5df8ce05b11454561e39243b"); break;
            case 3: Weapon(EquipmentSlots.FirstPrimaryWeapon, "blackdivision", "5ba26383d4351e00334c93d9"); break;
        }
    }

    private static void Finish(BotBase? __result)
    {
        var member = generating;
        generating = null;
        if (member == null || __result?.Id is not { } id || __result.Info == null || __result.Inventory == null) return;
        __result.Info.Nickname = Names[member.Role];
        member.Squad.Members[id] = member.Role;
    }

    private static void Stock(MongoId botId, BotBaseInventory botInventory)
    {
        if (generating is not { } member) return;
        void Give(MongoId tpl)
        {
            var item = new Item { Id = new MongoId(), Template = tpl, Upd = new Upd { StackObjectsCount = 1 } };
            current.helper.AddItemWithChildrenToEquipmentSlot(botId,
                [EquipmentSlots.Pockets, EquipmentSlots.TacticalVest, EquipmentSlots.Backpack],
                item.Id, tpl, [item], botInventory);
        }
        if (member.Squad.Carrier == member.Role) Give(Office.Coin);
        if (member.Role == 1) Give("5c10c8fd86f7743d7d706df3");
        if (Random.Shared.Next(10) == 0) Give("59faff1d86f7746c51718c9c");
    }

    internal static int Resolve(MongoId id, IEnumerable<Victim> victims)
    {
        if (!Raids.TryRemove(id, out var squad) || squad.IsTest) return 0;
        int killed = 0;
        foreach (var victim in victims)
            if (victim.ProfileId is { } bot && squad.Members.TryGetValue(bot, out int role))
                killed |= 1 << role;
        return killed;
    }
}
