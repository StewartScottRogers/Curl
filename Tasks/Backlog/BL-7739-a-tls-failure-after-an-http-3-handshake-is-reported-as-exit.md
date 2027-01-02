---
id: BL-7739
title: A TLS failure after an HTTP/3 handshake is reported as exit 60 with an empty message
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking]
requirement: none
created: 2027-01-02
completed:
---
# BL-7739 — A TLS failure after an HTTP/3 handshake is reported as exit 60 with an empty message

## Goal

A TLS alert raised after an HTTP/3 handshake ends with the exit code and text curl 8.24.0 gives.

## Context

Seen in BL-7726 before its fix: a server message after the handshake that TLS refused, over `--http3-only -k`, ended once with `curl: (60) ` and an empty message, once with exit 56. Not measured against curl.

## Acceptance criteria

- [ ] The Notes say what curl 8.24.0 prints, and a focused unit test pins it.

## Notes

## Log

- 2027-01-02: Created.
