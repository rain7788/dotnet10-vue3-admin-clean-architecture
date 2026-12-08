using Art.Infra.Cache;

namespace Art.Tests.TestSupport;

/// <summary>
/// 包装认证缓存：每次写入用户信息后，立即以“并发请求”的身份读取同一个 Token，
/// 记录该 Token 已被撤销却仍能从缓存读到用户信息的情况
/// </summary>
public sealed class ConcurrentReaderProbe(IAuthCache inner) : IAuthCache
{
    private readonly List<string> _servedRevoked = [];

    /// <summary>
    /// 已撤销却被并发请求从缓存读到的 Token 哈希
    /// </summary>
    public IReadOnlyList<string> ServedRevoked => _servedRevoked;

    public CachedUserInfo? GetUser(string tokenHash) => inner.GetUser(tokenHash);

    public bool TrySetUser(string tokenHash, CachedUserInfo userInfo, TimeSpan ttl)
    {
        var written = inner.TrySetUser(tokenHash, userInfo, ttl);
        if (inner.IsRevoked(tokenHash) && inner.GetUser(tokenHash) != null)
            _servedRevoked.Add(tokenHash);
        return written;
    }

    public void RemoveUsers(IEnumerable<string> tokenHashes) => inner.RemoveUsers(tokenHashes);

    public void RevokeUsers(IEnumerable<string> tokenHashes) => inner.RevokeUsers(tokenHashes);

    public bool IsRevoked(string tokenHash) => inner.IsRevoked(tokenHash);

    public long GetLoginFailures(string identifier) => inner.GetLoginFailures(identifier);

    public long IncrementLoginFailures(string identifier, TimeSpan window) => inner.IncrementLoginFailures(identifier, window);

    public void ResetLoginFailures(string identifier) => inner.ResetLoginFailures(identifier);
}
