#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet format --verify-no-changes --severity warn
dotnet build
dotnet test --no-build
