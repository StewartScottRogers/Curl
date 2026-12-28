# ADR-1999: what the memcached client does where its specification is silent

- **Status:** Accepted
- **Date:** 2026-12-27

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7449.

## Context

The memcached specification shared with Surl (version 1, `Documentation/Planning/Protocols-In-Work/Memcached.md` in the
Surly repository at commit 485535349) says what the two programs must agree on. The standard it rests on is
memcached's `protocol.txt` at 1.6.39.

## Decision

- Query keys are matched as written, values are percent-decoded, and an empty element (`?`, `a=1&&b=2`, a trailing `&`)
  is passed over, as the syslog client does (ADR-1971). Command names are matched after percent-decoding, in lower case.
- `flags` is decimal digits. `exptime` is decimal digits with an optional `-`, from -2147483648 to 2147483647; anything
  else is exit 3 with nothing sent. memcached 1.6.39, measured, accepts any signed 64-bit number but keeps only its low
  32 bits, so 4294967296 means "never expires" and 2147483648 makes the key vanish at once, both answered `STORED` or
  `TOUCHED`: success for something the user did not ask for. `protocol.txt` calls a Unix time 32-bit.
- The number of `incr` and `decr` is an unsigned 64-bit decimal, as `protocol.txt` says.
- A cache key is 1 to 250 bytes, none a space or an ASCII control character (0 to 31, 127). Bytes above 127 are taken.
- A new number followed by spaces, which `protocol.txt` says a server may send, is written without them.
- `stats` writes each `STAT` line ended by LF; the closing `END` is not written.
- A `VALUE` line must name the key asked for. A cas number after the length is taken and not written.
- Limits, so a server cannot make curl use memory without limit: a reply line holds at most 8192 bytes; a value at most
  1,073,741,824 bytes, memcached's largest item size (`-I`), and its memory is taken only as its bytes arrive; the lines
  of `stats` at most 1,048,576 bytes. Past a limit is exit 8.
