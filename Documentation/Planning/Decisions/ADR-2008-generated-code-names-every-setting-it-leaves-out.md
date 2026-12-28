# ADR-2008 — Generated code writes `-r` and `-C`, and names every other setting it leaves out

- **Status:** Accepted
- **Date:** 2026-12-27

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7487. Amends ADR-1138.

## Context

ADR-1138 left TLS, proxy, cookie-jar, timeout and authentication options out of `--csharp` and `--powershell` without
saying so in the output, and `-r` was lost too: the generated program downloaded the whole resource (EXT-338).

## Decision

- `-r` and a download's `-C` are written as `Range`; `-r` with a `-d` body as `Content-Range`, as curl sends them
  (measured with curl 8.24.0). `-C` with a body writes code that sends nothing, since curl refuses it with exit 43.
- A setting the transfer shows and the code does not reproduce gets a `Left out:` comment on its request.
- Settings a transfer hook cannot see, or cannot tell from a default (TLS, cookie jars, `--hsts`, `--alt-svc`, name and
  address choices, `--retry`), are named once in every file.
- A test sets each property of the transfer and its HTTP options and fails if the output does not change, or if a new
  property is neither tried nor listed as no request setting.

## Consequences

Every generated file has one comment more. Nothing is refused that was written before.