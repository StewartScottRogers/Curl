---
id: BL-7070
title: Check -k --cert against a server that asks for the certificate by TLS 1.2 renegotiation
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientStream.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientRouting.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7070 — Check -k --cert against a server that asks for the certificate by TLS 1.2 renegotiation

## Goal

On the OpenSSL build, `--cert`, with and without `-k`, works against a server that requests the client certificate by renegotiating, as curl 8.24.0 does.

## Context

Suspected by the review of BL-6974 (22a77fc4d4): `-k` with a client certificate now uses the hand-built client, which ignores a HelloRequest, so Apache with a per-directory `SSLVerifyClient` over TLS 1.2 may stall. Verified connections already had this limit. Measure curl 8.24.0 and Curl against such a server first; if both fail alike, record that and close.

## Acceptance criteria

- [ ] Curl gives curl 8.24.0's result for a TLS 1.2 per-directory `SSLVerifyClient` request, with and without `-k`, and a unit test pins it.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: f781ff31 c271975f efc6e1b7.
