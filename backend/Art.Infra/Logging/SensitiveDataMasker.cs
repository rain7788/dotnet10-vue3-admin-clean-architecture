using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Art.Infra.Logging;

/// <summary>
/// 日志敏感数据脱敏
/// 在日志采集阶段调用，保证密码、令牌、手机号等不进入持久化日志；查询历史日志时也会再次调用
/// </summary>
public static partial class SensitiveDataMasker
{
    public const string Mask = "***";

    /// <summary>
    /// 完整匹配即脱敏的字段名（忽略大小写）
    /// </summary>
    private static readonly HashSet<string> SensitiveKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "password",
        "pwd",
        "token",
        "secret",
        "authorization",
        "apiKey",
        "credential",
        "credentials"
    };

    /// <summary>
    /// 以这些后缀结尾的字段名同样脱敏，如 oldPassword、newPassword、accessToken、refreshToken、clientSecret
    /// </summary>
    private static readonly string[] SensitiveSuffixes = ["password", "pwd", "token", "secret", "apikey"];

    /// <summary>
    /// 部分脱敏的字段（保留前 3 位和后 4 位）
    /// </summary>
    private static readonly HashSet<string> PartialMaskKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "phone",
        "mobile"
    };

    /// <summary>
    /// 是否为需要完全脱敏的字段名
    /// </summary>
    public static bool IsSensitiveKey(string key)
    {
        if (SensitiveKeys.Contains(key))
            return true;

        return SensitiveSuffixes.Any(suffix => key.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// 脱敏 JSON 文本；无法解析（如被截断）时按 "key":"value" 模式兜底脱敏
    /// </summary>
    public static string? MaskJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return json;

        try
        {
            var node = JsonNode.Parse(json);
            if (node == null)
                return json;

            MaskNode(node);
            return node.ToJsonString();
        }
        catch (JsonException)
        {
            return MaskJsonLikeText(json);
        }
    }

    /// <summary>
    /// 脱敏 URL 查询字符串，如 ?token=xxx&amp;page=1
    /// </summary>
    public static string? MaskQueryString(string? queryString)
    {
        if (string.IsNullOrEmpty(queryString))
            return queryString;

        return QueryPairRegex().Replace(queryString, match =>
        {
            var key = Uri.UnescapeDataString(match.Groups["key"].Value);
            if (IsSensitiveKey(key))
                return $"{match.Groups["key"].Value}={Mask}";

            return PartialMaskKeys.Contains(key)
                ? $"{match.Groups["key"].Value}={MaskPartially(Uri.UnescapeDataString(match.Groups["value"].Value))}"
                : match.Value;
        });
    }

    private static void MaskNode(JsonNode node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Select(pair => pair.Key).ToList())
                {
                    var value = obj[key];
                    if (value == null)
                        continue;

                    if (IsSensitiveKey(key))
                        obj[key] = Mask;
                    else if (PartialMaskKeys.Contains(key) && value is JsonValue)
                        obj[key] = MaskPartially(value.ToString());
                    else
                        MaskNode(value);
                }
                break;

            case JsonArray array:
                foreach (var item in array)
                {
                    if (item != null)
                        MaskNode(item);
                }
                break;
        }
    }

    private static string MaskJsonLikeText(string text)
    {
        return JsonStringPairRegex().Replace(text, match =>
        {
            var key = match.Groups["key"].Value;
            if (IsSensitiveKey(key))
                return $"\"{key}\":\"{Mask}\"";

            return PartialMaskKeys.Contains(key)
                ? $"\"{key}\":\"{MaskPartially(match.Groups["value"].Value)}\""
                : match.Value;
        });
    }

    private static string MaskPartially(string value)
    {
        if (value.Length <= 7)
            return Mask;

        return $"{value[..3]}{new string('*', value.Length - 7)}{value[^4..]}";
    }

    /// <summary>
    /// "key" : "value"（value 允许转义字符，也匹配被截断的末尾值）
    /// </summary>
    [GeneratedRegex("\"(?<key>[^\"\\\\]+)\"\\s*:\\s*\"(?<value>(?:[^\"\\\\]|\\\\.)*)\"?")]
    private static partial Regex JsonStringPairRegex();

    [GeneratedRegex("(?<key>[^?&=]+)=(?<value>[^&]*)")]
    private static partial Regex QueryPairRegex();
}
