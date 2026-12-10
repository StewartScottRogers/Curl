---
id: BL-6607
title: Test an SCP upload of a byte[] and a seekable Stream through Curl.Api end to end
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Api/Curl.Api.UnitTests/ScpUploadEndToEndTests.cs]
requirement: none
created: 2026-12-09
completed:
---
# BL-6607 — Test an SCP upload of a byte[] and a seekable Stream through Curl.Api end to end

## Goal

A unit test sends an SCP upload through `Curl.Api` with a `byte[]` body and with a seekable `Stream` body over a fake SSH connection, and checks the bytes and declared size the server receives.

## Context

BL-6605 (commit `be0ab2b509`, a Surly bug) fixed "SCP requires a known file size for upload" by adding `scp` to `DeclaredLengthSchemes` in `Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Context.cs`. Its tests cover only `DeclaredUploadLengthOf` (`ManagedEasyTransferTests.InFileSize.cs`), and `UploadSchemeBodyTests` only checks that `Curl.Api` sets `InFileSize` for scp. Nothing drives the whole path from `Curl.Api` through the engine to the SSH handler's `scp` `C` line with a body, which is the path the Surly book hit. BL-6605's criterion for this was ticked without it.

Start from the existing SSH stand-in used by `Curl.Original.Protocol.Ssh.UnitTests` (`ScpFileUploadTests`) or `Curl.Conformance.SshServer`, whichever `Curl.Api.UnitTests` can reach without a new protocol reference; if neither can, put the test in the test project that can and change `touches` to name that file.

## Acceptance criteria

- [ ] A test uploads a `byte[]` body to an `scp://` URL through `Curl.Api` over an injected fake connection, and asserts the `C` line carries the body's length and the server receives exactly those bytes.
- [ ] A test does the same with a seekable `Stream` body.
- [ ] A test with a body of unknown length (non-seekable stream, no size given) still fails with the "SCP requires a known file size for upload" error.
- [ ] Every test is a fast unit test (no real socket), and the fast tests of the project they live in pass.

## Notes

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 87f64e7d a36c3c4a b4b0da28 cee039cf.
