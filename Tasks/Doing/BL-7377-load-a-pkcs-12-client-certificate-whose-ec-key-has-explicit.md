---
id: BL-7377
title: Load a PKCS#12 client certificate whose EC key has explicit curve parameters on Linux
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-24
completed:
---
# BL-7377 — Load a PKCS#12 client certificate whose EC key has explicit curve parameters on Linux

## Goal

A PKCS#12 file with an EC certificate and key that spell out the curve's parameters is presented on Linux as curl presents it.

## Context

Measured by session lane 4 on 2026-12-24 beside BL-7352: with files of `openssl ecparam -name prime256v1 -param_enc explicit`, curl 8.24.0 on Linux sends the certificate, and Curl gives exit 0 without sending it.

## Acceptance criteria

- [ ] A unit test loads such a file and signs with its key.
- [ ] The built Curl sends the certificate on Linux.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: becadbf8 5e797e25 c271975f.
