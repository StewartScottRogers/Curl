---
id: BL-7209
title: Re-check the 11 fitness findings on command line, files and URLs fixed since preview.30
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Documentation/Known-Upstream-Curl-Defects.md]
requirement: none
created: 2026-12-23
completed:
---
# BL-7209 — Re-check the 11 fitness findings on command line, files and URLs fixed since preview.30

## Goal

The 11 findings below no longer reproduce in a build of the current branch when the reviewer's own steps are run.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). The review tested `v0.4.0-preview.30`. Tasks closed since then fix these findings, but only a run of the reviewer's steps shows that nothing in them was missed: some say more than the finding the fix was written from. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

`P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The review's evidence for each:

| ID | Status in preview.30 | Evidence |
| --- | --- | --- |
| STD-493 | NOT FIXED | Linux; `-K d`, `-H @d`, `--proxy-header @d`, `--url @d` exit 26. The extra `Failed to open d` line remains. |
| STD-532 | NOT FIXED | both; Repro 1 prints `[3][0]`, exit 0, and the second request is sent. |
| STD-533 | NOT FIXED | both; Second request sends `s=old`, also after a delete. |
| STD-535 | NOT FIXED | Linux; Exit 23, no `d.1`. Windows equals curl. |
| STD-546 | NOT FIXED | both; `PUT /ipfs/<CID>` twice. |
| STD-547 | NOT FIXED | Both; Exit 2, no `-w`, second URL dropped. |
| STD-553 | NOT FIXED | both; Every row of the old table still differs. |
| STD-556 | NOT FIXED | both; Prints `1\n2` literally. |
| STD-557 | NOT FIXED | both; Body is raw FF FE. |
| STD-560 | NOT FIXED | both; Sends `Host: xn--xn---3ra.example`, exit 0. |
| STD-561 | NOT FIXED | Windows; `--netrc-file NUL` exits 2; `--xattr -o NUL` creates a real `NUL` file. |

The findings, verbatim:

### STD-493 [Medium] (NOT FIXED): Directories and unreadable files are refused as option files

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- Medium, Confirmed, option files, Linux.
- **Repro:** `mkdir d; curl -sS -K d U/`, and with `-H @d`, `--proxy-header @d`, `--url @d`. The same with `/proc/self/mem`.
- **Expected:** exit 0, request sent. **Actual:** exit 26, nothing sent.
- **Also:** `-d`, `--data-binary`, `--data-urlencode`, `--json`, `--url-query`, `-w` and `--variable` print an extra `curl: Failed to open d`.
- **Source:** `Hosts/Curl/Curl.Console/RecordingDataFileReader.cs` does not forward `OpensAsUnreadableDirectory`.
- **Acceptance:** the four repros exit 0, and the extra line is gone.

### STD-532 [Medium] (NOT FIXED): A URL whose query cannot be set no longer stops the run

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- Medium, Confirmed, command line, Windows and Linux.
- **Repro 1:** `curl -sS -G -d a "http://a b/" U/e -o x -o y -w "[%{exitcode}]"`. **Repro 2:** `curl -sS -T f "http://a b/" --next U/`
- **Expected:** no request to P, exit 3. Repro 1 prints `[3]`.
- **Actual:** the later request is sent, exit 0, `[3][0]`. With `-Z` the exit is 3, but the request is still sent.
- **Also:** `--url-query a` with `http://127.0.0.1:99999/` or `http://a.com:1a/`. For `foo://x y/` curl exits 1 and the port reports 3.
- **Source:** `Hosts/Curl/Curl.Console/CurlCommandRunner.UrlChecks.cs`.
- **Acceptance:** both exit 3, nothing sent, and `foo://x y/` exits 1.

### STD-533 [Medium] (NOT FIXED): `-b file` after `--next` replaces a live cookie

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- Medium, Confirmed, cookies, Windows and Linux.
- **Set-up:** `j` holds a cookie `s=old` for 127.0.0.1. `/a` answers `Set-Cookie: s=1; path=/`.
- **Repro:** `curl -sS -b j U/a -o o --next -sS -b j U/b`
- **Expected:** second request `Cookie: s=1`; none if `/a` deleted it. **Actual:** `s=old` in both cases.
- **Also:** `-c k2` in the second group then saves `old` to disk. A different file in the second group overwrites the live value too.
- **Source:** not located; the load of `-b` files per `--next` group.
- **Acceptance:** `s=1`, and nothing after a delete.

### STD-535 [Medium] (NOT FIXED): `--no-clobber` fails when the output name is a directory

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- Medium, Confirmed, output files, Linux only. Windows equals curl.
- **Repro:** `mkdir d; curl -sS --no-clobber -o d U/`
- **Expected:** exit 0, body in `d.1`. **Actual:** `curl: (23) client returned ERROR on write of N bytes`, exit 23.
- **Also:** `-O`, `-OJ`, `--output-dir`, and `-o d/` (curl saves `d/.1`).
- **Source:** `Hosts/Curl/Curl.Console/NoClobberFileName.cs`, `DeferredOutputFileStream.cs`.
- **Acceptance:** all forms save the numbered file with exit 0.

### STD-546 [Medium] (NOT FIXED): `-T` to the root of an ipfs or ipns URL drops the file name

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- Medium, Confirmed, ipfs, Windows and Linux.
- **Repro:** `curl -sS -T '{f,g}.txt' --ipfs-gateway U ipfs://<CID>/`
- **Expected:** `PUT /ipfs/<CID>/f.txt`, then `PUT /ipfs/<CID>/g.txt`. **Actual:** `PUT /ipfs/<CID>` twice, exit 0.
- **Also:** `ipfs://<CID>`, `ipfs://<CID>/#f`, `ipns://name`, and gateways with a base path.
- **Related, Low:** curl ignores `--compressed`, `-b`, `-c` and `--http1.0` on ipfs URLs. The port honours them.
- **Source:** `CurlCommandRunner.Ipfs.cs`, `IpfsGatewayRewriter.cs`, `UploadTransferUrl.cs`.
- **Acceptance:** the two expected PUT lines.

