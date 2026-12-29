# ADR-2041: Numbered versions are full releases, and preview is only the test build of master

- Status: Accepted
- Date: 2026-12-29
- Decided by Claude under Stewart's delegation (the change to releases is Stewart's: "Change publishing from preview
  to released")

## Context

Every published version was a pre-release: the numbered `v0.4.0-preview.N` tags the Surly book pins, and the rolling
`preview` build of `master` that the download links pointed to, because `releases/latest` skips pre-releases.

## Decision

- A numbered version has no hyphen. Stewart chose `v1.0.0` for the first one and approved it on 2026-12-29. After it, a fix release is the next
  patch version, under the rule in the root `CLAUDE.md`.
- `release.yml` makes a tag without a hyphen a release marked latest, and a tag with a hyphen a pre-release that is
  never latest.
- `preview` stays: rebuilt on every push to `master`, a pre-release, never latest, titled and described as a test
  build, never pushed to nuget.org. Its packages keep the version `0.2.0-rolling.<run number>`, which nuget treats as
  a pre-release.
- Download links, `llms.txt`, the download page and both installers use `releases/latest`. The installers do not fall
  back to `preview`: a test build is installed only when asked for, with `CURL_VERSION=preview` or `-Version preview`.
- `gource.yml` reads `resources.json` and `ai-help.md` from the latest release, and from `preview` while there is no
  full release, so the site keeps its pages before the first full release.
- Install commands for nuget.org carry no `--prerelease`. It stays where the package is a `preview` build from a
  folder, and `resources.json` adds it only when the version has a hyphen.

## Consequences

Until the first full release is published, the `releases/latest` links and both installers give nothing. Publish it when these
texts reach `master`. A published numbered release stays when a later one is wrong; the fix is the next patch version.
