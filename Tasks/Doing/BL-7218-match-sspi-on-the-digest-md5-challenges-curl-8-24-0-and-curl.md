---
id: BL-7218
title: Match SSPI on the DIGEST-MD5 challenges curl 8.24.0 and Curl still answer differently
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Authentication]
requirement: none
created: 2026-12-23
completed:
---
# BL-7218 — Match SSPI on the DIGEST-MD5 challenges curl 8.24.0 and Curl still answer differently

## Goal

Curl answers these DIGEST-MD5 challenges with the exit code and `-v` line curl 8.24.0 (Windows) gives.

## Context

Measured with curl 8.24.0 (LibreSSL Windows build) while fixing BL-7058: a challenge with an empty key (`=1`) is refused with SEC_E_INTERNAL_ERROR (0x80090304); a challenge of one NUL or a lone `,` is answered by curl (exit 67), Curl exits 94; `nonce="a",,algorithm=md5-sess,qop="auth"` is refused SEC_E_QOP_NOT_SUPPORTED by curl, Curl accepts it.

## Acceptance criteria

- [ ] A focused unit test in `Curl.Authentication.UnitTests` pins each of the four challenges to what curl 8.24.0 was measured to do.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 83658ccd.
