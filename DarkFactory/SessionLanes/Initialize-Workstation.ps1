# Checks that this computer has what working on Curl needs, says how to get what is missing, and makes the lane worktrees asked for.
# It installs nothing. Usage: pwsh -NoProfile -File Initialize-Workstation.ps1 [-Lanes 3]
param([ValidateRange(0, 7)][int]$Lanes = 0)
. (Join-Path $PSScriptRoot 'SessionLanePaths.ps1')
$script:missing = 0
function Write-Check([string]$Name, [bool]$Present, [string]$Remedy) {
    if ($Present) { "[ok]      $Name" } else { $script:missing++; "[MISSING] $Name -> $Remedy" }
}
function Test-Command([string]$Name) { return [bool](Get-Command $Name -ErrorAction SilentlyContinue) }

$root = Get-MainCheckout
$wanted = (Get-Content -LiteralPath (Join-Path $PSScriptRoot '../../global.json') -Raw | ConvertFrom-Json).sdk.version
Push-Location $PSScriptRoot
try { $sdk = if (Test-Command dotnet) { "$(dotnet --version 2>$null)".Trim() } else { '' } } finally { Pop-Location }
Write-Check ".NET SDK $wanted or a later feature band" ($sdk -match '^\d') 'https://dotnet.microsoft.com/download'
Write-Check 'PowerShell 7 (pwsh)' (Test-Command pwsh) 'https://learn.microsoft.com/powershell/scripting/install/installing-powershell'
Write-Check 'Claude Code (claude)' (Test-Command claude) 'https://claude.com/claude-code'
Write-Check 'GitHub CLI (gh)' (Test-Command gh) 'https://cli.github.com'
$signedIn = $false
if (Test-Command gh) { $null = gh auth status 2>&1; $signedIn = $LASTEXITCODE -eq 0 }
Write-Check 'GitHub sign-in' $signedIn 'gh auth login'
Write-Check 'git name and e-mail' ([bool](git -C $root config user.name) -and [bool](git -C $root config user.email)) 'git config --global user.name ..., and user.email'
if (Test-FactoryOnWindows) {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
    Write-Check 'Visual Studio C++ build tools (native publish only)' (Test-Path -LiteralPath $vswhere) 'Visual Studio Installer, "Desktop development with C++"'
}
if ($script:missing) { "$($script:missing) missing. Install them and run this again."; exit 1 }

if ($Lanes) { git -C $root fetch -q origin }
for ($n = 1; $n -le $Lanes; $n++) {
    $lane = "$root.lanes/lane-$n"
    if (Test-Path -LiteralPath $lane) { "[ok]      lane $n is already there"; continue }
    git -C $root worktree add -q --detach $lane origin/work/dark-factory
    if ($LASTEXITCODE) { throw "Making the worktree of lane $n failed." }
    "[made]    lane $n"
}
"Ready. Unfinished work saved from another computer:"
$saved = @(git -C $root ls-remote origin 'refs/heads/lane-work/*' | ForEach-Object { '  ' + ($_ -replace '^\S+\s+refs/heads/', '') })
if ($saved) { $saved } else { '  none' }
