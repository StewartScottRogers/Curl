# ADR-2017: An unusable Kerberos credential cache is worded by its fault

Status: Accepted. Decided by Claude under Stewart's delegation (BL-7042, STD-552).

## Decision
Off Windows, the hand-built Kerberos route gives MIT 1.22.3's minor message for a cache it cannot use, as curl 8.24.0
prints it in `gss_acquire_cred() failed: ...` (measured on Linux with `curlimages/curl:8.24.0` and nginx):

| Cache | Message after `No Kerberos credentials available` |
|---|---|
| missing file, or a type that is not read (`MEMORY:`, `API:`, `BOGUS:`) | ` (default cache: <name>)` |
| `KCM:` with no daemon | `: No KCM server found` |
| file not starting `05 04` | `: Unsupported credentials cache format version number (filename: <path>)` |
| empty, header cut short, or a directory | `: Bad format in credentials cache (filename: <path>)` |
| ends inside the default principal | `: End of credential cache reached (filename: <path>)` |

`CredentialCacheReader` reports the last as `KerberosFileError.EndOfCache`, no longer `Truncated`, and
`CredentialCacheStore` names the file in `KerberosFileException.FilePath`.

MIT also reads cache versions 1 to 3; Curl does not, and words them as an unsupported version.
Windows uses SSPI, which has no cache file, so nothing changes there.
