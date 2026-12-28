---
id: BL-7465
title: Fix fitness finding STD-628: --digest, --ntlm and --negotiate still send the password with AUTH PLAIN on mail
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/SaslMechanismPreference.cs, Security/Authentication/Curl.Authentication.UnitLibrary/SaslMechanismRanking.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7465 — Fix fitness finding STD-628: --digest, --ntlm and --negotiate still send the password with AUTH PLAIN on mail

## Goal

STD-628 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### STD-628 [High] (new): --digest, --ntlm and --negotiate do not restrict SASL on mail protocols; the port sends the password with AUTH PLAIN where curl refuses

- Confidence: Confirmed
- Protocol/area: pop3, smtp, imap; SASL mechanism choice (Windows and Linux)
- Repro: a POP3 server that offers only `SASL PLAIN LOGIN` (CAPA reply `+OK`, `SASL PLAIN LOGIN`, `.`), answers `AUTH PLAIN` with `+ `, accepts any response with `+OK` and serves RETR. Then `curl -sS --digest -u u:p pop3://127.0.0.1:P/1`; also `--negotiate`, `--ntlm`; also `smtp://127.0.0.1:P/h --mail-from a@b --mail-rcpt c@d -T mail.txt` and `imap://127.0.0.1:P/INBOX/;UID=1` against servers offering `AUTH PLAIN LOGIN`.
- Expected (curl 8.24.0; Git curl 8.22 for --ntlm): no AUTH command is sent, `curl: (67) Login denied` (`-v`: `SASL: no auth mechanism offered could be selected`), exit 67. These options limit SASL to DIGEST-MD5, GSSAPI and NTLM. With more mechanisms offered and `--negotiate`, curl tries only GSSAPI; the port picks DIGEST-MD5.
- Actual: the port sends `AUTH PLAIN` then `AHUAcA==` (the password, base64 only), transfers the data and exits 0, no message.
- Impact: a user who asks for a non-cleartext method sends the password in the clear to any server that advertises PLAIN.
- Likely location: the SASL mechanism selection in the Pop3/Smtp/Imap handlers; the HTTP auth options are not passed to it.
- Acceptance check: each repro exits 67 and the server log shows no AUTH command.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-628's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- 2026-12-27: reproduced on the current branch, then fixed (ADR-2005). Cause: the mail handlers never read the auth schemes,
  so they ran on curl's default mechanism set whatever `--digest`, `--ntlm` or `--negotiate` said.
- Measured curl 8.24.0 (official Windows build, and `i81b4u/byo-curl` on Linux) over 1696 cases on loopback: no option,
  each of `--basic`, `--digest`, `--ntlm`, `--negotiate`, `--anyauth`, every ordered pair, `--oauth2-bearer` with each,
  and `--login-options AUTH=...`, against PLAIN LOGIN, PLAIN with DIGEST-MD5 or CRAM-MD5, GSSAPI, NTLM, XOAUTH2, all
  of them, and no SASL (POP3 USER/PASS and APOP, IMAP LOGIN and LOGINDISABLED). The NTLM column is Git for Windows'
  curl 8.21.0, the official build having none. Linux differs only where GSSAPI is offered to a `user@domain` name.
- Rules: see ADR-2005. The native Curl (win-x64) repeated the matrix: no row sends the password where the reference
  does not, and every row without NTLM in it matches. Left different: NTLM, which Curl has no SASL mechanism for.
- Routes: `.curlrc` and libcurl/API options reach the same auth schemes; LDAP already mapped them and is unchanged.
- Pinned by `CurlCompositionSaslAuthOptionTests` (bytes sent) and an `*AuthSchemeTests` class in each fixed library.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: c067249b 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: pushed as 83b49e44f3 and 2345e37c22. GitHub lane run 52194786503: build and fast tests passed on Windows and Linux; its
  final gates job was cancelled at its time limit, so the gates were scored from that run's shard coverage and local runs.
- 2026-12-27: Doing -> Done. CI run 52211066811 passed
