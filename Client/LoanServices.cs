using System.Text.Json;
using EFT;
using EFT.Trading;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Common.Http;
using UnityEngine;

namespace TarkovLoaner.Client;

internal static class LoanServices
{
    private static ServicesScreen? host;
    private static ClientBackendSession? backend;
    private static AccountPanel? panel;
    private static Task<AccountView?>? reading;
    private static TaskCompletionSource<bool>? payment;
    private static float timeout;
    private static string notice = "";
    private static int? expectedBalance;
    private static bool firstOpen = true;
    private static int command;
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    internal static void Install()
    {
        var harmony = new Harmony("com.youyangzhou.tarkovloaner.services");
        harmony.Patch(AccessTools.Method(typeof(ServicesScreen), nameof(ServicesScreen.CheckAvailableServices)),
            prefix: new HarmonyMethod(typeof(LoanServices), nameof(Available)));
        harmony.Patch(AccessTools.Method(typeof(ServicesScreen), nameof(ServicesScreen.Show)),
            prefix: new HarmonyMethod(typeof(LoanServices), nameof(Show)));
        harmony.Patch(AccessTools.Method(typeof(ServicesScreen), nameof(ServicesScreen.Close)),
            prefix: new HarmonyMethod(typeof(LoanServices), nameof(Close)));
    }

    private static bool Available(Trader trader, ref bool __result)
    {
        if (trader?.Id != AccountView.Trader) return true;
        __result = trader.Info is { Unlocked: true, Disabled: false };
        return false;
    }

    private static bool Show(ServicesScreen __instance, Trader trader, IEftSession session)
    {
        if (host) Reset();
        if (trader?.Id != AccountView.Trader) return true;
        host = __instance;
        backend = session.TryCast<ClientBackendSession>();
        host.ShowGameObject();
        panel = new AccountPanel(host.RectTransform, Submit, Refresh);
        Refresh();
        return false;
    }

    private static bool Close(ServicesScreen __instance)
    {
        if (!host || host != __instance) return true;
        Reset();
        return false;
    }

    private static void Reset()
    {
        panel?.Dispose();
        if (host) host!.HideGameObject();
        panel = null;
        host = null;
        backend = null;
        reading = null;
        expectedBalance = null;
        notice = "";
    }

    private static AccountView? Request()
    {
        using var doc = JsonDocument.Parse(RequestHandler.GetJson(AccountView.Route));
        var root = doc.RootElement;
        if (root.TryGetProperty("data", out var data)) root = data;
        return root.TryGetProperty("account", out var account) ? account.Deserialize<AccountView>(Json) : null;
    }

    private static void Refresh()
    {
        if (panel == null || reading != null) return;
        panel.Message(payment != null ? "Waiting for the transaction…" : "Opening your account…");
        if (payment == null) reading = Task.Run(Request);
    }

    private static void Submit(AccountView view, int action)
    {
        if (payment != null || reading != null || panel == null) return;
        if (backend == null)
        {
            panel.Message("No inventory session. Reopen the trader screen.", true);
            return;
        }
        command = action;
        expectedBalance = action switch
        {
            AccountView.PayOne => view.Balance - view.Installment,
            AccountView.PayLate => view.Balance - view.Overdue,
            AccountView.Settle => 0,
            _ => action / 100 * (100 + view.Rate)
        };
        var response = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        payment = response;
        timeout = Time.unscaledTime + 30;
        panel.Message("Waiting for Kassa to confirm…");
        // Native command completion also applies stash stack and loyalty changes to the client.
        try
        {
            var request = new Il2CppSystem.Collections.Generic.Dictionary<string, string>();
            request.Add("Action", AccountView.Event);
            request.Add("Command", action.ToString());
            request.Add("Quote", view.Quote);
            backend.SendOperationRightNow(request, new Action<Comfort.Common.IResult>(result =>
                response.TrySetResult(result != null && !result.Failed)));
        }
        catch (Exception error)
        {
            Hunt.Logger.LogError($"Could not submit the loan inventory event: {error.GetBaseException().Message}");
            response.TrySetResult(false);
        }
    }

    internal static void Tick()
    {
        if (payment != null && (payment.Task.IsCompleted || Time.unscaledTime > timeout))
        {
            if (!payment.Task.IsCompletedSuccessfully || !payment.Task.Result)
                notice = "Confirmation unavailable. Check your balance and stash before retrying.";
            payment = null;
            Refresh();
        }
        if (panel == null) return;
        if (!host) { Reset(); return; }
        panel.Fit();
        if (reading is not { IsCompleted: true } task) return;
        reading = null;
        if (!task.IsCompletedSuccessfully)
        {
            Hunt.Logger.LogWarning($"Account request failed: {task.Exception?.GetBaseException().Message}");
            panel.Message("Account unavailable. Check the server connection and refresh.", true);
            return;
        }
        if (task.Result is not { } view)
        {
            panel.Message("This account is locked. Complete The Third Copy for Fence.", true);
            return;
        }
        if (firstOpen)
        {
            Hunt.Logger.LogInfo("Kassa's Services tab received the account summary.");
            firstOpen = false;
        }
        if (expectedBalance != null)
        {
            notice = view.Balance != expectedBalance ? "Expected balance not confirmed. Check your funds and the current terms." :
                command > AccountView.Settle ? "Loan signed. Collect the rubles in Messenger." : "Payment recorded. Receipt sent to Messenger.";
        }
        panel.Display(view, notice);
        notice = "";
        expectedBalance = null;
    }
}
