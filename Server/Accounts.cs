using System.Text.Json;
using HarmonyLib;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.DI.Routing;
using SPTarkov.Server.Core.Helpers.Commerce;
using SPTarkov.Server.Core.Helpers.Traders;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Request;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Eft.Match;
using SPTarkov.Server.Core.Models.Eft.Trade;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Services.Commerce;
using SPTarkov.Server.Core.Services.InRaid;
using SPTarkov.Server.Core.Utils;

namespace TarkovLoaner;

[Injectable]
public sealed class Accounts(SaveServer saves, PaymentService payments, MailSendService mail,
    TraderHelper traders, Collectors collectors, HttpResponseUtil http)
{
    private static Accounts current = null!;
    private const string Key = "tarkovLoaner";
    private const string Rubles = "5449016a4bdc2d6f028b456f";
    private static readonly JsonSerializerOptions Storage = new() { IgnoreReadOnlyProperties = true };

    internal void Install(Harmony harmony)
    {
        current = this;
        harmony.Patch(AccessTools.Method(typeof(GameController), nameof(GameController.GetGameConfig)),
            postfix: new HarmonyMethod(typeof(Accounts), nameof(Login)));
        harmony.Patch(AccessTools.Method(typeof(LocationLifecycleService), nameof(LocationLifecycleService.StartLocalRaidAsync)),
            prefix: new HarmonyMethod(typeof(Accounts), nameof(BeforeRaid)));
        harmony.Patch(AccessTools.Method(typeof(LocationLifecycleService), "HandlePostRaidPmc"),
            postfix: new HarmonyMethod(typeof(Accounts), nameof(AfterRaid)));
        harmony.Patch(AccessTools.Method(typeof(TradeHelper), nameof(TradeHelper.SellItem)),
            prefix: new HarmonyMethod(typeof(Accounts), nameof(CheckSale)));
        collectors.Install(harmony);
    }

    private static bool CheckSale(PmcData profileWithItemsToSell, ProcessSellTradeRequestData sellRequest,
        ItemEventRouterResponse output)
    {
        if (sellRequest.TransactionId == Office.Fence || sellRequest.Items == null) return true;
        var coins = profileWithItemsToSell.Inventory?.Items?.Where(i => i.Template == Office.Coin);
        if (coins?.Any(coin => sellRequest.Items.Any(sale => sale.Id == coin.Id)) != true) return true;
        current.RejectSale(output);
        return false;
    }

    private void RejectSale(ItemEventRouterResponse output) =>
        http.AppendErrorToOutput(output, "Only Fence accepts the Tarkov Sigil Coin.", BackendErrorCodes.UnknownTradingError);

    internal AccountView? Read(MongoId id)
    {
        AccountView? view = null;
        Edit(id, (loan, _, now) => view = loan.View(now));
        return view;
    }

    internal string AccountResponse(MongoId id) => http.GetBody(new { account = Read(id) });

    internal ItemEventRouterResponse Service(MongoId id, ServiceRequest request, ItemEventRouterResponse output)
    {
        Edit(id, (loan, pmc, now) =>
        {
            var view = loan.View(now);
            if (view.Reopens != null || request.Quote != view.Quote ||
                !int.TryParse(request.Command, out int command)) return;
            if (view.Offers.Contains(command) || (view.Balance > 0 &&
                (command is AccountView.PayOne or AccountView.Settle || command == AccountView.PayLate && view.Overdue > 0)))
                Transact(id, output, pmc, loan, now, command);
        });
        return output;
    }

    private void Edit(MongoId id, Action<Ledger, PmcData, DateTimeOffset> edit)
    {
        var profile = saves.GetProfile(id);
        if (profile?.CharacterData?.PmcData is not { } pmc ||
            pmc.TradersInfo?.TryGetValue(Office.Id, out var info) != true || info?.Unlocked != true || info.Disabled == true) return;
        lock (profile)
        {
            var loan = profile.ExtensionData!.TryGetValue(Key, out var raw) && raw is JsonElement json
                ? json.Deserialize<Ledger>() ?? throw new InvalidDataException("Empty loan ledger") : new Ledger();
            var now = DateTimeOffset.UtcNow;
            loan.TraderLevel = info.LoyaltyLevel ?? 1;
            loan.Visit(now);
            edit(loan, pmc, now);
            profile.ExtensionData[Key] = JsonSerializer.SerializeToElement(loan, Storage);
        }
    }

    private void Transact(MongoId id, ItemEventRouterResponse output, PmcData pmc, Ledger loan, DateTimeOffset now, int command)
    {
        List<Item>? cash = null;
        string receipt = "";
        if (command > AccountView.Settle)
        {
            int amount = command;
            int roll = Random.Shared.Next(16);
            if (loan.Sign(now, amount, roll < 4 ? roll : -1))
            {
                cash = [];
                for (int left = amount; left > 0; left -= 1000000)
                    cash.Add(new Item { Id = new MongoId(), Template = Rubles, Upd = new Upd { StackObjectsCount = Math.Min(left, 1000000) } });
                receipt = "Collect the enclosed cash. First payment due on your next active UTC day. ";
            }
        }
        else
        {
            int count = command switch { AccountView.PayOne => 1, AccountView.PayLate => loan.Arrears, _ => loan.Remaining };
            if (count > 0)
            {
                int cost = count * loan.Installment;
                payments.AddPaymentToOutput(pmc, Rubles, cost, id, output, null);
                if (output.Warnings?.Count > 0) return;
                int previous = loan.Level;
                loan.Pay(count);
                if (loan.Level != previous)
                {
                    traders.AddStandingToTrader(id, Office.Id, loan.Level - previous);
                    var relations = output.ProfileChanges[id].TraderRelations ??= [];
                    var info = pmc.TradersInfo![Office.Id];
                    relations[Office.Id] = new() { Loyalty = info.LoyaltyLevel, Standing = info.Standing, Unlocked = true };
                }
                receipt = $"Received RUB {cost:N0}. ";
            }
            else receipt = "Nothing to collect. ";
        }
        Send(id, receipt + loan.Statement(now), cash);
    }

    private void Send(MongoId id, string text, List<Item>? cash = null) =>
        mail.SendDirectNpcMessageToPlayer(id, Office.Id, MessageType.NpcTraderMessage, text, cash, 2592000);

    private static void Login(MongoId sessionId)
    {
        current.Edit(sessionId, (loan, _, now) =>
        {
            var today = DateOnly.FromDateTime(now.UtcDateTime);
            if (loan.Remaining == 0 || loan.Closed(now) || loan.LastReminder >= today) return;
            current.Send(sessionId, loan.Statement(now));
            loan.LastReminder = today;
        });
    }

    private static void BeforeRaid(MongoId sessionId, StartLocalRaidRequestData request)
    {
        bool pmc = Collectors.BeginRaid(sessionId, request.PlayerSide);
        current.Edit(sessionId, (loan, _, now) =>
        {
            if (pmc && loan.Hunters != 0)
                Collectors.Prepare(sessionId, loan);
        });
    }

    private static void AfterRaid(MongoId sessionId, EndLocalRaidRequestData request)
    {
        int kills = Collectors.Resolve(sessionId, request.Results?.Profile?.Stats?.Eft?.Victims ?? []);
        if (kills == 0) return;
        current.Edit(sessionId, (loan, _, now) =>
        {
            if (loan.Defeat(kills, now))
                current.Send(sessionId, "Four families came through here today. I paid them all. Arrears cleared. " + loan.Statement(now));
        });
    }
}

public sealed record ServiceRequest : BaseInteractionRequestData
{
    public string? Command { get; init; }
    public string? Quote { get; init; }
}

// Let SPT apply the normal item and trader deltas to the live client inventory.
[Injectable]
public sealed class ServiceRouter(Accounts accounts) : ItemEventRouter(
[
    new ItemRouteAction<ServiceRequest>(AccountView.Event, (_, _, request, id, output, _) =>
        ValueTask.FromResult(accounts.Service(id, request, output)))
]);

[Injectable]
public sealed class DispatchRouter(JsonUtil json, HttpResponseUtil http, Accounts accounts) : StaticRouter(json,
[
    new RouteAction(AccountView.Route, (_, _, id, _, _) =>
        ValueTask.FromResult<object>(accounts.AccountResponse(id))),
    new RouteAction("/loaner/dispatch", (url, info, id, output, ct) =>
        ValueTask.FromResult<object>(http.GetBody(new { count = Collectors.Arm(id) }))),
    new RouteAction("/loaner/debug/dispatch", (url, info, id, output, ct) =>
        ValueTask.FromResult<object>(http.GetBody(new { count = Collectors.Arm(id, test: true) })))
]);
