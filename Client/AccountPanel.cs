using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TarkovLoaner.Client;

internal sealed class AccountPanel(RectTransform host, Action<AccountView, int> submit, Action refresh) : IDisposable
{
    private static readonly Color Ink = new(.065f, .073f, .071f, .99f);
    private static readonly Color Slate = new(.125f, .136f, .13f);
    private static readonly Color Brass = new(.86f, .71f, .44f);
    private static readonly Color Paper = new(.94f, .93f, .87f);
    private static readonly Color Muted = new(.68f, .7f, .66f);
    private static readonly Color Danger = new(1, .44f, .33f);
    private readonly Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    private RectTransform? root;
    private Vector2 size;
    private const int Width = 850, Height = 490;

    private static string Rub(int value) => $"RUB {value:N0}";

    internal void Fit()
    {
        if (!root || !host || size == host.rect.size) return;
        size = host.rect.size;
        float scale = Mathf.Clamp(Mathf.Min(size.x / (Width + 16), size.y / (Height + 16)), .5f, 1.2f);
        root!.localScale = Vector3.one * scale;
    }

    private void Begin()
    {
        Dispose();
        var panel = new GameObject("Loaner account", Il2CppType.Of<RectTransform>(), Il2CppType.Of<Image>());
        root = panel.GetComponent<RectTransform>();
        root.SetParent(host, false);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
        root.anchoredPosition = Vector2.zero;
        root.sizeDelta = new Vector2(Width, Height);
        panel.GetComponent<Image>().color = Ink;
        size = Vector2.zero;
        Fit();
        Box(0, 0, Width, 3, Brass);
        Label("TARKOV LOANER", 30, 20, 260, 32, 23, Brass, true);
        Label("KASSA    /    ACCOUNT SERVICES", 290, 20, 360, 32, 14, Muted);
        Box(30, 66, 790, 1, Slate);
    }

