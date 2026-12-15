using System.Text.Json;

namespace PartsFlow.Application.Services;

/// confirm_evidence 等列为 MySQL JSON 类型：纯文本自动包装为 {"text": "..."}，合法 JSON 原样保存
public static class EvidenceJson
{
    private static readonly JsonSerializerOptions Opts = new(JsonSerializerDefaults.Web);

    public static string Normalize(string raw)
    {
        var s = raw.Trim();
        if (s.StartsWith('{') || s.StartsWith('['))
        {
            try
            {
                using var _ = JsonDocument.Parse(s);
                return s;
            }
            catch (JsonException)
            {
                // 非法 JSON 按纯文本处理
            }
        }
        return JsonSerializer.Serialize(new { text = s }, Opts);
    }
}
