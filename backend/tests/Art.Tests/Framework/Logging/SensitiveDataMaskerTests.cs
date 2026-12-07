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
}
