---
id: BL-7021
title: Fix fitness finding STD-548: a CRAM-MD5 challenge of `=` is answered as an empty challenge instead of cancelled
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSaslAuthentication.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapAuthentication.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3Login.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7021 — Fix fitness finding STD-548: a CRAM-MD5 challenge of `=` is answered as an empty challenge instead of cancelled

## Goal

Finding STD-548 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-548: a CRAM-MD5 challenge of `=` is answered as an empty challenge instead of cancelled

- **Confidence:** Confirmed.
- **Severity:** Medium. **Area:** SASL, SMTP/IMAP/POP3. **Platform:** Windows, Linux.
- **Server:** a mock offering CRAM-MD5 that sends `334 =` (IMAP and POP3: `+ =`) as the challenge.
- **Repro:** `curl -v -u user:pw --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:P/h`; `curl -v pop3://user:pw@127.0.0.1:P/1`; `curl -v "imap://user:pw@127.0.0.1:P/INBOX/;UID=1"`.
- **Expected:** curl sends `*`. SMTP then ends `(67) Authentication cancelled`, or uses the next mechanism (PLAIN) if offered. POP3 goes on to USER/PASS and IMAP to LOGIN.
- **Actual:** it sends `dXNlciA4MGZl...`, the HMAC of an empty challenge, a fixed value that can be attacked offline. If the server rejects it, the port ends with `(67) Login denied` where curl falls back to PLAIN and exits 0.
- **Source:** the challenge decoding in `SmtpSaslAuthentication.cs`, `ImapAuthentication.cs` and `Pop3Login.cs`, which treats text starting with `=` as empty.
- **Acceptance check:** `*` goes on the wire and nothing else. With PLAIN also offered on SMTP, exit 0.
- `mail.txt` is any small message.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-548's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: Done. Cause: all three handlers read any non-base64 text starting `=` as an empty challenge. curl 8.23.0 (measured, SMTP) and 8.24.0 (`get_server_message`, read) read only empty text so; `=` cancels with `*`. Fixed; the tests that pinned the old reading were corrected (ADR-1733).

- 2026-12-22 recheck on curl 8.24.0: SMTP, POP3 and IMAP, with CRAM-MD5 alone and CRAM-MD5 PLAIN, challenges `=`, `=!!`, `!!!` and empty (24 cases): Curl at 4ce5667b50 matches curl 8.24.0 in bytes sent, exit code, stdout and stderr (`-sS`). No change.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: dc327cf7 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
