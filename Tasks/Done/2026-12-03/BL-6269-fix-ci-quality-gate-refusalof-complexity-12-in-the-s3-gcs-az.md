---
id: BL-6269
title: Fix CI quality gate: RefusalOf complexity 12 in the S3, GCS, Azure and OCI request methods
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Extended.Protocol.S3.UnitLibrary/Client/S3RequestMethod.cs, Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Client/GcsRequestMethod.cs, Curl.Extended.Protocol.AzureStorage.UnitLibrary/Client/AzureStorageRequestMethod.cs, Curl.Extended.Protocol.OciRegistry.UnitLibrary/Client/OciRegistryRequestMethod.cs, Curl.Protocol.Abstractions.UnitLibrary/RequestBodyOptionRefusal.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6269 — Fix CI quality gate: RefusalOf complexity 12 in the S3, GCS, Azure and OCI request methods

## Goal

`RefusalOf(ITransferContext)` in the S3, GCS, Azure Storage and OCI registry request methods is at
cyclomatic complexity 10 or less, as the coverage report measures it, so the CI quality gate passes.

## Context

BL-6242 (commit `93350b48c3`) chained `RequestBodyOptionRefusal.RefusalOf` after each method's
`-I` and `-X` checks. CI run 47009954043's `Quality gates` job measured each of these four
methods at complexity 12, above the limit of 10:

- `S3RequestMethod.RefusalOf`, `S3RequestMethod.cs:18`
- `GcsRequestMethod.RefusalOf`, `GcsRequestMethod.cs:18`
- `AzureStorageRequestMethod.RefusalOf`, `AzureStorageRequestMethod.cs:19`
- `OciRegistryRequestMethod.RefusalOf`, `OciRegistryRequestMethod.cs:18`

`CA1502` at build time did not catch it, because the quality job measures complexity from the
coverage report, which counts `??` chains and pattern branches more strictly.

The fix is to split the checks into small named methods, or to compose the refusals through the
shared helper. Do not change the behaviour or the messages. Do not raise a threshold.

## Acceptance criteria

- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` (or a run scoped to these four libraries) reports each `RefusalOf` at complexity 10 or less, with 100% line and branch coverage kept.
- [x] The four libraries' tests and `RequestBodyOptionRefusalTests` still pass unchanged.
- [x] `dotnet build` is clean.

## Notes

Each `RefusalOf` now checks `-I`, then calls a private `CustomMethodRefusalOf` for the `-X` check, then `RequestBodyOptionRefusal.RefusalOf`; messages unchanged. `RefusalOf` is at complexity 3 and each helper at 6 or less by count of branches. `Measure-CodeQuality.ps1 -Library` for the four libraries: 0 failing members, 100% line (3037/3037) and 100% branch (1640/1640). Tests: AzureStorage 274, GoogleCloudStorage 182, OciRegistry 240, S3 198, Abstractions 1659 (2 skipped), all passing. `dotnet build` clean.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: c271cb39 413f1cd1 42b24d12.
- 2026-12-02: Doing -> Done. Split the -X check out of each RefusalOf; quality gate clean
