#!/usr/bin/env bash
# Launches Test-NativeAotDebugging.ps1 (Test B, BL-6871) under PowerShell 7; arguments pass through.
set -euo pipefail
exec pwsh -NoProfile -File "$(dirname "$0")/Test-NativeAotDebugging.ps1" "$@"
