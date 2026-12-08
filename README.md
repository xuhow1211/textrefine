# TextRefine

反白任選文字，按全域熱鍵交由 Claude API 轉換（譯英、譯中、修飾美化），彈窗預覽後複製或替換回原處的 Windows 常駐工具。

## 功能

| 預設熱鍵 | 功能 |
|---------|------|
| Ctrl+Alt+1 | 翻譯成英文 |
| Ctrl+Alt+2 | 翻譯成繁體中文 |
| Ctrl+Alt+3 | 修飾美化（依原文語言） |

- 全域熱鍵可在系統匣「設定」中自訂（熱鍵不可互重複）。
- 結果彈窗提供「複製」「替換原處」「關閉」；選 Esc 關閉。
- 使用者原剪貼簿內容（含非文字格式）會在擷取與替換後自動還原。
- 不留存任何歷史或日誌；選取文字僅送 Anthropic API。

## 建置

需要 .NET 8 SDK：

```
scripts/ci.sh   # dotnet format 檢查、build、test 三項即 CI
dotnet publish src/TextRefine.App -c Release -r win-x64 --self-contained
```

## 啟動與 API 金鑰

程式從環境變數 `ANTHROPIC_API_KEY` 讀取金鑰（不寫入任何檔案）。建議以「帳密」中心（OpenBao + cred 工具）登錄並在啟動時注入：

1. 使用者在終端機登入帳密中心：`cred login`
2. 登錄金鑰（依帳密 skill 的欄位指引，值不經對話）：`cred set anthropic-api-key`
3. 以注入方式啟動：`cred exec -- env ANTHROPIC_API_KEY=<引用> 文字化後啟動 TextRefine.App.exe`

未設金鑰時，熱鍵觸發會提示尚未設定，不會送出請求。

## 設定檔

`%APPDATA%\TextRefine\settings.json`（熱鍵、模型、逾時秒數；開機啟動由設定視窗寫入登錄機碼）。

## 限制

- 少數應用程式（終端機、提權視窗）不接受模擬鍵盤，擷取可能失敗；提權視窗需以管理員身份執行程式。
- 彈窗定位在多螢幕、不同 DPI 縮放組合下以主螢幕比例近似。
- 轉換品質與費用受所選模型影響；預設 claude-sonnet-4-6。
