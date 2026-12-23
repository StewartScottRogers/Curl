# Curl.Original.Protocol.File.UnitLibrary

Phase 1.

Local file access. No network involved.

**URL schemes:** `file`

This library may reference `Curl.Protocol.Abstractions.UnitLibrary` and nothing
else horizontal. Referencing another protocol library is a build break, and
`Curl.Protocol.Abstractions.UnitTests` fails if one appears.

Never construct a `FileStream` here. Take `IFileSystem` so the tests in the
matching `.UnitTests` project can drive this code against an in-memory fake with no
disk access. See `Documentation/Planning/Decisions/ADR-0002-ifilesystem-as-the-second-protocol-seam.md`
for why `file` uses `IFileSystem` instead of the `IConnection` seam every other
protocol library uses.

## Transfer options, per direction

ADR-0003 requires each protocol to state which `ITransferContext` transfer options it
ignores. `FileProtocolHandler` takes the upload path when `ITransferContext.Upload` is set
and the download path otherwise; the two diverge after `ExecuteAsync`, which refuses
a negative `ResumeFrom` as exit 36 for both before either starts.

| `ITransferContext` member | Download | Upload |
| --- | --- | --- |
| `ResumeFrom` | honoured: start of the window sent (`TryResolveWindow`) | honoured: a positive offset opens the destination for append and skips that many source bytes (`UploadAsync`, `UploadIntoAsync`) |
| `ResumeUploadFromUnknownOffset` | ignored | honoured: `-C -` with no `ResumeFrom` opens the destination for append and skips as many source bytes as it already holds (`UploadIntoDestinationAsync`, BL-4902) |
| `Range` | honoured: the window sent, when `ResumeFrom` is not set (`TryResolveWindow`) | ignored |
| `RangeText` | honoured only to refuse text that names no range (`RangeText` set, `Range` null) with exit 33, after the open and the `-i` headers and never under `-I` (`DownloadBodyAsync`, BL-1334) | ignored |
| `NoBody` | honoured: headers only, then success (`DownloadFromAsync`) | ignored |
| `TimeCondition` | honoured: an unmet condition is success with nothing written (`DownloadFromAsync`) | ignored |
| `HeaderOutput` | honoured: receives the pseudo-headers (`DownloadFromAsync`) | ignored |
| `ConvertLineEndings` | ignored | honoured: `--crlf` conversion of each chunk (`UploadIntoAsync`); off Windows `-B` (`UseAscii`) converts too |
| `TimeProvider` | read to stamp the report's timings (`%{time_*}`, `%{speed_*}`) and time the diagnostic log's transfer-end line (`ExecuteAsync`, BL-5101) | the same |
| `DiagnosticLog` | honoured: the path opened and its size, a failed open, and the transfer's end (`FileTransferLog`) | honoured: the path opened and its mode, a failed open, and the transfer's end (`FileTransferLog`) |
| `MaxFileSize` | honoured: exit 63 past the limit (`DownloadFromAsync`) | ignored |
| `CreateFileMode` | ignored | honoured: the mode the destination is opened with (`UploadAsync`) |
| `PathAsIs` | not read: `Url` was parsed with it, so `FileUrlPath.TryParse` gets its dot segments already kept or removed (`ExecuteAsync`) | the same |
| `Progress` | honoured: `ReportTransferStarted` once the source is open, so a failed open (exit 37) reports nothing; never a byte count (`DownloadAsync`) | honoured: `ReportTransferStarted` before the destination opens, so exit 23 still reports it; never a byte count (`UploadAsync`) |
| `PostData`, `Credentials`, `TelnetOptions`, `TftpBlockSize`, `TftpNoOptions` | ignored | ignored |

Every row was read from `FileProtocolHandler.cs` — `ExecuteAsync`, `DownloadFromAsync`,
`UploadAsync`, `UploadIntoAsync` and `TryResolveWindow` — on 2026-09-26, the `PathAsIs` and `Progress` rows on 2026-09-27,
and the `TimeProvider` and `DiagnosticLog` rows on 2026-09-29 (BL-927). When the handler
starts or stops reading a member, change its row in the same commit.

A directory takes the download path's listing branch (`ListDirectoryAsync`, BL-1401) on
every platform, as curl 8.22.0 does (BL-2166), when the `IFileSystem` is also an
`IDirectoryLister`; it honours `TimeCondition`, `HeaderOutput`
(only `Last-Modified`), `NoBody` and `MaxFileSize` as a file does, and honours `Range` and `ResumeFrom` against a size of zero (BL-4930), ignores
`RangeText`. Otherwise a directory is exit 37.

`TimeProvider` stamps the report's timings and times the diagnostic log's transfer-end line (BL-5101): nothing in a local file
transfer is timed out or retried, and `-z`/`--time-cond` compares against the timestamp the open
reported (`FileOpenResult.LastWriteTimeUtc`), not against now.

## No path sandboxing

No component between the URL and `IFileSystem` sandboxes or confines a path.
`FileUrlPath` removes dot segments the way curl does (so `..` climbs, it is not refused),
accepts any drive letter, and hands on paths the operating system may reject or resolve
somewhere surprising; `FileProtocolHandler` passes `FileUrlPath.OsPath` straight to
`IFileSystem.OpenForReadAsync` or `IFileSystem.OpenForWriteAsync`. Reading
`file:///C:/Windows/win.ini`, or writing over any file the process may write, is meant
to work.

This matches curl, checked against curl 8.21.0 and
<https://curl.se/docs/url-syntax.html>, which restricts only the hostname of a `file://`
URL and warns that on Windows a crafted path may become a network (SMB) access that curl
cannot control.

An `IFileSystem` implementation must therefore treat every path it receives as
unvalidated and untrusted input. A caller that embeds this library and needs confinement
must supply it itself, in its own `IFileSystem` or before the URL reaches the handler.
