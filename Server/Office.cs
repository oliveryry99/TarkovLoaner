using HarmonyLib;
using Path = System.IO.Path;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Services.Modding.Custom;
using SPTarkov.Server.Core.Utils;

namespace TarkovLoaner;

public sealed class Metadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.youyangzhou.tarkovloaner";
    public string Name { get; init; } = "TarkovLoaner";
    public string Author { get; init; } = "oliveryry99";
    public List<string>? Contributors { get; init; }
    public SemanticVersioning.Version Version { get; init; } = new("0.2.0");
    public SemanticVersioning.Range SptVersion { get; init; } = new("5.0.0");
    public bool HasPrepatcher { get; init; }
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; } = new() { ["com.sora.visitapi"] = new("1.4.0") };
    public string? Url { get; init; } = "https://github.com/oliveryry99/TarkovLoaner";
    public string License { get; init; } = "Private local use";
}

[Injectable(TypePriority = OnLoadOrder.TraderRegistration)]
public sealed class Office(TradersTable traders, TemplateTable templates, CustomItemService items,
    TraderConfig config, JsonUtil json, ImageRouter images) : IOnLoad
{
    internal const string Id = "6b40aab70c57ea0000000001";
    internal const string Coin = "6b40aab70c57ea0000000002";
    internal const string CoinBundle = "mods/tarkovloaner/sigil_coin.bundle";
    internal const string Slip = "6b40aab70c57ea0000000003";
    internal const string Command = "6b40aab70c57ea0000000004";
    internal const string Fence = "579dc571d53a0658a154fbec";

    public Task OnLoadAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var trader = json.Deserialize<TraderBase>(json.Serialize(traders[Traders.PRAPOR].Base))!;
        trader.Id = Id;
        trader.Nickname = "Tarkov Loaner";
        trader.Name = "Irina";
        trader.Surname = "Volkova";
        trader.Location = "Dispatch office";
        trader.MainDialogue = null;
        trader.UnlockedByDefault = false;
        trader.AvailableInRaid = false;
        trader.Insurance!.Availability = false;
        trader.Repair!.Availability = false;
        trader.ItemsBuy = new() { Category = [], IdList = [] };
        trader.ItemsSell = [];
        trader.SellCategory = [];
        trader.Avatar = $"/files/trader/avatar/{Id}-kassa.png";
        images.AddRoute(Path.ChangeExtension(trader.Avatar, null), Path.Combine(Path.GetDirectoryName(typeof(Office).Assembly.Location)!, "kassa.png"));
        for (int i = 0; i < 4; i++)
        {
            var level = trader.LoyaltyLevels![i];
            level.MinStanding = i;
            level.MinLevel = 1;
            level.MinSalesSum = 0;
        }
        traders.Add(Id, new Trader
        {
            Base = trader,
            Assort = new() { Items = [], BarterScheme = [], LoyalLevelItems = [] },
            Dialogue = [],
            QuestAssort = new() { ["started"] = [], ["success"] = [], ["fail"] = [] }
        });
        config.UpdateTime.Add(new() { TraderId = Id, Name = "TarkovLoaner", Seconds = new(3600, 3600) });
        Register(Slip, "591093bb86f7747caa7bb2ee", "Yellow waybill", "Third copy",
            "Four entries under freight, each with a date of birth. The imprint of a coin forms a broken circle.", 0);
        Register(Coin, "5d235b4d86f7742e017bc88a", "Tarkov Sigil Coin", "Sigil",
            "The broken circle of Tarkov Loaner. Only Fence will buy this.", 2083333);
        return Task.CompletedTask;
    }

    private void Register(MongoId id, MongoId donor, string name, string shortName, string description, int price)
    {
        var result = items.CreateItemFromClone(new NewItemFromCloneDetails
        {
            ItemTplToClone = donor,
            NewId = id,
            NewItemName = name,
            ParentId = templates.Items[donor].Parent,
            AddToHandbook = price > 0,
            HandbookParentId = "5b5f78b786f77447ed5636af",
            HandbookPriceRoubles = price,
            AddToFleaPriceDb = false,
            OverrideProperties = new TemplateItemProperties
            {
                StackMaxSize = 1,
                CanSellOnRagfair = false,
                CanRequireOnRagfair = false,
                Prefab = id == Coin ? new Prefab { Path = CoinBundle, Rcid = "" } : null
            },
            Locales = new() { ["en"] = new LocaleDetails { Name = name, ShortName = shortName, Description = description } }
        });
        if (!result.Success) throw new InvalidOperationException($"{name}: {string.Join(", ", result.Errors)}");
    }
}

[Injectable(TypePriority = OnLoadOrder.PostLoad + 9500)]
public sealed class OpenOffice(TradersTable traders, Accounts accounts) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        foreach (var (id, trader) in traders)
        {
            if (id == Office.Fence)
            {
                trader.Base.ItemsBuy!.IdList.Add(Office.Coin);
                trader.Base.ItemsBuyProhibited?.IdList.Remove(Office.Coin);
                continue;
            }
            trader.Base.ItemsBuyProhibited ??= new() { Category = [], IdList = [] };
            trader.Base.ItemsBuyProhibited.IdList.Add(Office.Coin);
        }
        var harmony = new Harmony("com.youyangzhou.tarkovloaner");
        accounts.Install(harmony);
        return Task.CompletedTask;
    }
}
