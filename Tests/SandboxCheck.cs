using System.Text.Json;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Inventory;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Services.Profile;
using SPTarkov.Server.Core.Utils.Cloners;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Models.Eft.Profile;

namespace TarkovLoaner;

// Included only in a separate sandbox build. Never ship this fixture to players.
[Injectable(TypePriority = OnLoadOrder.PostLoad + 9900)]
public sealed class SandboxCheck(TemplateTable tables, TradersTable traders, SaveServer saves,
    InventoryController inventory, BotController bots, ProfileActivityService activity,
    ICloner cloner, LocationTable locations, JsonUtil json, ISptLogger<SandboxCheck> log) : IOnLoad
{
    public async Task OnLoadAsync(CancellationToken token)
    {
        if (saves.GetProfiles().Count != 0) throw new InvalidOperationException("Test expects an empty sandbox");
        MongoId id = new();
        saves.CreateProfile(new() { ProfileId = id, Aid = 77777, Username = "loaner-test" });
        try
        {
            var profile = saves.GetProfile(id);
            var pmc = cloner.Clone(tables.Profiles.Values.First(p => p.Usec?.Character?.Inventory != null).Usec!.Character)!;
            profile.CharacterData!.PmcData = pmc;
            profile.DialogueRecords = [];
            pmc.Id = id;
            pmc.Info!.Nickname = "LoanTest";
            pmc.Info.Level = 11;
            pmc.Quests = [];
            // Raw edition templates can reuse IDs until profile creation remaps them. Only the stash is needed here.
            pmc.Inventory!.Items = [pmc.Inventory.Items!.First(i => i.Id == pmc.Inventory.Stash)];
            pmc.TradersInfo = traders.Keys.ToDictionary(key => key, _ => new TraderInfo
                { Standing = 0, LoyaltyLevel = 1, Unlocked = true, SalesSum = 0 });
            var trader = traders[Office.Id].Base;
            if (trader.UnlockedByDefault != false || !tables.Quests.ContainsKey("6b40aab70c57ea0000000005"))
                throw new InvalidOperationException("Missing quest or trader gate");
            var quest = tables.Quests["6b40aab70c57ea0000000005"];
            if (trader.Avatar != $"/files/trader/avatar/{Office.Id}-kassa.png" ||
                quest.Image != "/files/quest/icon/TarkovLoaner/third-copy.png" ||
                tables.Items[Office.Coin].Properties?.Prefab?.Path != Office.CoinBundle ||
                tables.Items[Office.Slip].Properties?.Prefab?.Path != tables.Items["591093bb86f7747caa7bb2ee"].Properties?.Prefab?.Path)
                throw new InvalidOperationException($"Loaner art registration failed for {trader.Avatar}, {quest.Image} or a loot prefab");
            var gate = quest.Conditions.AvailableForStart.Single();
            if (gate.CompareMethod != ">=" || gate.Value?.ToString() != "11" ||
                quest.Rewards!["Success"].Single().Target != Office.Id ||
                locations.GetLocation("bigmap")?.LooseLoot?.Value?.SpawnpointsForced?.Any(p =>
                    p.Template?.Items?.Any(i => i.Template == Office.Slip) == true) != true)
                throw new InvalidOperationException("Quest, reward or waybill failed to load");
            if (tables.Items[Office.Coin].Properties!.CanSellOnRagfair ||
                traders.Any(t => t.Key != Office.Fence && t.Value.Base.ItemsBuyProhibited?.IdList.Contains(Office.Coin) != true))
                throw new InvalidOperationException("Coin restrictions missing");
            var script = tables.Dialogue.Elements.Single(e => e.Id.ToString() == trader.MainDialogue);
            void Choose(int command)
            {
                var line = script.Lines.First(l => l.Actions?.Any(a => a.VariableId == Office.Command && a.Value?.Int == command) == true);
                var result = new ItemEventRouterResponse
                {
                    Warnings = [],
                    ProfileChanges = new() { [id] = new() { Items = new() { ChangedItems = [], DeletedItems = [], NewItems = [] } } }
                };
                inventory.SetDialogueProgress(pmc, new SaveDialogueStateRequest
                {
                    DialogueProgress = [new() { TraderId = Office.Id, DialogueId = script.Id, NodeId = line.Id }]
                }, id, result);
                if (result.Warnings?.Count > 0) throw new InvalidOperationException(result.Warnings.First().ErrorMessage);
            }
            Ledger Read() => ((JsonElement)profile.ExtensionData!["tarkovLoaner"]!).Deserialize<Ledger>()!;
            Choose(10250000);
            if (Read().Principal != 250000 || !profile.DialogueRecords.ContainsKey(Office.Id))
                throw new InvalidOperationException("No loan or payout message");
            const string rubles = "5449016a4bdc2d6f028b456f";
            Choose(10250000);
            var cash = profile.DialogueRecords[Office.Id].Messages!.SelectMany(m => m.Items?.Data ?? [])
                .Where(i => i.Template == rubles).Sum(i => i.Upd?.StackObjectsCount);
            if (cash != 250000) throw new InvalidOperationException($"Expected a single payout. Got {cash}");
            pmc.Inventory!.Items!.Add(new Item { Id = new MongoId(), Template = rubles, ParentId = pmc.Inventory.Stash.ToString(),
                SlotId = "hideout", Upd = new Upd { StackObjectsCount = 400000 } });
            double Cash() => pmc.Inventory.Items.Where(i => i.Template == rubles).Sum(i => i.Upd?.StackObjectsCount ?? 1);
            double start = Cash();
            var copy = json.Deserialize<SptProfile>(json.Serialize(profile))!;
            if (copy.ExtensionData!["tarkovLoaner"] is not JsonElement persisted ||
                persisted.Deserialize<Ledger>()?.Principal != 250000)
                throw new InvalidOperationException("SPT profile serialization lost the account");
            var yesterday = Read();
            yesterday.LastDay = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
            profile.ExtensionData!["tarkovLoaner"] = JsonSerializer.SerializeToElement(yesterday);
            Choose(1);
            if (Read().Paid != 1 || start - Cash() != 55000) throw new InvalidOperationException("Payment mismatch");
            Choose(3);
            if (Read().Remaining != 0 || start - Cash() != 275000) throw new InvalidOperationException("Settlement mismatch");
            if (Read().Level != 2 || pmc.TradersInfo[Office.Id]!.LoyaltyLevel != 2)
                throw new InvalidOperationException("Loyalty did not follow the credit level");
            log.Info("Loan sandbox: dialogue, credit, save, debit, settlement and LL2 passed");
            activity.AddActiveProfile(id, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            activity.GetProfileActivityRaidData(id).RaidConfiguration = new() { Location = "bigmap" };
            Collectors.Prepare(id, new Ledger { Hunters = 15, CoinCarrier = 2 });
            if (Collectors.Arm(id) != 4) throw new InvalidOperationException("Dispatch failed");
            var squad = (await bots.Generate(id, new()
            {
                Conditions = [new() { Role = "blackDivision", Difficulty = "impossible", Limit = 4 }]
            })).OfType<BotBase>().ToArray();
            foreach (var member in squad)
                log.Info($"Collector {member.Info!.Nickname} weapon {member.Inventory!.Items!.FirstOrDefault(i => i.SlotId == "FirstPrimaryWeapon")?.Template}");
            int coins = squad.SelectMany(b => b.Inventory!.Items!).Count(i => i.Template == Office.Coin);
            int deaths = Collectors.Resolve(id, squad.Select(b => new Victim { ProfileId = b.Id }));
            if (squad.Length != 4 || coins != 1 || deaths != 15)
                throw new InvalidOperationException($"Squad size {squad.Length}, coins {coins}, casualty mask {deaths}");
            log.Info("Loan sandbox: collectors passed");

            pmc.TradersInfo[Office.Id]!.Unlocked = false;
            if (Collectors.Arm(id, test: true) != 0 || Collectors.BeginRaid(id, "Savage") ||
                Collectors.Arm(id, test: true) != 0) throw new InvalidOperationException("Test outside a PMC raid");
            Collectors.BeginRaid(id, "Pmc");
            if (Collectors.Arm(id, test: true) != 4 || Collectors.Arm(id, test: true) != 0 || Collectors.Arm(id) != 0)
                throw new InvalidOperationException("Test must dispatch exactly once without an account");
            var testTeam = (await bots.Generate(id, new()
            {
                Conditions = [new() { Role = "blackDivision", Difficulty = "impossible", Limit = 4 }]
            })).OfType<BotBase>().ToArray();
            if (!testTeam.Select(b => b.Info!.Nickname).ToHashSet().SetEquals(["Klin", "Shov", "Igla", "Sled"]) ||
                testTeam.Length != 4 || Collectors.Resolve(id, testTeam.Select(b => new Victim { ProfileId = b.Id })) != 0)
                throw new InvalidOperationException("Debug squad must spawn four and award no debt kills");
            Collectors.BeginRaid(id, "pmc");
            if (Collectors.Arm(id) != 0) throw new InvalidOperationException("Test repeated on the next raid");
            var existing = new Ledger { Hunters = 12, CoinCarrier = 2 };
            Collectors.BeginRaid(id, "pmc");
            Collectors.Prepare(id, existing);
            if (Collectors.Arm(id, test: true) != 4 || existing.Hunters != 12 || existing.CoinCarrier != 2)
                throw new InvalidOperationException("Test modified the live contract");
            Collectors.BeginRaid(id, "pmc");
            Collectors.Prepare(id, existing);
            if (Collectors.Arm(id) != 2) throw new InvalidOperationException("Real hunt did not resume");
            Collectors.Resolve(id, []);
            log.Info("Loan sandbox: one-shot debug hunt, Scav exclusion and real hunt isolation passed");
        }
        finally
        {
            saves.DeleteProfileById(id);
        }
    }
}
