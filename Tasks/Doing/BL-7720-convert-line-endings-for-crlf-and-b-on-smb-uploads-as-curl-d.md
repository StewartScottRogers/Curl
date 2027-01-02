---
id: BL-7720
title: Convert line endings for --crlf and -B on SMB uploads as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Smb]
requirement: none
created: 2027-01-01
completed:
---
# BL-7720 — Convert line endings for --crlf and -B on SMB uploads as curl does

## Goal

An SMB upload under --crlf, or -B off Windows, sends the bytes curl 8.24.0 sends.

## Context

Found while doing BL-7709; read only, not measured. The SMB library reads neither ConvertLineEndings nor UseAscii, while upstream lib/smb.c reads its upload through the client reader stack, which converts under --crlf and, off Windows, under -B.

## Acceptance criteria

- [ ] SMB is measured against curl 8.24.0 under --crlf and -B, and unit tests in the SMB UnitTests project pin what it does on each platform.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-02: Backlog -> Doing. Criteria at claim: 21673c99.
