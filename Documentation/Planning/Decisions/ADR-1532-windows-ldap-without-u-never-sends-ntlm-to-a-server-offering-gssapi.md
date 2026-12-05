# ADR-1532: Windows LDAP without `-u` never sends NTLM to a server that offers SASL GSSAPI

Status: Accepted. Decided by Claude under Stewart's delegation. Date: 2026-12-02 (BL-6206, STD-246).

## Context
WinLDAP's logon bind (no `-u`) used SASL `GSS-SPNEGO` when offered and otherwise fell back to the Sicily NTLM bind,
which sends the logged-on user's NTLMv2 response to any server, including one that offers only `GSSAPI`.
The fitness review measured curl's WinLDAP: with `GSSAPI` only it sends SASL `GSSAPI` binds and never NTLM;
with `GSSAPI` beside other mechanisms it sends no bind.

## Decision
- `GSS-SPNEGO` offered: SASL `GSS-SPNEGO`, as before.
- `GSSAPI` offered, alone: SASL `GSSAPI` binds with the Negotiate package's tokens.
- `GSSAPI` offered beside other mechanisms: no bind; the attempt fails as `Timeout` (the finding gives no text; this is the code WinLDAP gives a bind that gets no answer).
- Otherwise: Sicily NTLM, as before.
