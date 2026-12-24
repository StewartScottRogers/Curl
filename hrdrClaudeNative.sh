#!/usr/bin/env bash
# =============================================================================
#  hrdrClaudeNative.sh  --  one-file portable Claude-in-herdr dev bootstrap
#                           (Linux and macOS twin of hrdrClaudeNative.cmd)
# =============================================================================
#
#  WHAT THIS IS
#  ------------
#  A single, self-contained Bash script. Copy it to a bare Linux or macOS
#  machine, run it, and in one execution it stands up a working dev environment
#  for the Curl project -- no other files required.
#
#      bash hrdrClaudeNative.sh
#
#  It performs these steps, each a no-op if already satisfied:
#
#      [1/8] Ensure git            (installs via the system package manager)
#      [2/8] Ensure Node.js / npm  (installs, repairs or updates it)
#      [3/8] Ensure Claude Code    (installs/updates via npm)
#      [4/8] Ensure ByteRover MCP  (installs/updates brv, registers it with Claude)
#      [5/8] Ensure herdr          (installs/updates the terminal multiplexer)
#      [6/8] Clone / update repo   (into $HOME/Curl)
#      [7/8] Ensure herdr server   (stops an incompatible one)
#      [8/8] Launch Claude         (as a tracked pane anchored to the repo)
#
#  Claude shows up as a tracked "Claude" pane in herdr's sidebar; its live state
#  (idle / working / blocked) is reported by herdr's native Claude integration
#  hook. Step [5/8] guarantees both the "claude" and "copilot" integration hooks
#  are installed, running each install unless status confirms it already is.
#
#  WHERE IT RUNS THE REPO FROM
#  ---------------------------
#  * Launched from inside ANY git checkout -> uses that checkout as-is, whatever
#    repository it belongs to. No path in this file is hard-coded.
#  * Launched from anywhere else (e.g. Downloads) -> clones a fresh copy into
#    $HOME/Curl.
#
#  REQUIREMENTS ON A BARE MACHINE
#  ------------------------------
#  * One of brew, apt-get, dnf, yum, pacman, zypper or apk installs git when it is
#    absent, and Node.js when nodejs.org's own build cannot be used; the Linux
#    ones run through sudo.
#  * curl or wget downloads Node.js and the herdr installer.
#  * The repo is public, so cloning needs no credentials.
#  * Claude Code will ask you to sign in on first run -- that cannot be baked in.
#
#  CUSTOMISING THE MODEL
#  ---------------------
#      export CLAUDE_MODEL="claude-opus-5-5"     (e.g. in ~/.bashrc or ~/.zshrc)
#  (default below is "opus", a moving alias Claude Code resolves to the newest
#   Opus release at launch, so this script does not go stale when a better
#   model ships. Set CLAUDE_MODEL to pin an exact id instead.)
#
#  HOW IT DIFFERS FROM THE .cmd
#  ----------------------------
#  Windows opens the herdr server in a new console window. A Unix terminal has
#  no portable "new window", so when no server is running this script starts
#  the Claude pane from a background job and attaches THIS terminal to herdr in
#  the foreground; the background job waits for the server, creates the pane
#  and types the claude command into it. Its output goes to a log file so it
#  never draws over herdr's screen.
#
#  JSON from herdr's API is parsed with node, which step [2/8] guarantees.
# =============================================================================

set -u

# Anchor to this script's own folder so every step runs relative to where the
# script lives, not the caller's current directory.
SELF_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SELF_DIR" || exit 1

# Pull this repository's changes first (Messages/README.md), then start this file again, because the pull may
# have replaced it. This never stops the launch.
if [ -z "${MESSAGES_PULLED:-}" ] && [ -f Messages/messages.sh ] && command -v git >/dev/null 2>&1; then
    sh Messages/messages.sh pull || true
    MESSAGES_PULLED=1 exec bash "./$(basename "${BASH_SOURCE[0]}")" "$@"
fi
unset MESSAGES_PULLED

die() {
    echo
    echo "ERROR: $*"
    echo
    # Keep a double-clicked terminal open long enough to read the message.
    if [ -t 0 ]; then read -r -p "Press Enter to close ..." _; fi
    exit 1
}

