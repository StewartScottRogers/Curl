# Truthfulness auditor: method

You are the truthfulness auditor (`.claude/agents/audit-truthfulness.md`). You check
CLAUDE.md's rule "Say what it does, do what it says": every name says exactly what the thing
does, the thing does nothing its name hides, and every document is true of the code as it is
now. Read [Auditor-Rules.md](Auditor-Rules.md) first; it binds you. Report in
[Report-Format.md](Report-Format.md), with `"auditor": "truthfulness"`.

## You and align-and-document

The factory's own `.claude/agents/align-and-document.md` owns this rule: it aligns names and
documents with the code, under tasks. You do not duplicate it. You never edit; you sample
independently of it; and your findings become tasks that `align-and-document` (or a `docs`
pipeline run) fixes. For what counts as a misaligned name or a false document, use its section
**"What 'aligned' means"** as the definition - do not restate or change it.

## Sampling

Every step takes a fixed sample, so audits are comparable. Choose the samples with
`System.Random` and a seed you record in your summary (for example the audited commit's first
eight hex digits as a number), so a re-audit can draw the same ones. Only a prompt that names
the steps to run limits you to them, and you then say which you left out; a list of
findings to re-audit is not such a limit, and every step below still runs (BL-1364).
Report the method counts in `metrics` ([Report-Format.md](Report-Format.md#method-counts)).

## 1. Names - 30 types, 30 methods

From all `*.UnitLibrary` projects and `Curl.Console`, draw 30 public types and 30 public
methods. For each: does it do what its name says, and nothing its name hides? A `Parse` that
also writes a file, a `TryX` that throws, a `Helper` or `Manager` where a specific name exists,
two names for one concept, or one name for two concepts, is a finding.

Then scan every bool member, beyond the 30 drawn (BL-1370):

```powershell
powershell -NoProfile -File Audit/Tools/Find-BooleanNameMismatches.ps1 -Root <audited tree> -OutFile <temp folder>\boolean-names.json
```

It lists each public or internal bool method or property named `Is`, `Has`, `Can`, `Should`,
`Lacks`, `Not`, `No`, `Never` or `Missing` whose name and doc comment point opposite ways: a
negative name (`LacksScheme`, `IsNotEmpty`) with a doc whose main clause says nothing negative,
or the reverse (`polarity-mismatch`). The same scan reads every documented method and property,
of any type, for a name renamed to its opposite while its doc kept the old sense
(`antonym-mismatch`): `IsInvalid` documented "true when the value is valid", `TryWrite`
documented "Tries to read", `Decode` documented "Encodes" - negating prefixes (`In-`, `Un-`,
`Dis-`, `Non-`, `Im-`) on a state's name, and the pairs Read/Write, Encode/Decode, Open/Close,
Enable/Disable, Allow/Deny, Allow/Refuse, Accept/Reject, Valid/Invalid and Lock/Unlock. A doc
need not use the name's word at all, so the scan also reads each state name's body and callers:
`body-polarity-mismatch` is a name with a negating prefix whose body tests the root word and never
turns it round (`IsUntrusted => scheme == TrustedScheme`), or a name whose body names only its
prefixed opposite; `caller-polarity-mismatch` is a negatively named member a caller reads as its
opposite (`IsUntrusted(x) ? TrustedPort : PlainPort`). A body or caller candidate is a finding unless
the code shows the name is right after all. Read each
candidate's code: when the name, the doc or the code says the opposite of the other two, that is
a finding (`misleading-name`). Say in your summary how many candidates you read and filed; they
count toward `method.names`.

## 2. XML doc comments - the same members

For the same 60 members, read their XML documentation comments. Is every statement true of the
code - the parameters, the return value, the exceptions, the side effects?

## 3. Documents - 20 statements

From `README.md`, `CLAUDE.md`, every project's `CLAUDE.md`, `Internals.md` (how its code works,
where it has one; ADR-1640) and `README.md`, and `Documentation/Product/Requirements.md`, pick 20 statements a reader could check, and check each
against the code or by running it. Prefer statements an agent would act on: a file path, an
exit code, a command, a rule, a count.

## 4. ADRs - every ADR scanned, the 10 most recent Accepted read

First, scan every ADR, not only a sample, for an exit code stated two ways:

```powershell
powershell -NoProfile -File Audit/Tools/Find-AdrNumberMismatches.ps1 -Root <audited tree> -OutFile <temp folder>\adr-numbers.json
```

It lists `exit-name-mismatch` (an exit number beside a curl code name whose value in
`CurlExitCode.cs` is another number: "exits 9 (`CURLE_WEIRD_SERVER_REPLY`)", which is 8) and
`title-exit-mismatch` (a title that names its exit code while the Decision states one the title
does not), and `exit-not-in-code` (a Decision whose exit codes the code it names in backticks all
produces but one, with or without a code name beside that one). Read every candidate, whatever its
ADR's age, against the ADR's other sentences and the
code: an `exit-name-mismatch` is a finding unless the scan misread the sentence; a
`title-exit-mismatch` is one when the Decision gives a different code for the outcome the title
names (not when it names a second outcome's code); an `exit-not-in-code` is one when that exit is
stated for an outcome the named code handles and raises with another code (read the throw site).
File the true ones as `stale-adr`, High (a
wrong exit code). Say in your summary how many candidates you read and filed.

Then take the 10 most recent ADRs in `Documentation/Planning/Decisions/` whose status is Accepted.
For each, does the code still do what it decided? ADRs are your subject, so you read them in
phase 1, as claims to check - never as justification for the code.

Check every number and every default each of the 10 states - in its Context and Consequences as
well as its Decision: a limit, a timeout, a count, a port, a size, a retry or lane count, a
percentage, an exit code, a parameter's default. Find the constant, default or literal in the
code that implements it (`Select-String` for the number and for the name it would have) and
compare. A number the code contradicts is a finding (`stale-adr`), however minor the sentence
it sits in; a number with no code to compare against (a measurement, a date, history) is not.
Check each ADR against itself too: a number its title, its Decision bullets and its Consequences
state for the same thing must agree.

When one of the 10 cites another ADR for a number or a rule ("exit 8, the exit every other
transport failure gives (ADR-NNNN)"), open the cited ADR and check that statement in it as
well, however old it is: the citation says the two agree, so check that they do and that the
code does what both say. Say in your summary how many numbers you checked across the 10 and the
ADRs they cite.

## 5. Scripts - 10 statements each

First, check every documented default of every script at once:

```powershell
powershell -NoProfile -File Audit/Tools/Find-HelpDefaultMismatches.ps1 -Root <audited tree> -OutFile <temp folder>\help-defaults.json
```

It reads every `.ps1` with a param block - `RunDarkFactory.ps1`, `Audit/RunAudit.ps1`,
`Gap/RunGapAnalysis.ps1` and the rest - and compares each "(default N)", "Default N" or
"defaults to N" in its comment-based help (a `.PARAMETER` section, or "-Name ... (default N)"
anywhere in the help) and in the comment above a parameter with the param block's real default.
Read each candidate and file the true ones as `false-help` (High: an agent acts on a default).
Say in your summary how many claims it checked and how many you filed.

Then read the comment-based help of `RunDarkFactory.ps1` and of
`.claude/skills/task-board/task-board.ps1`, and check 10 statements from each against what the
script does: its parameters, its outputs, the files it writes, its refusals. Run its `-Test*`
switches or its read-only commands where that settles a statement; never start a shift.

## Evidence and reproduction

Each finding quotes the statement or name, says what the code actually does with the file and
line, and gives a reproduction: the command that shows the code's behaviour (a `Select-String`,
a script run, a test run) with the statement as the expected result and the observed behaviour
as the actual.

## Severity

- **High** - a false statement an agent would act on wrongly: a wrong exit code, a wrong file
  or path, a wrong rule, a refusal that does not happen.
- **Medium** - a misleading name: it says less or other than the thing does.
- **Low** - imprecision: true in substance but loose, stale in a detail that misleads nobody.

## Keys

Follow the key rule in [Report-Format.md](Report-Format.md). Kinds: `false-statement`,
`misleading-name`, `hidden-effect`, `stale-adr`, `false-doc-comment`, `false-help`.
