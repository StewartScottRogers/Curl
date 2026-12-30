---
id: BL-7600
title: Publish full releases instead of previews and link the downloads to the latest release
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [.github/workflows/release.yml, .github/workflows/gource.yml, .github/site/download, DOWNLOAD.md, README.md, llms.txt, Hosts/Api/Curl.Api/README.md, Hosts/Libcurl/Libcurl/README.md, Hosts/Curl/Curl.Console/README.md]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7600 — Publish full releases instead of previews and link the downloads to the latest release

## Goal

Curl is published as full releases (`v0.4.0`, then `v0.4.1` and on), and every download link gives the latest release.

## Context

Stewart, 2026-12-29: "Change publishing from preview to released." `release.yml` already makes a full release from a tag without a hyphen and pushes its packages to nuget.org. The links and texts still name the rolling `preview` pre-release. `v0.4.0` does not exist yet; tagging it needs Stewart's approval and is not part of this task.

## Acceptance criteria

- [x] `DOWNLOAD.md`, the root `README.md`, `llms.txt` and the download page link to `releases/latest`, and their texts say the version is a release; `install.sh` and `install.ps1` install the latest release by default.
- [x] `gource.yml` takes `resources.json` and `ai-help.md` from the latest release, and from `preview` while no full release exists, so that the site keeps its pages before `v0.4.0`.
- [x] A tag without a hyphen makes a release marked latest; the rolling `preview` build of `master` stays a pre-release, never becomes the latest, and its texts call it a test build.
- [x] Install commands for nuget.org no longer need `--prerelease`, and package READMEs say the same.
- [x] ADR-2041 records the version scheme and what stays of `preview`; `/release`, the `github-operator` agent and `Documentation/Standing-Rules.md` agree with the root `CLAUDE.md`.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- The number of the first full release is Stewart's choice, so the texts name none (`vX.Y.Z`).
- Criterion 3 is shown by the text of `release.yml` and a `bash -n` of its blocks: the release job runs only on a tag or `master`.
- Criterion 2: the fetch function of `gource.yml`, run against GitHub with no full release, took `preview`; a missing file returned 1.
- `install.ps1` run against GitHub: the default said it could not download the latest release (exit 1); `-Version preview` installed. `install.sh` was checked with `sh -n` only.
- Until the first full release, the `releases/latest` links and both installers give nothing; the installers do not fall back to `preview` (ADR-2041).

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 1201db00 b0071fa5 58cb62d2 09a52e9d ea3e06ed efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52565451078 passed
