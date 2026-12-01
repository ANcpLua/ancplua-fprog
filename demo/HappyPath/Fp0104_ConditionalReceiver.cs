using Fprog;

namespace Demo.Fp0104_ConditionalReceiver;

[Fprog.FunctionalCore]
public sealed record Account(decimal Balance);

// Correct: the chosen account is copied with the new balance, and the caller gets both accounts back; the caller's
// objects stay as they were.
[Fprog.FunctionalCore]
public static class Booking
{
    public static (Account First, Account Second, decimal Total) Credit(bool toFirst, Account first, Account second, decimal amount)
    {
        var newFirst = toFirst ? first with { Balance = first.Balance + amount } : first;
        var newSecond = toFirst ? second : second with { Balance = second.Balance + amount };
        return (newFirst, newSecond, newFirst.Balance + newSecond.Balance);
    }

    public static (Option<Account> Preferred, Account Fallback) CreditFallback(Account? preferred, Account fallback, decimal amount)
        => preferred is null
            ? (new None(), fallback with { Balance = fallback.Balance + amount })
            : (new Some<Account>(preferred with { Balance = preferred.Balance + amount }), fallback);

    public static (Account First, Account Second) CreditByIndex(int index, Account first, Account second, decimal amount)
        => index switch
        {
            0 => (first with { Balance = amount }, second),
            _ => (first, second with { Balance = amount }),
        };
}
