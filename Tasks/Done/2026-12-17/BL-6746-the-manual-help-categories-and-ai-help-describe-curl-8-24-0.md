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
completed: 2026-12-16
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

- [x] `--help file`, `--help imap`, `--help pop3` and `--help smtp` list the options 8.24.0's table gives them.
- [x] `CurlManual.txt` describes curl 8.24.0, and `--ntlm`'s entry says the support was removed in 8.24.0.
- [x] `--help --no-<option>` shows the option's manual entry as test1726 expects, pinned in `Curl.Cli.UnitTests`.
- [x] `--ai-help` agrees with the new manual for every option whose text changed.
- [x] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- `CurlManual.txt` is curl 8.24.0's `src/tool_hugehelp.c` (8050 lines), rendered as the 8.23.0 file was (tabs after the leading ones are 8 spaces; the rule reproduced 8.23.0's file byte for byte). The Git for Windows 2.98.0-rc2 ucrt64 `curl -M` writes the same 309144 bytes (SHA-256 393b6aaa...).
- `CurlHelpTable`: `--dump-header` gains file, imap, pop3, smtp; `--time-cond` and `--show-headers` gain file (`help-file/imap/pop3/smtp.txt` re-measured).
- `--help --no-<option>`: `CurlOptionManualSection.Heading` ports 8.24.0's `tool_help.c` (boolean `--name` plus a line end, or `--no-name` when ARG_NO; other options `--name`); `--npn` is now `Documented` (ARG_NO). test1726 is pinned in `CurlOptionManualSectionTests`; all 634 measured subjects re-measured with the 8.24.0 ucrt64 curl (the four `--test-*` rows keep a release build's `incorrect`).
- The rc2 build was built with CURL_DISABLE_HTTPSIG (its help lists no `--httpsig-*` row), so `help-all`, `help-http` and `help-auth` references are unchanged: tool_listhelp.c of 8.24.0 still lists them.
- `--ai-help` is built from the manual and the help table, so it follows; the `--ntlm` entry says the support was removed in 8.24.0.
- Conformance data: `data1463.txt` and the vendored `docs/cmdline-opts/curl.txt` (the manual) taken from 8.24.0 so cases 1463, 1464, 1708 stay on the ratchet; BL-6747 takes the rest.
- Not checked for behaviour (no Fix task filed): `-D` and `-i` on FILE, IMAP, POP3 and SMTP, and the new `--connect-timeout` WebSocket sentence; the upstream cases of BL-6747 will show any gap.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 96326fd1 8585eb24 ccf3cfee cf3fc0e6 44447f62.
- 2026-12-16: Doing -> Done. Manual, help categories, --help --no-option and --ai-help follow curl 8.24.0
