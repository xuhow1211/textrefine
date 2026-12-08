using System.Net;
using System.Text;
using System.Text.Json;

using TextRefine.App.Services;
using TextRefine.Core.Conversion;
using TextRefine.Core.Models;

using Xunit;

namespace TextRefine.Core.Tests;

/// <summary>Anthropic 訊息組 body／解析回應的純函式測試。</summary>
public sealed class AnthropicMessagesTests
{
    /// <summary>請求 body 含 model、max_tokens、頂層 system 與 user 訊息。</summary>
    [Fact]
    public void BuildRequestBody_含模型與Token上限與訊息()
    {
        var body = AnthropicMessages.BuildRequestBody(
            "claude-sonnet-4-6",
            2048,
            PromptBuilder.BuildMessages(ConversionMode.ToEnglish, "你好"));

        Assert.Contains("\"model\":\"claude-sonnet-4-6\"", body);
        Assert.Contains("\"max_tokens\":2048", body);
        Assert.Contains("\"system\":\"", body);
        Assert.Contains("\"role\":\"user\"", body);
        Assert.DoesNotContain("\"role\":\"system\"", body);
    }

    /// <summary>回應解析串接所有 type=text 區塊，忽略非文字區塊。</summary>
    [Fact]
    public void ParseResponse_串接所有文字區塊()
    {
        var json = """
            {
              "content": [
                { "type": "text", "text": "第一段 " },
                { "type": "tool_use", "id": "tool1", "name": "t", "input": {} },
                { "type": "text", "text": "第二段" }
              ]
            }
            """;

        var text = AnthropicMessages.ParseResponse(json);

        Assert.Equal("第一段 第二段", text);
    }

    /// <summary>回應缺 content 欄位時回傳空字串，不丟例外。</summary>
    [Fact]
    public void ParseResponse_無Content回空字串()
    {
        var text = AnthropicMessages.ParseResponse("{}");

        Assert.Equal(string.Empty, text);
    }

    /// <summary>回應為非 JSON（如 HTML 錯誤頁）時丟 JsonException，由 AnthropicClient 的 catch 承接為「回應格式錯誤」。</summary>
    [Fact]
    public void ParseResponse_非JSON輸入丟JsonException()
    {
        Assert.Throws<JsonException>(() => AnthropicMessages.ParseResponse("<html>Internal Server Error</html>"));
    }

    /// <summary>HTTP 錯誤狀態碼映射為可理解的訊息。</summary>
    [Theory]
    [InlineData(401, "金鑰無效")]
    [InlineData(429, "超過用量限制")]
    [InlineData(500, "API 錯誤碼 500")]
    public void DescribeHttpError_映射錯誤訊息(int statusCode, string expected)
    {
        Assert.Equal(expected, AnthropicMessages.DescribeHttpError(statusCode));
    }
}

/// <summary>AnthropicClient 分支測試（假 HttpMessageHandler，不送真實請求）。</summary>
public sealed class AnthropicClientTests
{
    /// <summary>記錄收到請求並回傳預設回應的假訊息處理器。</summary>
    private sealed class StubHandler : HttpMessageHandler
    {
        /// <summary>取得自訂回應的工廠（null 時回 200 空內容）。</summary>
        public Func<HttpResponseMessage> Factory { get; set; } = () => new HttpResponseMessage(HttpStatusCode.OK);

        /// <summary>是否收到過 HTTP 請求。</summary>
        public bool WasCalled { get; private set; }

