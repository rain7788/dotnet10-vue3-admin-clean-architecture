using System.Security.Cryptography;
using System.Text;
using Art.Core.Shared;
using Art.Domain.Exceptions;
using Microsoft.AspNetCore.Identity;
using Xunit;

namespace Art.Tests.Services.Shared;

public class PasswordHelperTests
{
    [Fact]
    public void SamePassword_ProducesDifferentSaltedHashes()
    {
        var first = PasswordHelper.ComputeHash("123456");
        var second = PasswordHelper.ComputeHash("123456");

        Assert.NotEqual(first, second);
        Assert.Equal(PasswordVerificationResult.Success, PasswordHelper.Verify("123456", first));
        Assert.Equal(PasswordVerificationResult.Failed, PasswordHelper.Verify("1234567", first));
    }

    [Fact]
    public void LegacySha256Hash_IsAccepted_AndFlaggedForRehash()
    {
        var legacy = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes("123456")));

        Assert.Equal(PasswordVerificationResult.SuccessRehashNeeded, PasswordHelper.Verify("123456", legacy));
        Assert.Equal(PasswordVerificationResult.Failed, PasswordHelper.Verify("wrong", legacy));
    }

    [Fact]
    public void MalformedHash_FailsWithoutThrowing()
    {
        Assert.Equal(PasswordVerificationResult.Failed, PasswordHelper.Verify("123456", "not-a-hash"));
        Assert.Equal(PasswordVerificationResult.Failed, PasswordHelper.Verify("123456", string.Empty));
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("")]
    public void NewPassword_MustMeetLengthPolicy(string password)
    {
        Assert.Throws<BadRequestException>(() => PasswordHelper.EnsureValid(password));
    }
}
