namespace NytaarsBingo.Api.Auth;

// Locks the login after too many wrong admin codes: per IP (one guesser), and in total across all IPs
// (many machines guessing together). A lock lifts by itself once the oldest failure in the window is
// old enough. Being logged in already (the 30-day cookie) is unaffected.
public class LoginGuard(IConfiguration config, TimeProvider clock, ILogger<LoginGuard> log)
{
    public static readonly TimeSpan IpWindow = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan TotalWindow = TimeSpan.FromHours(1);

    // Enough IPs to remember while an attack is going on; beyond that the oldest are forgotten.
    const int MaxIps = 10_000;

    readonly int _perIp = config.GetValue("Auth:FailedLoginsPerIp", 5);
    readonly int _total = config.GetValue("Auth:FailedLoginsTotal", 30);
    readonly Dictionary<string, Queue<DateTimeOffset>> _byIp = [];
    readonly Queue<DateTimeOffset> _all = new();
    readonly Lock _lock = new();

    // How long until this IP may try again; null when it may try now.
    public TimeSpan? LockedFor(string ip)
    {
        lock (_lock)
        {
            var now = clock.GetUtcNow();
            Prune(_all, now - TotalWindow);
            if (_all.Count >= _total) return _all.Peek() + TotalWindow - now;
            if (_byIp.TryGetValue(ip, out var failures))
            {
                Prune(failures, now - IpWindow);
                if (failures.Count >= _perIp) return failures.Peek() + IpWindow - now;
            }
            return null;
        }
    }

    // True when this failure locked the login (for this IP, or for everyone).
    public bool Failed(string ip)
    {
        lock (_lock)
        {
            var now = clock.GetUtcNow();
            if (!_byIp.TryGetValue(ip, out var failures))
            {
                if (_byIp.Count >= MaxIps) Forget(now);
                _byIp[ip] = failures = new();
            }
            failures.Enqueue(now);
            _all.Enqueue(now);
            if (failures.Count == _perIp) log.LogWarning("Login locked for {Ip} after {Count} wrong admin codes", ip, _perIp);
            if (_all.Count == _total) log.LogWarning("Login locked for everyone after {Count} wrong admin codes within an hour", _total);
            return failures.Count == _perIp || _all.Count == _total;
        }
    }

    public void Succeeded(string ip)
    {
        lock (_lock) _byIp.Remove(ip);
    }

    static void Prune(Queue<DateTimeOffset> q, DateTimeOffset before)
    {
        while (q.Count > 0 && q.Peek() <= before) q.Dequeue();
    }

    // Drop IPs with no recent failures; if all are recent, the oldest.
    void Forget(DateTimeOffset now)
    {
        foreach (var (ip, q) in _byIp)
        {
            Prune(q, now - IpWindow);
            if (q.Count == 0) _byIp.Remove(ip);
        }
        if (_byIp.Count >= MaxIps) _byIp.Remove(_byIp.MinBy(kv => kv.Value.Peek()).Key);
    }
}
