using TarkovLoaner;
using System.Text.Json;

static void Check(bool success, string message)
{
    if (!success) throw new InvalidOperationException(message);
}

var now = DateTimeOffset.UnixEpoch;
var loan = new Ledger();
Check(!loan.Sign(now, 250500, -1) && loan.Sign(now, 250000, 1), "Initial ceiling");
Check(!loan.Sign(now, 500, 1) && loan.Installment == 55000, "Single loan and fixed interest");
loan.Visit(now.AddDays(90));
loan.Visit(now.AddDays(90));
Check(loan.Days == 1 && loan.Arrears == 0, "Skip offline dates and repeated visits");
for (int day = 91; day <= 93; day++) loan.Visit(now.AddDays(day));
Check(loan.Arrears == 3 && loan.Hunters == 0, "Final warning");
now = now.AddDays(94);
loan.Visit(now);
Check(loan.Hunters == 15 && loan.Arrears == 4, "Dispatch");
var paid = JsonSerializer.Deserialize<Ledger>(JsonSerializer.Serialize(loan))!;
paid.Pay(1);
Check(paid.Hunters == 15, "Partial catch-up");
paid.Pay(3);
Check(paid.Hunters == 0 && paid.Remaining == 1, "Clear overdue debt");
Check(!loan.Defeat(3, now) && loan.Hunters == 12 && !loan.Defeat(3, now), "Persistent casualties");
Check(loan.Defeat(12, now) && loan.Remaining == 1 && loan.Arrears == 0, "Forgive overdue only");
loan.Visit(now.AddHours(47));
Check(loan.Closed(now.AddHours(47)) && loan.Days == 4 && loan.Limit == 62500, "Freeze");
now = now.AddHours(48);
loan.Visit(now);
Check(!loan.Closed(now) && loan.Arrears == 0, "Reopen");
loan.Pay(1);
Check(loan.CleanLoans == 0 && loan.Limit == 62500, "No progression on default");
for (int i = 0; i < 6; i++)
{
    int limit = loan.Limit;
    Check(loan.Sign(now, limit, -1), "Sign");
    Check(loan.Installment * 500 == limit * (100 + loan.Rate), "Interest");
    for (int day = 1; day <= 5; day++)
    {
        now = now.AddDays(1);
        loan.Visit(now);
        loan.Pay(1);
    }
    Check(loan.CreditQuarters == Math.Min(4, i + 2), "Credit recovery");
}
Check(loan.Level == 4 && loan.Limit == 5000000 && loan.Rate == 4, "Top tier");
Check(loan.Sign(now, loan.Limit, -1), "LL4");
for (int i = 1; i <= 6; i++) loan.Visit(now.AddDays(i));
Check(loan.Defeat(15, now.AddDays(6)) && loan.Remaining == 0, "All overdue");
var imported = new Ledger { TraderLevel = 4, CreditQuarters = 1 };
Check(imported.View(now) is { Level: 4, Limit: 1250000, Rate: 4, Offers: [1250000] }, "LL4 respects credit penalty");
Check(imported.Sign(now, 1250000, -1), "Sign at reduced LL4");
Check(imported.View(now) is { Balance: 1300000, Available: 0, Offers.Length: 0 }, "Only one contract");
for (int i = 1; i <= 5; i++) imported.Visit(now.AddDays(i));
Check(imported.View(now) is { Overdue: 1040000, Due: 1300000, Hunting: true }, "Due versus overdue");
imported.Pay(imported.Arrears);
Check(imported.View(now) is { Remaining: 1, Overdue: 0, Due: 260000, Hunting: false }, "Clear arrears only");
Console.WriteLine("Loan lifecycle checks passed.");
