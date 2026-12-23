---
id: BL-7244
title: Make the PSS signature message test independent of the random keys it draws
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/OpenSslSignatureFailureTests.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7244 — Make the PSS signature message test independent of the random keys it draws

## Goal

`OpenSslSignatureFailureTests.MessageOf_APssSignatureUnderOtherKeys_NamesTheFirstOrTheLastOctet` passes on every run.

## Context

It failed once on Windows on 2026-12-23 for session lane 4 (Networking tests, 1 of 6,621), with "first octet invalid" missing. The test, from BL-7223, tries
random keys until it has seen two different messages, then expects exactly those of the first and the last octet. A random key can give a third
message (the last octet is right by chance about once in 256 keys), and the loop then ends with that one. Read in the test, not reproduced.
A red run of this test stops the shift-end merge.

## Acceptance criteria

- [ ] The test cannot end with another message, by using fixed keys or by waiting for the two messages it names.
- [ ] The product code is unchanged, or a focused test shows why it had to change.
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 5ac6913d 6a71a52d efc6e1b7.
