@echo off
setlocal
REM =============================================================================
REM  RunSandboxedClaude.cmd  --  RunClaude.cmd, inside a fresh Docker Sandbox
REM =============================================================================
REM  Every start installs or upgrades Docker Sandboxes (sbx), removes the folder's
REM  leftover sandbox, pulls Docker's newest Claude image and runs Claude in a new
REM  sandbox that is deleted when Claude exits.
REM
REM  The folder this file sits in is mounted read-write, so Claude's edits land in
REM  the real files. Nothing else on this PC is mounted: your own %USERPROFILE%\.claude
REM  settings, memory, plugins and MCP servers are not there, the folder's own
REM  CLAUDE.md and .claude are. Conversations outlive the sandbox (the
REM  claude-sessions kit); use /resume to pick one up.
REM
REM  One sandbox per folder: if this folder's sandbox is running, this file says so
REM  and stops, rather than end that session. Upgrading stops every sandbox, so the
REM  upgrade is skipped while any is running.
REM
REM  Needs Windows 11 with the Windows Hypervisor Platform feature, and a Docker
REM  account. The first start asks you to sign in to Docker, to choose a network
REM  policy, and to sign in to Claude.
REM
REM  The same sandbox steps are in hrdrSandboxedClaudeNative.cmd, which has to stand
REM  alone; change both together.
REM =============================================================================
pushd "%~dp0"
set "SANDBOX_DIR=%~dp0"
if not "%SANDBOX_DIR:~-2%"==":\" set "SANDBOX_DIR=%SANDBOX_DIR:~0,-1%"

REM "opus" is a moving alias that Claude Code resolves to the newest Opus release.
REM Set CLAUDE_MODEL to pin another model.
if not defined CLAUDE_MODEL set "CLAUDE_MODEL=opus"

call :prepare_sandbox
if errorlevel 1 goto :die

echo Starting Claude in sandbox %SANDBOX_NAME% ...
REM  Docker's Claude image passes --dangerously-skip-permissions itself, and keeps
REM  doing so when the first argument after "--" is a flag.
"%SBX%" run --rm --pull always --name "%SANDBOX_NAME%" --kit sbx/claude-sessions:1.0.0 claude -- --model %CLAUDE_MODEL% --verbose
set "EXIT_CODE=%ERRORLEVEL%"
popd
endlocal & exit /b %EXIT_CODE%

:die
echo.
echo ERROR: %ERRMSG%
echo.
pause
popd
endlocal & exit /b 1

REM -----------------------------------------------------------------------------
REM  :prepare_sandbox  --  leave sbx current and SANDBOX_DIR without a sandbox
REM
REM  Reads SANDBOX_DIR; sets SBX (the sbx program) and SANDBOX_NAME. On failure it
REM  sets ERRMSG and returns 1.
REM -----------------------------------------------------------------------------
:prepare_sandbox
call :find_sbx
if defined SBX goto :sbx_installed
echo       installing Docker Sandboxes via winget ...
winget install -e --id Docker.sbx --silent --accept-package-agreements --accept-source-agreements
call :find_sbx
if defined SBX goto :sbx_installed
set "ERRMSG=Docker Sandboxes could not be installed. Run: winget install -e --id Docker.sbx"
exit /b 1

:sbx_installed
call :make_sandbox_name
if not defined SANDBOX_NAME (
    set "ERRMSG=could not work out a sandbox name for this folder."
    exit /b 1
)
call :read_sandbox_state
if not "%SANDBOX_STATE%"=="unknown" goto :signed_in
echo       signing in to Docker ...
"%SBX%" login
call :read_sandbox_state
if not "%SANDBOX_STATE%"=="unknown" goto :signed_in
set "ERRMSG=sbx cannot list its sandboxes. Run: sbx diagnose"
exit /b 1

