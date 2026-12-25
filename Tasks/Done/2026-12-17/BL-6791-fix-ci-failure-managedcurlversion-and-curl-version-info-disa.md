---
id: BL-6791
title: Fix CI failure ManagedCurlVersion and curl_version_info disagree with the 8.24.0 Windows -V line
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/ManagedCurlVersion.cs, Transfer/Engine/Curl.Engine.UnitTests/ManagedCurlVersionTests.cs, Hosts/Api/Curl.Api.UnitLibrary/EngineContracts/CurlVersionInfo.cs, Hosts/Libcurl/Libcurl/Misc/Version, Hosts/Libcurl/Libcurl.UnitTests/Misc/Version]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6791 — Fix CI failure ManagedCurlVersion and curl_version_info disagree with the 8.24.0 Windows -V line

## Goal

The managed engine's curl_version/curl_version_info agree with the Windows curl -V line of 8.24.0 (ADR-1645).

## Context

CI run 49892672505 (head 0b40e26618; Windows, first failing commit 66a1db3df6 = BL-6757) fails ManagedCurlVersionTests.For_EachPlatform_DescribesTheBuildCurlVDescribes, VersionInfo_ProductionEngine_DescribesTheBuildCurlVDescribesOnTheRunningPlatform (ManagedCurlVersionTests.cs:81: -V line starts with the mingw triple, engine host is Windows) and Libcurl.UnitTests CurlVersionTests.TextAndInfo_ManagedEngine_AgreeWithCurlVOnTheRunningPlatform. BL-6757 changed CurlVersionText only.

## Acceptance criteria

- [x] ManagedCurlVersion reports host x86_64-w64-mingw32 and the zlib, brotli, zstd, WinIDN, libpsl, libssh2, WinLDAP library tokens on Windows, so curl_version and curl -V first lines agree in full
- [x] curl_version_info fills libz_version, brotli_version/num, zstd_version/num and libssh_version on Windows as curl does; Linux and macOS unchanged
- [x] Tests compare the whole -V first line; build clean, fast tests and quality gates green

## Notes

Root cause: BL-6757 changed CurlVersionText Windows line (mingw triple, library tokens) but ManagedCurlVersion still reported host Windows and no library data. CurlVersionInfo gained LibraryTokens and the libz/brotli/zstd/libssh fields; ManagedCurlVersion fills them on Windows only; Libcurl curl_version appends the tokens and curl_version_info maps the fields. Tests now compare the whole -V first line.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: b7b2e74d 38c0b0c6 78deddcb.
- 2026-12-16: Doing -> Done. Windows engine version info agrees with the 8.24.0 -V line; build, fast tests and quality gates green
