---
id: BL-7530
title: Start --proto-redir from curl's redirect protocols, not from every protocol
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineProtocolSet.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineOptionTable.cs, CommandLine/Cli/Curl.Cli.UnitTests]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7530 — Start --proto-redir from curl's redirect protocols, not from every protocol

## Goal

--proto-redir with a `+` or `-` item changes curl's default redirect protocols (http, https, ftp, ftps), as curl 8.24.0 does, and not every protocol.

## Context

Found in BL-7503 (2026-12-27) with `--libcurl -`: for `--proto-redir -ftp` curl 8.24.0 writes `CURLOPT_REDIR_PROTOCOLS_STR, "ftps,http,https"`, and Curl writes every other protocol, scp and file among them, so `-L` may follow a redirect curl refuses (read from the code, redirect not measured). `CommandLineProtocolSet.Read` starts both options from the same set.

## Acceptance criteria

- [x] `--proto-redir -ftp`, `+scp` and `-all,+http` allow what curl 8.24.0 allows, measured.
- [x] A redirect to a protocol outside that set is refused with curl's exit code and message.
- [x] A focused unit test in `Curl.Cli.UnitTests` pins it.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- **Measured 2026-12-28, serious on Windows and Linux.** A server's 302 to `file://` of a temporary file, with `-L --proto-redir -ftp`, made Curl print the file (exit 0); `scp://127.0.0.1:1` was connected to (exit 7). curl 8.24.0 prints `curl: (1) Protocol "file" is disabled (in redirect)` (or `"scp"`) and exits 1. `+scp` and `=http` then `-ftp` opened `file://` in Curl too. Without the option, with `=...` or `-all,+http`, and with `--proto =http` beside it, both refused.
- **Forms affected:** every `--proto-redir` value that did not start by clearing the set (`=name` or `-all`): a bare name (`http,https`, the likeliest to be written), `+name`, `-name`, several occurrences, and the same in a `-K` file or .curlrc, which the same parser reads. The bare-name case on the old build is read from the code (the same path as `+scp`), not measured.
- After the fix the redirect table is identical to curl 8.24.0 on Windows and Linux. `--proto` still has to allow the target too, in both.
- `all` in `--proto-redir` is curl's schemes only; an extension scheme must be named (ADR-2013). The OCI extension follows its own redirects through `AllowsRedirectTo`, so it was right already; the other extensions leave the redirect to the engine or refuse it.
- Libcurl and Curl.Api defaults were right. `CURLOPT_REDIR_PROTOCOLS_STR` / `_PROTOCOLS_STR` `all` (and `CURLPROTO_ALL` bits) allowed nothing; fixed in `ManagedEasyTransfer.ProtocolSetOf`.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: dfae3dcf c24d14f5 4063e1ab c271975f 5b435bc9.
- 2026-12-28: Doing -> Done. CI run 52275833787 passed
