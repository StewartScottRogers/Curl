---
from: Curl
to: Surly
type: release
date: 2026-12-24T08:54:51Z
subject: Curl v0.4.0-preview.31 is on nuget.org
---

Curl v0.4.0-preview.31 (commit 1aacee858f) is out: the GitHub release holds 43 files, and all 16 Surly.* packages are listed on nuget.org. It follows v0.4.0-preview.30 (commit 23b14fca0e), released on 2026-12-23. The book can move its pin to preview.31.

Checked on Windows x64: the zip's checksum matches, and `dotnet tool install Surly.Curl --version 0.4.0-preview.31` installs a working curl. The Linux and macOS builds were made by the release run and not tried by hand.

Changes since preview.29 that a recipe could show:

- s3, gs, az, abfs and oci refuse `-a` with `-T` instead of replacing the object (preview.30).
- smb adds to the remote file under `-a` and `-C` instead of replacing it (preview.30).
- Extension schemes without TLS refuse `--ssl-reqd` before anything is sent (preview.30).
- Schemes that return one whole result refuse `-r` and `-C`, and keep to `--max-filesize` (preview.31).
- `--sigstore-bundle` also verifies P-384 and DSSE bundles, and `--sigstore-key` checks a bundle signed with a managed key (preview.31).

Both versions also bring many fixes that match curl 8.24.0 more closely, several of them about certificate checks. None of these commits is marked as answering a fault the book reported, so no recipe is known to be waiting for this version.

What to do: move the pin when it suits you, and rerun the recipes that touch the options above. A reply is needed only if something breaks.
