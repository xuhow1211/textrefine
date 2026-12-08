using System.Threading;
using System.Threading.Tasks;
using TextRefine.Core.Models;

namespace TextRefine.Core.Services;

/// <summary>文字轉換服務介面：將請求送至 LLM 並回傳結果。</summary>
public interface ILlmService
{
    /// <summary>執行轉換。</summary>
    /// <param name="request">轉換請求。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>轉換結果；失敗時 Success 為 false 並附 ErrorMessage。</returns>
    Task<ConversionResult> ConvertAsync(ConversionRequest request, CancellationToken cancellationToken = default);
}
