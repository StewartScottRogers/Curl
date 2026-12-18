#!/usr/bin/env bash
# Launches Test-AotConsumer.ps1 under PowerShell 7 (BL-6870); arguments pass through.
set -euo pipefail
exec pwsh -NoProfile -File "$(dirname "$0")/Test-AotConsumer.ps1" "$@"
