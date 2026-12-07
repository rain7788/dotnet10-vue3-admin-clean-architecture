using System.Security.Cryptography;
using System.Text;

namespace Art.Infra.Common;

/// <summary>
/// Token 辅助类
/// 令牌使用加密随机数生成；数据库和缓存只保存 SHA-256 摘要，明文只返回给客户端一次
/// </summary>
public static class TokenHelper
{
    /// <summary>
    /// Access Token 前缀
    /// </summary>
    private const string AccessTokenPrefix = "sc_";

    /// <summary>
    /// 生成 Access Token（明文）
    /// </summary>
    public static string GenerateAccessToken() => $"{AccessTokenPrefix}{GenerateRandom()}";

    /// <summary>
    /// 生成 Refresh Token（明文）
    /// </summary>
    public static string GenerateRefreshToken() => GenerateRandom();

    /// <summary>
    /// 计算令牌摘要（SHA-256，Base64Url 无填充，固定 43 个字符）
    /// 数据库查询和缓存 Key 都使用摘要，避免令牌明文落库
    /// </summary>
    public static string Hash(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string GenerateRandom()
    {
        return Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
    }
}
