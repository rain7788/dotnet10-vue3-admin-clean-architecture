using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Art.Domain.Exceptions;

namespace Art.Core.Shared;

/// <summary>
/// 密码处理工具类
/// 使用 ASP.NET Core PasswordHasher（PBKDF2 + 随机盐）。兼容历史的 SHA256 无盐哈希，
/// 历史哈希验证成功时返回 SuccessRehashNeeded，由调用方升级为新格式。
/// </summary>
public static class PasswordHelper
{
    public const int MinLength = 6;
    public const int MaxLength = 128;

    private static readonly PasswordHasher<object> Hasher = new();

    /// <summary>
    /// 用户不存在时用于对齐验证耗时，避免通过响应时间判断用户名是否存在
    /// </summary>
    private static readonly Lazy<string> DummyHash = new(() => Hasher.HashPassword(new object(), Guid.NewGuid().ToString("N")));

    /// <summary>
    /// 计算密码哈希
    /// </summary>
    public static string ComputeHash(string password)
    {
        return Hasher.HashPassword(new object(), password);
    }

    /// <summary>
    /// 验证密码
    /// </summary>
    public static PasswordVerificationResult Verify(string password, string hashedPassword)
    {
        if (string.IsNullOrEmpty(hashedPassword))
            return PasswordVerificationResult.Failed;

        if (IsLegacyHash(hashedPassword))
        {
            var legacy = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(password)));
            return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(legacy), Encoding.ASCII.GetBytes(hashedPassword))
                ? PasswordVerificationResult.SuccessRehashNeeded
                : PasswordVerificationResult.Failed;
        }

        try
        {
            return Hasher.VerifyHashedPassword(new object(), hashedPassword, password);
        }
        catch (FormatException)
        {
            return PasswordVerificationResult.Failed;
        }
    }

    /// <summary>
    /// 执行一次不会成功的验证，用于用户不存在时对齐耗时
    /// </summary>
    public static void VerifyDummy(string password)
    {
        Hasher.VerifyHashedPassword(new object(), DummyHash.Value, password);
    }

    /// <summary>
    /// 校验新密码长度
    /// </summary>
    public static void EnsureValid(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinLength || password.Length > MaxLength)
            throw new BadRequestException($"密码长度需为 {MinLength}-{MaxLength} 位");
    }

    /// <summary>
    /// 历史格式：SHA256 摘要的 Base64（32 字节）
    /// </summary>
    private static bool IsLegacyHash(string hashedPassword)
    {
        if (hashedPassword.Length != 44)
            return false;

        Span<byte> buffer = stackalloc byte[33];
        return Convert.TryFromBase64String(hashedPassword, buffer, out var written) && written == 32;
    }
}