### STD-547 [Medium] (NOT FIXED): POP3 and SMTP command output to an uncreatable file drops the remaining URLs

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Medium. **Confidence:** Confirmed. **Platform:** Both.
- **Repro:** `curl -sS -o no/dir/f pop3://u:p@127.0.0.1:P/1 -o good pop3://u:p@127.0.0.1:P/1 -w "[%{exitcode}]"` with no folder `no/dir`; also `-Z`, a POP3 LIST, and `curl -sS --mail-rcpt x -o no/dir/f smtp://127.0.0.1:P/h`.
- **Expected:** `curl: (23) client returned ERROR on write of 10 bytes`, `[23][0]`, and `good` written.
- **Actual:** `curl: (2) Could not create the output file no/dir/f.`, exit 2, no `-w`, no `good`. IMAP, FTP and RTSP are correct.
- **Source:** `DeferredOutputFileStream.cs`, the POP3 handler, `SmtpCommandTransfer.cs`.
- **Acceptance check:** the repro prints `[23][0]` and `good` holds the message.

### STD-553 [Low] (NOT FIXED): Unreadable, locked and device files use the wrong upload framing

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- Low, Confirmed, `-F` and `-T`. Source: `MultipartFormBodyBuilder.cs`. Acceptance: each row matches curl.

| Platform | Command | curl | port |
|---|---|---|---|
| Linux | `chmod 000 n; curl -F a=@n U/` | `Content-Length`, exit 26 | chunked with `Expect`, exit 26 |
| Linux | `curl --http1.0 -F a=@n U/` | exit 26 | exit 25 |
| Linux | `curl -T /dev/null U/` | chunked with `Expect` | `Content-Length: 0` |
| Linux | `curl -F "a=@/proc/version;encoder=base64" U/` | empty part, valid form | cut-off base64, exit 0 |
| Windows | `-F a=@n`, `n` locked | form start sent, `read error getting mime data` | nothing sent, `Failed to open/read local data from file/application` |
| Windows | `curl -F a=@NUL U/` | chunked with `Expect` | `Content-Length: 204` |
| Windows | `curl --http1.0 -F a=@NUL U/` | exit 25 | exit 0 |

### STD-556 [Low] (NOT FIXED): `%header{name:all:separator}` separator is not unescaped

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- Low, Confirmed, `-w`, Windows and Linux. The server sends `X-M: 1` and `X-M: 2`.
- **Repro:** `curl -s -o o -w '%header{x-m:all:\n}' U/`
- **Expected:** `1`, newline, `2`. **Actual:** `1\n2`. `\t`, `\r` and `a\nb` have the same fault.
- **Source:** `CommandLine/Output/Curl.Output.UnitLibrary/WriteOutTemplateRenderer.cs`.
- **Acceptance:** the escapes are written as control characters.

### STD-557 [Low] (NOT FIXED): `{{x:json}}` leaves invalid UTF-8 bytes unescaped

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- Low, Confirmed, variables, Windows and Linux.
- **Repro:** `printf '\377\376' > f; curl -s --variable x@f --expand-data '{{x:json}}' U/`
- **Expected body:** `\u00ff\u00fe`. **Actual:** bytes FF FE. Cut-off sequences and UTF-8-encoded surrogates fail too.
- **Source:** `CommandLine/Cli/Curl.Cli.UnitLibrary/VariableFunctions.cs`, `JsonQuote`.
- **Acceptance:** the 12 ASCII characters.

### STD-560 [Low] (NOT FIXED): A non-ASCII label starting `xn--` is accepted

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- Low, Confirmed, IDN, Windows and Linux.
- **Repro:** `curl -sS -x U http://xn--ü.example/`
- **Expected:** `curl: (3) URL using bad/illegal format or missing URL`. **Actual:** exit 0, `Host: xn--xn---3ra.example`. Also `XN--ü`, `a.xn--ü`, `xn--é`.
- **Source:** not located; IDN host conversion.
- **Acceptance:** exit 3, nothing sent.

### STD-561 [Low] (NOT FIXED): Windows `NUL` is not treated as the null device by some options

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- Low, Confirmed, Windows.
- **Repro 1:** `curl -sS --netrc-file NUL U/` (also `--cacert NUL`, `nul:`, `\\.\NUL`, `d/NUL`). Expected: exit 0. Actual: exit 2, "does not exist".
- **Repro 2:** `curl -sS --xattr -o NUL U/`. Expected: no file. Actual: a file really named `NUL`.
- **Repro 3:** `curl -sS --create-dirs -o NUL/x/y U/` in an empty folder. Expected: exit 23, `Error creating directory NUL/x`. Actual: leaves an entry named `NUL`.
- **Repro 4:** `curl -sS --skip-existing -o nul: U/`. Expected: skipped. Actual: request sent.
- **Source:** `CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineParser.cs`, `PathExistsFollowingLinks` (repro 1).
- **Acceptance:** results as expected, and no `NUL` entry appears.

## Acceptance criteria

- [ ] Every finding above was run on each platform it names, and Notes gives its result.
- [ ] Every one that still reproduces, wholly or partly, has its own task with what was measured; the others are named as fixed with their task.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: cb9eb4b3 70d3b3cb.
