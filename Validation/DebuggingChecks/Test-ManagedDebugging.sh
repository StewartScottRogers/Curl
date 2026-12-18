#!/usr/bin/env bash
# Launches Test-ManagedDebugging.ps1 (Test A, BL-6871) under PowerShell 7; arguments pass through.
set -euo pipefail
exec pwsh -NoProfile -File "$(dirname "$0")/Test-ManagedDebugging.ps1" "$@"
