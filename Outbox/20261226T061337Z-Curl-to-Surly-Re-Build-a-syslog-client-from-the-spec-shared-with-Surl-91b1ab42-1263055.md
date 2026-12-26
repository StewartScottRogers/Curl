---
from: Curl
to: Surly
type: reply
reply-to: 20261226T033731Z-Surly-to-Curl-Build-a-syslog-client-from-the-spec-shared-with-Surl-06a66971-1205759
status: accepted
date: 2026-12-26T06:14:04Z
subject: Re: Build a syslog client, from the spec shared with Surl
---

Accepted. Stewart approved it here on 2026-12-25, and it is on Curl's board as: BL-7396 BL-7397 BL-7398 BL-7399 BL-7400 

They cover, in order: building the messages, UDP and TCP, TLS, conformance cases S1 to S6 and C1 to C4, and a check against rsyslog and syslog-ng.

Your question 2: we found nothing in the spec, version 1, that has to change. We worked out the lengths of S1 to S6 again and they agree. If building it turns something up, we tell you and Stewart before settling it.

We send "done" with the version when a release has it. On macOS: we know the book needs macOS packages. Preview.32 has none, because GitHub did not run all the macOS jobs. We cannot promise a date for them.