:signed_in
if "%SANDBOX_STATE%"=="running" goto :already_running
if not "%RUNNING_COUNT%"=="0" (
    echo       %RUNNING_COUNT% other sandbox running - not upgrading Docker Sandboxes this time.
    goto :remove_leftover
)
echo       upgrading Docker Sandboxes ...
REM  winget returns a failure code when there is nothing newer, so its exit code is
REM  not checked: the installed version is used when an upgrade fails.
winget upgrade -e --id Docker.sbx --silent --accept-package-agreements --accept-source-agreements
call :find_sbx
call :read_sandbox_state
if "%SANDBOX_STATE%"=="unknown" (
    set "ERRMSG=sbx stopped working after its upgrade. Run: sbx diagnose"
    exit /b 1
)
if "%SANDBOX_STATE%"=="running" goto :already_running

:remove_leftover
if "%SANDBOX_STATE%"=="absent" exit /b 0
echo       removing the leftover sandbox %SANDBOX_NAME% ...
"%SBX%" rm --force "%SANDBOX_NAME%"
if not errorlevel 1 exit /b 0
set "ERRMSG=the leftover sandbox %SANDBOX_NAME% could not be removed."
exit /b 1

:already_running
set "ERRMSG=this folder's sandbox is already running. Use that session, or end it with: sbx rm --force %SANDBOX_NAME%"
exit /b 1

REM  Sets SBX to sbx on PATH, else to its default install location (a fresh winget
REM  install does not update this session's PATH), else to nothing.
:find_sbx
set "SBX="
for /f "delims=" %%S in ('where sbx.exe 2^>nul') do if not defined SBX set "SBX=%%S"
if not defined SBX if exist "%LOCALAPPDATA%\DockerSandboxes\bin\sbx.exe" set "SBX=%LOCALAPPDATA%\DockerSandboxes\bin\sbx.exe"
exit /b 0

REM  Sets SANDBOX_NAME to claude-<folder>-<hash of the full path>, so two folders
REM  that share a name get different sandboxes.
:make_sandbox_name
set "SANDBOX_NAME="
for /f "usebackq delims=" %%N in (`powershell -NoProfile -Command "$p = $env:SANDBOX_DIR.ToLowerInvariant(); $h = [Security.Cryptography.SHA256]::Create().ComputeHash([Text.Encoding]::UTF8.GetBytes($p)); $x = [BitConverter]::ToString($h, 0, 4).Replace('-', '').ToLowerInvariant(); $f = ((Split-Path $p -Leaf) -replace '[^a-z0-9]+', '-').Trim('-'); if ($f.Length -gt 40) { $f = $f.Substring(0, 40).Trim('-') }; (@('claude', $f, $x) -ne '') -join '-'"`) do set "SANDBOX_NAME=%%N"
exit /b 0

REM  Sets SANDBOX_STATE to absent, stopped, running or unknown (sbx could not say,
REM  for example before signing in), and RUNNING_COUNT to how many sandboxes of any
REM  folder run. A status other than "stopped" counts as running, so a sandbox that
REM  is still starting is never removed.
:read_sandbox_state
set "SANDBOX_STATE=unknown"
set "RUNNING_COUNT=0"
for /f "usebackq tokens=1,2" %%A in (`powershell -NoProfile -Command "$j = & $env:SBX ls --json 2>$null; if ($LASTEXITCODE -ne 0) { 'unknown 0'; exit }; $d = ($j -join ' ') | ConvertFrom-Json; if ($d -and $d.PSObject.Properties['sandboxes']) { $d = $d.sandboxes }; $n = 0; $s = 'absent'; foreach ($b in $d) { $t = 'running'; if ($b.status -eq 'stopped') { $t = 'stopped' } else { $n++ }; if ($b.name -eq $env:SANDBOX_NAME) { $s = $t } }; $s + ' ' + $n"`) do (
    set "SANDBOX_STATE=%%A"
    set "RUNNING_COUNT=%%B"
)
exit /b 0
