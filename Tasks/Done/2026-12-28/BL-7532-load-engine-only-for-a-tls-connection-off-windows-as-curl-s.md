---
id: BL-7532
title: Load --engine only for a TLS connection off Windows, as curl's OpenSSL build does
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/NoCryptoEngines.cs, Transfer/Engine/Curl.Engine.UnitLibrary/TransferPerformer.Setup.cs, Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7532 — Load --engine only for a TLS connection off Windows, as curl's OpenSSL build does

## Goal

`--engine <name>` fails a transfer only when a TLS connection begins, off Windows.

## Context

curl 8.24.0 loads the engine only for a TLS connection; Curl failed every transfer at set-up (ADR-0151).

## Acceptance criteria

- [x] A plain transfer with `--engine <name>` succeeds, and a TLS one fails with exit 53 or 66 and curl 8.24.0's text before the handshake, off Windows, pinned by unit tests.

## Notes

- Compared with `curlimages/curl:8.24.0` (OpenSSL 3.5.10), an engine build: `--engine list` prints `rdrand` and `dynamic`.
- Measured: plain HTTP succeeds; HTTPS and an HTTPS proxy fail after the TCP connect, before `--ciphers`, `--cert`, `--curves` and `--sigalgs` are read; the dynamic text is now spelt `initialize`.
- HTTP/3 with an engine is unmeasured (no engine build with HTTP/3); Curl fails it as over TCP.
- `--engine rdrand` loads in that build; Curl has no engines and fails it with 53, as ADR-0151 lists none.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: fbecace0.
- 2026-12-28: Doing -> Backlog. Filed with the empty template criterion; lane 2 replaced it with the real one. Claimed again so that the board records it.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 104312b3.
- 2026-12-28: Doing -> Done. CI run 52294906878 passed.