        /// <summary>記錄呼叫並回傳自訂回應。</summary>
        /// <param name="request">收到的請求。</param>
        /// <param name="cancellationToken">取消權杖。</param>
        /// <returns>自訂回應。</returns>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            WasCalled = true;
            return Task.FromResult(Factory());
        }
    }

    /// <summary>暫時移除 ANTHROPIC_API_KEY，測試結束還原原值。</summary>
    /// <returns>還原原值用的委派。</returns>
    private static Action WithoutApiKey()
    {
        var original = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
        Environment.SetEnvironmentVariable("ANTHROPIC_API_KEY", null);
        return () => Environment.SetEnvironmentVariable("ANTHROPIC_API_KEY", original);
    }

    /// <summary>暫時設定 ANTHROPIC_API_KEY，測試結束還原原值。</summary>
    /// <returns>還原原值用的委派。</returns>
    private static Action WithTestApiKey()
    {
        var original = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
        Environment.SetEnvironmentVariable("ANTHROPIC_API_KEY", "test-key");
        return () => Environment.SetEnvironmentVariable("ANTHROPIC_API_KEY", original);
    }

    /// <summary>組回應訊息的輔助方法。</summary>
    /// <param name="statusCode">HTTP 狀態碼。</param>
    /// <param name="body">回應內容。</param>
    /// <returns> HttpResponseMessage。</returns>
    private static HttpResponseMessage Response(HttpStatusCode statusCode, string body)
        => new(statusCode)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };

    /// <summary>金鑰未設定時直接回失敗，不送任何 HTTP 請求。</summary>
    [Fact]
    public async Task ConvertAsync_金鑰未設定不送請求()
    {
        var restore = WithoutApiKey();
        try
        {
            var handler = new StubHandler();
            var client = new AnthropicClient(new AppConfig(), new HttpClient(handler));

            var result = await client.ConvertAsync(new ConversionRequest(ConversionMode.ToEnglish, "你好"));

            Assert.False(result.Success);
            Assert.Equal("尚未設定金鑰", result.ErrorMessage);
            Assert.False(handler.WasCalled);
        }
        finally
        {
            restore();
        }
    }

    /// <summary>HTTP 非 2xx（401）時回傳映射的錯誤訊息。</summary>
    [Fact]
    public async Task ConvertAsync_非2xx回傳錯誤訊息()
    {
        var restore = WithTestApiKey();
        try
        {
            var handler = new StubHandler { Factory = () => Response(HttpStatusCode.Unauthorized, "{}") };
            var client = new AnthropicClient(new AppConfig(), new HttpClient(handler));

            var result = await client.ConvertAsync(new ConversionRequest(ConversionMode.ToEnglish, "你好"));

            Assert.False(result.Success);
            Assert.Equal("金鑰無效", result.ErrorMessage);
        }
        finally
        {
            restore();
        }
    }

    /// <summary>HTTP 成功時解析 content 文字區塊，回傳成功結果。</summary>
    [Fact]
    public async Task ConvertAsync_成功解析回應()
    {
        var restore = WithTestApiKey();
        try
        {
            var body = """
                {
                  "content": [
                    { "type": "text", "text": "Hello" },
                    { "type": "text", "text": " world" }
                  ]
                }
                """;
            var handler = new StubHandler { Factory = () => Response(HttpStatusCode.OK, body) };
            var client = new AnthropicClient(new AppConfig(), new HttpClient(handler));

            var result = await client.ConvertAsync(new ConversionRequest(ConversionMode.Polish, "你好"));

            Assert.True(result.Success);
            Assert.Equal("Hello world", result.Output);
            Assert.Null(result.ErrorMessage);
            Assert.True(handler.WasCalled);
        }
        finally
        {
            restore();
        }
    }

    /// <summary>回應時間超過設定的逾時秒數時，回傳轉換逾時。</summary>
    [Fact]
    public async Task ConvertAsync_逾時回傳轉換逾時()
    {
        var restore = WithTestApiKey();
        try
        {
            var handler = new StubHandler
            {
                Factory = () =>
                {
                    Thread.Sleep(2000);
                    return Response(HttpStatusCode.OK, "{}");
                },
            };
            var config = new AppConfig { TimeoutSeconds = 1 };
            var client = new AnthropicClient(config, new HttpClient(handler));

            var result = await client.ConvertAsync(new ConversionRequest(ConversionMode.ToChinese, "你好"));

            Assert.False(result.Success);
            Assert.Equal("轉換逾時", result.ErrorMessage);
        }
        finally
        {
            restore();
        }
    }
}