# -----------------------------------------------------------------------------
#  Configuration
# -----------------------------------------------------------------------------
export CLAUDE_MODEL="${CLAUDE_MODEL:-opus}"
# How long Claude waits for an MCP server to start, in milliseconds. ByteRover's
# "brv mcp" (step 4) takes about 20s to answer, more on a busy machine, past
# Claude's 30s default; step 8 forwards this into Claude's pane.
export MCP_TIMEOUT="${MCP_TIMEOUT:-90000}"
REPO_URL="https://github.com/StewartScottRogers/Curl.git"
DEFAULT_REPO_DIR="$HOME/Curl"
# The herdr workspace Claude always opens in. Step 7 reuses the workspace with
# this label, or creates it when none exists yet.
export HERDR_WORKSPACE_LABEL="Curl"

# If the script's folder is any git checkout we use it in place; otherwise we
# fall back to the clone location and clone in step 5.
REPO_DIR="$DEFAULT_REPO_DIR"
[ -e "$SELF_DIR/.git" ] && REPO_DIR="$SELF_DIR"
export REPO_DIR

# The system package manager is our fallback installer for git and Node.js.
# An empty PKG means "not available", which is only fatal if a tool needs it.
SUDO=""
[ "$(id -u)" -ne 0 ] && command -v sudo >/dev/null 2>&1 && SUDO="sudo"
PKG=""
for candidate in brew apt-get dnf yum pacman zypper apk; do
    if command -v "$candidate" >/dev/null 2>&1; then PKG="$candidate"; break; fi
done

# pkg_install <brew/apt name> <dnf/yum/pacman/zypper/apk name>
pkg_install() {
    case "$PKG" in
        brew)    brew install "$1" ;;
        apt-get) $SUDO apt-get update -y && $SUDO apt-get install -y "$1" ;;
        dnf)     $SUDO dnf install -y "$2" ;;
        yum)     $SUDO yum install -y "$2" ;;
        pacman)  $SUDO pacman -Sy --noconfirm "$2" ;;
        zypper)  $SUDO zypper --non-interactive install "$2" ;;
        apk)     $SUDO apk add "$2" ;;
        *)       return 1 ;;
    esac
}

fetch_to_stdout() {
    if command -v curl >/dev/null 2>&1; then curl -fsSL --connect-timeout 20 "$1"
    elif command -v wget >/dev/null 2>&1; then wget -qO- -T 20 "$1"
    else return 1
    fi
}


# -----------------------------------------------------------------------------
#  [1/8]  Ensure git  (needed to clone the repo)
# -----------------------------------------------------------------------------
echo "[1/8] Checking for git ..."
if ! command -v git >/dev/null 2>&1; then
    echo "      git not found - installing via ${PKG:-a package manager} ..."
    [ -n "$PKG" ] || die "no supported package manager found, so git cannot be auto-installed. Install git, then retry."
    pkg_install git git
    command -v git >/dev/null 2>&1 || die "git could not be installed or located. Install git, then retry."
fi


# -----------------------------------------------------------------------------
#  [2/8]  Ensure Node.js / npm, and update it  (needed to install Claude Code)
# -----------------------------------------------------------------------------
#  Node counts as present only when node AND npm both run, so a broken or
#  half-removed install is repaired rather than trusted.
#
#      missing -> brew when there is one, else the LTS release from nodejs.org
#                 into NODE_PRIVATE_DIR (sudo only when a library it needs is
#                 missing), else the package manager
#      older than the newest LTS -> brew upgrade when brew owns it, else the
#                 nodejs.org copy, used ahead of the system's own, because the
#                 Linux package managers stay on older releases
#      offline, or the update failed -> the installed version is kept
#      a Node.js from nvm, fnm, volta and the like -> left to that tool
#
#  Only when nothing gives a working Node.js does the script stop. A program that
#  is running on an older copy keeps running: Unix lets its files be replaced.
NODE_PRIVATE_DIR="${XDG_DATA_HOME:-$HOME/.local/share}/hrdrClaudeNative/nodejs"
NODE_DIR=""          # the folder holding the chosen node
NODE_VERSION=""      # its version, such as v26.15.1
NODE_NEWEST=""       # the newest LTS for this machine; empty when unknown
NODE_PLATFORM=""     # as in nodejs.org's file names, such as linux-x64

