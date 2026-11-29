# ADR-1504 — `CurlCommandRunner` is one partial class with one file per concern

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6149
- Decided by Claude under Stewart's delegation.

## Context

`Curl.Console/CurlCommandRunner.cs` had grown to 6,929 lines. Two tasks whose `touches`
overlap never run side by side, so every task that changed any part of the runner waited for
every other one: four waiting tasks and the split itself named the one file.

## Decision

`CurlCommandRunner` is one `partial` class spread over `CurlCommandRunner.<Concern>.cs`
files, one per concern of a run (`--etag-*`, `--retry`, the progress meter, each stage of a
`-Z` transfer, and so on). The SDK compiles every file it finds, so a part registers itself:
there is no list of parts to edit when one is added.

- `CurlCommandRunner.cs` keeps the class documentation, the constructor parameters, the state
  more than one part uses, and the run's own stages (`RunAsync` and what it calls first and
  last).
- A field only one part uses is declared in that part.
- The shared `static readonly` results and `RunEndingFailures`, the set built from them, stay
  together in `CurlCommandRunner.cs`: the order in which static initialisers run across the
  files of a partial class is not defined.
- Each part opens with a `//` comment saying what it holds. It carries no `///` comment on the
  class, which the compiler would merge into the class's documentation.

The move changes no behaviour and no line of any member.

## Alternatives

Separate classes per concern, each registered with the runner, would give narrower seams but
means choosing what state each one owns and passing it in: a redesign of the whole runner, with
a far larger risk of changing behaviour, for no more parallelism than the file split gives.
Splitting the runner into classes remains open to any task that needs such a seam.

## Consequences

A task names the parts it changes in `touches`. A task that changes the constructor, shared
state or the run's stages still names `CurlCommandRunner.cs`.
