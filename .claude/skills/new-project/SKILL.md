---
name: new-project
description: Add a new C# project (and its matching test project) to the Curl solution following repository conventions. Use when asked to create, scaffold, or add a project, library, console app, or web app to the solution.
---
# Add a project to the Curl solution

Every project sits on disk at the path of its `Curl.slnx` solution folder, its full name kept
as its own folder (ADR-1540): `Transfer/Core/Curl.Core.UnitLibrary`,
`Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary`. A project and its tests share
one area folder. There is no `src/` and no `tests/` — do not create them.

1. Confirm the name and template. Libraries are `Curl.<Area>.UnitLibrary` (curl's own protocols
   `Curl.Original.Protocol.<Name>.UnitLibrary`, ADR-1176); the template is `classlib` unless it is the
   `Curl.Console` executable. Ask if unclear.
2. Pick the folder: `<Group>/<Area>` for a new area, under the group it belongs to (Hosts,
   CommandLine, Transfer, Wire or Security; see CLAUDE.md, ADR-0731);
   `Original/Protocols/<Name>` for one of curl's protocols; `Conformance/<Part>` for a conformance
   part; `Extended/Features/<Name>` or `Extended/Protocols/<Name>` for an extension (CLAUDE.md
   "Extensions"). Call it `<Folder>` below.
3. Create the production project in it:
   `dotnet new classlib --name Curl.<Area>.UnitLibrary --output <Folder>/Curl.<Area>.UnitLibrary --framework net10.0`
4. Create the matching test project beside it:
   `dotnet new mstest --name Curl.<Area>.UnitTests --output <Folder>/Curl.<Area>.UnitTests --framework net10.0`
5. Add both to the solution in the solution folder of the same path:
   `dotnet sln Curl.slnx add --solution-folder <Folder> <Folder>/Curl.<Area>.UnitLibrary <Folder>/Curl.<Area>.UnitTests`.
   An extension instead gets its one single-line `<Folder>` element under the marker comment
   (CLAUDE.md "Extensions").
6. Reference production from test:
   `dotnet add <Folder>/Curl.<Area>.UnitTests reference <Folder>/Curl.<Area>.UnitLibrary`
7. For a protocol library, also reference the contracts, and nothing else horizontal:
   `dotnet add <Folder>/Curl.Original.Protocol.<Name>.UnitLibrary reference Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary`
   Check the written `ProjectReference`: its relative path counts `..\` from the new project's
   own folder.
8. Strip any `Version` attributes and settings duplicated by `Directory.Build.props` /
   `Directory.Packages.props` at the root.
9. Add `<Folder>/Curl.<Area>.UnitLibrary/CLAUDE.md` with a short purpose statement and any
   project-specific rules, at most 8,192 characters (the build checks it). Describe how the code
   works in `Internals.md` beside it, if it needs describing.
10. Leave ahead-of-time compilation alone. `Directory.Build.props` sets
    `IsAotCompatible` for every project that is not `*.UnitTests` or `*.IntegrationTests`, and its
    `VerifyAotCompatibility` target fails the build if a project overrides it, so a new
    project is AOT-checked the moment it exists. Never add `IsAotCompatible` or
    `PublishAot` to a new csproj, and never set `IsAotCompatible` on a test project -
    MSTest finds tests by reflection and the AOT analyzers forbid it.
11. Run `dotnet build` and `dotnet test`; both must pass before finishing.

## Add an IntegrationTests project when an area first needs one

Integration tests - tests that touch a socket, the disk, the OS, a native API or a system
agent - live only in `Curl.<Area>.IntegrationTests`, never in `Curl.<Area>.UnitTests`
(ADR-0421). Every test in it carries `[TestCategory("Integration")]`.

1. Create `<Folder>/Curl.<Area>.IntegrationTests/Curl.<Area>.IntegrationTests.csproj` by copying
   `Transfer/Networking/Curl.Networking.IntegrationTests/Curl.Networking.IntegrationTests.csproj`: the MSTest
   `PackageReference` with no version, the `Using` for
   `Microsoft.VisualStudio.TestTools.UnitTesting`, and one `ProjectReference` to
   `Curl.<Area>.UnitLibrary`. Reference the area's `.UnitTests` project only to share its
   test doubles, as `Curl.Networking.IntegrationTests` does.
2. Give it no `MSTestSettings.cs` of its own: `Directory.Build.props` links the root one
   into every `*.UnitTests` and `*.IntegrationTests` project, and a copy is `error CS0579`.
3. Add `<InternalsVisibleTo Include="Curl.<Area>.IntegrationTests" />` to the library's
   csproj only when the tests use its internals.
4. Add it to `Curl.slnx` in the area's own solution folder, before the library there:
   `dotnet sln Curl.slnx add --solution-folder <Folder> <Folder>/Curl.<Area>.IntegrationTests`.
   It sorts immediately before `Curl.<Area>.UnitLibrary` (for `Curl.Console`, before
   `Curl.Console.UnitTests`).
5. Run `dotnet build` and `dotnet test <Folder>/Curl.<Area>.IntegrationTests --filter "TestCategory=Integration"`.
