using TextRefine.Core.Models;

namespace TextRefine.Core.Services;

/// <summary>設定服務介面：讀寫應用設定檔。</summary>
public interface ISettingsService
{
    /// <summary>載入設定；檔案不存在或損壞時回傳預設值，不丟例外。</summary>
    /// <returns>應用設定。</returns>
    AppConfig Load();

    /// <summary>儲存設定；設定檔目錄不存在時自動建立。</summary>
    /// <param name="config">要儲存的應用設定。</param>
    void Save(AppConfig config);
}