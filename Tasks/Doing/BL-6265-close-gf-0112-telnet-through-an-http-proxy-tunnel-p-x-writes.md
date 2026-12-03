---
id: BL-6265
title: Close GF-0112: telnet:// through an HTTP proxy tunnel (-p -x) writes the proxy's CONNECT reply to stdout as session data
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary, Curl.Networking.UnitTests, Curl.Original.Protocol.Telnet.UnitLibrary, Curl.Original.Protocol.Telnet.UnitTests]
requirement: none
created: 2026-12-02
completed:
---
# BL-6265 — Close GF-0112: telnet:// through an HTTP proxy tunnel (-p -x) writes the proxy's CONNECT reply to stdout as session data

## Goal

Curl behaves as curl 8.23.0 does for every item of gap finding GF-0112 (telnet:// through an HTTP proxy tunnel (-p -x) writes the proxy's CONNECT reply to stdout as session data), so a later gap analysis measures each of `behaviour:test3555` as `match`.

## Context

- Finding: GF-0112, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test3555`.
- Targeted curl version: 8.23.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.23.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test3555 (telnet://host --upload-file - -p -x http://proxy/; the proxy's <connect> reply is '200 welcome' with Content-Length: 0 and Connection: close): <verify><stdout> differs at byte 0 (line 1): expected "test3555", got "HTTP/1.1 200 welcome", "Date: ...", "Server: test-server/fake" and so on. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <release>/tests/data $env:TEMP/raw.json 3555

Suggestion, copied from the finding:

In Curl.Networking.UnitLibrary (TcpConnector.HttpProxyTunnel.cs and HttpProxyTunnelReply) and Curl.Original.Protocol.Telnet.UnitLibrary (TelnetProtocolHandler.ExecuteAsync), make sure a telnet transfer with --proxytunnel sends CONNECT and fully consumes the 200 reply's head before the telnet session reads. A 200 that says Connection: close must still open the tunnel, as curl 8.23.0 does. Only the telnet server's bytes reach stdout. The harness logs were not kept, so first confirm whether CONNECT was sent at all.

## Acceptance criteria

- [ ] `behaviour:test3555`: Curl answers what curl 8.23.0 answers, `upstream test3555 passes`, so the item measures `match`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 5840d550 1fd5de8c 28346828.
