---
id: BL-6679
title: Re-fix fitness finding STD-343: Windows -k -v prints close_notify where curl does when the alert arrives after the first read
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamConnection.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ConnectionStream.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SessionTicketRecordDetector.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd343Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6679 — Re-fix fitness finding STD-343: Windows -k -v prints close_notify where curl does when the alert arrives after the first read

## Goal

With `-k -v` against a TLS 1.3 server that sends close_notify after the response, Windows Curl prints the close_notify line where System32 curl 8.23.0 does, as the `--cacert` case now does.

## Context

Fitness finding STD-343 (review 2026-12-10T1200), second re-fix. BL-6655 fixed the `--cacert` repro: `HandBuiltTlsConnection.ReadAsync` now reports the session tickets the read took in, then the read-ahead close_notify, then returns the data. The `-k` repro is still open. There the alert is not yet on the socket at the first read, so the read-ahead cannot see it and the line lands later than curl's. Read BL-6655's Notes, BL-6556 and BL-6598 (macOS exclusion) in Tasks/Done, and the finding text quoted in BL-6655. First measure System32 curl.exe with `-k -v` against `openssl s_server -tls1_3` (or Record-CurlExchange.ps1) several times to see whether curl's placement is fixed or also timing-dependent; if curl's own placement varies, record that and pin only what is stable.

## Acceptance criteria

- [x] System32 curl 8.23.0's placement of the close_notify line for the `-k` repro is measured (at least 5 runs) and written in Notes, with whether it varies.
- [x] If curl's placement is stable, Windows Curl's `-k -v` puts the line in the same place; a test in `FitnessStd343Tests` pins it with a scripted connection whose alert arrives after the first read.
- [x] Linux and macOS output is unchanged; the existing `FitnessStd343Tests` rows pass.
- [x] `dotnet build -warnaserror` is clean and the changed code keeps 100% line and branch coverage and complexity <= 10.

## Notes

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 1f400379 13c83a68 90141c21 ac2f57ed.
- 2026-12-10: Doing -> Done. -k -v prints close_notify before the response head, as System32 curl does
