using System.Text.Json;

namespace TextRefine.Core.Conversion;

/// <summary>Anthropic API 回應的單一 content 區塊。</summary>
/// <param name="Type">區塊類型（"text"、"tool_use" 等）。</param>
/// <param name="Text">區塊文字內容；非文字區塊為 null。</param>
public sealed record AnthropicContentBlock(string Type, string? Text);

/// <summary>Anthropic API 回應本體（僅解析需要的欄位）。</summary>
public sealed record AnthropicResponseBody(IReadOnlyList<AnthropicContentBlock> Content);

/// <summary>組 Anthropic Messages API 請求 body 與解析回應的純函式，供單元測試直接驗證。</summary>
public static class AnthropicMessages
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>組出請求 body JSON：model、max_tokens、system（來自 messages 的 system 訊息）與其餘訊息。</summary>
    /// <param name="model">模型名稱。</param>
    /// <param name="maxTokens">max_tokens 上限。</param>
    /// <param name="messages">由 PromptBuilder 組出的訊息（system 會抽到頂層 system 欄位，符合 Anthropic API 規範）。</param>
    /// <returns>請求 body 的 JSON 字串。</returns>
    public static string BuildRequestBody(string model, int maxTokens, IReadOnlyList<LlmMessage> messages)
    {
        var system = messages.FirstOrDefault(m => m.Role == "system")?.Content ?? string.Empty;
        var chatMessages = messages.Where(m => m.Role != "system").Select(m => new { m.Role, m.Content });
        var payload = new { model, max_tokens = maxTokens, system, messages = chatMessages };
        return JsonSerializer.Serialize(payload, SerializerOptions);
    }

    /// <summary>解析回應 JSON：串接所有 type=text 區塊的 text。</summary>
    /// <param name="json">HTTP 回應的 JSON 字串。</param>
    /// <returns>串接後的輸出文字；無可解析內容時為空字串。</returns>
    public static string ParseResponse(string json)
    {
        var response = JsonSerializer.Deserialize<AnthropicResponseBody>(json, SerializerOptions);
        if (response?.Content is null)
        {
            return string.Empty;
        }

        return string.Concat(response.Content
            .Where(block => block.Type == "text")
            .Select(block => block.Text));
    }

    /// <summary>將 HTTP 非 2xx 狀態碼映射為使用者可理解的錯誤訊息。</summary>
    /// <param name="statusCode">HTTP 狀態碼。</param>
    /// <returns>錯誤訊息。</returns>
    public static string DescribeHttpError(int statusCode) => statusCode switch
    {
        401 => "金鑰無效",
        429 => "超過用量限制",
        _ => $"API 錯誤碼 {statusCode}",
    };
}