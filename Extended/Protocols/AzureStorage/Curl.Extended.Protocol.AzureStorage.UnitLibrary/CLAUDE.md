# Curl.Extended.Protocol.AzureStorage.UnitLibrary

The Azure Storage extension (ADR-0999), for the `az://` and `abfs://` schemes. Namespace
`Curl.Extended.Protocol.AzureStorage`. It references the base class library and `Curl.Protocol.Abstractions`
(for `IConnection`) and `Curl.Extension.Abstractions` (for its description), never `Curl.Original.Protocol.Http`
or another extension. It is registered in `ExtensionCatalogue.cs` and `ExtensionDescriptionCatalogue.cs`.

- `Client/` is the handler (ADR-1105). `AzureStorageExtension` gives the description and creates
  `AzureStorageProtocolHandler`, which maps the URL, chooses the credential and hands `az` to
  `AzureBlobOperations` (Get Blob, Put Blob, Put Block and Put Block List from 8 MiB, Delete Blob with `-X DELETE`, List Blobs) and
  `abfs`/`abfss` to `AzureDataLakeOperations` (Path Read, Path Create, Path Update append and flush,
  Path List). A source that shrinks ends an upload with exit 26 before the block list is sent; Path Create, which replaces the file, waits for the first block, and the file it made is deleted by its ETag, so the replaced file is lost; ADR-2004 says why it is not a temporary file renamed. Listed names are written through `ServerTextEscaping.EscapeListedName` (ADR-1887). `AzureStorageClient` sends one request per connection over HTTPS on 443 (`abfs://` is plain HTTP on 80, `abfss://` HTTPS, ADR-1591) and turns a status
  of 300 or above into exit 22 naming the `Error` code (the XML `Error` body, else the DFS JSON
  `error` body); every other failure is an
  `AzureStorageTransferException` carrying its exit code. Before any connection the handler refuses with
  exit 4 what it cannot send: `-I` and an unsendable `-X` (`AzureStorageRequestMethod`, ADR-1249), and
  `-r` and `-C` (`AzureStorageByteRangeRefusal`, ADR-1348).

- `Http/AzureStorageHttpClientConnection` sends one HTTP/1.1 request at a time over an `IConnection`
  (RFC 9112) and returns an `AzureStorageHttpResponse` whose body is a stream framed by
  `Content-Length`, chunked or the close; `ConnectionPersists` says whether the caller may mark the
  connection reusable once the body is read. Every failure is an `AzureStorageHttpException` naming an
  `AzureStorageHttpFailure`. `Expect: 100-continue` is not sent. It follows the S3 extension's client
  (ADR-1018) under this library's names; extensions never reference each other, so it is a copy, not a
  reference.
- `Bodies/` reads and writes the bodies the handler exchanges: `AzureBlobListingParser` (List Blobs
  `EnumerationResults`, with `NextMarker`), `AzureStorageErrorParser` (the `Error` body), `AzureStorageJsonErrorParser` (the DFS JSON `error` body),
  `AzureBlockListWriter` (Put Block List `BlockList`) and `AzureStoragePathListParser` (ADLS Gen2
  Path List JSON; the `x-ms-continuation` header is the caller's). A parser never throws on a bad
  body: it returns a failed `AzureStorageBodyParseResult` saying why. `System.Xml.Linq` and
  `JsonDocument` only, so nothing needs reflection under Native AOT.
- `Requests/AzureStorageUrlMapping` maps `az://account/container/blob` to the Blob endpoint and
  `abfs[s]://filesystem@account.dfs.core.windows.net/path` to the DFS endpoint (a bare account name gets
  `.blob.core.windows.net` or `.dfs.core.windows.net`). `AzureStorageCredential.Choose` takes
  `--oauth2-bearer`, then `-u account:key` (a Shared Key), then `AZURE_STORAGE_BEARER_TOKEN`, then `AZURE_STORAGE_SAS_TOKEN`, else anonymous.
  `AzureStorageRequestAuthorizer` appends a SAS token to the query, sends `Authorization: Bearer`, or signs with Shared Key (`AzureStorageSharedKeyStringToSign`, `AzureStorageSharedKeySigner`; BL-5569), and
  always sends `Host`, `x-ms-version` (`2025-01-05`) and `x-ms-date` from its `TimeProvider`. Every failure
  is an `AzureStorageRequestException` naming an `AzureStorageRequestFailure`. A bad account key is
  `InvalidSharedKey`, exit 67.
