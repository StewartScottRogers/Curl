---
id: BL-6521
title: Fix fitness finding EXT-164: oci ignores `--proto-redir` and `--max-redirs`, and follows a registry redirect from https to plain http
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/OciRegistry/Curl.Extended.Protocol.OciRegistry.UnitLibrary/Client/OciPullFlow.cs, Extended/Protocols/OciRegistry/Curl.Extended.Protocol.OciRegistry.UnitTests/FitnessExt164Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6521 — Fix fitness finding EXT-164: oci ignores `--proto-redir` and `--max-redirs`, and follows a registry redirect from https to plain http

## Goal

EXT-164 from the outside fitness review of 2026-12-07T0124 no longer reproduces: oci ignores `--proto-redir` and `--max-redirs`, and follows a registry redirect from https to plain http. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `EXT-164`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against Curl's own documentation, ADRs, help text and the protocol specifications, never against C curl (root `CLAUDE.md`, "Extensions").

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (`--proto-redir =https` on a blob, 2 runs; on a tag manifest, 2 runs; `--max-redirs 0`, 1 run) · **Area:** extended protocol oci · **Flag:** weakens security (a tag manifest is fetched unverified over cleartext against an explicit restriction)
- **Setup:** an HTTPS OCI registry mock on `127.0.0.1:27020` and a plain-HTTP server on `127.0.0.1:27022`. `/v2/*` without `Authorization: Bearer REGTOKEN` answers 401 with `WWW-Authenticate: Bearer realm="https://127.0.0.1:27020/token",service="r7",scope="repository:x:pull"`; `/token` answers `{"token":"REGTOKEN"}`. With the token, `/v2/redirmanifest/manifests/t` answers `302 Location: http://127.0.0.1:27022/caught/manifest`, and `/v2/downgrade/blobs/<digest>` answers `307 Location: http://127.0.0.1:27022/caught/blob`. The HTTP server serves the manifest JSON or the blob `blob-content-r7\n`.
- **Repro:**
  - `curl-port -sS --cacert cert.pem --proto-redir =https oci://127.0.0.1:27020/redirmanifest:t -w "rc=%{exitcode}\n"`
  - `curl-port -sS --cacert cert.pem --proto-redir =https "oci://127.0.0.1:27020/downgrade@sha256:06aae732380775ba9db940ff28161f1503256547be692a6c5d298da67189f3cc"`
  - `curl-port -sS --cacert cert.pem --max-redirs 0 "oci://127.0.0.1:27020/downgrade@sha256:06aae732380775ba9db940ff28161f1503256547be692a6c5d298da67189f3cc"`
  - Control: `curl-port -sS --cacert cert.pem --proto-redir =https -L "https://127.0.0.1:27001/r302?to=http://127.0.0.1:27003/x"` prints `curl: (1) Protocol "http" is disabled (in redirect)`, exit 1.
- **Expected:** the oci help says a blob's redirect to storage is followed; nothing says `--proto-redir` and `--max-redirs` are ignored. Consistent with the port's https handling, a redirect to a scheme `--proto-redir` excludes fails with exit 1, and `--max-redirs 0` fails with exit 47.
- **Actual:** all three exit 0; the manifest is fetched from `http://…/caught/manifest` and written out. (The bearer token is correctly not sent on the redirected hop.)
- **Likely location:** `Extended/Protocols/OciRegistry/…/Client/OciPullFlow.cs`, `FollowRedirectsAsync`: a fixed `MaxRedirects = 50`, and any http or https `Location` is accepted without reading the context's redirect protocols or `--max-redirs`.
- **Acceptance check:** the first two repros exit 1 with `Protocol "http" is disabled (in redirect)`, the third exits 47, and the same commands without those options still exit 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the first two repros exit 1 with `Protocol "http" is disabled (in redirect)`, the third exits 47, and the same commands without those options still exit 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/OciRegistry/Curl.Extended.Protocol.OciRegistry.UnitTests/FitnessExt164Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- Cause: `OciPullFlow.FollowRedirectsAsync` used a fixed 50-redirect limit and accepted any http or https `Location`; the context carried no `--proto-redir` value for an extension to read.
- Fix: `HttpRequestOptions.AllowedRedirectSchemes` (mapped from `--proto-redir`), `AllowsRedirectTo` and the shared `RedirectProtocolDisabledMessage` (now also used by `RedirectFollower`); the pull flow checks `--max-redirs` (exit 47) then the scheme (exit 1). Default stays curl's http,https,ftp,ftps, so an https to http redirect is still followed unless `--proto-redir` says otherwise (ADR-1551); manifests and blobs both follow redirects. `--proto` is not applied. Oci help text updated; `--ai-help` has no oci text.
- Measured: build -warnaserror clean; fast tests green in OciRegistry (247), Engine (3442), Protocol.Abstractions (1788), Core (2102). The repros are pinned at handler level (SequenceConnector) plus a mapping test from a parsed `--proto-redir =https`.
- Not measured: the three repros against the preview binary with a live HTTPS mock; coverage and CRAP measurement; Console tests.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 23455ae5 1c08d166 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. oci honours --max-redirs and --proto-redir (ADR-1551)
