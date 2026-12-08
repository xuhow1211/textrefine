using System.Net.Http;
using System.Text;
using System.Text.Json;

using TextRefine.Core.Conversion;
using TextRefine.Core.Models;
using TextRefine.Core.Services;

namespace TextRefine.App.Services;

/// <summary>以 Anthropic Messages API 呼叫 LLM 的服務；只負責 HTTP 與逾時，組 body 與解析回應交給 Core 純函式。</summary>
public sealed class AnthropicClient : ILlmService, IDisposable
{
    /// <summary>預設 Anthropic Messages API 端點（環境變數 ANTHROPIC_BASE_URL 未設定時使用）。</summary>
    private const string DefaultBaseUrl = "https://api.anthropic.com";

    /// <summary>單次回覆的輸出上限（tokens）。</summary>
    private const int MaxTokens = 2048;

    /// <summary>API 版本標頭。</summary>
    private const string ApiVersion = "2023-06-01";

    /// <summary>跨實例共用的 HttpClient：每次轉換不再重建連線池；逾時由 per-request 的 CancellationTokenSource 控制。</summary>
    private static readonly HttpClient SharedClient = new();

    private readonly AppConfig _config;
    private readonly HttpClient _client;
    private readonly bool _ownsClient;

    /// <summary>以設定建立服務；使用共用的 HttpClient，timeout 取自設定的逾時秒數。</summary>
    /// <param name="config">應用設定（提供模型名稱與逾時秒數）。</param>
    public AnthropicClient(AppConfig config) : this(config, SharedClient)
    {
    }

    /// <summary>以設定與指定的 HttpClient 建立服務（供測試注入假訊息處理器）。</summary>
    /// <param name="config">應用設定。</param>
    /// <param name="httpClient">用於發送請求的 HttpClient。</param>
    public AnthropicClient(AppConfig config, HttpClient httpClient)
    {
        _config = config;
        _client = httpClient;
        _ownsClient = !ReferenceEquals(httpClient, SharedClient);
    }

    /// <summary>執行轉換：金鑰未設定時直接回失敗且不送出 HTTP 請求。</summary>
    /// <param name="request">轉換請求。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>轉換結果；失敗時 Success 為 false 並附 ErrorMessage。</returns>
    public async Task<ConversionResult> ConvertAsync(ConversionRequest request, CancellationToken cancellationToken = default)
    {
        var apiKey = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return new ConversionResult(false, string.Empty, "尚未設定金鑰");
        }

        try
        {
            using var timeoutTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutTokenSource.CancelAfter(TimeSpan.FromSeconds(_config.TimeoutSeconds));

            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, ResolveEndpoint());
            httpRequest.Headers.Add("x-api-key", apiKey);
            httpRequest.Headers.Add("anthropic-version", ApiVersion);
            var body = AnthropicMessages.BuildRequestBody(
                _config.Model,
                MaxTokens,
                PromptBuilder.BuildMessages(request.Mode, request.Text));
            httpRequest.Content = new StringContent(body, Encoding.UTF8, "application/json");

            using var response = await _client.SendAsync(httpRequest, timeoutTokenSource.Token);
            if (!response.IsSuccessStatusCode)
            {
                return new ConversionResult(false, string.Empty, AnthropicMessages.DescribeHttpError((int)response.StatusCode));
            }

            var json = await response.Content.ReadAsStringAsync(timeoutTokenSource.Token);
            var output = AnthropicMessages.ParseResponse(json);
            return new ConversionResult(true, output, null);
        }
        catch (OperationCanceledException)
        {
            return new ConversionResult(false, string.Empty, "轉換逾時");
        }
        catch (HttpRequestException)
        {
            return new ConversionResult(false, string.Empty, "網路連線失敗");
        }
        catch (JsonException)
        {
            return new ConversionResult(false, string.Empty, "回應格式錯誤");
        }
        catch (Exception ex)
        {
            // 常駐程式不允許例外逃逸而閃退；未知例外一律轉為失敗結果回報。
            return new ConversionResult(false, string.Empty, $"轉換失敗：{ex.Message}");
        }
    }

    /// <summary>
    /// 解析 API 端點：環境變數 ANTHROPIC_BASE_URL 有值時（公司閘道等相容服務）以該網址
    /// 加上 /v1/messages，否則用官方端點。網址結尾的連接埠與斜線差異在此統一。
    /// </summary>
    /// <returns>完整的 /v1/messages 端點網址。</returns>
    private static string ResolveEndpoint()
    {
        var baseUrl = Environment.GetEnvironmentVariable("ANTHROPIC_BASE_URL");
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            baseUrl = DefaultBaseUrl;
        }

        return baseUrl.TrimEnd('/') + "/v1/messages";
    }

    /// <summary>釋放資源；共用的 HttpClient 隨應用程式生命週期存在，不在此 Dispose（測試注入的 client 才由本類別釋放）。</summary>
    public void Dispose()
    {
        if (_ownsClient)
        {
            _client.Dispose();
        }
    }
}