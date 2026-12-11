# ADR-1611: Curl records C curl's plain defects instead of copying them

- Status: Accepted
- Date: 2026-12-10
- Decided by Stewart (2026-12-10: "if the original curl findings are a bug in the original C curl
  code then we should remember them and not try and fix the .NET curl if it is obviously correct").

## Context

Curl is a drop-in replacement: it matches the platform's curl in options, exit codes and output
bytes, odd choices included, because scripts cannot tell which binary they ran. Outside fitness
reviews and gap runs compare Curl with curl 8.23.0 and file every difference as a Curl defect. Some
of those differences are curl's own defects: curl hangs, mislabels something or accepts input the
governing standard forbids, and Curl already does the correct thing. ADR-1549 made one such
deviation ad hoc; this ADR makes it the rule.

## Decision

Every Part A (original curl protocol) finding is put in one of three classes before a task is filed:

1. **Curl is wrong.** Curl differs from curl, and curl is right. File a fix task (most findings).
2. **curl chose.** curl's behaviour is a deliberate choice, even an odd one: a message's wording, an
   exit code, a counter's value, an `-v` line. Match it; scripts depend on these.
3. **curl is plainly defective and Curl is obviously correct.** curl hangs, loses data, mislabels
   what happened, or accepts input the governing standard forbids, and Curl's behaviour is the
   correct one. Do **not** change Curl. Add the item to
   [Known upstream curl defects](../../Known-Upstream-Curl-Defects.md) with its finding ID and the
   standard or evidence that shows curl is wrong, and close the finding as `upstream-defect`.

Class 3 is applied only when curl's behaviour is plainly a defect, never when it is merely odd or
unusual; when in doubt, the finding is class 2. Each class 3 entry names the evidence, so Stewart can
overrule it.

## Consequences

- Fewer fix tasks per review; the known-defects list grows instead.
- A script that relied on one of curl's defects sees Curl behave correctly. Each entry says what it
  would see.
- If upstream fixes a listed defect, the entry is removed and Curl already matches.
- Gap and fitness findings closed as `upstream-defect` are not refiled by later runs: the list is
  what a later triage checks first.
