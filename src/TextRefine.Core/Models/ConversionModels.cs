using TextRefine.Core.Conversion;

namespace TextRefine.Core.Models;

/// <summary>一次轉換請求：模式與待轉換文字。</summary>
/// <param name="Mode">轉換模式。</param>
/// <param name="Text">使用者選取的原文。</param>
public sealed record ConversionRequest(ConversionMode Mode, string Text);

/// <summary>轉換結果。</summary>
/// <param name="Success">是否成功。</param>
/// <param name="Output">轉換後的文字；失敗時為空字串。</param>
/// <param name="ErrorMessage">失敗原因（逾時、無金鑰、網路錯誤等）；成功時為 null。</param>
public sealed record ConversionResult(bool Success, string Output, string? ErrorMessage);
