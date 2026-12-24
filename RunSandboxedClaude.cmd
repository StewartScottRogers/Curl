@echo off
REM  Pull this repository's changes first (Messages\README.md), then start this file again, because the
REM  pull may have replaced it. The brackets make cmd read all of it before the pull. It never stops the launch.
if defined MESSAGES_PULLED goto :messages_pulled
setlocal DisableDelayedExpansion
set "MESSAGES_PULLED=1"
where git >nul 2>nul && if exist "%~dp0Messages\messages.sh" (
    git -C "%~dp0." -c "alias.messages=!sh Messages/messages.sh" messages pull
    call "%~f0" %*
    exit /b
)
endlocal
:messages_pulled
set "MESSAGES_PULLED="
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
REM  Into the sandbox go your git name and email and, when gh is signed in here, the use
REM  of that GitHub sign-in, for every repository it reaches. A folder that has the kit
REM  Sandbox\dotnet-powershell also gets the .NET SDK, PowerShell and nuget.org.
REM
REM  The sandbox protects the rest of this PC, not this folder: Claude can change any
REM  file here, this one included, so look over its changes before running them here.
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
set "PATH=%SANDBOX_PATH%"
"%SBX%" run %SANDBOX_OPTIONS% claude -- --model %CLAUDE_MODEL% --verbose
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
REM  Reads SANDBOX_DIR; sets SBX (the sbx program), SANDBOX_NAME, SANDBOX_OPTIONS
REM  (what "sbx run" needs for a new sandbox, run from SANDBOX_DIR), SANDBOX_PATH
REM  (the PATH to run it with) and the GIT_* names it forwards. On failure it sets
REM  ERRMSG and returns 1.
REM -----------------------------------------------------------------------------
:prepare_sandbox
call :clear_folder_sandbox
if errorlevel 1 exit /b 1
call :share_github_sign_in
call :build_sandbox_options
call :make_sandbox_path
exit /b 0

REM  Installs or upgrades sbx and removes SANDBOX_DIR's leftover sandbox.
:clear_folder_sandbox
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

REM  Lets sandboxes use this PC's GitHub sign-in, once: sbx asks gh for the token when
REM  it is needed, and its proxy puts it into requests to GitHub, so the token itself
REM  is never in a sandbox. Undo with: sbx secret rm github
:share_github_sign_in
"%SBX%" secret ls 2>nul | findstr /I /R /C:" github " >nul
if not errorlevel 1 exit /b 0
where gh >nul 2>nul
if errorlevel 1 goto :no_github_sign_in
gh auth status >nul 2>nul
if errorlevel 1 goto :no_github_sign_in
echo       sharing the GitHub sign-in of gh with sandboxes ...
"%SBX%" secret set github --command "gh auth token"
exit /b 0

:no_github_sign_in
echo       gh is not signed in to GitHub, so Claude will not be able to push.
exit /b 0

REM  Sets SANDBOX_OPTIONS. The .NET and PowerShell kit is added when the folder has
REM  it, and the git name and email when git knows them.
:build_sandbox_options
set "SANDBOX_OPTIONS=--rm --pull always --name %SANDBOX_NAME% --kit sbx/claude-sessions:1.0.0"
if exist "%SANDBOX_DIR%\Sandbox\dotnet-powershell\dotnet-powershell.yaml" set "SANDBOX_OPTIONS=%SANDBOX_OPTIONS% --kit ./Sandbox/dotnet-powershell"
set "GIT_AUTHOR_NAME="
set "GIT_AUTHOR_EMAIL="
for /f "delims=" %%G in ('git -C "%SANDBOX_DIR%" config user.name 2^>nul') do set "GIT_AUTHOR_NAME=%%G"
for /f "delims=" %%G in ('git -C "%SANDBOX_DIR%" config user.email 2^>nul') do set "GIT_AUTHOR_EMAIL=%%G"
set "GIT_COMMITTER_NAME=%GIT_AUTHOR_NAME%"
set "GIT_COMMITTER_EMAIL=%GIT_AUTHOR_EMAIL%"
if defined GIT_AUTHOR_NAME if defined GIT_AUTHOR_EMAIL set "SANDBOX_OPTIONS=%SANDBOX_OPTIONS% -e GIT_AUTHOR_NAME -e GIT_AUTHOR_EMAIL -e GIT_COMMITTER_NAME -e GIT_COMMITTER_EMAIL"
exit /b 0

REM  Sets SANDBOX_PATH to this PATH with sbx on it and docker off it. With docker on
REM  PATH, sbx builds the kit in Docker Desktop and fails when that is not running;
REM  without it, sbx builds the kit in a sandbox of its own, sbx-kit-builder.
REM  No entry keeps a trailing backslash: hrdrSandboxedClaudeNative.cmd passes the
REM  PATH to herdr as an argument, and Windows PowerShell quotes it as "PATH=...\bin\", where the
REM  final \" escapes the closing quote and splits the arguments after it.
:make_sandbox_path
set "SANDBOX_PATH=%PATH%"
for /f "usebackq delims=" %%P in (`powershell -NoProfile -Command "(@(Split-Path $env:SBX) + @($env:PATH -split ';' | ForEach-Object { $_.TrimEnd('\') } | Where-Object { $_ -and -not (Test-Path -LiteralPath ($_ + '\docker.exe') -ErrorAction SilentlyContinue) })) -join ';'"`) do set "SANDBOX_PATH=%%P"
exit /b 0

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
REM  folder run, the kit builder aside. A status other than "stopped" counts as running, so a sandbox that
REM  is still starting is never removed.
:read_sandbox_state
set "SANDBOX_STATE=unknown"
set "RUNNING_COUNT=0"
for /f "usebackq tokens=1,2" %%A in (`powershell -NoProfile -Command "$j = & $env:SBX ls --json 2>$null; if ($LASTEXITCODE -ne 0) { 'unknown 0'; exit }; $d = ($j -join ' ') | ConvertFrom-Json; if ($d -and $d.PSObject.Properties['sandboxes']) { $d = $d.sandboxes }; $n = 0; $s = 'absent'; foreach ($b in $d) { $t = 'running'; if ($b.name -eq 'sbx-kit-builder') { continue }; if ($b.status -eq 'stopped') { $t = 'stopped' } else { $n++ }; if ($b.name -eq $env:SANDBOX_NAME) { $s = $t } }; $s + ' ' + $n"`) do (
    set "SANDBOX_STATE=%%A"
    set "RUNNING_COUNT=%%B"
)
exit /b 0
