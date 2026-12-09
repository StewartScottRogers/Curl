---
id: BL-6556
title: Re-fix fitness finding STD-343: Windows -v on the --cacert revocation path prints the close_notify line after the body
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd343Tests.cs]
requirement: none
created: 2026-12-09
completed:
---
# BL-6556 — Re-fix fitness finding STD-343: Windows -v on the --cacert revocation path prints the close_notify line after the body

## Goal

STD-343 from the outside fitness review of 2026-12-08T2149 still reproduces only in part: an earlier task fixed the rest, and only what the finding's Status line says is left is to be fixed: Windows -v on the --cacert revocation path prints the close_notify line after the body. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-343`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Already partly worked by an earlier task: search `Tasks/Done` for `STD-343` and read its Notes before starting; do not redo what it fixed.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 runs) · **Area:** `-v` diagnostics, Windows build
- **Status:** the close_notify lines now appear on TLS 1.2, with `-k` and with `--ssl-no-revoke`. Only the `--cacert` revocation path still differs.
- **Server:** `openssl s_server -quiet -www -tls1_2 -accept 127.0.0.1:41302 -cert ok.pem -key leaf.key -cert_chain intOK.pem` (leaf with a reachable empty CRL); a TLS 1.3 server shows the same.
- **Repro:** `curl -sv -o NUL --cacert root.pem https://localhost:41302/`
- **Expected (System32 curl 8.23.0):** `* schannel: server close notification received (close_notify)` comes right after `* Request completely sent off` and before `< HTTP/1.0 200 ok`; later come `* schannel: server indicated shutdown in a prior call` and `{ [0 bytes data]`.
- **Actual (.NET):** the close_notify line comes after `{ [4534 bytes data]`, just before "server indicated shutdown". With `-k` or `--ssl-no-revoke` the order matches.
- **Likely location:** the hand-built TLS read path (`HandBuiltTlsProvider`): it logs close_notify when the application reads past the body, not when the record carrying it is decrypted.
- **Acceptance check:** in the repro's `-v`, the close_notify line sits between `Request completely sent off` and `< HTTP/1.0 200 ok`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] in the repro's `-v`, the close_notify line sits between `Request completely sent off` and `< HTTP/1.0 200 ok`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd343Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-09: Created.
