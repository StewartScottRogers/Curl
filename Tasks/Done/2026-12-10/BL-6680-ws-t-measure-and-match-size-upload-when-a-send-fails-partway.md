---
id: BL-6680
title: ws:// -T: measure and match %{size_upload} when a send fails partway (STD-422 follow-up)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsProtocolHandler.cs, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsReadAheadConnection.cs, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsUploadedBytes.cs, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6680 — ws:// -T: measure and match %{size_upload} when a send fails partway (STD-422 follow-up)

## Goal

When a `ws://` or `wss://` upload (`-T`) fails partway through a send, `%{size_upload}` reports what curl 8.23.0 reports for the same failure, not always 0.

## Context

Follow-up from BL-6621 (fitness finding STD-422, review 2026-12-10T1200). BL-6621 added `WsReadAheadConnection.cs` so the ws handler reads while it uploads; its lane noted that `%{size_upload}` still reads 0 when a send fails partway. Whether curl reports the bytes sent was not measured. Measure System32 curl.exe (Windows) and, if possible, the OpenSSL build with a WebSocket server that closes the connection mid-upload (extend `Record-CurlExchange.ps1` if it has no WebSocket mode; no Python). Then match it. BL-6669 and ADR-1610 show the `UploadSizeIsFinal` mechanism a handler uses to report its own upload size on failure.

## Acceptance criteria

- [x] curl 8.23.0's `%{size_upload}` and exit code for a ws upload cut off mid-send are measured and written in Notes.
- [x] Curl reports the same; a unit test in the WebSocket protocol's `.UnitTests` project pins it with a scripted connection that fails partway through the upload.
- [x] Transfers without an upload and successful uploads are unchanged; the BL-6621 back-pressure test still passes.
- [x] `dotnet build -warnaserror` is clean and the changed code keeps 100% line and branch coverage and complexity <= 10.

## Notes

- **Measured** (System32 curl.exe 8.23.0, loopback PowerShell WebSocket server that completes the handshake, reads N bytes of a 5 MB `-T` upload and closes; plain close and reset alike, since unread data makes Windows reset): `[101 0 <up> 56]` with `curl: (56) Recv failure: Connection was reset`. `size_upload` is a whole number of 65 550-byte frames and is more than the server read; it varies with socket buffers (196650, 393300, 458850, 1179900, 3146400 across runs), so only 'exit 56, whole frames sent, nonzero' is stable.
- **Cause:** a send that failed threw before the count was kept (size_upload 0), and the failure was exit 55 even though the reset also failed the read ahead.
- **Fix:** `WsUploadedBytes` counts each completed send, so a failure keeps the frames sent; when a send fails and the read ahead ended in an IOException, `SendUploadAsync` reports that receive failure (exit 56) as curl does; otherwise the send failure (55) stands.
- **Test:** `WsProtocolHandlerCutOffUploadTests` (scripted `ResettingUploadConnection`): reset gives 56 with 2 frames counted, plain close gives 55 with 3 frames counted. BL-6621 back-pressure test passes unchanged. Not measured against the OpenSSL build.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: f615da41 56516c52 831b368d ac2f57ed.
- 2026-12-10: Doing -> Done. ws -T upload cut off mid-send reports exit 56 and the frames sent as size_upload, as curl 8.23.0 does
