using System.Text;
using System.Text.Json;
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
    /// 被截断的正文末尾追加的标记
    /// </summary>
    public const string TruncatedSuffix = "... [truncated]";

    /// <summary>
    /// 正文超过记录上限时的占位
    /// </summary>
    public const string BodyTooLarge = "[Content too large]";

    /// <summary>
    /// 非 JSON 正文的占位
    /// </summary>
    public const string BodyNotJson = "[非 JSON 正文未记录]";

    /// <summary>
    /// 无法按 JSON 解析、因而无法可靠脱敏的正文占位
    /// </summary>
    public const string BodyUnreadable = "[无法解析的 JSON 正文未记录]";

    private static readonly HashSet<string> Placeholders = [BodyTooLarge, BodyNotJson, BodyUnreadable];

    /// <summary>
    /// 与 API 的 JSON 配置保持一致：允许注释和尾随逗号，避免“接口能解析、脱敏解析失败”
    /// </summary>
    private static readonly JsonReaderOptions ReaderOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    /// <summary>
    /// 脱敏 JSON 文本：按 JSON 词法逐个读取并重新输出，敏感字段的值整体替换。
    /// - 完整 JSON：输出脱敏后的 JSON
    /// - 被截断的 JSON（如超过记录上限）：只输出已完整读取的部分，并追加 <see cref="TruncatedSuffix"/>
    /// - 无法按 JSON 读取的文本：无法可靠脱敏，整体替换为 <see cref="BodyUnreadable"/>
    /// </summary>
    public static string? MaskJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || Placeholders.Contains(json))
            return json;

        var bytes = Encoding.UTF8.GetBytes(json);

        try
        {
            return MaskTokens(bytes, isFinalBlock: true);
        }
        catch (Exception)
        {
            // 可能只是被截断，按前缀再读一次
        }

        try
        {
            return MaskTokens(bytes, isFinalBlock: false) + TruncatedSuffix;
        }
        catch (Exception)
        {
            return BodyUnreadable;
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

    /// <summary>
    /// 逐个读取 JSON 词法单元并写出；isFinalBlock 为 false 时把输入当作前缀，读到不完整的单元即停止
    /// </summary>
    private static string MaskTokens(byte[] utf8, bool isFinalBlock)
    {
        var reader = new Utf8JsonReader(utf8, isFinalBlock, new JsonReaderState(ReaderOptions));
        using var output = new MemoryStream();
        using (var writer = new Utf8JsonWriter(output, new JsonWriterOptions { SkipValidation = !isFinalBlock }))
        {
            string? propertyName = null;
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.PropertyName)
                {
                    // GetString 会还原转义，"pass\u0077ord" 同样按 password 识别
                    propertyName = reader.GetString()!;
                    writer.WritePropertyName(propertyName);
                    continue;
                }

                var key = propertyName;
                propertyName = null;

                if (key != null && IsSensitiveKey(key))
                {
                    // 对象或数组整体跳过；前缀中不完整时停止，不输出任何内容
                    if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray && !reader.TrySkip())
                        break;

                    writer.WriteStringValue(Mask);
                }
                else if (key != null && PartialMaskKeys.Contains(key) &&
                         reader.TokenType is JsonTokenType.String or JsonTokenType.Number)
                {
                    var value = reader.TokenType == JsonTokenType.String
                        ? reader.GetString()!
                        : Encoding.UTF8.GetString(reader.ValueSpan);
                    writer.WriteStringValue(MaskPartially(value));
                }
                else
                {
                    WriteToken(ref reader, writer);
                }
            }
        }

        return Encoding.UTF8.GetString(output.ToArray());
    }

    private static void WriteToken(ref Utf8JsonReader reader, Utf8JsonWriter writer)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.StartObject:
                writer.WriteStartObject();
                break;
            case JsonTokenType.EndObject:
                writer.WriteEndObject();
                break;
            case JsonTokenType.StartArray:
                writer.WriteStartArray();
                break;
            case JsonTokenType.EndArray:
                writer.WriteEndArray();
                break;
            case JsonTokenType.String:
                writer.WriteStringValue(reader.GetString());
                break;
            case JsonTokenType.Number:
                writer.WriteRawValue(reader.ValueSpan, skipInputValidation: true);
                break;
            case JsonTokenType.True:
            case JsonTokenType.False:
                writer.WriteBooleanValue(reader.GetBoolean());
                break;
            case JsonTokenType.Null:
                writer.WriteNullValue();
                break;
        }
    }

    private static string MaskPartially(string value)
    {
        if (value.Length <= 7)
            return Mask;

        return $"{value[..3]}{new string('*', value.Length - 7)}{value[^4..]}";
    }

    [GeneratedRegex("(?<key>[^?&=]+)=(?<value>[^&]*)")]
    private static partial Regex QueryPairRegex();
}
