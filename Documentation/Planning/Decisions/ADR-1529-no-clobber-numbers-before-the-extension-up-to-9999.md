# ADR-1529: `--no-clobber` puts the number before the extension and tries up to 9999

- Status: Accepted
- Date: 2026-12-02
- Decided by Claude under Stewart's delegation (BL-6192, ADR-1528 step 3.3).

## Context

curl 8.23.0 changed `--no-clobber`: the number goes before the last extension (`a.txt` gives
`a-1.txt`, `x.tar.gz` gives `x.tar-1.gz`) and numbers up to 9999 are tried. Measured on 2026-12-02 with the
8.23.0 Schannel reference: a name with no extension, or whose only dot is the leading one, keeps `.N`
(`noext.1`, `.hidden.1`).

## Decision

`Curl.Console/NoClobberFileName.cs` names the files. The extension is the last dot after the last `/` or `\`
that is not the first character of the file's own name, so a dot in a directory part is not an extension.
The limit is 9999; when every number is taken the behaviour is unchanged from 8.21.0 (exit 23,
`%{filename_effective}` names the last name tried), with the last name now `-9999`. The upstream exhaustion
case was not measurable here (it needs 9999 files), so that part is kept from the 8.21.0 measurement.
Upstream case 1683 (100 files taken, expects exit 23) describes the 8.21.0 limit and leaves the ratchet.
`--ai-help` adds a line to the `--no-clobber` entry, as the pinned manual text is 8.21.0's.
