# ADR-2023: The OpenSSL build's signature_algorithms follow OpenSSL 3.5

Status: Accepted. Date: 2026-12-28. Decided by Claude under Stewart's delegation (BL-7231).

## Context

curl 8.24.0 sends what the OpenSSL it was built against offers. Measured on 2026-12-28 with `openssl s_server -trace`:
the official Linux image `curlimages/curl:8.24.0` (OpenSSL 3.5.10) sends 26 schemes, the same as Curl, in the same order.
A build of curl 8.24.0 on OpenSSL 4.1.1 appends the SLH-DSA schemes and SM2 (seen in BL-7142).

## Decision

The OpenSSL build's default list follows OpenSSL 3.5, the long-term release the official curl image and Linux
distributions ship. Curl offers no SLH-DSA and no SM2 scheme.

## Why

- The reference build sends neither.
- A scheme that is offered must be checkable; every scheme in the list is.

## Consequences

Moving the reference to a build on OpenSSL 4 means adding SLH-DSA and SM2 verification first, each in its own library.
`ClientHelloProfileTests` pins the list.
