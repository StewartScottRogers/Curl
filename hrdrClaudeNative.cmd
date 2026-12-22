@echo off
setlocal EnableDelayedExpansion

REM  Anchor to this script's own folder so every step runs relative to where the
REM  .cmd lives, not the caller's current directory (%~dp0 is that folder, with a
REM  trailing backslash). This makes the launched herdr server and all path
REM  detection deterministic no matter where the script is invoked from.
cd /d "%~dp0"

REM =============================================================================
REM  hrdrClaudeNative.cmd  --  one-file portable Claude-in-herdr dev bootstrap
REM =============================================================================
REM
REM  WHAT THIS IS
REM  ------------
REM  A single, self-contained batch file. Email it to yourself, run it on a bare
REM  Windows machine, and in one execution it stands up a working dev environment
REM  for the Curl project -- no other files required.
REM
REM  It performs these steps, each a no-op if already satisfied:
REM
REM      [1/8] Ensure git            (installs via winget if missing)
REM      [2/8] Ensure Node.js / npm  (installs, repairs or updates it)
REM      [3/8] Ensure Claude Code    (installs/updates via npm)
REM      [4/8] Ensure ByteRover MCP  (installs/updates brv, registers it with Claude)
REM      [5/8] Ensure herdr          (installs/updates the terminal multiplexer)
REM      [6/8] Clone / update repo   (into %USERPROFILE%\Curl)
REM      [7/8] Ensure herdr server   (starts a compatible one if needed)
REM      [8/8] Launch Claude         (as a tracked pane anchored to the repo)
REM
REM  Claude shows up as a tracked "Claude" pane in herdr's sidebar; its live state
REM  (idle / working / blocked) is reported by herdr's native Claude integration
REM  hook. Step [5/8] guarantees both the "claude" and "copilot" integration hooks
REM  are installed, running each install unless status confirms it already is.
REM
REM  WHERE IT RUNS THE REPO FROM
REM  ---------------------------
REM  * Launched from inside ANY git checkout -> uses that checkout as-is, whatever
REM    repository it belongs to. No path in this file is hard-coded.
REM  * Launched from anywhere else (e.g. Downloads) -> clones a fresh copy into
REM    %USERPROFILE%\Curl.
REM
REM  REQUIREMENTS ON A BARE MACHINE
REM  ------------------------------
REM  * winget (ships with Windows 10 1809+ / Windows 11) is used to install git
REM    when it is absent, and to install or update Node.js; those MSI installs may
REM    raise a UAC prompt. Without winget, Node.js is downloaded from nodejs.org.
REM  * The repo is public, so cloning needs no credentials.
REM  * Claude Code will ask you to sign in on first run -- that cannot be baked in.
REM
REM  CUSTOMISING THE MODEL
REM  ---------------------
REM      setx CLAUDE_MODEL "claude-opus-5-5"
REM  (default below is "opus", a moving alias Claude Code resolves to the newest
REM   Opus release at launch -- today Opus 5.5 -- so this script does not go stale
REM   when a better model ships. Set CLAUDE_MODEL to pin an exact id instead.)
REM
REM  IMPLEMENTATION NOTE
REM  -------------------
REM  Batch has no exceptions, so every fatal condition sets ERRMSG and jumps to the
REM  ":die" handler at the bottom, which prints the message, keeps the window open
REM  (so a double-click user can read it), and exits with code 1.
REM =============================================================================


REM -----------------------------------------------------------------------------
REM  Configuration
REM -----------------------------------------------------------------------------
if not defined CLAUDE_MODEL set "CLAUDE_MODEL=opus"
REM  How long Claude waits for an MCP server to start, in milliseconds. ByteRover's
REM  "brv mcp" (step 4) takes about 20s to answer, more on a busy machine, past
REM  Claude's 30s default; step 8 forwards this into Claude's pane.
if not defined MCP_TIMEOUT set "MCP_TIMEOUT=90000"
set "REPO_URL=https://github.com/StewartScottRogers/Curl.git"
set "DEFAULT_REPO_DIR=%USERPROFILE%\Curl"
REM  The herdr workspace Claude always opens in. Step 7 reuses the workspace with
REM  this label, or creates it when none exists yet.
set "HERDR_WORKSPACE_LABEL=Curl"

