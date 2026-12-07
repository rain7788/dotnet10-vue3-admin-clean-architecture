using System.Collections.Concurrent;
using Art.Infra.Cache;

namespace Art.Tests.TestSupport;

/// <summary>
/// 测试用认证缓存，行为与 Redis 实现一致（按 Key 存取、过期即失效）
/// </summary>
public sealed class InMemoryAuthCache : IAuthCache
{
    private readonly ConcurrentDictionary<string, (CachedUserInfo Info, DateTime ExpiresAt)> _users = new();
    private readonly ConcurrentDictionary<string, long> _loginFailures = new();

    public IReadOnlyCollection<string> CachedTokenHashes => _users.Keys.ToArray();

    public DateTime? ExpiresAtOf(string tokenHash) => _users.TryGetValue(tokenHash, out var entry) ? entry.ExpiresAt : null;

    public CachedUserInfo? GetUser(string tokenHash)
    {
        if (!_users.TryGetValue(tokenHash, out var entry))
            return null;

        if (entry.ExpiresAt > DateTime.UtcNow)
            return entry.Info;

        _users.TryRemove(tokenHash, out _);
        return null;
    }

    public void SetUser(string tokenHash, CachedUserInfo userInfo, TimeSpan ttl)
    {
        if (ttl > TimeSpan.Zero)
            _users[tokenHash] = (userInfo, DateTime.UtcNow.Add(ttl));
    }

    public void RemoveUsers(IEnumerable<string> tokenHashes)
    {
        foreach (var tokenHash in tokenHashes)
            _users.TryRemove(tokenHash, out _);
    }

    public long GetLoginFailures(string identifier) => _loginFailures.GetValueOrDefault(identifier);

    public long IncrementLoginFailures(string identifier, TimeSpan window) => _loginFailures.AddOrUpdate(identifier, 1, (_, count) => count + 1);

    public void ResetLoginFailures(string identifier) => _loginFailures.TryRemove(identifier, out _);
}
