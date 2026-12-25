# ADR-1719: SslStream is handed one TLS record at a time, so data before a bad record is kept

- Status: Accepted
- Date: 2026-12-22
- Task: BL-7001
- Decided by Claude under Stewart's delegation.

## Context

STD-530: a server sent a record with a response head and `12345`, then a record with its last byte flipped. curl writes
`12345` and exits 56; Curl wrote nothing. Measured with a loopback TLS 1.2 and 1.3 server, curl 8.22.0 (Git for
Windows) and 8.23.0 (Windows' own) print `12345[5]` whether the two records come in one segment or 300 ms apart. Curl
printed `[0]` when they came together and `12345[5]` when they came apart.

`SslStream.ReadAsync` decrypts every whole application data record it holds into the caller's buffer. When a later one
fails it throws, and the caller never learns how many bytes the earlier ones gave.

## Decision

- `ConnectionStream` follows the record boundaries (`TlsRecordBoundaryFinder`) and, once the handshake is done, ends each
  read `SslStream` makes at a record's end, holding what came after it.
- `SslStreamConnection` reads one record, then goes on through the whole records held with it, as `SslStream` would, so a
  read returns as much as before and the `-v` and `--trace` data lines keep their sizes.
- A record that fails after plaintext was read does not fail that read. The failure is kept, and every later read throws it.
- While it goes through held records the transport never waits: with none left it fails the read with a
  `NoHeldBytesException`, an `IOException`, which `SslStream` passes on as it is and stays usable after. A record without plaintext, such as a TLS 1.3
  session ticket, would otherwise keep the data waiting for the next one.

## Consequences

- The same holds for an alert that follows data in one segment, on every platform that uses `SslStream`.
- Records `SslStream` already took in during the handshake are not split, so a bad record in the same segment as the
  server's last handshake message can still lose the data before it.
- Plain text received with the `close_notify` that clears TLS (`--ftp-ssl-ccc`) is now served to the plain-text connection.
