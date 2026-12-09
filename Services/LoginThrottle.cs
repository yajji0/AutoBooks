using System.Collections.Concurrent;

namespace AutoBooks.Services;

// In-memory failed-login counter. Shortcut: it resets when the app restarts and is
// per server process; move it to a shared store if the app runs on more than one server.
public static class LoginThrottle
{
    private const int MaxAttempts = 10;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private static readonly ConcurrentDictionary<string, (int Count, DateTime First)> Attempts = new();
    private static int _failuresSincePrune;

    public static bool IsBlocked(string email)
    {
        if (!Attempts.TryGetValue(email, out var entry))
        {
            return false;
        }

        if (DateTime.UtcNow - entry.First > Window)
        {
            Attempts.TryRemove(email, out _);
            return false;
        }

        return entry.Count >= MaxAttempts;
    }

    public static void Fail(string email)
    {
        var now = DateTime.UtcNow;
        Attempts.AddOrUpdate(
            email,
            _ => (1, now),
            (_, entry) => now - entry.First > Window ? (1, now) : (entry.Count + 1, entry.First));

        // Old entries would stay in memory forever. Clear them now and then.
        if (Interlocked.Increment(ref _failuresSincePrune) >= 100)
        {
            Interlocked.Exchange(ref _failuresSincePrune, 0);
            Prune(now);
        }
    }

    private static void Prune(DateTime now)
    {
        foreach (var pair in Attempts)
        {
            if (now - pair.Value.First > Window)
            {
                Attempts.TryRemove(pair.Key, out _);
            }
        }
    }

    public static void Reset(string email)
    {
        Attempts.TryRemove(email, out _);
    }
}