REM  Decide which checkout to use. %~dp0 is the folder this script lives in (with a
REM  trailing backslash, which we strip so the path quotes cleanly later). If that
REM  folder is any git checkout we use it in place -- nothing here is tied to one
REM  project -- otherwise we fall back to the clone location and clone in step 5.
set "SELF_DIR=%~dp0"
if "%SELF_DIR:~-1%"=="\" set "SELF_DIR=%SELF_DIR:~0,-1%"
set "REPO_DIR=%DEFAULT_REPO_DIR%"
if exist "%SELF_DIR%\.git" set "REPO_DIR=%SELF_DIR%"

REM  winget is our fallback installer for git and Node.js. Locate it once; a blank
REM  WINGET means "not available", which is only fatal if a tool actually needs it.
set "WINGET="
where winget >nul 2>nul && set "WINGET=winget"


REM -----------------------------------------------------------------------------
REM  [1/8]  Ensure git  (needed to clone the repo)
REM -----------------------------------------------------------------------------
REM  Prefer git on PATH; otherwise try its default install location. Only if both
REM  miss do we install it, then look again (a fresh winget install does not update
REM  THIS session's PATH, so we must probe the known path directly).
echo [1/8] Checking for git ...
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
REM  [2/8]  Ensure Node.js / npm, and update it  (needed to install Claude Code)
REM -----------------------------------------------------------------------------
REM  Node counts as present only when node.exe AND its npm both run, so a broken or
REM  half-removed install is repaired rather than trusted.
REM
REM      present -> update it (best-effort; see :update_node)
REM      missing -> install the LTS release through winget
REM      still missing (no winget, UAC declined, install failed)
REM              -> download the LTS zip from nodejs.org into NODE_PRIVATE_DIR,
REM                 which needs no administrator rights
REM
REM  Only when all of that fails does the script stop.
echo [2/8] Checking for Node.js / npm ...
set "NODE_PRIVATE_DIR=%LOCALAPPDATA%\hrdrClaudeNative\nodejs"
call :find_node
if defined NODE_DIR call :update_node
if defined NODE_DIR goto :node_ready

if not defined WINGET goto :node_download
echo       Node.js not found - installing via winget ...
winget install -e --id OpenJS.NodeJS.LTS --silent --accept-package-agreements --accept-source-agreements
call :find_node
if defined NODE_DIR goto :node_ready

:node_download
echo       downloading Node.js LTS from nodejs.org ...
call :download_node
call :find_node

:node_ready
if not defined NODE_DIR (
    set "ERRMSG=Node.js could not be installed, downloaded or located. Check your network connection, or install Node.js LTS from nodejs.org, then retry."
    goto :die
)

REM  Put the Node just checked FIRST on THIS session's PATH, and the npm global-bin
REM  directory after it. This matters twice over: `claude` resolves here, and it also
REM  resolves inside the herdr server (and its panes) that we launch later, because
REM  a freshly started server inherits this console's environment.
set "PATH=%NODE_DIR%;%PATH%;%APPDATA%\npm"
for /f "delims=" %%V in ('node --version') do echo       using Node.js %%V from "%NODE_DIR%"


REM -----------------------------------------------------------------------------
REM  [3/8]  Ensure Claude Code  (npm global package), then update it
REM -----------------------------------------------------------------------------
REM  Missing  -> install. Present -> best-effort update (an offline failure is
REM  swallowed so the launch still proceeds on the version already installed).
echo [3/8] Checking for Claude Code ...
where claude >nul 2>nul
if not errorlevel 1 goto :claude_update

echo       installing Claude Code via npm ...
call "%NPM%" install -g @anthropic-ai/claude-code
if errorlevel 1 (
    set "ERRMSG=npm could not install Claude Code ^(exit code !ERRORLEVEL!^). Check your network connection and npm's output above, then retry."
    goto :die
)
goto :claude_ready

:claude_update
echo       updating Claude Code ...
call claude update 2>nul

:claude_ready


REM -----------------------------------------------------------------------------
REM  [4/8]  Ensure the ByteRover MCP server, update it, register it with Claude
REM -----------------------------------------------------------------------------
REM  ByteRover (npm byterover-cli, command "brv"; the successor of the deprecated
REM  cipher, https://mcpmarket.com/server/cipher) gives Claude a project context
REM  tree over MCP: "brv mcp" serves the brv-query and brv-curate tools. It is
REM  installed into its own folder, not npm's global one: a global install of a
REM  large tree on Windows fails with ENOTEMPTY. Every launch reinstalls @latest,
REM  so it stays current (the first install takes several minutes).
REM
REM  Claude is pointed at node and brv's script by full path, so nothing depends
REM  on PATH. The registration is user-wide and redone on every launch, so it
REM  always names the current install; the old "cipher" registration is removed.
REM  brv's LLM provider is set once with "brv providers connect" (or "brv webui").
REM  Any failure here only warns: Claude still starts.
echo [4/8] Ensuring the ByteRover MCP server ...
set "BRV_DIR=%LOCALAPPDATA%\byterover-cli"
set "BRV_ENTRY=%BRV_DIR%\node_modules\byterover-cli\bin\run.js"
if not exist "%BRV_DIR%" mkdir "%BRV_DIR%"
REM  A quoted bare "npm" makes npm.cmd look for npm in the CURRENT folder, so
REM  call npm by its full path (NPM is just "npm" when it was found on PATH).
set "BRV_NPM=%NPM%"
if /I "%NPM%"=="npm" for /f "delims=" %%N in ('where npm.cmd 2^>nul') do if /I "!BRV_NPM!"=="npm" set "BRV_NPM=%%N"
call "%BRV_NPM%" install --prefix "%BRV_DIR%" byterover-cli@latest --no-audit --no-fund --loglevel=error
if not exist "%BRV_ENTRY%" (
    echo       WARNING: ByteRover could not be installed; Claude will start without it.
    goto :byterover_ready
)
call claude mcp remove cipher -s user >nul 2>nul
call claude mcp remove byterover -s user >nul 2>nul
call claude mcp add byterover -s user -- node "%BRV_ENTRY%" mcp >nul
if errorlevel 1 echo       WARNING: ByteRover could not be registered with Claude.

:byterover_ready


REM -----------------------------------------------------------------------------
REM  [5/8]  Ensure herdr, update it, and install its Claude integration hook
REM -----------------------------------------------------------------------------
REM  Locate herdr on PATH first, then at its default install location. If missing,
REM  run the official Windows installer (a PowerShell script that drops versioned
REM  binaries under %USERPROFILE%\.herdr and points %LOCALAPPDATA%\Programs\Herdr\
REM  bin at the current one), then probe the known path again.
echo [5/8] Checking for herdr ...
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
REM  [6/8]  Clone or update the repo  (skipped when using an in-place checkout)
REM -----------------------------------------------------------------------------
REM  We only touch the DEFAULT clone location. If REPO_DIR points at a checkout the
REM  script was launched from, we leave that working tree strictly alone.
echo [6/8] Preparing the repository ...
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
REM  [7/8]  Ensure a COMPATIBLE herdr server is running to host the pane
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
echo [7/8] Ensuring a herdr server is running ...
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
REM  [8/8]  Launch Claude as a tracked pane inside herdr
REM -----------------------------------------------------------------------------
:server_ready
echo [8/8] Launching Claude in herdr ...

REM  Choose a friendly, incrementing tab label ("Claude", "Claude 2", ...) by
REM  counting the claude agents herdr already tracks. The agent itself is
REM  identified by detection (herdr's integration hook), not by this label, so the
REM  label is display-only. PowerShell parses herdr's JSON API output for the count.
REM  Every value handed to PowerShell here and below is read from the environment
REM  ($env:HERDR, $env:REPO_DIR, ...) rather than pasted into a quoted string, so a
REM  path or label containing an apostrophe cannot end the string early.
set "CLAUDE_COUNT=0"
for /f "usebackq delims=" %%N in (`powershell -NoProfile -Command "@((& $env:HERDR agent list | ConvertFrom-Json).result.agents | Where-Object { $_.agent -eq 'claude' }).Count"`) do set "CLAUDE_COUNT=%%N"
set /a LABEL_N=CLAUDE_COUNT+1
REM  Put the containing folder's name in the tab caption so Claude tabs opened on
REM  different checkouts/folders are easy to tell apart. %%~nxI is the last path
REM  component of REPO_DIR (the tab's --cwd), i.e. the folder name.
for %%I in ("%REPO_DIR%") do set "REPO_NAME=%%~nxI"
if "%LABEL_N%"=="1" (set "AGENT_LABEL=Claude - %REPO_NAME%") else (set "AGENT_LABEL=Claude %LABEL_N% - %REPO_NAME%")

REM  Create the pane that will host Claude. Newer herdr (protocol 17+) redesigned
REM  the launch flow: `agent start` now attaches to an EXISTING pane by id, and the
REM  cwd/env options moved onto pane/tab creation. So we create a labelled tab
REM  anchored to the repo (with CLAUDE_MODEL forwarded into its environment) and
REM  read the new pane's id out of the JSON response.
REM
REM  The tab always goes into the workspace labelled HERDR_WORKSPACE_LABEL
REM  ("Curl"), never into whichever workspace happens to be focused. If that
REM  workspace does not exist yet it is created, and its own first tab hosts
REM  Claude (renamed to the agent label) so no empty tab is left behind. Either
REM  way the workspace is then focused so Claude is on screen.
set "PANE_ID="
for /f "usebackq delims=" %%P in (`powershell -NoProfile -Command "$ws = @((& $env:HERDR workspace list | ConvertFrom-Json).result.workspaces | Where-Object { $_.label -eq $env:HERDR_WORKSPACE_LABEL })[0]; if ($ws) { $r = (& $env:HERDR tab create --workspace $ws.workspace_id --cwd $env:REPO_DIR --env ('CLAUDE_MODEL=' + $env:CLAUDE_MODEL) --env ('MCP_TIMEOUT=' + $env:MCP_TIMEOUT) --label $env:AGENT_LABEL --focus | ConvertFrom-Json).result } else { $r = (& $env:HERDR workspace create --cwd $env:REPO_DIR --env ('CLAUDE_MODEL=' + $env:CLAUDE_MODEL) --env ('MCP_TIMEOUT=' + $env:MCP_TIMEOUT) --label $env:HERDR_WORKSPACE_LABEL --focus | ConvertFrom-Json).result; & $env:HERDR tab rename $r.tab.tab_id $env:AGENT_LABEL | Out-Null }; & $env:HERDR workspace focus $r.root_pane.workspace_id | Out-Null; $r.root_pane.pane_id"`) do set "PANE_ID=%%P"
if not defined PANE_ID (
    set "ERRMSG=herdr could not create a pane for Claude."
    goto :die
)

REM  Start Claude by TYPING its command into the pane's shell. We deliberately do
REM  not use `agent start --kind claude`: on Windows that spawns the agent via
REM  PowerShell's Start-Process, which cannot execute the npm `claude.cmd` shim
REM  ("%1 is not a valid Win32 application"). Typing the command runs Claude through
REM  the shell exactly as a human would, and herdr's integration hook then detects
REM  it and tracks the pane. These are the flags the old RunClaude.cmd used, now
REM  inlined so no companion file is needed.
REM
REM  wait-output first blocks until the pane's shell prints a prompt (a ">"), so we
REM  do not fire keystrokes into a shell that has not finished starting.
"%HERDR%" pane wait-output "%PANE_ID%" --match ">" --timeout 15000 >nul 2>nul
"%HERDR%" pane send-text "%PANE_ID%" "claude --model %CLAUDE_MODEL% --dangerously-skip-permissions --verbose"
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
REM  :find_node  --  set NODE_DIR and NPM to the first Node.js that works
REM
REM  Looks on PATH, then in the default install folder, then in this script's own
REM  download folder (a fresh install does not update THIS session's PATH). Leaves
REM  both variables undefined when none works.
REM -----------------------------------------------------------------------------
:find_node
set "NODE_DIR="
set "NPM="
for /f "delims=" %%N in ('where node.exe 2^>nul') do if not defined NODE_DIR call :try_node_dir "%%~dpN"
if not defined NODE_DIR call :try_node_dir "%ProgramFiles%\nodejs"
if not defined NODE_DIR call :try_node_dir "%NODE_PRIVATE_DIR%"
goto :eof

:try_node_dir
set "TRY_DIR=%~1"
if "%TRY_DIR:~-1%"=="\" set "TRY_DIR=%TRY_DIR:~0,-1%"
if not exist "%TRY_DIR%\node.exe" goto :eof
if not exist "%TRY_DIR%\npm.cmd" goto :eof
"%TRY_DIR%\node.exe" --version >nul 2>nul
if errorlevel 1 goto :eof
call "%TRY_DIR%\npm.cmd" --version >nul 2>nul
if errorlevel 1 goto :eof
set "NODE_DIR=%TRY_DIR%"
set "NPM=%TRY_DIR%\npm.cmd"
goto :eof


REM -----------------------------------------------------------------------------
REM  :update_node  --  bring the Node.js in NODE_DIR up to the newest LTS release
REM
REM  NODE_STATE compares it with nodejs.org's list: current (the newest LTS or
REM  later), old, busy (old, but a program such as another Claude's MCP server is
REM  running on that node.exe, and the installer would close it or fail), or unknown
REM  (nodejs.org did not answer). Only an old one is updated. "winget install" is
REM  used, not "winget upgrade", because winget files an older Node.js under another
REM  id (OpenJS.NodeJS.22) and would find nothing to upgrade.
REM
REM  Best-effort: a declined UAC prompt or a failed update keeps the installed
REM  version, and NODE_DIR is looked up again afterwards, so an update that broke it
REM  leads to a fresh install. A Node.js from another tool (nvm, fnm, scoop) is left
REM  to that tool.
REM -----------------------------------------------------------------------------
:update_node
set "NODE_STATE=unknown"
for /f "usebackq delims=" %%S in (`powershell -NoProfile -Command "$ProgressPreference = 'SilentlyContinue'; [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12; $exe = Join-Path $env:NODE_DIR 'node.exe'; try { $releases = Invoke-RestMethod -UseBasicParsing -TimeoutSec 20 'https://nodejs.org/dist/index.json' -ErrorAction Stop; $newest = @($releases | Where-Object { $_.lts })[0].version; if ([version](& $exe --version).TrimStart('v') -ge [version]$newest.TrimStart('v')) { 'current' } elseif (@(Get-Process node -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }).Count) { 'busy' } else { 'old' } } catch { 'unknown' }"`) do set "NODE_STATE=%%S"
if "%NODE_STATE%"=="current" goto :eof
if "%NODE_STATE%"=="unknown" (
    echo       could not ask nodejs.org for the newest version - keeping the installed Node.js
    goto :eof
)
if "%NODE_STATE%"=="busy" (
    echo       a newer Node.js LTS exists, but programs are running on this one - close them and rerun to update
    goto :eof
)
if /I "%NODE_DIR%"=="%NODE_PRIVATE_DIR%" (
    echo       updating Node.js ...
    call :download_node
    call :find_node
    goto :eof
)
if /I not "%NODE_DIR%"=="%ProgramFiles%\nodejs" goto :eof
if not defined WINGET goto :eof
echo       updating Node.js via winget ...
winget install -e --id OpenJS.NodeJS.LTS --silent --accept-package-agreements --accept-source-agreements
call :find_node
goto :eof

REM -----------------------------------------------------------------------------
REM  :download_node  --  put the newest LTS release from nodejs.org in
REM  NODE_PRIVATE_DIR, for this user only
REM
REM  The zip's SHA-256 must match nodejs.org's SHASUMS256.txt, and an old copy is
REM  replaced only once the new one is unpacked. npm's global folder is set to %APPDATA%\npm, as Node's own
REM  installer does, and both folders are added to the user's PATH for later
REM  consoles. The PowerShell text is passed through the environment; it must hold
REM  no double quote, percent sign or exclamation mark. It uses .NET for the checksum
REM  and the zip because Get-FileHash and Expand-Archive can be missing when this
REM  script is started from PowerShell 7.
REM -----------------------------------------------------------------------------
:download_node
set "NODE_PS=$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'; [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12;"
set "NODE_PS=!NODE_PS! $dir = $env:NODE_PRIVATE_DIR; $new = $dir + '.new'; $old = $dir + '.old';"
set "NODE_PS=!NODE_PS! $arch = 'x64'; if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64' -or $env:PROCESSOR_ARCHITEW6432 -eq 'ARM64') { $arch = 'arm64' };"
set "NODE_PS=!NODE_PS! try { $releases = Invoke-RestMethod -UseBasicParsing 'https://nodejs.org/dist/index.json';"
set "NODE_PS=!NODE_PS! $version = @($releases | Where-Object { $_.lts -and $_.files -contains ('win-' + $arch + '-zip') })[0].version;"
set "NODE_PS=!NODE_PS! foreach ($path in $new, $old) { if (Test-Path $path) { Remove-Item $path -Recurse -Force } }; New-Item -ItemType Directory -Force $new | Out-Null;"
set "NODE_PS=!NODE_PS! $name = 'node-' + $version + '-win-' + $arch; $zip = Join-Path $new 'node.zip'; $site = 'https://nodejs.org/dist/' + $version + '/';"
set "NODE_PS=!NODE_PS! Invoke-WebRequest -UseBasicParsing ($site + $name + '.zip') -OutFile $zip;"
set "NODE_PS=!NODE_PS! $sums = (Invoke-WebRequest -UseBasicParsing ($site + 'SHASUMS256.txt')).Content; if ($sums -is [byte[]]) { $sums = [Text.Encoding]::ASCII.GetString($sums) };"
set "NODE_PS=!NODE_PS! $line = @($sums -split '\r?\n' | Where-Object { $_.EndsWith('  ' + $name + '.zip') })[0];"
set "NODE_PS=!NODE_PS! $hash = [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash([IO.File]::ReadAllBytes($zip))) -replace '-';"
set "NODE_PS=!NODE_PS! if (-not $line -or ($line -split ' ')[0] -ne $hash) { throw 'the download does not match its published checksum' };"
set "NODE_PS=!NODE_PS! Add-Type -AssemblyName System.IO.Compression.FileSystem; [IO.Compression.ZipFile]::ExtractToDirectory($zip, $new); $unpacked = Join-Path $new $name;"
set "NODE_PS=!NODE_PS! Set-Content -Encoding ASCII (Join-Path $unpacked 'node_modules\npm\npmrc') 'prefix=${APPDATA}\npm';"
set "NODE_PS=!NODE_PS! New-Item -ItemType Directory -Force (Join-Path $env:APPDATA 'npm') | Out-Null;"
set "NODE_PS=!NODE_PS! if (Test-Path $dir) { Move-Item $dir $old }; try { Move-Item $unpacked $dir } catch { if (Test-Path $old) { Move-Item $old $dir }; throw };"
set "NODE_PS=!NODE_PS! foreach ($path in $new, $old) { if (Test-Path $path) { Remove-Item $path -Recurse -Force -ErrorAction SilentlyContinue } };"
set "NODE_PS=!NODE_PS! $key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Environment'); $userPath = [string]$key.GetValue('Path', '', 'DoNotExpandEnvironmentNames');"
set "NODE_PS=!NODE_PS! $known = $userPath -split ';' | ForEach-Object { [Environment]::ExpandEnvironmentVariables($_).TrimEnd('\') };"
set "NODE_PS=!NODE_PS! $add = @($dir, (Join-Path $env:APPDATA 'npm') | Where-Object { $known -notcontains $_ });"
set "NODE_PS=!NODE_PS! if ($add) { $key.SetValue('Path', ((@($userPath.TrimEnd(';')) + $add | Where-Object { $_ }) -join ';'), 'ExpandString') };"
set "NODE_PS=!NODE_PS! Write-Host ('      downloaded Node.js ' + $version) } catch { Write-Host ('      Node.js download failed: ' + $_.Exception.Message); exit 1 }"
powershell -NoProfile -ExecutionPolicy Bypass -Command "& ([scriptblock]::Create($env:NODE_PS))"
set "NODE_PS="
goto :eof
