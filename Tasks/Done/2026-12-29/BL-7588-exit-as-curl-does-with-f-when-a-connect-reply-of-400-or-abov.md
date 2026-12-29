---
id: BL-7588
title: Exit as curl does with -f when a CONNECT reply of 400 or above is broken or cut short
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests, Original/Protocols/Dict/Curl.Original.Protocol.Dict.UnitLibrary, Original/Protocols/Dict/Curl.Original.Protocol.Dict.UnitTests, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests, Original/Protocols/Gopher/Curl.Original.Protocol.Gopher.UnitLibrary, Original/Protocols/Gopher/Curl.Original.Protocol.Gopher.UnitTests, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests, Original/Protocols/Mqtt/Curl.Original.Protocol.Mqtt.UnitLibrary, Original/Protocols/Mqtt/Curl.Original.Protocol.Mqtt.UnitTests, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitTests, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests, Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitLibrary, Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests, Original/Protocols/Telnet/Curl.Original.Protocol.Telnet.UnitLibrary, Original/Protocols/Telnet/Curl.Original.Protocol.Telnet.UnitTests, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests]
requirement: none
created: 2026-12-28
completed: 2026-12-29
---
# BL-7588 — Exit as curl does with -f when a CONNECT reply of 400 or above is broken or cut short

## Goal

With `-f`, Curl exits with curl's code when a proxy answers CONNECT with a status of 400 or above but the reply itself is broken or cut short.

## Context

Measured in BL-7581 against curl 8.24.0 on Windows and Linux: curl exits with the reply's own code (8, 43 or 56), Curl with 22. Seen over http, https, ftp and ws, for a 403 that is cut short or holds a NUL, a stray carriage return or a line without a colon, and for a 407 followed by a refused or cut reply. Each protocol handler makes the test itself (`ProxyConnectResponseCode >= 400`), so the fix belongs in one shared place.

## Acceptance criteria

- [x] Every reply named in Context, with `-f`, gives curl 8.24.0's exit code and error text; measured on Windows and Linux.
- [x] A whole CONNECT reply of 400 or above still gives exit 22 with `-f` where curl gives it.
- [x] No protocol handler decides this by itself any more, or Notes say why one must.
- [x] Unit tests in the changed libraries pin it.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed by session lane 3 on 2026-12-29 in 941002e01b, decided in ADR-2035.

- Cause: thirteen handlers each turned a failed connect carrying a status of 400 or above into exit 22 under `-f`, whether or not the reply had been read whole. `TcpConnector`'s tunnel failure now decides it alone, from `ConnectTarget.FailsOnHttpErrorStatus`; the handlers (Dict, Ftp, Gopher, Http, Imap, Ldap, Mqtt, Pop3, Rtsp, Smtp, Ssh, Telnet, Ws) only set that flag and pass the failure on. `ConnectResult.IsProxyAuthenticationProblem` had no reader left and is gone. The handler libraries are outside the task's first `touches` and were added.
- Measured with curl 8.24.0 on Windows (official build) and Linux (`i81b4u/byo-curl:8.24.0-2026121601`): BL-7581's 21 replies and 25 more, over `http`, `https`, `ftp`, `ws` and `imap` with `-f`, and over `http` without it and with `--fail-with-body`. Curl's exit code and error text equal curl's for every reply named in Context, on both platforms.
- Also right now, from the same cause: exit 28 when the answer to a 407 never comes before `-m`; exit 56 when a 407's own body is cut short or malformed; exit 94 on Windows for a Digest challenge without a nonce; and on Windows the SSPI failure's text with exit 22 for a refused `--proxy-negotiate`.
- `ftp` and `imap` skip a header line without a colon, so a 403 holding one is whole there and stays exit 22, as in curl.
- GitHub's whole CI run 52473521076 passed, quality gates included.

Differences left, all older than this task:

- `Content-Length: x` keeps the status 000 in `%{http_connect}`, and `%{num_headers}` differs as BL-7587 says. New for BL-7587: `imap` counts the lines in curl as `ftp` does, and Curl gives 0.
- Linux, `-f --proxy-digest` with a Digest challenge without a nonce: exit 22 in both; curl says `HTTP response code said error`, Curl `The requested URL returned error: 407`.
- Windows, `--proxy-negotiate` with a malformed token: the same lines under `-v`, the SSPI failure one line earlier.
- `--proxy-ntlm` could not be compared: neither reference build supports it.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 97a2819e 24b382cd 04c3567b 99424f2c c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52476708123 passed
