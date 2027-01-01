# Curl.Extended.Protocol.Plugin.UnitLibrary

The helper program extension (ADR-0999, ADR-1142): a URL whose scheme neither curl nor another extension serves
runs through a program named `curl-proto-<scheme>` on `PATH`, git's remote-helper model adapted. Namespace
`Curl.Extended.Protocol.Plugin`. Tested against gitremote-helpers and ADR-1142, not against curl.

- `PluginProtocolExtension` holds the `ExtensionDescription`, `CurlSchemes` (the schemes a helper never takes) and
  `CreateHandler`, which `Curl.Extension.Composition`'s `ExtensionCatalogue` calls with the other extensions' schemes.
- `HelperProgramSearch` finds the programs in the absolute `PATH` directories (ADR-2052; `PATHEXT` on Windows); `HelperProgramDirectory`
  lists one directory's `curl-proto-*` files, excluded from coverage (ADR-0083).
- `HelperProtocolHandler` serves one scheme per program found, starting it through an `IHelperProcessStarter`;
  `HelperExchange` holds the conversation (`capabilities`, `get` or `put`, the `ok` or `error` reply and the body);
  `HelperProtocolException` carries a failure's exit code. `SystemHelperProcessStarter` is the thin `Process`
  adapter, excluded from coverage (ADR-0083), used when the host gives no process starter; given one in
  `ProtocolHandlerServices.ProcessStarter`, `CreateHandler` reads `PATH` and `PATHEXT` through it and starts helpers
  through `ExtensionHelperProcessStarter` (ADR-1184).

An upload that cannot be read to its end, such as a file that shrank, ends the helper with its input still open: end of input would tell it the upload was whole (ADR-2004).

Held to the four quality gates in the root `CLAUDE.md`. Its tests are in `Curl.Extended.Protocol.Plugin.UnitTests`.

A transfer with a selected proxy (exit 97) or credentials from -u, --netrc or --netrc-file that the URL does not itself write (exit 4) is refused before a helper runs, because the helper protocol cannot carry either (ADR-1552, EXT-169). A helper's command-line argument is the URL without its password; the whole URL goes only on its standard input (ADR-1597, EXT-200).

`-r` and `-C` (other than from offset 0) are refused with exit 4 before a helper runs (EXT-293). A `--oauth2-bearer` token or an `-H "Authorization: ..."` header is refused the same way, with exit 4 (ADR-1552, EXT-199). A `DPoP` header (from `--dpop`) is refused naming `--dpop` (EXT-222).
