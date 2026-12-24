---
id: BL-7270
title: Apply --crlfile over HTTP/3 on Windows to a certificate the Windows stores trust
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7270 — Apply --crlfile over HTTP/3 on Windows to a certificate the Windows stores trust

## Goal

Over HTTP/3 on Windows `--crlfile` without `--cacert` is applied to the certificate, as in curl 8.24.0.

## Context

Measured by session lane 3 on 2026-12-23 beside BL-7146 (ADR-1867) on Windows with curl 8.24.0 and `--http3-only`: `--ca-native --crlfile <a list of another CA>` refuses a public server with exit 60, which it accepts without the list. Read, not run: `QuicDialer` judges by the Windows stores there, as the Schannel build, which ignores `--crlfile`, so Curl is expected to accept it. The option without `--ca-native` was not measured, and may need a server on this computer whose root the reference curl trusts.

## Acceptance criteria

- [x] curl 8.24.0 is measured on Windows for `--crlfile` over HTTP/3 with and without `--ca-native`, and an ADR names the cases.
- [x] Curl gives the same exit codes, pinned by unit tests; over TCP the Schannel build still ignores the option.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Fixed by commit 1cd95febcd; decision and cases in ADR-1897. Cause: without `--cacert` or `--capath` `QuicDialer` judged as Schannel does, which
  ignores `--crlfile`. It now judges as beside `--ca-native --cacert` (ADR-1867), lists applied.
- 36 command lines with and without a list compared over HTTP/3 with curl 8.24.0 against servers on this computer: equal, but for the
  self-signed certificate the Windows stores trust when no list is given (BL-7323). Over TCP the option is still ignored.
- Not measured: a server under a root the Windows stores trust, without `--ca-native` or with its own CA's list. None can be on this computer
  without changing a store; `-v` names the same stores with and without `--ca-native`. The public server's 60 is from 2026-12-23.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 623d0f8e 3db4f83a c271975f.
- 2026-12-24: Doing -> Done. CI run 51601182904 passed
