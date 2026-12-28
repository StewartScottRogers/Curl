---
id: BL-7553
title: Go on without a ticket when the KRB5CCNAME directory may not be listed
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Security/Kerberos/Curl.Kerberos.UnitLibrary/CredentialCacheStore.cs, Transfer/Engine/Curl.Engine.UnitLibrary/KerberosDiskFileReader.cs]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7553 — Go on without a ticket when the KRB5CCNAME directory may not be listed

## Goal

A `KRB5CCNAME` directory that the user may not list ends the search for a ticket as a missing cache does, not the whole transfer.

## Context

Found by the shift-end review (ADR-0710, code reviewer) of 832c1f30ea...3edc6eb562 on 2026-12-28, by reading; nothing was run.

`CredentialCacheStore.ReadCacheFile` (line 218) calls `KerberosDiskFileReader.ListFileNames` when the file cannot be read. For `KRB5CCNAME=/root curl --negotiate -u : URL` as another user than root, the directory exists and `Directory.EnumerateFiles` throws `UnauthorizedAccessException`.
`ReadAllBytes` beside it catches, `ListFileNames` does not, and `HandBuiltKerberosSecurityContext.InitialStepAsync` catches only the Kerberos exceptions, so the program ends with `curl: (2) Access to the path ... is denied.` Before the change this was `KerberosFileError.NotFound`, and the request went on without a ticket.

## Acceptance criteria

- [x] The case above, a directory that may be listed and one that vanishes meanwhile go on without a ticket, with the exit code and message curl 8.24.0 (MIT Kerberos) gives on Linux, measured.
- [x] A focused, platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Real fault, measured 2026-12-28 against curl 8.24.0 (MIT, Linux): an unlistable KRB5CCNAME directory ended Curl with exit 2 and no request. curl sends the request and says "Credentials cache permissions incorrect (filename: X)", for an unreadable file too; a listable directory says "Bad format in credentials cache"; `DIR:` over a directory that cannot be searched names the default cache. All now match. The vanishing directory cannot be raced against curl: it was measured as a path that is not there, the state it ends in, and the unit test pins that a directory gone during listing reads as absent.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 905696ec 9007b27c c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52391177585 passed
