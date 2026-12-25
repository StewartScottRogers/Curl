# ADR-1747: `--har` writes credential headers and form fields as `REDACTED`

Status: Accepted. Date: 2026-12-22. Decided by Claude under Stewart's delegation (BL-7084).

## Context

`--har` redacted URLs (ADR-1689) but wrote `Authorization`, cookies and posted passwords in clear, and nothing told
the user. A HAR file is made to be passed to someone else; an owner-only file mode (EXT-206) does not protect it
once it is attached to a report. Chrome's HAR export leaves `Authorization`, `Cookie` and `Set-Cookie` out by default.

## Decision

- **Header fields**, request and response: the whole value is written as `REDACTED` for `Cookie`, `Set-Cookie`,
  `Set-Cookie2` and any name ADR-1689 reads as a credential (`Authorization`, `Proxy-Authorization`, `X-Api-Key`,
  `X-Auth-Token` and the like). Fields that hold URLs keep their URL redaction.
- **Form bodies.** When the request's `Content-Type` (a `-H` one, else the body's own) is
  `application/x-www-form-urlencoded`, `postData.text` has the value of each credential-named field replaced; a field
  ends only at the next `&`. `bodySize` stays the number of bytes sent.
- **Everything else is written as it is**: a request body of another type, such as JSON, and every response body,
  which may hold tokens. The option help and `--ai-help extensions` say so.
- **No option to record the secrets.** Nothing has asked for one; `--trace` and `-v` show what was sent.

This amends ADR-1146's request paragraph and ADR-1689's "Not redacted" for HAR header values and `postData`.

## Consequences

A HAR file no longer replays an authenticated request as it stands. A harmless field whose name holds a credential
word, such as `Access-Control-Allow-Credentials`, is written as `REDACTED` too.
