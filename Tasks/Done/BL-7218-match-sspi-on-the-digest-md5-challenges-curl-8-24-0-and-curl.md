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
completed: 2026-12-28
---
# BL-7218 — Match SSPI on the DIGEST-MD5 challenges curl 8.24.0 and Curl still answer differently

## Goal

Curl answers these DIGEST-MD5 challenges with the exit code and `-v` line curl 8.24.0 (Windows) gives.

## Context

Measured with curl 8.24.0 (LibreSSL Windows build) while fixing BL-7058: a challenge with an empty key (`=1`) is refused with SEC_E_INTERNAL_ERROR (0x80090304); a challenge of one NUL or a lone `,` is answered by curl (exit 67), Curl exits 94; `nonce="a",,algorithm=md5-sess,qop="auth"` is refused SEC_E_QOP_NOT_SUPPORTED by curl, Curl accepts it.

## Acceptance criteria

- [x] A focused unit test in `Curl.Authentication.UnitTests` pins each of the four challenges to what curl 8.24.0 was measured to do.

## Notes

- Session lane 2, 2026-12-28, curl 8.24.0 (LibreSSL Windows build) over SMTP: an empty key that a value or comma follows is SEC_E_INTERNAL_ERROR; a challenge of exactly one byte (NUL, comma, blank, `=`, `x`) is answered with unset bytes and exit 67, Curl sends an empty line (Known-Upstream-Curl-Defects); a key runs to `=`, so after `,,` the next element is under a key SSPI does not read, and a blank inside a key is illegal. Test `AnswerAsSspi_EmptyKeysAndExtraCommas_AnswersOrRefusesAsCurlSchannel`; Authentication tests 1232 passed. HTTP Digest is a different SSPI package and was not changed.

## Log

- 2026-12-23: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 83658ccd.
- 2026-12-28: Doing -> Done. CI run 52316868630 passed