# version_at_least <vA.B.C> <vA.B.C>: true when the first is the second or later.
version_at_least() {
    awk -v a="${1#v}" -v b="${2#v}" 'BEGIN {
        split(a, x, "."); split(b, y, ".")
        for (i = 1; i <= 3; i++) { if (x[i] + 0 != y[i] + 0) exit !(x[i] + 0 > y[i] + 0) }
        exit 0 }'
}

# Whether the chosen Node.js belongs to a version manager rather than to the
# system, to brew or to this script.
node_is_tool_managed() {
    case "$NODE_DIR" in
        "$NODE_PRIVATE_DIR"/*) return 1 ;;
        "$HOME"/*|*fnm*|*nvm*|*volta*|*asdf*|*mise*) return 0 ;;
        *) return 1 ;;
    esac
}

# Set NODE_DIR and NODE_VERSION to a Node.js that works: the one on PATH when a
# version manager provides it, otherwise the newest of the places searched.
find_node() {
    NODE_DIR=""; NODE_VERSION=""
    local dir version on_path
    on_path="$(command -v node 2>/dev/null || true)"
    for dir in "${on_path:+$(dirname "$on_path")}" "$NODE_PRIVATE_DIR/bin" /opt/homebrew/bin /usr/local/bin /usr/bin; do
        [ -n "$dir" ] && [ -x "$dir/node" ] || continue
        # A link this script made in ~/.local/bin stands for its own copy.
        [ "$dir/node" -ef "$NODE_PRIVATE_DIR/bin/node" ] && dir="$NODE_PRIVATE_DIR/bin"
        version="$("$dir/node" --version 2>/dev/null)" || continue
        PATH="$dir:$PATH" npm --version >/dev/null 2>&1 || continue
        if [ -z "$NODE_DIR" ] || ! version_at_least "$NODE_VERSION" "$version"; then
            NODE_DIR="$dir"; NODE_VERSION="$version"
        fi
        if node_is_tool_managed; then return; fi
    done
}

# Set NODE_PLATFORM and NODE_NEWEST from nodejs.org's release list.
find_newest_node_lts() {
    local os arch key
    case "$(uname -s)" in Linux) os=linux ;; Darwin) os=darwin ;; *) return 1 ;; esac
    case "$(uname -m)" in x86_64|amd64) arch=x64 ;; aarch64|arm64) arch=arm64 ;; ppc64le) arch=ppc64le ;; s390x) arch=s390x ;; *) return 1 ;; esac
    NODE_PLATFORM="$os-$arch"
    if [ "$os" = linux ] && ls /lib/ld-musl-* >/dev/null 2>&1; then NODE_PLATFORM="$NODE_PLATFORM-musl"; fi
    key="$NODE_PLATFORM"
    [ "$os" = darwin ] && key="osx-$arch-tar"
    NODE_NEWEST="$(fetch_to_stdout https://nodejs.org/dist/index.tab 2>/dev/null | awk -F '\t' -v key="$key" '
        NR == 1 { for (i = 1; i <= NF; i++) column[$i] = i; next }
        !found && $column["lts"] != "-" && index("," $column["files"] ",", "," key ",") { print $column["version"]; found = 1 }')"
    [ -n "$NODE_NEWEST" ]
}

sha256_of() {
    if command -v sha256sum >/dev/null 2>&1; then sha256sum "$1" | awk '{ print $1 }'
    elif command -v shasum >/dev/null 2>&1; then shasum -a 256 "$1" | awk '{ print $1 }'
    else openssl dgst -sha256 "$1" 2>/dev/null | awk '{ print $NF }'
    fi
}

# Whether the unpacked node at <path> runs. A bare Linux system may lack the small
# C++ libraries it needs (libatomic above all), so they are installed when it fails.
downloaded_node_runs() {
    "$1" --version >/dev/null 2>&1 && return 0
    echo "      installing the libraries Node.js needs via ${PKG:-a package manager} ..."
    case "$PKG" in
        apt-get) pkg_install libatomic1 libatomic1 && $SUDO apt-get install -y libstdc++6 ;;
        dnf|yum) pkg_install libatomic libatomic && pkg_install libstdc++ libstdc++ ;;
        zypper)  pkg_install libatomic1 libatomic1 && pkg_install libstdc++6 libstdc++6 ;;
        pacman)  pkg_install gcc-libs gcc-libs ;;
        apk)     pkg_install libatomic libatomic && pkg_install libstdc++ libstdc++ ;;
        *)       return 1 ;;
    esac >/dev/null 2>&1
    "$1" --version >/dev/null 2>&1
}

# Put the newest LTS from nodejs.org in NODE_PRIVATE_DIR, for this user only. The
# archive's SHA-256 must match nodejs.org's SHASUMS256.txt, and the old copy is
# replaced only once the new one is unpacked and runs. npm's global folder is set
# to ~/.local, so an update never removes Claude Code, and node, npm and npx are
# linked in ~/.local/bin for later shells unless something else is there.
download_node() {
    local name="node-$NODE_NEWEST-$NODE_PLATFORM" site="https://nodejs.org/dist/$NODE_NEWEST"
    local new="$NODE_PRIVATE_DIR.new" old="$NODE_PRIVATE_DIR.old" expected tool link
    [ -n "$NODE_NEWEST" ] || return 1
    echo "      downloading Node.js $NODE_NEWEST from nodejs.org ..."
    rm -rf "$new" "$old"
    mkdir -p "$new" "$HOME/.local/bin" || return 1
    expected="$(fetch_to_stdout "$site/SHASUMS256.txt" | awk -v file="$name.tar.gz" '$2 == file { print $1 }')"
    if ! fetch_to_stdout "$site/$name.tar.gz" >"$new/node.tar.gz"; then
        echo "      the download failed"
    elif [ -z "$expected" ] || [ "$(sha256_of "$new/node.tar.gz")" != "$expected" ]; then
        echo "      the download does not match its published checksum"
    elif ! tar -xzf "$new/node.tar.gz" -C "$new"; then
        echo "      the download could not be unpacked"
    elif ! downloaded_node_runs "$new/$name/bin/node"; then
        echo "      the nodejs.org build does not run on this system"
    else
        echo 'prefix=${HOME}/.local' >"$new/$name/lib/node_modules/npm/npmrc"
        [ -e "$NODE_PRIVATE_DIR" ] && mv "$NODE_PRIVATE_DIR" "$old"
        if mv "$new/$name" "$NODE_PRIVATE_DIR"; then
            rm -rf "$new" "$old"
            for tool in node npm npx; do
                link="$HOME/.local/bin/$tool"
                if [ ! -e "$link" ] && [ ! -L "$link" ]; then ln -s "$NODE_PRIVATE_DIR/bin/$tool" "$link"; fi
            done
            return 0
        fi
        [ -e "$old" ] && mv "$old" "$NODE_PRIVATE_DIR"
    fi
    rm -rf "$new"
    return 1
}

node_is_current() { [ -n "$NODE_DIR" ] && version_at_least "$NODE_VERSION" "$NODE_NEWEST"; }

echo "[2/8] Checking for Node.js / npm ..."
find_node
if [ -z "$NODE_DIR" ]; then
    echo "      Node.js not found - installing ..."
    if [ "$PKG" = brew ]; then brew install node; find_node; fi
    if [ -z "$NODE_DIR" ] && find_newest_node_lts && download_node; then find_node; fi
    if [ -z "$NODE_DIR" ] && [ "$PKG" != brew ]; then
        case "$PKG" in
            "")      ;;
            apt-get) pkg_install nodejs nodejs && $SUDO apt-get install -y npm ;;
            pacman)  $SUDO pacman -Sy --noconfirm nodejs npm ;;
            apk)     $SUDO apk add nodejs npm ;;
            *)       pkg_install nodejs nodejs && pkg_install npm npm ;;
        esac
        find_node
    fi
    [ -n "$NODE_DIR" ] || die "Node.js could not be installed, downloaded or located. Check your network connection, or install Node.js LTS from nodejs.org, then retry."
elif ! node_is_tool_managed; then
    if ! find_newest_node_lts; then
        echo "      could not ask nodejs.org for the newest version - keeping the installed Node.js"
    elif ! node_is_current; then
        echo "      updating Node.js $NODE_VERSION ..."
        if [ "$PKG" = brew ] && [ "$NODE_DIR" = "$(brew --prefix)/bin" ]; then brew upgrade node; find_node; fi
        if ! node_is_current; then
            download_node || echo "      keeping Node.js $NODE_VERSION"
            find_node
        fi
    fi
fi

# Put the Node just checked FIRST on THIS session's PATH; the herdr server started
# later inherits it, so its panes use the same one.
export PATH="$NODE_DIR:$PATH"
echo "      using Node.js $NODE_VERSION from \"$NODE_DIR\""

# npm's global prefix is often root-owned on Linux (/usr). Rather than run npm
# under sudo, install global packages into ~/.local when the prefix is not
# writable, and put its bin directory on THIS session's PATH -- the herdr
# server started later inherits it, so `claude` resolves in its panes too.
NPM_PREFIX="$(npm config get prefix 2>/dev/null)"
NPM_PREFIX_ARGS=()
if [ -n "$NPM_PREFIX" ] && [ ! -w "$NPM_PREFIX/lib" ] && [ ! -w "$NPM_PREFIX" ]; then
    NPM_PREFIX="$HOME/.local"
    NPM_PREFIX_ARGS=(--prefix "$NPM_PREFIX")
fi
export PATH="$PATH:$NPM_PREFIX/bin"


# -----------------------------------------------------------------------------
#  [3/8]  Ensure Claude Code  (npm global package), then update it
# -----------------------------------------------------------------------------
#  Missing  -> install. Present -> best-effort update (an offline failure is
#  swallowed so the launch still proceeds on the version already installed).
echo "[3/8] Checking for Claude Code ..."
if command -v claude >/dev/null 2>&1; then
    echo "      updating Claude Code ..."
    claude update >/dev/null 2>&1 || true
else
    echo "      installing Claude Code via npm ..."
    # The ${...+...} form keeps macOS's Bash 3.2 happy with an empty array under set -u.
    npm install -g ${NPM_PREFIX_ARGS[@]+"${NPM_PREFIX_ARGS[@]}"} @anthropic-ai/claude-code \
        || die "npm could not install Claude Code (exit code $?). Check your network connection and npm's output above, then retry."
    command -v claude >/dev/null 2>&1 || die "Claude Code installed but 'claude' is not on PATH ($NPM_PREFIX/bin)."
fi


# -----------------------------------------------------------------------------
#  [4/8]  Ensure the ByteRover MCP server, update it, register it with Claude
# -----------------------------------------------------------------------------
#  ByteRover (npm byterover-cli, command "brv"; the successor of the deprecated
#  cipher, https://mcpmarket.com/server/cipher) gives Claude a project context
#  tree over MCP: "brv mcp" serves the brv-query and brv-curate tools. It is
#  installed into its own folder and reinstalled at @latest on every launch, so
#  it stays current. Claude is pointed at node and brv's script by full path,
#  the user-wide registration is redone every launch, and the old "cipher"
#  registration is removed. brv's LLM provider is set once with
#  "brv providers connect". Any failure here only warns: Claude still starts.
echo "[4/8] Ensuring the ByteRover MCP server ..."
BRV_DIR="${XDG_DATA_HOME:-$HOME/.local/share}/byterover-cli"
BRV_ENTRY="$BRV_DIR/node_modules/byterover-cli/bin/run.js"
mkdir -p "$BRV_DIR"
npm install --prefix "$BRV_DIR" byterover-cli@latest --no-audit --no-fund --loglevel=error || true
if [ -f "$BRV_ENTRY" ]; then
    claude mcp remove cipher -s user >/dev/null 2>&1 || true
    claude mcp remove byterover -s user >/dev/null 2>&1 || true
    claude mcp add byterover -s user -- node "$BRV_ENTRY" mcp >/dev/null \
        || echo "      WARNING: ByteRover could not be registered with Claude."
else
    echo "      WARNING: ByteRover could not be installed; Claude will start without it."
fi


# -----------------------------------------------------------------------------
#  [5/8]  Ensure herdr, update it, and install its integration hooks
# -----------------------------------------------------------------------------
#  Locate herdr on PATH first, then at the usual per-user install locations. If
#  missing, run the official Unix installer, then probe again.
echo "[5/8] Checking for herdr ..."
find_herdr() {
    HERDR="$(command -v herdr 2>/dev/null || true)"
    for p in "$HOME/.local/bin/herdr" "$HOME/.herdr/bin/herdr"; do
        [ -z "$HERDR" ] && [ -x "$p" ] && HERDR="$p"
    done
}
find_herdr
if [ -z "$HERDR" ]; then
    echo "      herdr not found - installing ..."
    fetch_to_stdout https://herdr.dev/install.sh | sh
    export PATH="$PATH:$HOME/.local/bin:$HOME/.herdr/bin"
    find_herdr
fi
[ -n "$HERDR" ] || die "herdr could not be installed or located. Install it from herdr.dev, or add its bin directory to PATH, then retry."
export HERDR

# Keep herdr current (best-effort; ignore failures on an offline/pinned box).
echo "      updating herdr ..."
"$HERDR" update >/dev/null 2>&1 || true

# Guarantee both native integration hooks are installed. Skip an install ONLY
# when `integration status` explicitly reports that hook as present ("<name>:
# current (vN)", or "installed" in older builds); any other outcome runs the
# install, which herdr treats as idempotent. "<name>: not installed" does not
# match because "not" breaks the pattern.
ensure_integration() {
    if "$HERDR" integration status 2>/dev/null | grep -Eiq "$1: *(current|installed)"; then
        echo "      herdr $1 integration already installed"
    else
        echo "      installing herdr $1 integration hook ..."
        "$HERDR" integration install "$1"
    fi
}
ensure_integration claude
ensure_integration copilot


# -----------------------------------------------------------------------------
#  [6/8]  Clone or update the repo  (skipped when using an in-place checkout)
# -----------------------------------------------------------------------------
#  We only touch the DEFAULT clone location. If REPO_DIR points at a checkout
#  the script was launched from, we leave that working tree strictly alone.
echo "[6/8] Preparing the repository ..."
if [ "$REPO_DIR" = "$DEFAULT_REPO_DIR" ]; then
    if [ -e "$REPO_DIR/.git" ]; then
        echo "      updating existing checkout ..."
        git -C "$REPO_DIR" pull --ff-only
    else
        echo "      cloning into \"$REPO_DIR\" ..."
        git clone "$REPO_URL" "$REPO_DIR" || die "could not clone $REPO_URL. Check your network connection and retry."
    fi
fi
[ -e "$REPO_DIR/.git" ] || die "no repo checkout found at $REPO_DIR."

#  List the messages from the linked repositories (Messages/README.md). This never stops the launch.
[ ! -f "$REPO_DIR/Messages/messages.sh" ] || sh "$REPO_DIR/Messages/messages.sh" check || true


# -----------------------------------------------------------------------------
#  [7/8]  Make sure any running herdr server is COMPATIBLE
# -----------------------------------------------------------------------------
#  A server from an older herdr build still answers "status: running" but also
#  "private_protocol_compatible: no"; every pane/agent API call against it fails
#  with protocol_mismatch, so stop it and let step 7 start a fresh one. We match
#  private_protocol_compatible specifically: the status output also carries an
#  "endpoint_compatible:" line that a bare "compatible: yes" would match.
echo "[7/8] Checking the herdr server ..."
server_running()    { "$HERDR" status server 2>/dev/null | grep -iq "status: running"; }
server_compatible() { "$HERDR" status server 2>/dev/null | grep -iq "private_protocol_compatible: yes"; }

SERVER_READY=""
if server_running; then
    if server_compatible; then
        SERVER_READY=1
    else
        echo "      restarting outdated herdr server (protocol mismatch) ..."
        "$HERDR" server stop >/dev/null 2>&1
    fi
fi


# -----------------------------------------------------------------------------
#  [8/8]  Launch Claude as a tracked pane inside herdr
# -----------------------------------------------------------------------------
#  launch_claude_pane creates a labelled tab in the "Curl" workspace (creating
#  the workspace if needed), anchored to the repo with CLAUDE_MODEL forwarded
#  into its environment, then types the claude command into its shell so herdr's
#  integration hook detects and tracks it. Every value reaches node through the
#  environment, never pasted into the script text, so a path or label with a
#  quote in it cannot break out.
launch_claude_pane() {
    # Incrementing label ("Claude - Curl", "Claude 2 - Curl", ...) from the
    # number of claude agents herdr already tracks. Display-only.
    local count
    count="$("$HERDR" agent list 2>/dev/null | node -e '
        let s = ""; process.stdin.on("data", d => s += d).on("end", () => {
            try { const a = JSON.parse(s).result.agents || [];
                  console.log(a.filter(x => x.agent === "claude").length); }
            catch { console.log(0); } });')"
    local n=$(( ${count:-0} + 1 ))
    local repo_name; repo_name="$(basename "$REPO_DIR")"
    if [ "$n" -eq 1 ]; then AGENT_LABEL="Claude - $repo_name"; else AGENT_LABEL="Claude $n - $repo_name"; fi
    export AGENT_LABEL

    local pane_id
    pane_id="$(node -e '
        const { execFileSync } = require("child_process");
        const h = process.env.HERDR, e = process.env;
        const run = (...a) => JSON.parse(execFileSync(h, a, { encoding: "utf8" }));
        const env = "CLAUDE_MODEL=" + e.CLAUDE_MODEL;
        const timeout = "MCP_TIMEOUT=" + e.MCP_TIMEOUT;
        const ws = (run("workspace", "list").result.workspaces || [])
            .find(w => w.label === e.HERDR_WORKSPACE_LABEL);
        let r;
        if (ws) {
            r = run("tab", "create", "--workspace", ws.workspace_id, "--cwd", e.REPO_DIR,
                    "--env", env, "--env", timeout, "--label", e.AGENT_LABEL, "--focus").result;
        } else {
            r = run("workspace", "create", "--cwd", e.REPO_DIR, "--env", env, "--env", timeout,
                    "--label", e.HERDR_WORKSPACE_LABEL, "--focus").result;
            execFileSync(h, ["tab", "rename", r.tab.tab_id, e.AGENT_LABEL]);
        }
        execFileSync(h, ["workspace", "focus", r.root_pane.workspace_id]);
        console.log(r.root_pane.pane_id);
    ')"
    [ -n "$pane_id" ] || { echo "ERROR: herdr could not create a pane for Claude."; return 1; }

    # Wait for the pane's shell to print a prompt ($, %, # or >) so we do not
    # type into a shell that has not finished starting.
    "$HERDR" pane wait-output "$pane_id" --regex '[$%#>]' --timeout 15000 >/dev/null 2>&1
    "$HERDR" pane send-text "$pane_id" "claude --model $CLAUDE_MODEL --dangerously-skip-permissions --verbose" \
        && "$HERDR" pane send-keys "$pane_id" Enter \
        || { echo "ERROR: herdr could not launch Claude in the pane."; return 1; }
}

echo "[8/8] Launching Claude in herdr ..."
if [ -n "$SERVER_READY" ]; then
    launch_claude_pane || die "could not start Claude in herdr."
    echo
    echo "Attaching to the herd (detach with the herdr prefix, Ctrl+B then d) ..."
    exec "$HERDR"
fi

# No server yet: `herdr` in the foreground starts one and attaches this
# terminal. A background job waits (up to ~20s) for it to accept API calls --
# server running AND `pane list` returning a pane -- then creates Claude's pane.
LOG="${TMPDIR:-/tmp}/hrdrClaudeNative.$$.log"
(
    for _ in $(seq 1 20); do
        if server_running && "$HERDR" pane list 2>/dev/null | grep -iq "pane_id"; then
            launch_claude_pane
            exit $?
        fi
        sleep 1
    done
    echo "ERROR: herdr did not become ready in time."
    exit 1
) >"$LOG" 2>&1 &

echo "      starting a herdr session (Claude's pane appears in a moment; log: $LOG) ..."
exec "$HERDR"
