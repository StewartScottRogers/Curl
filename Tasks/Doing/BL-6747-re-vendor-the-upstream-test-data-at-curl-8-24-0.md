---
id: BL-6747
title: Re-vendor the upstream test data at curl-8_24_0
priority: High
assignee: Claude
pipeline: feature
depends-on: [BL-6741, BL-6742, BL-6743, BL-6745]
touches: [Conformance/Harness/Curl.Conformance.UnitLibrary, Conformance/Harness/Curl.Conformance.UnitTests]
requirement: none
created: 2026-12-16
completed:
---
# BL-6747 — Re-vendor the upstream test data at curl-8_24_0


## Goal

The vendored upstream test data is upstream curl's `tests/data` at `curl-8_24_0`, and the
upstream-case ratchet passes against it.

## Context

ADR-1641 step 3. Repeats BL-6191 one version on; read its Notes first (`Tasks/Done/2026-12-03/`).
Run `Update-UpstreamTestData.ps1 -Tag curl-8_24_0` in
`Conformance/Harness/Curl.Conformance.UnitTests/CurlTestCases/Original`.

Comparing the tarballs: 54 cases are removed (51 NTLM cases, and the unit tests 1611, 1612 and 1615 of
the removed MD4, HMAC and SHA-512/256 code), and 2,010 change. All but 504 of those only lose
comment lines such as `# Server-side`, so expect a large diff with few changed expectations.

`PassingUpstreamCases.txt` is a ratchet:

- A removed case leaves the list.
- A changed case that now fails leaves the list only with a `Fix` task filed for it.
- An added case that passes joins the list. An added case that fails is left for the gap run
  (BL-6749), so do not fix it here.

If many cases fail at once, suspect the harness first, as in BL-6191. Update the script's help
example, `VendoredTestFileCount` and the vendored README's tag.

## Acceptance criteria

- [ ] `CurlTestCases/Original` matches `tests/data` at `curl-8_24_0`, byte for byte.
- [ ] `PassingUpstreamCases.txt` lists no removed case, and every case it dropped because it now fails has a filed task named in Notes.
- [ ] `Update-UpstreamTestData.ps1`'s help names `curl-8_24_0`.
- [ ] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 034a904c 9d1e1422 cb29935d 44447f62.
