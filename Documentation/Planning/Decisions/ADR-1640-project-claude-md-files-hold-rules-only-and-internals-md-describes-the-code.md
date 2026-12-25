# ADR-1640: A project's CLAUDE.md holds rules only, and Internals.md describes the code

Status: Accepted. Approved by Stewart (2026-12-16) from a list of token savings; the file name and the limit decided by Claude under his delegation.

Date: 2026-12-16

## Context

Claude Code loads a project folder's `CLAUDE.md` into every session and dark factory lane that works in that folder, and the text is read again on every turn. `align-and-document` already said the file holds rules "and nothing descriptive", but tasks kept appending what they had built. On 2026-12-16, 16 project files were above 8,192 characters, `Curl.Engine.UnitLibrary`'s at 114,167 (about 29,000 tokens at four characters a token), and almost all of it was description.

## Decision

1. `<Project>/CLAUDE.md` holds that project's rules only, at most 8,192 characters. `VerifyProjectClaudeMdSize` in `Directory.Build.props` fails the build above that. Carriage returns are not counted, so a Windows and a Linux checkout give the same answer.
2. `<Project>/Internals.md` describes how the project's code works. It loads only when someone reads it; a session searches it for the type or option it is changing and reads that part. A change corrects the paragraph it belongs to rather than appending a section for the task.
3. The file is not `README.md`, because the READMEs of `Curl.Console`, `Curl.Api`, `Curl.Mcp` and `Libcurl` are their nuget.org pages, and one name for every project is easier to find.
4. The root `CLAUDE.md` follows the same idea: how the dark factory, the audit office and the gap analysis office are operated moved to the skills `dark-factory`, `audit-office` and `gap-office`, which load on demand. The rules that must hold in every session stayed.

## Consequences

- The 16 files' text moved to `Internals.md` unchanged, so nothing was lost, and older records that cite a project's `CLAUDE.md` for a description now mean its `Internals.md`.
- A session that skips `Internals.md` knows less about the code than before. Each `CLAUDE.md` points to it and says how to use it.
- `Internals.md` has no size limit, since nothing loads it whole.
