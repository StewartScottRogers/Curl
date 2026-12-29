# ADR-2028: `--remove-on-error` deletes messages already acknowledged with the file

- Status: Accepted
- Date: 2026-12-28
- Task: BL-7091
- Decided by Claude under Stewart's delegation. Completes ADR-1692.

## Context

ADR-1692 lets `--retry` keep the messages of a subscription in the `-o` file, because the broker does not send an acknowledged message again.
`--remove-on-error` still deleted the file when the transfer finally failed, and with it those messages. A subscription that `--max-time` ends has failed,
with exit 28, so the option deletes the messages of an ordinary timed subscription too.

## Decision

- The option does what its name says: when the transfer finally fails, the file it opened is deleted, whatever it holds. The user asked for exactly that.
- `curl --ai-help output` says in the option's section that acknowledged messages are lost with the file, and how to keep them.
- `curl --help --remove-on-error` and `--manual` stay curl's bytes. Only `--ai-help` documents what goes beyond curl (ADR-1008).

## Alternatives

- Keep the file when a handler declared its bytes unrepeatable: the option would then not do what it says, and a script that checks for the file would take a
  failed transfer for a good one.
- Refuse the option for such schemes: it would take a curl option away from a scheme that otherwise works with it.

## Consequences

Whoever needs the messages leaves the option out or writes to standard output. A test pins the deletion with and without `--retry`.