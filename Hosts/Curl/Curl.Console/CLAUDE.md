# Curl.Console

The entry point, published native ahead-of-time as a single file that drops onto PATH as
`curl.exe`. `README.md` is its nuget.org package page, so nothing internal goes there.

## Rules

- This is the composition root. `CurlComposition` is plain constructor calls: no container, no
  reflection, no assembly scanning, so native AOT sees every type.
- Reference `Libcurl`, not `Curl.Engine.UnitLibrary`: the engine comes transitively through it.
- `Curl.Core.UnitLibrary` dispatches through the `IProtocolHandler` instances it is given and
  must never reference a protocol library directly.
- `CurlCommandRunner` is one `partial` class, one `CurlCommandRunner.<Concern>.cs` file per
  concern, each opening with a `//` comment saying what it holds. Put new behaviour in the part
  for its concern, or in a new part, so `touches` names only that file.
- Keep a `static readonly` field that another static initialiser reads in the same file as that
  initialiser, as their order across files is not defined (ADR-1504, BL-6149).
- Transfer behaviour belongs to `Curl.Engine.UnitLibrary`; only what the curl tool itself does
  belongs here.
- Every standard error write goes through the run's `WriteGate`.
- The diagnostic log never holds a credential, only `credentials given`.

## How it works

`Internals.md` describes the code. It is long: search it for the type, option or `CURLOPT_` name
you are changing and read only that part. Describe new behaviour there, never in this file, which
holds rules only.
