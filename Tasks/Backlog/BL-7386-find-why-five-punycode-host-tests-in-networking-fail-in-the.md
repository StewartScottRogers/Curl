---
id: BL-7386
title: Find why five punycode host tests in Networking fail in the .NET SDK Linux container
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests, Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-25
completed:
---
# BL-7386 — Find why five punycode host tests in Networking fail in the .NET SDK Linux container

## Goal

The five punycode and IDN host tests of Curl.Networking.UnitTests that fail in the `mcr.microsoft.com/dotnet/sdk:10.0` container pass there, or the cause in the container is written down.

## Context

Session lane 7, 2026-12-25 (BL-7296): in that container `Map_WithPunycodeEntryHostAndUnicodeRequestHost_SendsTheConnectionToTheDestination`, `HostMatchesOn_OnWindowsWithTheTextAsTyped_MatchesInAsciiCase`, `Map_WithPunycodeEntryAndUnicodeUrlTypedHost_SendsTheConnectionToTheDestination` and two `ProxyUnicodeNameResolutionFailureTests` tests fail; the proxy message keeps `bücher.example` where `xn--bcher-kva.example` is expected. Whether the cause is the image (ICU) or the code is not known.

## Acceptance criteria

- [ ] The cause is named in the Notes.
- [ ] The five tests pass on Windows and Linux, or are fixed to state the platform they pin.

## Notes

## Log

- 2026-12-25: Created.
