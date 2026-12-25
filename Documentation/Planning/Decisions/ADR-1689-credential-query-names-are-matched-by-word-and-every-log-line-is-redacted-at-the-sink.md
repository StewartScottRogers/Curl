# ADR-1689: Credential query names are matched by word, and every log line is redacted where it is written

Status: Accepted. Date: 2026-12-22. Decided by Claude under Stewart's delegation (BL-6994).

## Context

Fitness finding EXT-205 came back a third time: `CredentialQueryRedactor` (ADR-1617) compared undecoded names
with a fixed list, so `access%5Ftoken`, `private_token`, `passwd`, `x-functions-key`, `;token=` and others were
written in clear, and the WebSocket upgrade line never called it. This replaces the list of ADR-1617 and the
`url.full` key list of ADR-1595.

## Decision

- **Parameters.** `name=value` after `?`, `&`, `;` or `#`. A value ends at the next `&` or `#`, so a `;` or `?`
  inside a secret is redacted with it. In a line of text it also ends at white space, `<`, `>` or `"`. A value that
  percent-decodes to a URL holding a credential parameter is replaced whole.
- **Names** are percent-decoded once and compared by their ASCII letters and digits, without regard to case.
- **Credential** when the name holds `token`, `secret`, `passw`, `passphrase`, `passcode`, `signature`,
  `credential`, `session`, `sessid`, `assertion`, `verifier`, `jwt`, `bearer`, `authorization`, `apikey` or
  `accesskey`; ends with `key`, `auth` or `pwd`; or is `code`, `authcode`, `devicecode`, `pass`, `sig`, `apisig`,
  `hmac`, `otp`, `ticket` or `samlresponse`.
- **Ordinary** by intent: `author`, `authority`, `keyword`, `key_id`, `country_code`, `code_challenge`, and, though
  they hold a word above, `page_token`, `next_page_token`, `NextToken`, `continuation_token`, `max_tokens`,
  `token_type`, `SignatureMethod` and `SignatureVersion`. Any other name holding a word is redacted: a log that
  hides too much costs less than one that shows a secret.
- **Where.** `DiagnosticLogWriter`, the one writer of log lines, redacts every message, so a component that logs a
  URL cannot miss. The redirect and header log lines still redact the URL itself. `url.full` and the span's status
  message, `--har`'s URL, `queryString`, `redirectURL` and header URLs, and `--record`'s request line and
  `--replay`'s message redact too. `--record`'s key is still made from the unredacted URL, so two values stay two
  recordings.
- **Not redacted.** curl's own `-v` and `--trace` output stays curl's bytes. Recorded response heads and bodies and
  HAR header values that are not URLs, bodies and `postData` are the capture itself, kept in owner-only files (EXT-206). For HAR header values and form `postData` this is amended by ADR-1747.

## Consequences

Some harmless values, such as `sort_key`, are written as `REDACTED` in logs.