---
id: BL-6245
title: Fix fitness finding EXT-138: kafka ignores --oauth2-bearer: against an OAUTHBEARER-only broker it fails with exit 56 instead of authenticating or refusing clearly
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Extended.Protocol.Kafka.UnitLibrary/Client/KafkaProtocolHandler.cs, Curl.Extended.Protocol.Kafka.UnitLibrary/Client/KafkaClientFlow.cs, Curl.Extended.Protocol.Kafka.UnitLibrary/Wire/KafkaSasl/KafkaSaslMechanisms.cs, Curl.Extended.Protocol.Kafka.UnitTests/KafkaOAuthBearerTests.cs]
requirement: none
created: 2026-12-02
completed:
---
# BL-6245 — Fix fitness finding EXT-138: kafka ignores --oauth2-bearer: against an OAUTHBEARER-only broker it fails with exit 56 instead of authenticating or refusing clearly

## Goal

EXT-138 from the outside fitness review of 2026-12-02T1448 no longer reproduces: kafka ignores --oauth2-bearer: against an OAUTHBEARER-only broker it fails with exit 56 instead of authenticating or refusing clearly. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** extended protocol kafka, SASL.
- **Server:** the review workspace's `docker/kafka-oauth` (Strimzi `1.3.1-0-kafka-4.3.0` + Keycloak 26.8.2), external listener on `127.0.0.1:47160`, Keycloak on `127.0.0.1:47140`. Token: `TOKEN=$(curl -s -u curl-confidential:curl-secret -d grant_type=client_credentials http://127.0.0.1:47140/realms/curlreview/protocol/openid-connect/token | jq -r .access_token)`.
- **Repro:** `curl -sS -m 20 --oauth2-bearer "$TOKEN" -d hello kafka://127.0.0.1:47160/t1`
- **Expected:** SASL OAUTHBEARER (RFC 7628, KIP-255) with the token, record produced, exit 0; or a clear refusal with exit 67 naming OAUTHBEARER, as `-u` already gives (`Kafka broker does not enable SASL PLAIN, it enables: OAUTHBEARER`).
- **Actual (.NET):** `curl: (56) Connection disconnected`; the broker logs a METADATA request during the SASL handshake.
- **Likely location:** `Curl.Extended.Protocol.Kafka.UnitLibrary`, SASL mechanism selection: no OAUTHBEARER, and `context.Http?.BearerToken` is never read.
- **Acceptance check:** the repro produces the record and exits 0, or exits 67 with a message naming OAUTHBEARER / `--oauth2-bearer`.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] the repro produces the record and exits 0, or exits 67 with a message naming OAUTHBEARER / `--oauth2-bearer`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Extended.Protocol.Kafka.UnitTests/KafkaOAuthBearerTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `curl --ai-help` stays right for the option whose behaviour changes (BL-911).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: c65a31e7 5f55d629 06ae493a 1e5edaba efc6e1b7.
