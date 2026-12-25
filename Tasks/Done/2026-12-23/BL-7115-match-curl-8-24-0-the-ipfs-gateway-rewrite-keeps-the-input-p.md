---
id: BL-7115
title: Match curl 8.24.0: the IPFS gateway rewrite keeps the input path percent-encoded
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/IpfsGatewayRewriter.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-23
---
# BL-7115 — Match curl 8.24.0: the IPFS gateway rewrite keeps the input path percent-encoded

## Goal

An `ipfs://` or `ipns://` URL's path reaches the gateway percent-encoded exactly as curl 8.24.0 sends it.

## Context

Found during BL-7019, read but not measured: curl 8.24.0's `ipfs_url_rewrite` (`src/tool_ipfs.c`) takes the input path without decoding it and appends it to `<gateway>/ipfs/<cid>`, while `IpfsGatewayRewriter` percent-decodes it and re-encodes only some bytes (as measured on curl 8.21.0, BL-210), so for example `%26` in a `-T` file name goes out as `&`. Measure with curl 8.24.0 first.

## Acceptance criteria

- [x] Request lines for paths holding `%XX` escapes match those measured from curl 8.24.0, pinned by unit tests in `Curl.Core.UnitTests`; changed libraries stay inside the four quality gates.

## Notes

Done by session lane 7. Measured curl 8.24.0 (2026-12-23): neither the gateway's path nor the input's is decoded; hex digits of each %XX are upper-cased; %zz and escaped control bytes (%00, %0a) go out as written (no more "malformed target URL" for them); literal " < > ^ ` { | } stay raw. Query unchanged. No ADR: it matches curl. Built curl.exe re-measured, -T file names included.

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 408a06a5.
- 2026-12-23: Doing -> Done. CI run 51282949280 passed on Windows, Linux and quality; macOS tests are skipped
