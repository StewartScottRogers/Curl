---
id: BL-7105
title: Apply --ssl-reqd to extension schemes that can reach a cleartext endpoint: s3, gs, az, abfs, oci, dns and plugin schemes
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/S3, Extended/Protocols/GoogleCloudStorage, Extended/Protocols/AzureStorage, Extended/Protocols/OciRegistry, Extended/Protocols/DnsQuery, Extended/Protocols/Plugin]
requirement: none
created: 2026-12-22
completed:
---
# BL-7105 — Apply --ssl-reqd to extension schemes that can reach a cleartext endpoint: s3, gs, az, abfs, oci, dns and plugin schemes

## Goal

Once `--ssl-reqd` is given, no extension scheme sends a request in clear text.

## Context

Left out of ADR-1704 (EXT-264): `s3`, `gs`, `az` and `oci` run over HTTPS unless something points them at `http://`, `abfs://` is plain HTTP, `dns://` sends UDP or TCP in the clear by default, and a `curl-proto` helper cannot be told to use TLS.

## Acceptance criteria

- [ ] Under `--ssl-reqd`, `s3`, `gs` and `abfs` transfers to a plain-HTTP endpoint end with exit 64 before any connection.
- [ ] Under `--ssl-reqd`, `oci://` opens no connection without TLS (token realm, redirect and upload location included).
- [ ] Under `--ssl-reqd`, `dns://` over `udp` or `tcp` and every `curl-proto` helper scheme end with exit 64 before anything is sent.
- [ ] Without `--ssl-reqd`, and over TLS with it, behaviour is unchanged.
- [ ] A unit test in each changed library's `.UnitTests` project pins each behaviour, seen failing first.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: cc9a00d9 cb4c5b96 122be11c 0d676233 39716923 c271975f.
