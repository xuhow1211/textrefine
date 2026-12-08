# TextRefine 專案規範

> 取用反白文字，經 Claude API 轉換（譯英、譯中、修飾），彈窗預覽後複製或替換回原處的 Windows 常駐工具。

## 語言

- 對話、commit、文件、註解一律繁體中文。

## 分支策略

- 採 GitHub Flow：`main` 為主線，開發用 `feature/<名稱>`，修復用 `fix/<名稱>`。
- 合併回 `main` 需使用者回覆 `OKOKYES`。

## 專案結構

| 路徑 | 職責 |
|------|------|
| `src/TextRefine.Core` | 純邏輯類別庫（提示詞、設定、模型、介面），不含 UI，須可單元測試 |
| `src/TextRefine.App` | WPF 主程式（熱鍵、擷取、LLM 呼叫、彈窗、系統匣、設定視窗） |
| `tests/TextRefine.Core.Tests` | Core 單元測試（xUnit） |
| `docs/` | 分析報告等文件（`docs/analysis/`） |
| `memory/` | 專案記憶與待辦（跟著 git 版控） |

## 程式規範

- 公開類別、方法、屬性須有繁中 XML 文件註解。
- 視窗程式碼（xaml.cs）只做事件轉發，邏輯放在可注入的服務類別。
- API 金鑰一律從環境變數 `ANTHROPIC_API_KEY` 讀取，禁止寫進任何檔案或 commit。

## CI 指令（完成定義）

`scripts/ci.sh`：依序執行 `dotnet format --verify-no-changes`、`dotnet build`、`dotnet test`。三者全綠即為通過。

## 測試

- 單元測試（xUnit）覆蓋 Core 層全部行為。
- 實機情境測試（記事本、Chrome 文字框、Word、終端機）於驗收階段由主控執行。
