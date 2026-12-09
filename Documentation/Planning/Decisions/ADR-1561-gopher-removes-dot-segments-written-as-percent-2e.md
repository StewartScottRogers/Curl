# ADR-1561: Gopher removes dot segments written as %2e

Status: Accepted. Decided by Claude under Stewart's delegation. Supersedes the "only literal dots count" reading of CGR-105 for the targeted curl 8.23.0.

## Context

STD-368 (BL-6554): the outside fitness review found `gopher://host/1/a/%2e%2e/b` sent `/a/../b` where curl 8.18.0 to 8.23.0 all send `/b`. `GopherSelector` removed only literal `.` and `..` segments.

## Decision

`GopherSelector` treats `%2e` and `%2E` as a dot in a `.` or `..` segment (`.%2e`, `%2e.`, `%2e%2e` and their cases) when removing dot segments; decoding still happens afterwards. `--path-as-is` keeps every segment and decodes it.

## Consequences

`FitnessStd368Tests` pins the reviewed URLs. No curl was re-measured locally; the expected selectors are the review's, which four curl builds agreed on.
