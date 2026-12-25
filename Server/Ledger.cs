namespace TarkovLoaner;

public sealed class Ledger
{
    public int CleanLoans { get; set; }
    public int CreditQuarters { get; set; } = 4;
    public int Principal { get; set; }
    public int Installment { get; set; }
    public int Paid { get; set; }
    public int Forgiven { get; set; }
    public int Days { get; set; }
    public DateOnly LastDay { get; set; }
    public DateOnly LastReminder { get; set; }
    public DateTimeOffset ClosedUntil { get; set; }
    public bool Late { get; set; }
    public int Hunters { get; set; }
    public int CoinCarrier { get; set; } = -1;

    public long Revision { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public int TraderLevel { get; set; } = 1;
    public int Level => Math.Max(Math.Clamp(TraderLevel, 1, 4), CleanLoans switch { >= 6 => 4, >= 3 => 3, >= 1 => 2, _ => 1 });
    public int Rate => 12 - 2 * Level;
    private int Step => Level switch { 4 => 1250000, 3 => 500000, 2 => 187500, _ => 62500 };
    public int Limit => Step * CreditQuarters;
    public int Remaining => Principal == 0 ? 0 : 5 - Paid - Forgiven;
    public int Arrears => Math.Max(0, Math.Min(5, Days - 1) - Paid - Forgiven);
    public bool Closed(DateTimeOffset now) => now < ClosedUntil;
    public int Due => Math.Max(0, Math.Min(Days, 5) - Paid - Forgiven) * Installment;

    public AccountView View(DateTimeOffset now)
    {
        bool closed = Closed(now);
        int available = closed || Remaining != 0 ? 0 : Limit;
        int[] offers = available == 0 ? [] : Enumerable.Range(1, CreditQuarters).Select(i => Step * i).ToArray();
        // A double click, old payment confirmation or change of day must not charge a second time.
        string quote = $"{Revision}-{Level}-{Limit}-{Days}-{Paid}-{Forgiven}-{Principal}-{Hunters}-{closed}";
        return new(Level, Limit, available, Rate, Remaining * Installment, Installment, Remaining,
            Due, Arrears * Installment, Hunters != 0, closed ? ClosedUntil.UtcDateTime.ToString("u") : null, offers, quote);
    }

    // Only observed dates count. Close the previous payment window, never the intervening offline dates.
    public void Visit(DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        if (Principal == 0 || Closed(now) || today <= LastDay) return;
        LastDay = today;
        Days = Math.Min(6, Days + 1);
        Late |= Arrears > 0;
        if (Arrears >= 4 && Hunters == 0) Hunters = 15;
    }

    public bool Sign(DateTimeOffset now, int amount, int carrier)
    {
        if (Principal != 0 || Closed(now) || amount <= 0 || amount > Limit || amount % 500 != 0) return false;
        Principal = amount;
        Revision++;
        Installment = amount / 500 * (100 + Rate);
        LastDay = DateOnly.FromDateTime(now.UtcDateTime);
        Paid = Forgiven = Days = Hunters = 0;
        CoinCarrier = carrier;
        Late = false;
        return true;
    }

    public void Pay(int count)
    {
        if (count < 1 || count > Remaining) throw new ArgumentOutOfRangeException(nameof(count));
        Paid += count;
        Revision++;
        if (Arrears == 0) Hunters = 0;
        if (Remaining > 0) return;
        if (!Late && Days >= 1 && Principal >= Limit / 2)
        {
            CleanLoans++;
            CreditQuarters = Math.Min(4, CreditQuarters + 1);
        }
        Principal = Installment = Days = Paid = Forgiven = 0;
    }

    public bool Defeat(int casualties, DateTimeOffset now)
    {
        if (Hunters == 0) return false;
        Hunters &= ~casualties;
        if (Hunters != 0) return false;
        Forgiven += Arrears;
        if (Remaining == 0) Principal = Installment = Days = Paid = Forgiven = 0;
        ClosedUntil = now.AddHours(48);
        CreditQuarters = 1;
        // Reopen with the first non-forgiven installment due, giving a full played day to pay.
        Days = Paid + Forgiven;
        return true;
    }

    public string Statement(DateTimeOffset now)
    {
        if (Closed(now)) return $"Office closed until {ClosedUntil:u}. Payments paused.";
        string terms = $"LL{Level}. Limit RUB {Limit:N0} at {Rate}%.";
        if (Remaining == 0) return $"{terms} No outstanding debt.";
        string warning = Hunters != 0 ? " COLLECTION ORDER ACTIVE." :
            Arrears == 3 ? " Final notice. One more missed payment and I send the car." : "";
        return $"{terms} Balance RUB {Remaining * Installment:N0}. {Remaining} x {Installment:N0}. " +
            $"Overdue {Arrears} (RUB {Arrears * Installment:N0}). " +
            $"Due through today RUB {Due:N0}.{warning}";
    }
}
