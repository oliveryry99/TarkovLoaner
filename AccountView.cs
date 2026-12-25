namespace TarkovLoaner;

// Shared contract for the native Services tab and the server.
public sealed record AccountView(int Level, int Limit, int Available, int Rate, int Balance, int Installment,
    int Remaining, int Due, int Overdue, bool Hunting, string? Reopens, int[] Offers, string Quote)
{
    public const string Event = "LoanerService";
    public const string Route = "/loaner/account";
    public const string Trader = "6b40aab70c57ea0000000001";
    public const int PayOne = 1, PayLate = 2, Settle = 3;
}
