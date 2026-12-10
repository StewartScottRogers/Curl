---
id: BL-6682
title: Fix CI failure: extended conformance stomp, amqp0 and amqp1 cases pin the wire bytes from before ADR-1593, ADR-1580 and today's amqp1 change
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Extended/Curl.Conformance.Extended.UnitTests/Stomp, Conformance/Extended/Curl.Conformance.Extended.UnitTests/Amqp0, Conformance/Extended/Curl.Conformance.Extended.UnitTests/Amqp1]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6682 — Fix CI failure: extended conformance stomp, amqp0 and amqp1 cases pin the wire bytes from before ADR-1593, ADR-1580 and today's amqp1 change

## Goal

The `CI` workflow's fast tests pass on Windows, Linux and macOS again for the stomp, amqp0 and amqp1 cases in `Curl.Conformance.Extended.UnitTests`.

## Context

CI run 48658998497 (work/dark-factory, commit fbe16dd63a, 2026-12-10) failed "Build and test" on windows-latest, ubuntu-latest and macos-latest, and quality shard 2. The lanes that changed these extensions today (BL-6660/ADR-1593 stomp destination, ADR-1580 amqp durable, BL-6672/ADR-1606 stomp receipt wait, BL-6669/ADR-1610, and the amqp1 work) ran only their own library's tests, not `Curl.Conformance.Extended.UnitTests`. Failing tests and errors:
- Stomp (StompConnectCases, StompSendCases, StompSubscribeCases): Publish_NoCredentials_SendsConnectSendAndDisconnectAndEndsOnTheReceipt, Publish_Stomps_SpeaksTlsFromTheFirstByteOnPort61614, Publish_UploadFile_SendsTheFileAsTheSendBodyAndNeverSubscribes, Subscribe_ConnectedHeaderWithBackslash_IsNotUnescaped, Subscribe_RepeatedVersionInConnected_UsesTheFirst, Publish_BodyHoldingNul_SendsItsWholeOctetCountAsContentLength, Publish_DestinationWithColonAndBackslash_IsEscaped, Publish_NonAsciiDestination_IsSentAsUtf8, Subscribe_MessagesWithAndWithoutContentLength_AreWrittenUntilTheServerCloses. Example: expected `destination:/q`, actual `destination:q`.
- Amqp0 (Amqp0MessagingTests): Publish_EmptyBody_SendsAHeaderOfSizeZeroAndNoBodyFrame, Publish_UnderFrameMax_SendsPublishHeaderAndOneBodyFrameOnTheOpenChannel: expected PropertyFlags 0, actual 4096 (delivery-mode, durable).
- Amqp1 (Amqp1SendCases): Send_SettledAccepted_OneDataSectionAndExit0, Send_1500BytesAt512PerFrame_SplitWithMoreOnAllButTheLast: "Sequence contains more than one element".

For each, decide from the ADRs whether the test pins behaviour an ADR deliberately changed (update the test, citing the ADR) or the product regressed (fix the product). Do not weaken an assertion beyond what the ADR changed.

## Acceptance criteria

- [x] Every test listed above passes, each change citing the ADR that justifies it, or the product is fixed where it regressed.
- [x] `Curl.Conformance.Extended.UnitTests` passes in full with `--filter "TestCategory!=Integration"`.
- [x] The Stomp, Amqp0 and Amqp1 libraries' own `.UnitTests` projects still pass.

## Notes

- Stomp (9 tests): ADR-1593 makes a one-segment URL path name a slashless destination, so stomp://localhost/q sends destination:q; expected SEND and SUBSCRIBE frames updated. Test-only.
- Amqp0 (2 tests): ADR-1580 sends delivery-mode 2, so content header property flags are 4096.
- Amqp1 (2 tests): ADR-1580 puts a header section (durable true) before the data section; tests now expect header then data.
- No product regression. Extended conformance 1739 passed; Stomp, Amqp0, Amqp1 UnitTests pass.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: b49a8903 dadb01f6 8a8751a3.
- 2026-12-10: Doing -> Done. Conformance cases updated for ADR-1593 and ADR-1580; no product regression
