---
id: BL-7630
title: Name a refused handshake with --cert from a file as curl's Schannel build does over TLS 1.2
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-29
completed: 2026-12-30
---
# BL-7630 — Name a refused handshake with --cert from a file as curl's Schannel build does over TLS 1.2

## Goal

With `--cert` from a file over TLS 1.2, Curl on Windows gives curl 8.24.0's exit code and text for a refused handshake.

## Context

Left over from BL-7607 (its Notes). Read from the code and the BL-7607 work: the hand-built client names the alert's own status where curl says `SEC_E_DECRYPT_FAILURE`, and has no rule for a failed send (exit 55). Measure again before changing it. See ADR-1558.

## Acceptance criteria

- [x] The case is measured with curl 8.24.0's Schannel build, closing and resetting servers, at least 20 runs each.
- [x] Curl gives the answer curl gives in most runs, or ADR-1558 names why it cannot.
- [x] Unit tests pin each rule, and the changed libraries stay inside the four quality gates.

## Notes

Commit: `fix(tls): BL-7630 ...`. Measured on Windows with curl 8.24.0 (Schannel, PortableGit 2.98.0-rc2) and the native build, 20 runs a case,
close and reset after 0, 2, 5, 20, 50, 200 and 3000 ms, `-k` and `--cacert`, `--cert` from an OpenSSL-made PKCS#12 file, TLS 1.2.
(curl refuses a .NET-exported one with exit 35, ADR-2034.) Before: Curl named the alert's status (`SEC_E_UNTRUSTED_ROOT`). After: Curl's
most frequent answer is curl's in 23 of 28 cases; ADR-1558's BL-7630 addition names the other five and why.
Gates: 0 failing members of Curl.Networking; 8497 Networking unit tests; Curl.Console and Conformance tests passed. `InMemoryDuplexStream`
gained a synchronous `Write`, which `SslStream` uses for a refusing alert.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 66ee4136 3f2ff4aa e5413fb2.
- 2026-12-30: Doing -> Done. CI run 52703436527 passed
