# CurlSurface: transfer options for the SMB schemes

curl's generic transfer options (`-v`, `-o`, `-O`, `-w`, `--fail`, `--fail-with-body`, `-m`, `-s`, `-S` and the URL
errors) for `smb` and `smbs`, which became an extension when curl 8.23.0 dropped SMB (ADR-1528). The extended
conformance harness has no SMB reference server, so every row is `n/a` here: the SMB library's own tests
(`Curl.Extended.Protocol.Smb.UnitTests`) drive the handler through recorded SMBv1 exchanges and pin the transfer
behaviour against the bytes measured from curl 8.22.0. One row per check covers both schemes, each naming `smb` and `smbs`.

| ID | Level | Requirement | Covered by |
|----|-------|-------------|------------|
| CurlSurface:verbose-smb-1 | MUST | `smb`, `smbs`: `-v` writes curl's connection lines on standard error and nothing extra on standard output (manual, "-v"). | n/a: the extended harness has no SMB reference server; Curl.Extended.Protocol.Smb.UnitTests pins the handler against recorded SMBv1 exchanges (ADR-1528). |
| CurlSurface:output-smb-1 | MUST | `smb`, `smbs`: `-o file` writes the body to the file and nothing to standard output (manual, "-o"). | n/a: the extended harness has no SMB reference server; Curl.Extended.Protocol.Smb.UnitTests pins the handler against recorded SMBv1 exchanges (ADR-1528). |
| CurlSurface:remote-name-smb-1 | MUST | `smb`, `smbs`: `-O` writes the body to a file named after the URL path's last segment (manual, "-O"). | n/a: the extended harness has no SMB reference server; Curl.Extended.Protocol.Smb.UnitTests pins the handler against recorded SMBv1 exchanges (ADR-1528). |
| CurlSurface:write-out-smb-1 | MUST | `smb`, `smbs`: `-w` writes the exit code, error message, URL and transfer variables (manual, "-w"). | n/a: the extended harness has no SMB reference server; Curl.Extended.Protocol.Smb.UnitTests pins the handler against recorded SMBv1 exchanges (ADR-1528). |
| CurlSurface:fail-smb-1 | MUST | `smb`, `smbs`: `--fail` ends as curl does for a failed transfer (manual, "--fail"). | n/a: the extended harness has no SMB reference server; Curl.Extended.Protocol.Smb.UnitTests pins the handler against recorded SMBv1 exchanges (ADR-1528). |
| CurlSurface:fail-with-body-smb-1 | MUST | `smb`, `smbs`: `--fail-with-body` ends as curl does for a failed transfer (manual, "--fail-with-body"). | n/a: the extended harness has no SMB reference server; Curl.Extended.Protocol.Smb.UnitTests pins the handler against recorded SMBv1 exchanges (ADR-1528). |
| CurlSurface:max-time-smb-1 | MUST | `smb`, `smbs`: `-m` ends a transfer that takes too long with exit 28 (manual, "-m"). | n/a: the extended harness has no SMB reference server; Curl.Extended.Protocol.Smb.UnitTests pins the handler against recorded SMBv1 exchanges (ADR-1528). |
| CurlSurface:connection-refused-smb-1 | MUST | `smb`, `smbs`: A transfer to a port nothing listens on ends with exit 7. | n/a: the extended harness has no SMB reference server; Curl.Extended.Protocol.Smb.UnitTests pins the handler against recorded SMBv1 exchanges (ADR-1528). |
| CurlSurface:unresolvable-host-smb-1 | MUST | `smb`, `smbs`: A host that does not resolve ends with exit 6. | n/a: the extended harness has no SMB reference server; Curl.Extended.Protocol.Smb.UnitTests pins the handler against recorded SMBv1 exchanges (ADR-1528). |
| CurlSurface:url-bad-port-smb-1 | MUST | `smb`, `smbs`: A malformed port (`localhost:99999`) ends with exit 3. | n/a: the extended harness has no SMB reference server; Curl.Extended.Protocol.Smb.UnitTests pins the handler against recorded SMBv1 exchanges (ADR-1528). |
| CurlSurface:url-bad-percent-encoding-smb-1 | MUST | `smb`, `smbs`: A bad percent encoding in the URL ends with exit 3. | n/a: the extended harness has no SMB reference server; Curl.Extended.Protocol.Smb.UnitTests pins the handler against recorded SMBv1 exchanges (ADR-1528). |
| CurlSurface:url-space-smb-1 | MUST | `smb`, `smbs`: A space in the URL ends with exit 3. | n/a: the extended harness has no SMB reference server; Curl.Extended.Protocol.Smb.UnitTests pins the handler against recorded SMBv1 exchanges (ADR-1528). |
| CurlSurface:silent-smb-1 | MUST | `smb`, `smbs`: `-s` writes no progress meter or error message. | n/a: the extended harness has no SMB reference server; Curl.Extended.Protocol.Smb.UnitTests pins the handler against recorded SMBv1 exchanges (ADR-1528). |
| CurlSurface:show-error-smb-1 | MUST | `smb`, `smbs`: `-s -S` writes only the error message. | n/a: the extended harness has no SMB reference server; Curl.Extended.Protocol.Smb.UnitTests pins the handler against recorded SMBv1 exchanges (ADR-1528). |
