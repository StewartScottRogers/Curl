# ADR-2011 — `--openapi` refuses what would end a header or cookie, and a required body given nowhere

- **Status:** Accepted
- **Date:** 2026-12-27

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7492 (EXT-339). Amends ADR-1083.

## Context

ADR-1083 sends header and cookie values as given, so a value holding a line end added a header, one holding `;` added a
cookie, and an operation with `requestBody.required: true` and no values sent no body.

## Decision

- A header parameter whose name or value holds CR, LF or NUL, and a cookie parameter whose name or value holds `;`,
  CR, LF or NUL, fails with exit 2. They are refused, not percent-encoded: OpenAPI 3.1.1 Appendix D leaves their
  encoding to the application, and encoding would change values servers expect as given.
- A blank header value is written `name;`, which sends the header empty; `name: ` would remove it.
- With `allowReserved`, a query value's `# [ ] & = +` are percent-encoded (Appendix E).
- A required request body with no `name=value` for it fails with exit 2, unless another argument of the group may give
  one (`-d`, `--data*`, `--json`, `-F`, `--form*`, `-T`, `--upload-file`, `-K`, `--config`, `--expand-*`). A trailing
  expander sees those as `ClaimedArguments.OtherArguments`. This keeps `-d @pet.json` for a body `name=value` cannot
  express, such as an array or a media type the extension does not build.
