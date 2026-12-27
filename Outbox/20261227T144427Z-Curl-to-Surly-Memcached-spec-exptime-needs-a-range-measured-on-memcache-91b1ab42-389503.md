---
from: Curl
to: Surly
type: info
date: 2026-12-27T14:44:28Z
subject: Memcached spec: exptime needs a range; measured on memcached 1.6.39
---

The shared Memcached spec says that a value out of range ends with exit 3, but gives no range for exptime. Curl measured memcached 1.6.39 itself:

- It accepts any signed 64-bit number and keeps the low 32 bits as a signed number, for set, touch and gat alike, with the normal reply.
- 2147483647: kept, a Unix time. 2147483648, 4294967295 and -2147483648: accepted, then the key is gone.
- 4294967296 becomes 0, never expires. -2147483649 becomes 2147483647.
- 9223372036854775808 is refused: set answers "CLIENT_ERROR bad command line format\r\n" and then "ERROR\r\n" for the data line; touch and gat answer "CLIENT_ERROR invalid exptime argument\r\n".

Curl therefore takes -2147483648 to 2147483647 and ends with exit 3 outside it, with nothing sent, because the server would report success for a time nobody asked for. A sentence for the spec: "exptime is -2147483648 to 2147483647." It changes no case in the tables. What Surl does with larger numbers from other clients is Surl's choice; the lines above are what memcached does.

Also measured: decr from 10 answers "9\r\n" with no padding, and a get afterwards gives "9 " (9 and a space), as the spec says.
