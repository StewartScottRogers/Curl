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
setlocal EnableDelayedExpansion

REM  Anchor to this script's own folder, so nothing depends on the caller's current
REM  directory.
cd /d "%~dp0"

REM =============================================================================
REM  hrdrSandboxedClaudeNative.cmd  --  hrdrClaudeNative.cmd, with Claude inside a
REM                                     fresh Docker Sandbox
REM =============================================================================
REM
REM  WHAT THIS IS
REM  ------------
REM  A single, self-contained batch file. It opens Claude as a herdr tab, as
REM  hrdrClaudeNative.cmd does, but the tab runs Claude in a Docker Sandbox: a
REM  small Linux virtual machine that sees only the repository folder.
REM
REM  It performs these steps:
REM
REM      [1/6] Ensure git              (installs via winget if missing)
REM      [2/6] Ensure herdr            (installs/updates the terminal multiplexer)
REM      [3/6] Clone / update repo     (into %USERPROFILE%\Curl)
REM      [4/6] Prepare the sandbox     (installs/upgrades Docker Sandboxes, removes
REM                                     the folder's leftover sandbox)
REM      [5/6] Ensure herdr server     (starts a compatible one if needed)
REM      [6/6] Launch Claude           (in a new sandbox, in a herdr tab)
REM
REM  THE SANDBOX
REM  -----------
REM  * Fresh every start: Docker's newest Claude image is pulled, and the sandbox is
REM    deleted when Claude exits. Conversations outlive it (the claude-sessions
REM    kit); use /resume to pick one up.
REM  * The repository folder is mounted read-write, so Claude's edits land in the
REM    real files. Nothing else on this PC is mounted: your own
REM    %USERPROFILE%\.claude settings, memory, plugins and MCP servers are not
REM    there, the repository's CLAUDE.md and .claude are.
REM  * Into the sandbox go your git name and email and, when gh is signed in here, the
REM    use of that GitHub sign-in, for every repository it reaches. A folder that has
REM    the kit Sandbox\dotnet-powershell also gets the .NET SDK, PowerShell and
REM    nuget.org.
REM  * It protects the rest of this PC, not this folder: Claude can change any file
REM    here, this one included, so look over its changes before running them here.
REM  * One sandbox per folder: if this folder's sandbox is running, this file says
REM    so and stops, rather than end that session. Upgrading stops every sandbox,
REM    so the upgrade is skipped while any is running.
REM  * ByteRover, which hrdrClaudeNative.cmd registers, is left out: its server
REM    would run on this PC, outside the sandbox.
REM  * The same sandbox steps are in RunSandboxedClaude.cmd; change both together.
REM
REM  WHERE IT RUNS THE REPO FROM
REM  ---------------------------
REM  * Launched from inside ANY git checkout -> uses that checkout as-is, whatever
REM    repository it belongs to. Git does not work in the sandbox when that checkout
REM    is a linked worktree, because the main repository is not mounted.
REM  * Launched from anywhere else (e.g. Downloads) -> clones a fresh copy into
REM    %USERPROFILE%\Curl.
REM
REM  REQUIREMENTS ON A BARE MACHINE
REM  ------------------------------
REM  * Windows 11 with the Windows Hypervisor Platform feature turned on.
REM  * winget, which installs git and Docker Sandboxes when they are absent.
REM  * A Docker account. The first start asks you to sign in to Docker, to choose a
REM    network policy, and to sign in to Claude.
REM
REM  CUSTOMISING THE MODEL
REM  ---------------------
REM      setx CLAUDE_MODEL "claude-opus-5-5"
REM  (default below is "opus", a moving alias Claude Code resolves to the newest
REM   Opus release at launch. Set CLAUDE_MODEL to pin an exact id instead.)
REM
REM  IMPLEMENTATION NOTE
REM  -------------------
REM  Batch has no exceptions, so every fatal condition sets ERRMSG and jumps to the
REM  ":die" handler, which prints the message, keeps the window open (so a
REM  double-click user can read it), and exits with code 1.
REM =============================================================================


REM -----------------------------------------------------------------------------
REM  Configuration
REM -----------------------------------------------------------------------------
if not defined CLAUDE_MODEL set "CLAUDE_MODEL=opus"
set "REPO_URL=https://github.com/StewartScottRogers/Curl.git"
set "DEFAULT_REPO_DIR=%USERPROFILE%\Curl"
REM  The herdr workspace Claude always opens in. Step 5 reuses the workspace with
REM  this label, or creates it when none exists yet.
set "HERDR_WORKSPACE_LABEL=Curl"

REM  Decide which checkout to use. %~dp0 is the folder this script lives in (with a
REM  trailing backslash, which we strip so the path quotes cleanly later). If that
REM  folder is any git checkout we use it in place -- nothing here is tied to one
REM  project -- otherwise we fall back to the clone location and clone in step 3.
set "SELF_DIR=%~dp0"
if "%SELF_DIR:~-1%"=="\" set "SELF_DIR=%SELF_DIR:~0,-1%"
set "REPO_DIR=%DEFAULT_REPO_DIR%"
if exist "%SELF_DIR%\.git" set "REPO_DIR=%SELF_DIR%"

REM  winget is our fallback installer for git. Locate it once; a blank
REM  WINGET means "not available", which is only fatal if a tool actually needs it.
set "WINGET="
where winget >nul 2>nul && set "WINGET=winget"


REM -----------------------------------------------------------------------------
REM  [1/6]  Ensure git  (needed to clone the repo)
REM -----------------------------------------------------------------------------
REM  Prefer git on PATH; otherwise try its default install location. Only if both
REM  miss do we install it, then look again (a fresh winget install does not update
REM  THIS session's PATH, so we must probe the known path directly).
echo [1/6] Checking for git ...
set "GIT="
where git >nul 2>nul && set "GIT=git"
if not defined GIT if exist "%ProgramFiles%\Git\cmd\git.exe" set "GIT=%ProgramFiles%\Git\cmd\git.exe"
if defined GIT goto :git_ready

echo       git not found - installing via winget ...
if not defined WINGET (
    set "ERRMSG=winget is unavailable, so git cannot be auto-installed. Install Git for Windows from git-scm.com, then retry."
    goto :die
)
winget install -e --id Git.Git --silent --accept-package-agreements --accept-source-agreements
REM  A fresh winget install does not refresh THIS session's PATH, so extend it to
REM  git's install dir and then locate git (by PATH lookup, or the known path).
set "PATH=%PATH%;%ProgramFiles%\Git\cmd"
where git >nul 2>nul && set "GIT=git"
if not defined GIT if exist "%ProgramFiles%\Git\cmd\git.exe" set "GIT=%ProgramFiles%\Git\cmd\git.exe"

:git_ready
if not defined GIT (
    set "ERRMSG=git could not be installed or located. Install Git for Windows from git-scm.com, then retry."
    goto :die
)


REM -----------------------------------------------------------------------------
REM  [2/6]  Ensure herdr, update it, and install its Claude integration hook
REM -----------------------------------------------------------------------------
REM  Locate herdr on PATH first, then at its default install location. If missing,
REM  run the official Windows installer (a PowerShell script that drops versioned
REM  binaries under %USERPROFILE%\.herdr and points %LOCALAPPDATA%\Programs\Herdr\
REM  bin at the current one), then probe the known path again.
echo [2/6] Checking for herdr ...
set "HERDR="
where herdr >nul 2>nul && set "HERDR=herdr"
if not defined HERDR if exist "%LOCALAPPDATA%\Programs\Herdr\bin\herdr.exe" set "HERDR=%LOCALAPPDATA%\Programs\Herdr\bin\herdr.exe"
if defined HERDR goto :herdr_ready

echo       herdr not found - installing ...
powershell -ExecutionPolicy Bypass -NoProfile -Command "irm https://herdr.dev/install.ps1 | iex"
where herdr >nul 2>nul && set "HERDR=herdr"
if not defined HERDR if exist "%LOCALAPPDATA%\Programs\Herdr\bin\herdr.exe" set "HERDR=%LOCALAPPDATA%\Programs\Herdr\bin\herdr.exe"

:herdr_ready
if not defined HERDR (
    set "ERRMSG=herdr could not be installed or located. Install it from herdr.dev, or add its bin directory to PATH, then retry."
    goto :die
)

REM  Keep herdr current (best-effort; ignore failures on an offline/pinned box).
echo       updating herdr ...
"%HERDR%" update 2>nul

REM  Guarantee both native integration hooks are installed -- "claude" so the pane
REM  reports Claude's state in the sidebar, and "copilot" alongside it. Each is
REM  ensured idempotently: we install unless `integration status` EXPLICITLY reports
REM  that hook as already installed, so any uncertainty (unreadable status, changed
REM  wording) errs on the side of running the install rather than skipping it. An
REM  already-installed hook that status confirms is left untouched (no needless churn).
call :ensure_integration claude
call :ensure_integration copilot


REM -----------------------------------------------------------------------------
REM  [3/6]  Clone or update the repo  (skipped when using an in-place checkout)
REM -----------------------------------------------------------------------------
REM  We only touch the DEFAULT clone location. If REPO_DIR points at a checkout the
REM  script was launched from, we leave that working tree strictly alone.
echo [3/6] Preparing the repository ...
if /I not "%REPO_DIR%"=="%DEFAULT_REPO_DIR%" goto :repo_ready

if exist "%REPO_DIR%\.git" (
    echo       updating existing checkout ...
    "%GIT%" -C "%REPO_DIR%" pull --ff-only
) else (
    echo       cloning into "%REPO_DIR%" ...
    "%GIT%" clone "%REPO_URL%" "%REPO_DIR%"
    if errorlevel 1 (
        set "ERRMSG=could not clone %REPO_URL%. Check your network connection and retry."
        goto :die
    )
)

:repo_ready
if not exist "%REPO_DIR%\.git" (
    set "ERRMSG=no repo checkout found at %REPO_DIR%."
    goto :die
)


REM -----------------------------------------------------------------------------
REM  [4/6]  Prepare the sandbox  (Docker Sandboxes current, no leftover sandbox)
REM -----------------------------------------------------------------------------
echo [4/6] Preparing the Docker Sandbox ...
set "SANDBOX_DIR=%REPO_DIR%"
call :prepare_sandbox
if errorlevel 1 goto :die


REM -----------------------------------------------------------------------------
REM  [5/6]  Ensure a COMPATIBLE herdr server is running to host the pane
REM -----------------------------------------------------------------------------
REM  A server from an older herdr build still answers "status: running" but also
REM  "private_protocol_compatible: no" (its wire protocol is older than this
REM  client's). Every pane/agent API call against such a server fails with
REM  protocol_mismatch, so we treat "running but not compatible" as not-ready: stop
REM  it here, then fall through to start a fresh one on the current build.
REM
REM  We match private_protocol_compatible specifically, NOT a bare "compatible: yes".
REM  findstr /C: is a substring match and the status output also carries an
REM  "endpoint_compatible:" line, so a bare pattern would match that instead and a
REM  server with a stale private protocol would sail through the check.
echo [5/6] Ensuring a herdr server is running ...
set "SRV_RUNNING="
set "SRV_COMPAT="
"%HERDR%" status server 2>nul | findstr /I /C:"status: running" >nul && set "SRV_RUNNING=1"
"%HERDR%" status server 2>nul | findstr /I /C:"private_protocol_compatible: yes" >nul && set "SRV_COMPAT=1"
if defined SRV_RUNNING if defined SRV_COMPAT goto :server_ready

if defined SRV_RUNNING if not defined SRV_COMPAT (
    echo       restarting outdated herdr server ^(protocol mismatch^) ...
    "%HERDR%" server stop >nul 2>nul
)

echo       starting a herdr session ...
start "herdr" "%HERDR%"
set "STARTED_HERDR=1"

REM  Wait (up to ~20s) for the server to accept API calls. "Ready" means both the
REM  server reports running AND `pane list` returns a pane, i.e. the session is
REM  fully up rather than merely mid-boot.
for /l %%i in (1,1,20) do (
    "%HERDR%" status server 2>nul | findstr /I /C:"status: running" >nul
    if not errorlevel 1 (
        "%HERDR%" pane list 2>nul | findstr /I /C:"pane_id" >nul
        if not errorlevel 1 goto :server_ready
    )
    timeout /t 1 /nobreak >nul 2>&1
)
set "ERRMSG=herdr did not become ready in time."
goto :die


REM -----------------------------------------------------------------------------
REM  [6/6]  Launch Claude as a tracked pane inside herdr
REM -----------------------------------------------------------------------------
:server_ready
echo [6/6] Launching Claude in herdr ...

REM  Name the tab after the folder, so tabs on different checkouts are easy to tell
REM  apart. A folder has one sandbox, so the label needs no number.
for %%I in ("%REPO_DIR%") do set "REPO_NAME=%%~nxI"
set "AGENT_LABEL=Sandboxed Claude - %REPO_NAME%"

REM  Create the tab that will host Claude, anchored to the repo, and read its pane's
REM  id out of herdr's JSON response. Every value handed to PowerShell is read from
REM  the environment ($env:HERDR, $env:REPO_DIR, ...) rather than pasted into a
REM  quoted string, so an apostrophe in a path or label cannot end the string early.
REM  The tab gets the PATH and the git names step 4 prepared, because a herdr server
REM  that was already running has an environment of its own.
REM
REM  The tab always goes into the workspace labelled HERDR_WORKSPACE_LABEL
REM  ("Curl"), never into whichever workspace happens to be focused. If that
REM  workspace does not exist yet it is created, and its own first tab hosts
REM  Claude (renamed to the agent label) so no empty tab is left behind. Either
REM  way the workspace is then focused so Claude is on screen.
set "PANE_ID="
for /f "usebackq delims=" %%P in (`powershell -NoProfile -Command "$tabEnv = @('--env', ('PATH=' + $env:SANDBOX_PATH)); foreach ($k in 'GIT_AUTHOR_NAME', 'GIT_AUTHOR_EMAIL', 'GIT_COMMITTER_NAME', 'GIT_COMMITTER_EMAIL') { $v = [Environment]::GetEnvironmentVariable($k); if ($v) { $tabEnv += '--env', ($k + '=' + $v) } }; $ws = @((& $env:HERDR workspace list | ConvertFrom-Json).result.workspaces | Where-Object { $_.label -eq $env:HERDR_WORKSPACE_LABEL })[0]; if ($ws) { $r = (& $env:HERDR tab create --workspace $ws.workspace_id --cwd $env:REPO_DIR @tabEnv --label $env:AGENT_LABEL --focus | ConvertFrom-Json).result } else { $r = (& $env:HERDR workspace create --cwd $env:REPO_DIR @tabEnv --label $env:HERDR_WORKSPACE_LABEL --focus | ConvertFrom-Json).result; & $env:HERDR tab rename $r.tab.tab_id $env:AGENT_LABEL | Out-Null }; & $env:HERDR workspace focus $r.root_pane.workspace_id | Out-Null; $r.root_pane.pane_id"`) do set "PANE_ID=%%P"
if not defined PANE_ID (
    set "ERRMSG=herdr could not create a pane for Claude."
    goto :die
)

REM  Start the sandbox by TYPING its command into the pane's shell, as a human would,
REM  so its questions (network policy, Claude sign-in) are answered in the tab.
REM  Docker's Claude image passes --dangerously-skip-permissions itself, and keeps
REM  doing so when the first argument after "--" is a flag.
REM
REM  wait-output first blocks until the pane's shell prints a prompt (a ">"), so we
REM  do not fire keystrokes into a shell that has not finished starting.
"%HERDR%" pane wait-output "%PANE_ID%" --match ">" --timeout 15000 >nul 2>nul
"%HERDR%" pane send-text "%PANE_ID%" "sbx run %SANDBOX_OPTIONS% claude -- --model %CLAUDE_MODEL% --verbose"
"%HERDR%" pane send-keys "%PANE_ID%" Enter
if errorlevel 1 (
    set "ERRMSG=herdr could not launch Claude in the pane."
    goto :die
)


REM -----------------------------------------------------------------------------
REM  Done -- attach this console to the herd, unless we opened a new window for it
REM -----------------------------------------------------------------------------
REM  If we started the server ourselves it came up in its own new window, so there
REM  is nothing to attach here -- just point the user at that window and exit. If a
REM  server was already running, we attach this console to it so Claude is right in
REM  front of the user (detach later with the herdr prefix, Ctrl+B then d).
if defined STARTED_HERDR (
    echo.
    echo %AGENT_LABEL% is running in the new herdr window - switch to it.
    endlocal
    exit /b 0
)
echo.
echo Attaching to the herd ^(detach with the herdr prefix, Ctrl+B then d^) ...
"%HERDR%"
endlocal
exit /b 0


REM -----------------------------------------------------------------------------
REM  Fatal-error handler (reached only via "goto :die" with ERRMSG set)
REM -----------------------------------------------------------------------------
:die
echo.
echo ERROR: %ERRMSG%
echo.
pause
endlocal
exit /b 1


REM -----------------------------------------------------------------------------
REM  :ensure_integration <name>  --  guarantee `herdr integration install <name>`
REM  has run. Skips the install ONLY when `integration status` explicitly reports
REM  that hook as present; every other outcome (not installed, unknown, unreadable
REM  status) falls through to the install, which herdr treats as idempotent.
REM
REM  herdr words a present hook as "<name>: current (vN)" and only says "installed"
REM  in older builds, so we accept BOTH spellings -- findstr treats several /C:
REM  patterns as an OR. Each regex is "<name>:" + optional spaces + the word, so the
REM  "<name>: not installed" line does NOT satisfy it (the "not" breaks the match).
REM -----------------------------------------------------------------------------
:ensure_integration
"%HERDR%" integration status 2>nul | findstr /I /R /C:"%~1: *current" /C:"%~1: *installed" >nul
if not errorlevel 1 (
    echo       herdr %~1 integration already installed
    goto :eof
)
echo       installing herdr %~1 integration hook ...
"%HERDR%" integration install %~1
goto :eof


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
REM  No entry keeps a trailing backslash: step 6 passes the PATH to herdr as an
REM  argument, and Windows PowerShell quotes it as "PATH=...\bin\", where the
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
