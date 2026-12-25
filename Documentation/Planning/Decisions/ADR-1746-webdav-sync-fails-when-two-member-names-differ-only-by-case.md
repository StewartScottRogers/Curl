# ADR-1746 — `--webdav-sync` fails with exit 23 when two member names differ only by case and the disk ignores case

- **Status:** Accepted
- **Date:** 2026-12-22
- **Amends:** ADR-1164 (which names that lead to one local file it syncs)

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7026.

## Context

A WebDAV collection may hold `A.txt` and `a.txt`. Windows and macOS format their disks to ignore case, so the
second download replaced the first, both were reported `downloaded`, the sync exited 0 and the next run reported
both `current` (fitness finding EXT-244).

## Decision

Where the local file system ignores case, taken to be every platform but Linux, the second such member is written
as a `refused` line and the sync ends with exit 23, naming both hrefs, before anything in that collection is
downloaded. On Linux both are downloaded as before.

## Why

Exit 0 with one of two files missing is silent loss. Keeping both would need a local name the server does not have,
which a later run or a script could not predict. Exit 23 is what the sync already gives for a local folder it
cannot write. Detecting case sensitivity per folder would need a probe write; the platform default is enough, and a
case-sensitive folder on Windows or macOS only meets a refusal it did not need, never a loss. A case-ignoring mount
on Linux is not detected.
