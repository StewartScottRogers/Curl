#!/usr/bin/env bash
# Linux and macOS twin of RunClaude.cmd.
# Always run the best available coding model. "opus" is a moving alias that Claude
# Code resolves to the newest Opus release at launch, so this file does not go stale
# when a newer model ships. Honour CLAUDE_MODEL if the caller set one (e.g.
# hrdrClaudeNative.sh forwards it into the herdr pane), which allows pinning an exact
# id such as claude-opus-5-5 or claude-sonnet-5.
cd "$(dirname "${BASH_SOURCE[0]}")" || exit 1

# Pull this repository's changes first (Messages/README.md), then start this file again, because the pull may
# have replaced it. This never stops the launch.
if [ -z "${MESSAGES_PULLED:-}" ] && [ -f Messages/messages.sh ] && command -v git >/dev/null 2>&1; then
    sh Messages/messages.sh pull || true
    MESSAGES_PULLED=1 exec bash "./$(basename "${BASH_SOURCE[0]}")" "$@"
fi
unset MESSAGES_PULLED
# List the messages from the linked repositories (Messages/README.md). This never stops the launch.
[ ! -f Messages/messages.sh ] || sh Messages/messages.sh check || true
exec claude --model "${CLAUDE_MODEL:-opus}" --dangerously-skip-permissions --verbose
