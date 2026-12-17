---
id: BL-6863
title: Run upstream cases 3039, 3040 and 3772 in the conformance harness: the progress-line strip rule and the test3772.pl command
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Harness/Curl.Conformance.UnitLibrary/UpstreamPerlProgressLineExtraction.cs, Conformance/Harness/Curl.Conformance.UnitLibrary/UpstreamTest3772Script.cs, Conformance/Harness/Curl.Conformance.UnitLibrary/IUpstreamPerlLineEdit.cs, Conformance/Harness/Curl.Conformance.UnitTests/UpstreamPerlCommandScripts.Test3772.cs, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-17
completed:
---
# BL-6863 — Run upstream cases 3039, 3040 and 3772 in the conformance harness: the progress-line strip rule and the test3772.pl command

## Goal

Upstream cases 3039 and 3040 (a strip rule that extracts a progress-meter line) and 3772 (a command of type perl) run in the conformance harness and pass, so the gap office can measure them.

## Context

Curl 8.24.0 cases. The harness carries out Perl strip lines as IUpstreamPerlLineEdit (no Perl is run) and Perl commands as registered C# interpretations (UpstreamPerlCommandScripts.*).

## Acceptance criteria

- [ ] A strip line of the form `---
id: BL-6863
title: Run upstream cases 3039, 3040 and 3772 in the conformance harness: the progress-line strip rule and the test3772.pl command
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Harness/Curl.Conformance.UnitLibrary/UpstreamPerlProgressLineExtraction.cs, Conformance/Harness/Curl.Conformance.UnitLibrary/UpstreamTest3772Script.cs, Conformance/Harness/Curl.Conformance.UnitLibrary/IUpstreamPerlLineEdit.cs, Conformance/Harness/Curl.Conformance.UnitTests/UpstreamPerlCommandScripts.Test3772.cs, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-17
completed:
---
# BL-6863 — Run upstream cases 3039, 3040 and 3772 in the conformance harness: the progress-line strip rule and the test3772.pl command

## Goal

<!-- One sentence: the observable outcome once this task is done. -->

## Context

<!-- Why this matters, and where to start: requirement IDs, ADRs, projects, files, upstream curl links with the curl version. -->

## Acceptance criteria

- [ ] <!-- A statement someone else can check from the repository without asking a question. -->

## Notes

## Log

- 2026-12-17: Created.
 = /PATTERN/ ? "$1 $2 $3 $4\r\n" : "";` is carried out by its own IUpstreamPerlLineEdit with unit tests.
- [ ] test3772.pl has a C# interpretation with unit tests, registered one per file.
- [ ] Cases 3039, 3040 and 3772 pass and are in PassingUpstreamCases.txt (3772 off Windows only if needed).
- [ ] Curl.Conformance.UnitLibrary has 0 failing quality members.

## Notes

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: 548a6bc0.
