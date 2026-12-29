---
id: BL-7231
title: Decide whether the OpenSSL build offers the SLH-DSA and SM2 signature schemes OpenSSL 4 adds to the ClientHello
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientHelloProfile.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-28
---
# BL-7231 — Decide whether the OpenSSL build offers the SLH-DSA and SM2 signature schemes OpenSSL 4 adds to the ClientHello

## Goal

The OpenSSL build's default `signature_algorithms` list matches the curl build it stands for, or an ADR says why it does not.

## Context

Seen in BL-7142, measured on 2026-12-23 on Linux: the hello of curl 8.24.0 on OpenSSL 4.1.1 ends its list with 0x0911 to 0x091c and 0x0708,
which Curl's does not send. Everything before them is the same, in the same order. The code points were read from `openssl s_server -trace`;
that they are the SLH-DSA schemes and SM2 is from memory, not measured.

Curl's list was taken from an OpenSSL 3.5 build, as Linux distributions ship. No record was found of which OpenSSL release the list should follow
now that 8.24.0 is the reference. A scheme that is offered must also be checkable, so matching it needs SLH-DSA and SM2 verification.

## Acceptance criteria

- [x] An ADR says which OpenSSL release the default list follows, and the list matches that release, pinned by a unit test.
- [x] Curl offers no scheme it cannot verify.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- ADR-2023: OpenSSL 3.5. `curlimages/curl:8.24.0` and built Curl send the same 26 schemes (`openssl s_server -trace`).

## Log

- 2026-12-23: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 10101846 e85cb926 c271975f.
- 2026-12-28: Doing -> Done. CI run 52294906878 passed
