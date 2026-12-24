---
id: BL-7284
title: Accept a good stapled OCSP response with bytes after it for --cert-status
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/OcspBasicResponse.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7284 — Accept a good stapled OCSP response with bytes after it for --cert-status

## Goal

`--cert-status` accepts a good stapled OCSP response that has bytes after it, as curl 8.24.0 does.

## Context

Measured by session lane 3 on 2026-12-23 beside BL-7144 (ADR-1868) with curl 8.24.0 and `--http3-only`, on Windows and Linux: a good response with two more bytes after it is `SSL certificate status: good (0)`. `OcspBasicResponse.Read` refuses bytes after the response, so Curl ends with exit 91 `Invalid OCSP response` (compared on both). TCP and the revocation check of the Schannel build, which share the reader, were not measured.

## Acceptance criteria

- [ ] A good response with bytes after it passes `--cert-status` over HTTP/3, pinned by a unit test, and over TCP on Linux as curl 8.24.0 is measured there.
- [ ] The revocation check of the Schannel build answers as before unless curl is measured to differ.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 5b37f76c b7576e6a c271975f.
