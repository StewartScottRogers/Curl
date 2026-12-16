---
id: BL-6746
title: The manual, --help categories and --ai-help describe curl 8.24.0's options
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6741, BL-6742]
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/CurlManual.txt, CommandLine/Cli/Curl.Cli.UnitLibrary/CurlHelpTable.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/CurlAiHelpText.cs, CommandLine/Cli/Curl.Cli.UnitTests]
requirement: none
created: 2026-12-16
completed:
---
# BL-6746 — The manual, --help categories and --ai-help describe curl 8.24.0's options


## Goal

`--manual`, `--help <category>` and `--ai-help` say what curl 8.24.0's say.

## Context

ADR-1641 step 3. Between the tarballs, `src/tool_listhelp.c` changes three rows' categories:

- `--dump-header` gains file, imap, pop3 and smtp
- `--time-cond` gains file
- a third row gains file: `--show-headers`, by `docs/cmdline-opts/show-headers.md`

These are the gap office's GF-0137. `docs/cmdline-opts/*.md` also changes text, and
`src/tool_help.c` now finds the manual entry of a negated option (`--help --no-npn`, test1726).
`--npn` now takes the `--no-` form as its listed one (`ARG_NO` in `src/tool_getparam.c`).

The manual is `CurlManual.txt`. Take its new text from the release tarball's `src/tool_hugehelp.c`, or
however the file's header or `git log` says it was made. A changed sentence often marks changed
behaviour, for example `-D` and `-i` on `FILE`, IMAP, POP3 and SMTP. Where Curl does not behave as
the new text says, file a `Fix` task and name it in Notes; do not widen this task.

## Acceptance criteria

- [ ] `--help file`, `--help imap`, `--help pop3` and `--help smtp` list the options 8.24.0's table gives them.
- [ ] `CurlManual.txt` describes curl 8.24.0, and `--ntlm`'s entry says the support was removed in 8.24.0.
- [ ] `--help --no-<option>` shows the option's manual entry as test1726 expects, pinned in `Curl.Cli.UnitTests`.
- [ ] `--ai-help` agrees with the new manual for every option whose text changed.
- [ ] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 96326fd1 8585eb24 ccf3cfee cf3fc0e6 44447f62.
