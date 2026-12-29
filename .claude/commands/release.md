---
description: Propose the next Semantic Versioning number and release notes from the commits, and push the tag once Stewart confirms.
---
Delegate to the `github-operator` subagent. Arguments: **$ARGUMENTS**

1. Orient, and find the last `v*` tag.
2. List the commits since that tag, grouped by Conventional Commit type.
3. Propose the next version: `feat` means minor, `fix` means patch, a `!` or
   `BREAKING CHANGE` means major. Show the arithmetic.
4. Propose the tag - `vX.Y.Z`, a full release that `release.yml` marks latest; a pre-release
   (`vX.Y.Z-preview.N`) only when Stewart asks for one (ADR-2041) - and the notes, grouped under Features / Fixes / Other.

The subagent stops there. **Wait for Stewart to confirm the version**, then push the tag yourself,
not through the subagent. `.github/workflows/release.yml` builds the tag, makes its GitHub release
and pushes its packages to nuget.org, which cannot be undone, so never tag without confirmation.
The one exception is the Surly patch release in `CLAUDE.md`'s "Git and GitHub".

End with the Did / Result / Needs you block.
