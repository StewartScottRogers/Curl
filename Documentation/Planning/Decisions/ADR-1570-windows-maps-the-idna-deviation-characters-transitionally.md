# ADR-1570: Windows maps the IDNA deviation characters transitionally

Status: Accepted. Decided by Claude under Stewart's delegation.

## Context

STD-367 (BL-6553): the outside fitness review found `straße.example`, `faß.de.example` and `ςa.example` contacted as `xn--strae-oqa.example`, `xn--fa-hia.de.example` and `xn--a-xmb.example` on Windows, where curl 8.23.0 (WinIDN) contacts `strasse.example`, `fass.de.example` and `xn--a-zmb.example`. `CurlUrlHostNameMapping` kept ß and final sigma, the UTS #46 deviation characters, as libidn2 does (non-transitional).

## Decision

`CurlUrlHostNameMapping.Map` takes a `transitional` flag, true on Windows (`OperatingSystem.IsWindows()`), where ß becomes `ss` and ς becomes `σ` before the table is read. Linux and macOS stay non-transitional (libidn2), unchanged.

## Consequences

`FitnessStd367Tests` pins the mapping for both flag values and the host contacted on each platform with `[OSCondition]`. The expected hosts are the review's; curl was not re-measured here.