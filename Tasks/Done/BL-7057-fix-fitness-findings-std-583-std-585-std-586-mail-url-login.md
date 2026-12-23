---
id: BL-7057
title: Fix fitness findings STD-583, STD-585, STD-586: mail URL login options, empty IMAP UID, and --crlf upload of an empty file
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSaslAuthentication.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapLoginOptions.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3LoginOptions.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapAppend.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapUrlPath.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-23
---
# BL-7057 — Fix fitness findings STD-583, STD-585, STD-586: mail URL login options, empty IMAP UID, and --crlf upload of an empty file

## Goal

Findings STD-583, STD-585, STD-586 from the outside fitness review of 2026-12-21T1902 no longer reproduce. They are one task because each is a small, Low difference in a related area (Stewart, 2026-12-10: merge the Low findings into clusters).

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### STD-583: URL login options are not percent-decoded

- **Confidence:** Confirmed.
- **Severity:** Low. **Area:** SMTP/IMAP/POP3 URLs. **Platform:** Windows, Linux.
- **Repro:** `curl "pop3://user;AUTH=%2A:pw@127.0.0.1:P/1"`. The same form for `imap://` and `smtp://`.
- **Expected:** the option is read as `AUTH=*`; exit 0.
- **Actual:** `curl: (3) URL using bad/illegal format or missing URL`. Unencoded options work.
- **Source:** where the URL's user info is split into user and options, before `SmtpSaslAuthentication`, `ImapLoginOptions` and `Pop3LoginOptions`.
- **Acceptance check:** the repro exits 0.

### STD-585: IMAP `--crlf` upload of an empty file fails

- **Confidence:** Confirmed.
- **Severity:** Low. **Platform:** Windows, Linux.
- **Repro:** `curl --crlf -T empty.txt imap://u:p@127.0.0.1:P/INBOX`
- **Expected:** `APPEND INBOX (\Seen) {0}`, exit 0.
- **Actual:** `curl: (25) Cannot APPEND with CRLF conversion making size unknown`. Non-empty files match curl.
- **Source:** `ImapAppend.cs`.
- **Acceptance check:** exit 0 with `{0}` on the wire.

### STD-586: an empty IMAP `;UID=` or `;MAILINDEX=` sends an invalid FETCH

- **Confidence:** Confirmed.
- **Severity:** Low. **Platform:** Windows, Linux.
- **Repro:** `curl "imap://u:p@127.0.0.1:P/INBOX/;UID="`, and with `;MAILINDEX=`.
- **Expected:** the empty value is ignored and `LIST "INBOX" *` is sent.
- **Actual:** `SELECT INBOX`, then `UID FETCH  BODY[]` (or `FETCH  BODY[]`) with no number.
- **Source:** `ImapUrlPath.cs`.
- **Acceptance check:** the repro sends LIST.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-583's acceptance check holds on the platforms it names.
- [x] STD-585's acceptance check holds on the platforms it names.
- [x] STD-586's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Commit: "fix(mail): BL-7057 ...". Cause: the handlers read CurlUrl.Options still percent-encoded (now CurlUrl.DecodedOptions); ImapUrlPath stored an empty value; ImapAppend refused --crlf whatever the size. No ADR: each is curl 8.24.0's measured behaviour; its empty-parameter-followed-by-another quirk is in Documentation/Known-Upstream-Curl-Defects.md. Measure-CodeQuality on IMAP, POP3 and SMTP: 100/100; the two IMAP methods over complexity were split and re-read from Imap.UnitTests coverage (at most 8).

## Log

- 2026-12-21: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: ca17988e 00200d05 28876f58 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51282949280 passed on Windows, Linux and quality; macOS tests are skipped
