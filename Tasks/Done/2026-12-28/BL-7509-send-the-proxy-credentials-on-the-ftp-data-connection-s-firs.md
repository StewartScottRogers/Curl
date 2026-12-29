---
id: BL-7509
title: Send the proxy credentials on the FTP data connection's first CONNECT
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.HttpProxyTunnel.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7509 — Send the proxy credentials on the FTP data connection's first CONNECT

## Goal

FTP through an HTTP proxy that asks for credentials gets one 407, not one for each connection.

## Context

Found by session lane 6 on 2026-12-27 beside BL-7458, on Linux against curl 8.24.0 with `-p -x http://127.0.0.1:P -U a:b --proxy-anyauth
-D file`. After the control connection's CONNECT was answered 407 and then 200, curl sends the data connection's CONNECT with the credentials
at once. Curl sends it without them, gets a second 407 and asks again. So the `-D` file holds one more 407 head, and `%{size_header}` is 286
where curl's is 197. An HTTPS proxy behaves the same.

## Acceptance criteria

- [x] With an HTTP and an HTTPS proxy, the CONNECT requests the proxy receives and the `-D` file equal curl 8.24.0's.
- [x] A focused unit test pins that the data connection's first CONNECT carries the credentials.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- curl 8.24.0 on Windows and Linux: the data CONNECT carries the picked Basic or Digest (nc=2) credential at once; stale gets one retry; a new URL starts without. Curl compared on Windows; Linux curl orders Digest fields as OpenSSL builds do.
- Credentials go only to the proxy: they are set on the CONNECT request. Changed Abstractions, Engine and PoolingConnector beyond `touches`. An HTTP/2 proxy (--proxy-http2) does not keep the credential yet.
- Commit ac1a10f56b; CI run 52270308390 passed.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: e5362b2c f24ff61e 722cb6df c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52273131629 passed
