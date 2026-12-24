# ADR-1861: Composition escapes control characters in every extended protocol's failure message

- Status: Accepted
- Date: 2026-12-23
- Decided by Claude under Stewart's delegation (BL-7228)

## Context

A server's text reaches error messages from many places in the extensions: status lines, error bodies, close reasons,
and the text of exceptions from the wire libraries. Two rounds of fixing site by site, each judged complete by reading
the code, left sites behind. An escape sequence in an error message acts on the user's terminal.

## Decision

- `ExtendedProtocolHandlers` puts every extended protocol's handler inside `ControlCharacterEscapingProtocolHandler`,
  which writes each control character of a result's `ErrorMessage` and `WriteOutErrorMessage` as `\xHH`. A new
  extended protocol is covered without doing anything.
- Option extensions (hooks and connectors) are not wrapped, because their results include curl's own failures, which
  an extension must not change (ADR-0999). Each escapes the server text it puts in a message itself, with
  `ServerTextEscaping`.

## Consequences

An extended protocol's message can hold no line break or tab of its own either; none does today. A library that
escapes its own server text stays as it is, since escaped text passes through unchanged. Warnings, `-v` lines and
listings are not error messages and are not covered here (BL-7250 covers listings).
