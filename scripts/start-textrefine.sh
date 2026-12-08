#!/usr/bin/env bash
# 以帳密中心注入 ANTHROPIC_API_KEY 並啟動 TextRefine。
# ANTHROPIC_API_KEY 來自 OpenBao 項目 anthropic-apikey（cred 預設注入變數 CRED_ANTHROPIC_API_KEY）；
# ANTHROPIC_BASE_URL 未設定時指向公司閘道（閘道金鑰僅對閘道有效）。
set -euo pipefail
cd "$(dirname "$0")/.."
: "${ANTHROPIC_BASE_URL:=http://192.168.5.217:8080}"
export ANTHROPIC_BASE_URL
exec cred exec anthropic-apikey -- sh -c 'ANTHROPIC_API_KEY="$CRED_ANTHROPIC_API_KEY" exec src/TextRefine.App/bin/Debug/net8.0-windows/TextRefine.App.exe'
