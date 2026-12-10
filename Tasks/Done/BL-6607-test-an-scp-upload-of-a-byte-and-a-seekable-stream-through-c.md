---
id: BL-6607
title: Test an SCP upload of a byte[] and a seekable Stream through Curl.Api end to end
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitTests/ScpUploadThroughCurlApiTests.cs, Transfer/Engine/Curl.Engine.UnitTests/Curl.Engine.UnitTests.csproj]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6607 — Test an SCP upload of a byte[] and a seekable Stream through Curl.Api end to end

## Goal

A unit test sends an SCP upload through `Curl.Api` with a `byte[]` body and with a seekable `Stream` body over a fake SSH connection, and checks the bytes and declared size the server receives.

## Context

BL-6605 (commit `be0ab2b509`, a Surly bug) fixed "SCP requires a known file size for upload" by adding `scp` to `DeclaredLengthSchemes` in `Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Context.cs`. Its tests cover only `DeclaredUploadLengthOf` (`ManagedEasyTransferTests.InFileSize.cs`), and `UploadSchemeBodyTests` only checks that `Curl.Api` sets `InFileSize` for scp. Nothing drives the whole path from `Curl.Api` through the engine to the SSH handler's `scp` `C` line with a body, which is the path the Surly book hit. BL-6605's criterion for this was ticked without it.

Start from the existing SSH stand-in used by `Curl.Original.Protocol.Ssh.UnitTests` (`ScpFileUploadTests`) or `Curl.Conformance.SshServer`, whichever `Curl.Api.UnitTests` can reach without a new protocol reference; if neither can, put the test in the test project that can and change `touches` to name that file.

## Acceptance criteria

- [x] A test uploads a `byte[]` body to an `scp://` URL through `Curl.Api` over an injected fake connection, and asserts the `C` line carries the body's length and the server receives exactly those bytes.
- [x] A test does the same with a seekable `Stream` body.
- [x] A test with a body of unknown length (non-seekable stream, no size given) still fails with the "SCP requires a known file size for upload" error.
- [x] Every test is a fast unit test (no real socket), and the fast tests of the project they live in pass.

## Notes

The tests live in `Transfer/Engine/Curl.Engine.UnitTests/ScpUploadThroughCurlApiTests.cs`, not in `Curl.Api.UnitTests`: that project cannot reach the in-memory SSH server (`Curl.Original.Protocol.Ssh.UnitTests`) or the engine's internal constructor that takes a connector (InternalsVisibleTo does not name it), while `Curl.Engine.UnitTests` has both. It gained one test-only `ProjectReference` to `Curl.Api`, so `touches` names the file and the csproj. Each test drives `CurlClient.SendAsync` over `ManagedCurlEngine` and `InMemorySshServer`: the byte[] and seekable-stream bodies assert the server saw `scp C0644 <length> up.txt` and exactly the body bytes; the non-seekable stream with no length fails with a `CurlException` containing "SCP requires a known file size for upload". No production code changed.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 87f64e7d a36c3c4a b4b0da28 cee039cf.
- 2026-12-09: Doing -> Done. An scp upload of a byte[] or seekable Stream through Curl.Api reaches the SSH server with the right C line and bytes, and an unknown-length body still fails