    private GameObject Element(string name, int x, int y, int width, int height)
    {
        var go = new GameObject(name, Il2CppType.Of<RectTransform>());
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(root, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return go;
    }

    private Image Box(int x, int y, int width, int height, Color color)
    {
        var image = Element("Surface", x, y, width, height).AddComponent<Image>();
        image.color = color;
        return image;
    }

    private void Label(string value, int x, int y, int width, int height, int points, Color color,
        bool bold = false, bool center = false)
    {
        var label = Element("Label", x, y, width, height).AddComponent<Text>();
        label.font = font;
        label.fontSize = points;
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.color = color;
        label.alignment = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
        label.raycastTarget = false;
        label.text = value;
    }

    private void Button(string title, int x, int y, int w, int h, Action click, bool primary = false)
    {
        var surface = Box(x, y, w, h, primary ? Brass : Slate);
        var button = surface.gameObject.AddComponent<Button>();
        button.targetGraphic = surface;
        button.onClick.AddListener(DelegateSupport.ConvertDelegate<UnityEngine.Events.UnityAction>(click));
        Label(title, x + 4, y, w - 8, h, 15, primary ? Ink : Paper, true, true);
    }

    internal void Message(string text, bool retry = false)
    {
        Begin();
        Label(text, 40, 170, 770, 78, 20, Paper, false, true);
        if (retry) Button("REFRESH", 325, 280, 200, 44, refresh, true);
    }

    internal void Display(AccountView view, string notice)
    {
        Begin();
        Button("REFRESH", 702, 18, 118, 36, refresh);
        Label($"LL{view.Level}    /    {view.Rate}% flat fee on new loans", 30, 79, 480, 28, 17, Brass, true);
        Label($"Credit limit    {Rub(view.Limit)}", 516, 79, 304, 28, 17, Paper);
        Box(30, 122, 383, 92, Slate);
        Box(427, 122, 393, 92, Slate);
        Label("AVAILABLE TO BORROW", 48, 130, 350, 26, 14, Muted);
        Label(Rub(view.Available), 48, 157, 350, 44, 28, Brass, true);
        Label("TOTAL OWED", 445, 130, 355, 26, 14, Muted);
        Label(Rub(view.Balance), 445, 157, 355, 44, 28, Paper, true);

        if (view.Remaining > 0)
        {
            Label($"Remaining installments     {view.Remaining} × {Rub(view.Installment)}", 30, 222, 790, 34, 19, Paper, true);
            Label($"Due through today    {Rub(view.Due)}", 30, 259, 390, 29, 17, Muted);
            Label($"Overdue    {Rub(view.Overdue)}", 430, 259, 390, 29, 17, view.Overdue > 0 ? Danger : Muted);
        }
        else if (view.Reopens == null)
        {
            Label("No outstanding debt", 30, 222, 790, 34, 19, Paper, true);
            Label("Choose a principal to review the five payments before signing.", 30, 259, 790, 29, 17, Muted);
        }

        if (view.Reopens != null)
            Label($"Office closed until {view.Reopens}. Payments paused.", 30, 309, 790, 58, 19, Brass);
        else if (view.Balance > 0)
        {
            int x = 30;
            void Pay(string title, int action, int amount)
            {
                Button(title + "\n" + Rub(amount), x, 306, 252, 64, () => Confirm(view, action, amount), x == 30);
                x += 269;
            }
            if (view.Remaining > 1) Pay("PAY ONE", AccountView.PayOne, view.Installment);
            if (view.Overdue > view.Installment && view.Overdue < view.Balance)
                Pay("CLEAR OVERDUE", AccountView.PayLate, view.Overdue);
            Pay("SETTLE BALANCE", AccountView.Settle, view.Balance);
        }
        else
        {
            for (int i = 0; i < view.Offers.Length; i++)
            {
                int amount = view.Offers[i];
                Button(Rub(amount), 30 + i * 200, 306, 190, 64, () => Confirm(view, amount, amount));
            }
        }

        string hint = view.Reopens != null ? "Check back after the office reopens." :
            view.Hunting ? "COLLECTION ORDER ACTIVE    /    Clear all overdue payments to call off the team." :
            view.Balance > 0 ? "Settle this contract before borrowing again. Payments cover the oldest installment first." :
            "First installment due on your next active UTC date. Offline days are skipped.";
        Box(30, 391, 790, 1, Slate);
        Label(hint, 30, 398, 790, 36, 16, view.Hunting ? Danger : Muted);
        Label(notice, 30, 435, 790, 40, 16, Brass);
    }

    private void Confirm(AccountView view, int command, int amount)
    {
        Begin();
        bool borrow = command > AccountView.Settle;
        int total = borrow ? amount / 100 * (100 + view.Rate) : view.Balance - amount;
        Label(borrow ? "REVIEW CONTRACT" : "REVIEW PAYMENT", 30, 95, 790, 30, 17, Muted);
        Label((borrow ? "Borrow   " : "Pay   ") + Rub(amount), 30, 136, 790, 54, 31, Brass, true);
        Label(borrow ? $"Total owed   {Rub(total)}     /     5 × {Rub(total / 5)}     /     {view.Rate}% flat fee" :
            $"Balance after payment   {Rub(total)}", 30, 204, 790, 42, 20, Paper);
        Label(borrow ? "Debt starts on signing. Collect the cash in Messenger within 30 days." :
            "Payment is taken directly from your rubles. A receipt will arrive in Messenger.", 30, 258, 790, 70, 17, Muted);
        Button("BACK", 30, 390, 200, 54, () => Display(view, ""));
        Button(borrow ? "SIGN CONTRACT" : "CONFIRM PAYMENT", 520, 390, 300, 54, () => submit(view, command), true);
    }

    public void Dispose()
    {
        if (root)
        {
            root!.gameObject.SetActive(false);
            Object.Destroy(root.gameObject);
        }
        root = null;
    }
}
