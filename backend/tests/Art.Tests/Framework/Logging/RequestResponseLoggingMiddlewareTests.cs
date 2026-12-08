using System.Text;
using Art.Infra.Framework;
using Art.Infra.Framework.Middlewares;
using Art.Tests.TestSupport;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Art.Tests.Framework.Logging;

public class RequestResponseLoggingMiddlewareTests
{
    [Fact]
    public async Task JsonRequest_IsMaskedBeforeLogging_AndStillReadableDownstream()
    {
        var diagnostics = new RecordingDiagnosticContext();
        string? downstreamBody = null;
        var middleware = new RequestResponseLoggingMiddleware(async context =>
        {
            downstreamBody = await new StreamReader(context.Request.Body).ReadToEndAsync();
        }, diagnostics);
        var context = CreateContext("POST", """{"username":"u1","password":"secret-pwd"}""");

        await middleware.Invoke(context);

        Assert.Equal("""{"username":"u1","password":"secret-pwd"}""", downstreamBody);
        Assert.DoesNotContain("secret-pwd", diagnostics.Get("Request"));
        Assert.Contains("u1", diagnostics.Get("Request"));
    }

    [Fact]
    public async Task JsonRequestWithComments_IsMaskedBeforeLogging()
    {
        var diagnostics = new RecordingDiagnosticContext();
        var middleware = new RequestResponseLoggingMiddleware(_ => Task.CompletedTask, diagnostics);
        var context = CreateContext("POST", """{"username":"u1","password":/* bypass */"secret-pwd"}""");

        await middleware.Invoke(context);

        Assert.DoesNotContain("secret-pwd", diagnostics.Get("Request"));
        Assert.Contains("u1", diagnostics.Get("Request"));
    }

    [Fact]
    public async Task MalformedJsonRequest_IsNotLogged()
    {
        var diagnostics = new RecordingDiagnosticContext();
        var middleware = new RequestResponseLoggingMiddleware(_ => Task.CompletedTask, diagnostics);
        var context = CreateContext("POST", """{password:"secret-pwd"}""");

        await middleware.Invoke(context);

        Assert.Equal(Art.Infra.Logging.SensitiveDataMasker.BodyUnreadable, diagnostics.Get("Request"));
    }

    [Fact]
    public async Task SkipBodyLoggingEndpoint_LogsNoBodies()
    {
        var diagnostics = new RecordingDiagnosticContext();
        var middleware = new RequestResponseLoggingMiddleware(
            context => WriteJsonAsync(context, """{"token":"sc_abc"}"""),
            diagnostics);
        var context = CreateContext("POST", """{"password":"secret-pwd"}""", SkipBodyLoggingMeta.Instance);

        await middleware.Invoke(context);

        Assert.False(diagnostics.Properties.ContainsKey("Request"));
        Assert.False(diagnostics.Properties.ContainsKey("Response"));
    }

    [Fact]
    public async Task JsonResponse_IsMasked()
    {
        var diagnostics = new RecordingDiagnosticContext();
        var middleware = new RequestResponseLoggingMiddleware(
            context => WriteJsonAsync(context, """{"data":{"accessToken":"sc_abc","name":"ok"}}"""),
            diagnostics);

        await middleware.Invoke(CreateContext("GET"));

        Assert.DoesNotContain("sc_abc", diagnostics.Get("Response"));
        Assert.Contains("ok", diagnostics.Get("Response"));
    }

    [Fact]
    public async Task LargeResponse_ReachesClientInFull_ButOnlyPrefixIsLogged()
    {
        var diagnostics = new RecordingDiagnosticContext();
        var payload = "[" + string.Join(",", Enumerable.Repeat("\"0123456789\"", 5000)) + "]";
        var middleware = new RequestResponseLoggingMiddleware(context => WriteJsonAsync(context, payload), diagnostics);
        var context = CreateContext("GET");
        var client = (MemoryStream)context.Response.Body;

        await middleware.Invoke(context);

        Assert.Equal(payload, Encoding.UTF8.GetString(client.ToArray()));
        Assert.EndsWith("[truncated]", diagnostics.Get("Response"));
        Assert.True(diagnostics.Get("Response")!.Length < payload.Length);
    }

    [Fact]
    public async Task NonJsonBodies_AreNotLogged()
    {
        var diagnostics = new RecordingDiagnosticContext();
        var middleware = new RequestResponseLoggingMiddleware(async context =>
        {
            context.Response.ContentType = "application/octet-stream";
            await context.Response.Body.WriteAsync(new byte[] { 1, 2, 3 });
        }, diagnostics);
        var context = CreateContext("POST", "password=secret", contentType: "application/x-www-form-urlencoded");

        await middleware.Invoke(context);

        Assert.DoesNotContain("secret", diagnostics.Get("Request"));
        Assert.False(diagnostics.Properties.ContainsKey("Response"));
    }

    private static DefaultHttpContext CreateContext(string method, string? body = null, object? metadata = null, string contentType = "application/json")
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Response.Body = new MemoryStream();
        if (body != null)
        {
            var bytes = Encoding.UTF8.GetBytes(body);
            context.Request.Body = new MemoryStream(bytes);
            context.Request.ContentLength = bytes.Length;
            context.Request.ContentType = contentType;
        }

        var endpointMetadata = metadata == null ? new EndpointMetadataCollection() : new EndpointMetadataCollection(metadata);
        context.SetEndpoint(new Endpoint(_ => Task.CompletedTask, endpointMetadata, "test"));
        return context;
    }

    private static async Task WriteJsonAsync(HttpContext context, string json)
    {
        context.Response.ContentType = "application/json; charset=utf-8";
        var bytes = Encoding.UTF8.GetBytes(json);
        // 分块写入，模拟流式响应
        for (var offset = 0; offset < bytes.Length; offset += 4096)
            await context.Response.Body.WriteAsync(bytes.AsMemory(offset, Math.Min(4096, bytes.Length - offset)));
    }
}
