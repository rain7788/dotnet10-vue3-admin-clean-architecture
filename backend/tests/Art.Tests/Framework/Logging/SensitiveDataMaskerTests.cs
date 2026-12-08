using Art.Infra.Logging;
using Xunit;

namespace Art.Tests.Framework.Logging;

public class SensitiveDataMaskerTests
{
    [Fact]
    public void MaskJson_MasksCredentialsAtAnyDepth()
    {
        var masked = SensitiveDataMasker.MaskJson("""
            {"username":"admin","password":"p@ss","data":{"token":"sc_abc","refreshToken":"r1","items":[{"newPassword":"n"}]}}
            """)!;

        Assert.Contains("\"username\":\"admin\"", masked);
        Assert.DoesNotContain("p@ss", masked);
        Assert.DoesNotContain("sc_abc", masked);
        Assert.DoesNotContain("\"r1\"", masked);
        Assert.DoesNotContain("\"n\"", masked);
    }

    [Fact]
    public void MaskJson_PartiallyMasksPhone()
    {
        var masked = SensitiveDataMasker.MaskJson("""{"phone":"13812345678"}""");

        Assert.Equal("""{"phone":"138****5678"}""", masked);
    }

    [Fact]
    public void MaskJson_TruncatedJson_FallsBackToPatternMasking()
    {
        var masked = SensitiveDataMasker.MaskJson("""{"items":[{"accessToken":"sc_secret_value","name":"a"},{"password":"abc""")!;

        Assert.DoesNotContain("sc_secret_value", masked);
        Assert.DoesNotContain("abc", masked);
        Assert.Contains("\"name\":\"a\"", masked);
    }

    [Fact]
    public void MaskQueryString_MasksSensitiveParameters()
    {
        var masked = SensitiveDataMasker.MaskQueryString("?token=sc_abc&page=1&mobile=13812345678");

        Assert.Equal("?token=***&page=1&mobile=138****5678", masked);
    }

    [Theory]
    [InlineData("""{"password":/* c */"secret-pwd"}""")]
    [InlineData("""{/* c */"password":"secret-pwd"}""")]
    [InlineData("{\"password\":\"secret-pwd\", // c\n\"name\":\"a\"}")]
    [InlineData("""{"name":"a","password":"secret-pwd",}""")]
    [InlineData("""{"pass\u0077ord":"secret-pwd"}""")]
    public void MaskJson_InputAcceptedByApi_IsMasked(string json)
    {
        // API 的 JSON 配置允许注释和尾随逗号，这些写法能被接口正常绑定，必须同样被脱敏
        var masked = SensitiveDataMasker.MaskJson(json)!;

        Assert.DoesNotContain("secret-pwd", masked);
        Assert.NotEqual(SensitiveDataMasker.BodyUnreadable, masked);
    }

    [Theory]
    [InlineData("""{password:"secret-pwd"}""")]
    [InlineData("""{"password" "secret-pwd"}""")]
    [InlineData("""{"password"/* 接口同样拒绝 */:"secret-pwd"}""")]
    [InlineData("""{'password':'secret-pwd'}""")]
    [InlineData("password=secret-pwd")]
    public void MaskJson_TextThatIsNotJson_IsNotLogged(string text)
    {
        Assert.Equal(SensitiveDataMasker.BodyUnreadable, SensitiveDataMasker.MaskJson(text));
    }

    [Fact]
    public void MaskJson_TruncatedSensitiveObject_LeaksNothing()
    {
        var masked = SensitiveDataMasker.MaskJson("""{"name":"a","token":{"value":"sc_secret_value","exp""")!;

        Assert.DoesNotContain("sc_secret_value", masked);
        Assert.StartsWith("""{"name":"a",""", masked);
        Assert.EndsWith(SensitiveDataMasker.TruncatedSuffix, masked);
    }

    [Fact]
    public void MaskJson_KeepsPlaceholdersAndIsIdempotent()
    {
        Assert.Equal(SensitiveDataMasker.BodyTooLarge, SensitiveDataMasker.MaskJson(SensitiveDataMasker.BodyTooLarge));
        Assert.Equal(SensitiveDataMasker.BodyNotJson, SensitiveDataMasker.MaskJson(SensitiveDataMasker.BodyNotJson));

        var once = SensitiveDataMasker.MaskJson("""{"items":[{"password":"x"}],"phone":"13800138000"}""");
        Assert.Equal(once, SensitiveDataMasker.MaskJson(once));
    }
}
