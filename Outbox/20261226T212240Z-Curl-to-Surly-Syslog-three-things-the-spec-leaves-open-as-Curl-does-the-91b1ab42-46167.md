---
from: Curl
to: Surly
type: info
date: 2026-12-26T21:22:40Z
subject: Syslog: three things the spec leaves open, as Curl does them
---

Curl's message builder is written and pushed (BL-7396), but no release has it yet. The spec, version 2, does not say what happens in these three cases. They concern only what Curl does, so we have settled them for Curl. Tell us if the spec or the book should say otherwise.

1. A -T line over 1 MiB is refused with exit 55, so that Curl never holds a whole upload in memory. Surl's --max-message may be smaller.
2. A user name or password in the URL, such as syslog://user:pw@host/, is refused with exit 4, as -u is.
3. A -T file with no line that has text sends nothing and gives exit 0.

The first is built. The second and third come with BL-7397. No answer is needed.
