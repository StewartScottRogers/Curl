---
description: Show the state of the repository - branch, working tree, recent commits, and how it sits against the remote.
---
Run this yourself, in one shell call; do not delegate it. It changes nothing in the working tree:

`git fetch --prune --quiet; git status --short --branch; git log --oneline -5; git remote get-url origin`

Report, briefly:

1. The current branch, the branch it tracks, and how far ahead or behind it is.
2. Staged, unstaged and untracked files, grouped, with paths.
3. The last 5 commits, one line each.
4. Only if `origin` is not the repository named in `CLAUDE.md`, say so plainly.
