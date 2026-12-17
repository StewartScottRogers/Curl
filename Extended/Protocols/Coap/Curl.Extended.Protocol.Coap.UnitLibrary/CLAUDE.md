# Curl.Extended.Protocol.Coap.UnitLibrary

The CoAP extension (ADR-0999): `coap` and `coaps`.

## Rules

- Tested against RFC 7252, RFC 7959, RFC 7641 and RFC 6347, not against curl.
- Reference only `Curl.Extension.Abstractions` (and through it `Curl.Protocol.Abstractions`), the
  shared layer `Curl.Tls` (ADR-1042) and the base class library.
- Its handler is registered by one line in `ExtensionCatalogue.cs` and described in
  `ExtensionDescriptionCatalogue.cs`.
- Its tests are in `Curl.Extended.Protocol.Coap.UnitTests`, in folders that mirror this
  project's; `Dtls/Handshake` runs the client against `Dtls/TestServer`.

## How it works

`Internals.md` describes the code. It is long: search it for the type, option or `CURLOPT_` name
you are changing and read only that part. Describe new behaviour there, never in this file, which
holds rules only.
