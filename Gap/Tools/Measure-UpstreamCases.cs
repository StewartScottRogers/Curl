// Runs every upstream tests/data case of one curl release through Curl in process, with the
// conformance harness of Curl.Conformance.UnitLibrary (ADR-0013, ADR-0420), and writes each
// case's raw outcome as JSON - the gap analysis office's "behaviour" area (ADR-0433 decisions 2
// and 9, BL-1728).
//
// Usage: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- [--keep-logs] <tests/data folder> <out.json> [cases]
//
// Inputs:
//   --keep-logs          optional: keep each case's log folder (its stdout<N>, stderr<N>, curl<N>.out
//                        and the --trace-ascii file trace<N>) instead of deleting it, to read what
//                        Curl did in a failing case.
//   <tests/data folder>  a release's tests/data, as Gap/Tools/Get-UpstreamRelease.ps1 caches it;
//                        every file named test<N> in it is a case.
//   <out.json>           the file to write; its folder must exist.
//   [cases]              optional comma-separated case numbers, e.g. 1,2,3, to run only those.
//
// Output, one JSON object, cases in test-number order:
//   { "release": "<tests/data path>", "platform": "Windows" | "Unix", "commit": "<git HEAD>",
//     "startedAt", "finishedAt",
//     "cases": [ { "number", "kind": "Passed" | "Failed" | "Skipped", "detail", "milliseconds" } ] }
// "detail" is the first difference of a failed case, the harness's reason for a skipped one, and
// empty for a passed one.
//
// Wiring, copied from Conformance/Harness/Curl.Conformance.UnitTests/UpstreamConformanceTests.cs: curl runs in
// process through Curl.Console's public InProcessCurl (BL-1750) over TcpConnector with its dial
// and name lookup replaced (copies of that project's InMemoryServerTcpDialer and
// LoopbackOnlyDnsResolver, below), with the case's <client><setenv> as the whole environment
// Curl reads (BL-2016) and NTLM answered by curl's own hand-built messages rather than SSPI, which
// InProcessCurl composes with usesHandBuiltNtlm: true as the conformance harness does (ADR-0455,
// BL-2033), so the !SSPI NTLM cases match on Windows (BL-2031, GF-0003), the platform is Windows or Unix
// by OS, the runner's time limit is 20 seconds and a case still running after 30 seconds is
// judged failed. Cases run in parallel, up to Environment.ProcessorCount at once, each with its
// own %LOGDIR under <out.json's folder>/upstream-case-logs, which must hold no blank (the runner
// throws on one, as an unquoted %LOGDIR would split); each case's log folder is deleted afterwards.
// Curl's working folder during the run is that log folder, so a case's relative output file
// (upstream runs curl from tests/) is deleted with it.
//
// Programs run in place of curl (as UpstreamConformanceTests.RunCaseOnceAsync gives them): the ported libtest
// programs, over the managed engine with the same in-memory dialing (MeasuredLibTests, below); the ported unit
// programs (UnitPrograms.Ported); and the C# interpretations of the Perl scripts a <command type="perl"> runs
// (PerlCommandScriptsFor). So a <tool> libtest or unit case runs instead of being skipped "libtest program not
// ported", and a case of a newer release whose "libtest" keyword stands for the tool lib<N> gets that <tool>
// line (NameImpliedLibTestTool). The engine's internals are visible only to Curl.Conformance.UnitTests, so this
// app is built under that assembly name (#:property below) and compiles that project's four small stand-ins
// (ForcedEntropy*, ZeroMaskWebSocketRandomSource, StalledLookupDnsResolver) in through Directory.Build.props.
// Not mirrored: the test project's per-case platform stand-ins (PlatformFor's Debug features and DNS override),
// feature mask (!proxy, !IPv6, !IDN) and curl composition options; curl itself runs through InProcessCurl.
//// Host variables (BL-1839): the runner supplies %HOSTIP, %HTTPPORT, %LOGDIR and the like, but not
// the two that name the machine, so this tool replaces them in each case's bytes before the
// runner reads it, with the values upstream's runtests.pl (servers.pm subvariables) gives them:
//   %SRCDIR  the release's tests folder (the parent of <tests/data folder>), forward slashes;
//   %PWD     the folder runtests.pl runs from, which is that same tests folder, so %PWD/../docs
//            is the release's docs folder; "%PWD/%LOGDIR" is first reduced to "%LOGDIR", because
//            upstream's %LOGDIR is relative ("log") and here it is already absolute;
//            when the tests folder's path holds a blank (a cache under C:\Users\<first last>),
//            the release is first copied to <out.json's folder>/upstream-release and both name
//            the copy, since an unquoted blank splits the command line (GF-0044).
// %PERL is left as written (BL-2857): the runner binds it to the bare program name "perl"
// (UpstreamPerlOneLiner.Program), the only one its C# interpretations of precheck and postcheck
// lines recognise, and it never starts a real perl. An absolute path to a perl found on the
// machine made every such line "the harness does not interpret ..." and the case unmeasured.
// REPLY escapes (BL-2012): \xHH and \x{H...} in a <servercmd> REPLY or REPLYLF line are expanded to the byte
// they name, as ftpserver.pl's eval "qq{...}" does; the runner expands \r, \n, \t and \\ itself.
// Disabled cases (BL-2027): a case the release's tests/data/DISABLED lists (its %if blocks tested
// against the harness platform's features) is not run; it is written Skipped with the detail
// "disabled upstream", which ConvertTo-BehaviourMeasurement.ps1 measures excluded, disabled-upstream.
// "--self-test" instead checks these substitutions and prints a PASS or FAIL line per check.
// Servers and certificates (BL-2233), as UpstreamConformanceTests.RunCaseOnceAsync gives them: the
// runner gets the SSH stand-in for the platform's curl build (UpstreamSshServerFactory, %SSHPORT),
// the HTTP/2 stand-ins (%HTTP2PORT, %HTTP2TLSPORT) and the HTTP/3 one (%HTTP3PORT), and %CERTDIR is a
// folder generated once per run from the release's tests/certs into <out.json's folder>/
// upstream-certificates (UpstreamCertificateFolder.Prepare), so the SFTP, SCP and TLS cases run
// instead of skipping for a missing variable. That folder is deleted with the logs.
//
// Known limit: UpstreamCaseRunner.CurlVersion is a constant ("8.24.0" since BL-6741), so %VERSION in
// a newer release's cases is substituted with it until the next retarget ADR moves it (ADR-1641).
#:project ../../Conformance/Harness/Curl.Conformance.UnitLibrary/Curl.Conformance.UnitLibrary.csproj
#:project ../../Conformance/SshServer/Curl.Conformance.SshServer.UnitLibrary/Curl.Conformance.SshServer.UnitLibrary.csproj
#:project ../../Conformance/Http2Server/Curl.Conformance.Http2Server.UnitLibrary/Curl.Conformance.Http2Server.UnitLibrary.csproj
#:project ../../Conformance/Http3Server/Curl.Conformance.Http3Server.UnitLibrary/Curl.Conformance.Http3Server.UnitLibrary.csproj
#:project ../../Hosts/Curl/Curl.Console/Curl.Console.csproj
#:project ../../Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Curl.Conformance.LibTest.UnitLibrary.csproj
#:project ../../Conformance/UnitProgram/Curl.Conformance.UnitProgram.UnitLibrary/Curl.Conformance.UnitProgram.UnitLibrary.csproj
#:project ../../Transfer/Engine/Curl.Engine.UnitLibrary/Curl.Engine.UnitLibrary.csproj
#:project ../../Hosts/Libcurl/Libcurl/Libcurl.csproj
#:project ../../Hosts/Api/Curl.Api.UnitLibrary/Curl.Api.UnitLibrary.csproj
#:project ../../Wire/WebSocket/Curl.WebSocket.UnitLibrary/Curl.WebSocket.UnitLibrary.csproj
#:project ../../Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/Curl.Original.Protocol.Ws.UnitLibrary.csproj
#:property AssemblyName=Curl.Conformance.UnitTests
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Curl.Conformance;
using Curl.Conformance.Http2Server;
using Curl.Conformance.Http3Server;
using Curl.Conformance.LibTest;
using Curl.Conformance.SshServer;
using Curl.Conformance.UnitProgram;
using Curl.Console;
using Curl.Api.EngineContracts;
using Curl.Engine;
using Curl.Networking;
using Libcurl.Misc.ErrorText;
using Curl.Protocol.Abstractions;
using Curl.Tls;

const string KeepLogsOption = "--keep-logs";

if (IsSelfTestRequest(args))
{
    return await RunSelfTestAsync();
}

bool keepLogs = args.Contains(KeepLogsOption);
args = [.. args.Where(argument => argument != KeepLogsOption)];
if (args.Length is < 2 or > 3)
{
    Console.Error.WriteLine("Usage: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- [--keep-logs] <tests/data folder> <out.json> [comma-separated case numbers]");
    return 2;
}

TimeSpan timeLimit = TimeSpan.FromSeconds(20);
TimeSpan caseHangLimit = TimeSpan.FromSeconds(30);

string testDataFolder = Path.GetFullPath(args[0]);
string outputPath = Path.GetFullPath(args[1]);
if (!Directory.Exists(testDataFolder))
{
    Console.Error.WriteLine($"No tests/data folder at {testDataFolder}");
    return 2;
}

string logFolder = Path.Combine(Path.GetDirectoryName(outputPath)!, "upstream-case-logs");
if (logFolder.Contains(' ', StringComparison.Ordinal))
{
    Console.Error.WriteLine($"The log folder {logFolder} holds a blank, which the harness refuses; write the output to a folder without one.");
    return 2;
}

SortedSet<int> caseNumbers = new(
    Directory.GetFiles(testDataFolder, "test*")
        .Select(Path.GetFileName)
        .Select(name => int.TryParse(name!["test".Length..], NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number : -1)
        .Where(number => number >= 0));
if (args.Length == 3)
{
    HashSet<int> wanted = args[2].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(text => int.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture))
        .ToHashSet();
    caseNumbers.IntersectWith(wanted);
}

UpstreamCurlPlatform platform = OperatingSystem.IsWindows() ? UpstreamCurlPlatform.Windows : UpstreamCurlPlatform.Unix;
DateTimeOffset startedAt = DateTimeOffset.Now;
Directory.CreateDirectory(logFolder);
string commit = ReadCommit();
string releaseCopy = Path.Combine(Path.GetDirectoryName(outputPath)!, "upstream-release");
string testsFolder = NameTestsFolder((Path.GetDirectoryName(testDataFolder.TrimEnd('\\', '/')) ?? testDataFolder).Replace('\\', '/'), releaseCopy);
string disabledFile = Path.Combine(testDataFolder, "DISABLED");
IReadOnlySet<int> disabledCases = File.Exists(disabledFile)
    ? DisabledCases.Read(File.ReadAllLines(disabledFile), platform.Features)
    : new HashSet<int>();
string certificateFolder = Path.Combine(Path.GetDirectoryName(outputPath)!, "upstream-certificates");
string certificateDirectory = UpstreamCertificateFolder.Prepare(
    Path.Combine(Path.GetDirectoryName(testDataFolder.TrimEnd('\\', '/'))!, "certs"), certificateFolder, TimeProvider.System);
UpstreamServers servers = new(
    UpstreamSshServerFactory.Create(windowsBuildOfCurl: false), // Ed25519 keys on every platform: every platform's curl links the OpenSSL libssh2 (BL-6889, ADR-1663)
    new UpstreamHttp2Server(UpstreamHttp2ServerFactory.Create, UpstreamHttp2ServerFactory.CreateTls),
    new UpstreamHttp3Server((backend, certificate) => UpstreamHttp3ServerFactory.Create(
        backend,
        new Http3ServerTlsSettings
        {
            CertificateChain = [certificate.RawData],
            SigningKey = new EcdsaTlsSigningKey(certificate.GetECDsaPrivateKey()!),
            QuicTransportParameters = Http3ServerConnection.DefaultTransportParameters.Encode(),
        })),
    certificateDirectory);

// Some cases name a file relative to curl's working folder (upstream runs them from tests/,
// e.g. "-o %"); run them all from the log folder so such files go where the run deletes them,
// never into the checkout the app was started from.
string startingFolder = Environment.CurrentDirectory;
Environment.CurrentDirectory = logFolder;
IReadOnlyDictionary<string, Func<UpstreamCurlInvocation, Func<UpstreamCurlInvocation, Task<int>>, Task<int>>> perlCommandScripts = PerlCommandScriptsFor(Path.GetDirectoryName(testsFolder)!);
var results = new (int Number, UpstreamCaseOutcome Outcome, long Milliseconds)[caseNumbers.Count];
int[] ordered = [.. caseNumbers];
int finished = 0;

await Parallel.ForEachAsync(
    Enumerable.Range(0, ordered.Length),
    new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
    async (index, _) =>
    {
        int number = ordered[index];
        byte[] testFile = ReplyEscapes.ExpandReplyHexEscapes(NameImpliedLibTestTool(SubstituteHostVariables(await File.ReadAllBytesAsync(Path.Combine(testDataFolder, $"test{number}")), testsFolder)));
        Stopwatch stopwatch = Stopwatch.StartNew();
        UpstreamCaseOutcome outcome = disabledCases.Contains(number)
            ? UpstreamCaseOutcome.Skipped(DisabledCases.Reason)
            : await RunCaseAsync(number, testFile, Directory.CreateDirectory(Path.Combine(logFolder, $"test{number}-{Guid.NewGuid():N}")), platform, servers, perlCommandScripts, timeLimit, caseHangLimit, keepLogs);
        results[index] = (number, outcome, stopwatch.ElapsedMilliseconds);
        int done = Interlocked.Increment(ref finished);
        if (done % 100 == 0 || done == ordered.Length)
        {
            Console.Error.WriteLine($"{done}/{ordered.Length} cases run");
        }
    });

Environment.CurrentDirectory = startingFolder;
if (keepLogs)
{
    Console.Error.WriteLine($"Each case's log folder is kept under {logFolder}");
}
else
{
    DeleteLogDirectory(new DirectoryInfo(logFolder));
}

DeleteLogDirectory(new DirectoryInfo(releaseCopy));
DeleteLogDirectory(new DirectoryInfo(certificateFolder));
DateTimeOffset finishedAt = DateTimeOffset.Now;

await using (FileStream output = File.Create(outputPath))
await using (Utf8JsonWriter json = new(output, new JsonWriterOptions { Indented = true }))
{
    json.WriteStartObject();
    json.WriteString("release", testDataFolder);
    json.WriteString("platform", OperatingSystem.IsWindows() ? "Windows" : "Unix");
    json.WriteString("commit", commit);
    json.WriteString("startedAt", startedAt);
    json.WriteString("finishedAt", finishedAt);
    json.WriteStartArray("cases");
    foreach ((int number, UpstreamCaseOutcome outcome, long milliseconds) in results)
    {
        json.WriteStartObject();
        json.WriteNumber("number", number);
        json.WriteString("kind", outcome.Kind.ToString());
        json.WriteString("detail", outcome.Detail);
        json.WriteNumber("milliseconds", milliseconds);
        json.WriteEndObject();
    }

    json.WriteEndArray();
    json.WriteEndObject();
}

Console.WriteLine(string.Join(", ", results.GroupBy(result => result.Outcome.Kind).OrderBy(group => group.Key).Select(group => $"{group.Key} {group.Count()}")));
return 0;

// Curl as UpstreamConformanceTests.RunCurlAsync runs it: every TCP dial reaches the case's in-memory
// servers through TcpConnector, names resolve as on upstream's test machine, the case's <setenv> is
// the whole environment Curl reads (BL-2016), and an active-mode FTP case's listener takes the data
// connection (BL-1978).
static Task<int> RunCurlAsync(UpstreamCurlInvocation invocation)
{
    Func<string, string?> readEnvironmentVariable = name => invocation.EnvironmentVariables.GetValueOrDefault(name);
    InMemoryServerTcpDialer dialer = new(invocation.Connector);
    LoopbackOnlyDnsResolver resolver = new();
    return invocation.ConnectionListener is { } ftpListener
        ? InProcessCurl.RunAsync(invocation.Arguments, invocation.StandardOutput, invocation.StandardError, invocation.StandardInput, dialer, resolver, invocation.DatagramConnector, readEnvironmentVariable, ftpListener)
        : InProcessCurl.RunAsync(invocation.Arguments, invocation.StandardOutput, invocation.StandardError, invocation.StandardInput, dialer, resolver, invocation.DatagramConnector, readEnvironmentVariable);
}

// Runs one case in its own log folder, which is deleted afterwards unless keepLogs, and judges a hang or a throw failed.
static async Task<UpstreamCaseOutcome> RunCaseAsync(int number, byte[] testFile, DirectoryInfo logDirectory, UpstreamCurlPlatform platform, UpstreamServers servers, IReadOnlyDictionary<string, Func<UpstreamCurlInvocation, Func<UpstreamCurlInvocation, Task<int>>, Task<int>>> perlCommandScripts, TimeSpan timeLimit, TimeSpan caseHangLimit, bool keepLogs)
{
    try
    {
        UpstreamCaseRunner runner = new(RunCurlAsync, platform, TimeProvider.System, timeLimit, servers.Ssh, servers.Http2, servers.Http3, libTests: MeasuredLibTests.Programs, unitPrograms: UnitPrograms.Ported, perlCommandScripts: perlCommandScripts);
        return await Task.Run(() => runner.RunAsync(number, testFile, logDirectory.FullName, certificateDirectory: servers.CertificateDirectory)).WaitAsync(caseHangLimit);
    }
    catch (TimeoutException)
    {
        return UpstreamCaseOutcome.Failed($"the case did not finish within {caseHangLimit.TotalSeconds.ToString(CultureInfo.InvariantCulture)} seconds");
    }
    catch (Exception exception) when (exception is not OutOfMemoryException)
    {
        return UpstreamCaseOutcome.Failed($"the harness threw {exception.GetType().Name}: {exception.Message}");
    }
    finally
    {
        if (!keepLogs)
        {
            DeleteLogDirectory(logDirectory);
        }
    }
}

// Replaces %SRCDIR and %PWD in a case's bytes (one character per byte, so binary data survives);
// %PERL is left for the runner to bind.
static byte[] SubstituteHostVariables(byte[] testFile, string testsFolder)
{
    string text = System.Text.Encoding.Latin1.GetString(testFile);
    if (!text.Contains('%', StringComparison.Ordinal))
    {
        return testFile;
    }

    text = text.Replace("%PWD/%LOGDIR", "%LOGDIR", StringComparison.Ordinal)
        .Replace("%SRCDIR", testsFolder, StringComparison.Ordinal)
        .Replace("%PWD", testsFolder, StringComparison.Ordinal);
    return System.Text.Encoding.Latin1.GetBytes(text);
}


// The Perl scripts a case's <command type="perl"> runs, each interpreted in C#, as the module initializers of
// Curl.Conformance.UnitTests' UpstreamPerlCommandScripts.*.cs register them (that class is internal there).
// sourceTreeFolder is the release's folder holding tests and docs, which test1707's script reads.
static IReadOnlyDictionary<string, Func<UpstreamCurlInvocation, Func<UpstreamCurlInvocation, Task<int>>, Task<int>>> PerlCommandScriptsFor(string sourceTreeFolder) =>
    new Dictionary<string, Func<UpstreamCurlInvocation, Func<UpstreamCurlInvocation, Task<int>>, Task<int>>>
    {
        [UpstreamChecksrcScript.ScriptName] = UpstreamChecksrcScript.RunAsync,
        [UpstreamManagenScript.ScriptName] = new UpstreamManagenScript(TimeProvider.System).RunAsync,
        [UpstreamTest1119Script.ScriptName] = UpstreamTest1119Script.RunAsync,
        [UpstreamTest1135Script.ScriptName] = UpstreamTest1135Script.RunAsync,
        [UpstreamTest1139Script.ScriptName] = UpstreamTest1139Script.RunAsync,
        [UpstreamTest1140Script.ScriptName] = UpstreamTest1140Script.RunAsync,
        [UpstreamTest1165Script.ScriptName] = UpstreamTest1165Script.RunAsync,
        [UpstreamTest1167Script.ScriptName] = UpstreamTest1167Script.RunAsync,
        [UpstreamRunTestsScript.ScriptName] = UpstreamRunTestsScript.RunAsync,
        [UpstreamTest1173Script.ScriptName] = UpstreamTest1173Script.RunAsync,
        [UpstreamTest1175Script.ScriptName] = UpstreamTest1175Script.RunAsync,
        [UpstreamTest1177Script.ScriptName] = UpstreamTest1177Script.RunAsync,
        [UpstreamTest1222Script.ScriptName] = UpstreamTest1222Script.RunAsync,
        [UpstreamTest1275Script.ScriptName] = UpstreamTest1275Script.RunAsync,
        [UpstreamTest1276Script.ScriptName] = UpstreamTest1276Script.RunAsync,
        [UpstreamTest1477Script.ScriptName] = UpstreamTest1477Script.RunAsync,
        [UpstreamTest1486Script.ScriptName] = UpstreamTest1486Script.RunAsync,
        [UpstreamTest1488Script.ScriptName] = UpstreamTest1488Script.RunAsync,
        [UpstreamTest1544Script.ScriptName] = UpstreamTest1544Script.RunAsync,
        [UpstreamTest1707Script.ScriptName] = (invocation, runCurl) => new UpstreamTest1707Script(sourceTreeFolder).RunAsync(invocation, runCurl),
        [UpstreamTest3772Script.ScriptName] = new UpstreamTest3772Script(TimeProvider.System).RunAsync,
        [UpstreamTest745Script.ScriptName] = UpstreamTest745Script.RunAsync,
        [UpstreamTest971Script.ScriptName] = UpstreamTest971Script.RunAsync,
    };
// A libtest case of a newer release names no <client><tool>: its "libtest" keyword stands for the tool
// lib%TESTNUMBER, which runtests.pl derives and the harness reads only from a <tool> line (the vendored
// cases still carry it). So a case with the keyword, no <tool> and no unittest feature gets that line.
static byte[] NameImpliedLibTestTool(byte[] testFile)
{
    string text = System.Text.Encoding.Latin1.GetString(testFile);
    const string ClientStart = "\n<client>\n";
    int client = text.IndexOf(ClientStart, StringComparison.Ordinal);
    int keywordsEnd = text.IndexOf("\n</keywords>", StringComparison.Ordinal);
    bool hasKeyword = keywordsEnd >= 0 && text[..(keywordsEnd + 1)].Contains("\nlibtest\n", StringComparison.Ordinal) && text.IndexOf("<keywords>", StringComparison.Ordinal) is var start and >= 0 && start < keywordsEnd;
    if (!hasKeyword || client < 0 || text.Contains("\n<tool>", StringComparison.Ordinal) || text.Contains("\nunittest\n", StringComparison.Ordinal))
    {
        return testFile;
    }

    return System.Text.Encoding.Latin1.GetBytes(text.Insert(client + ClientStart.Length, "<tool>\nlib%TESTNUMBER\n</tool>\n"));
}
static bool IsSelfTestRequest(string[] arguments) => arguments is ["--self-test"];

static async Task<int> RunSelfTestAsync()
{
    bool failed = false;
    void Check(bool passed, string check)
    {
        Console.WriteLine($"{(passed ? "PASS" : "FAIL")} {check}");
        failed |= !passed;
    }

    string Substitute(string line) =>
        System.Text.Encoding.Latin1.GetString(SubstituteHostVariables(System.Text.Encoding.Latin1.GetBytes(line), "/rel/tests"));

    Check(Substitute("%SRCDIR/data/data-xml1 %SRCDIR/..") == "/rel/tests/data/data-xml1 /rel/tests/..", "%SRCDIR is the tests folder, wherever it stands");
    Check(Substitute("%PWD/../docs/ %FILE_PWD") == "/rel/tests/../docs/ %FILE_PWD", "%PWD is the tests folder and %FILE_PWD is left to the runner");
    Check(Substitute("--proto-default file %PWD/%LOGDIR/test%TESTNUMBER.txt") == "--proto-default file %LOGDIR/test%TESTNUMBER.txt", "%PWD/%LOGDIR is reduced to the absolute %LOGDIR");
    Check(Substitute("%PERL %SRCDIR/libtest/test610.pl mkdir %LOGDIR/x") == "%PERL /rel/tests/libtest/test610.pl mkdir %LOGDIR/x", "%PERL is left for the runner, which binds it to the bare perl its interpretations recognise (BL-2857)");
    Check(Substitute("%PERL -e 1") == "%PERL -e 1", "%PERL before a one-liner is left for the runner");
    Check(Substitute("http://%HOSTIP:%HTTPPORT/1 100%") == "http://%HOSTIP:%HTTPPORT/1 100%", "other variables and a lone percent are untouched");

    string ImpliedTool(string file) => System.Text.Encoding.Latin1.GetString(NameImpliedLibTestTool(System.Text.Encoding.Latin1.GetBytes(file)));

    Check(ImpliedTool("<testcase>\n<info>\n<keywords>\nFTP\nlibtest\n</keywords>\n</info>\n<client>\n<server>\nftp\n</server>\n</client>\n</testcase>\n").Contains("<client>\n<tool>\nlib%TESTNUMBER\n</tool>\n<server>", StringComparison.Ordinal), "a libtest keyword with no <tool> names lib%TESTNUMBER (8.23.0's test520)");
    Check(ImpliedTool("<keywords>\nlibtest\n</keywords>\n<client>\n<tool>\nlib1\n</tool>\n</client>\n") == "<keywords>\nlibtest\n</keywords>\n<client>\n<tool>\nlib1\n</tool>\n</client>\n", "a case that names its <tool> is left as written");
    Check(ImpliedTool("<keywords>\nHTTP\n</keywords>\n<client>\n</client>\n") == "<keywords>\nHTTP\n</keywords>\n<client>\n</client>\n", "a case without the libtest keyword is left as written");
    // The runner, given a case's precheck as the tool leaves it, interprets the line rather than
    // skipping the case as "the harness does not interpret ..." (BL-2857): a printing one-liner
    // skips the case with what it printed, as runtests.pl does, and a test610.pl line runs.
    async Task<UpstreamCaseOutcome> RunPrecheckCase(string precheck)
    {
        string testCase = "<testcase>\n<info>\n<keywords>\nFILE\n</keywords>\n</info>\n<client>\n<server>\nfile\n</server>\n<name>\nself-test\n</name>\n"
            + $"<command>\nfile://localhost/%LOGDIR/x\n</command>\n<precheck>\n{precheck}\n</precheck>\n</client>\n<verify>\n</verify>\n</testcase>\n";
        // The runner refuses a log folder with a blank, as a temp folder under C:\Users\<first last> has.
        string temporaryFolder = Path.GetTempPath();
        DirectoryInfo logDirectory = temporaryFolder.Contains(' ', StringComparison.Ordinal)
            ? Directory.CreateDirectory(Path.Combine(AppContext.GetData("EntryPointFileDirectoryPath") as string ?? Environment.CurrentDirectory, $"gap-self-test-{Guid.NewGuid():N}"))
            : Directory.CreateTempSubdirectory("gap-self-test-");
        try
        {
            UpstreamCaseRunner runner = new(_ => Task.FromResult(0), OperatingSystem.IsWindows() ? UpstreamCurlPlatform.Windows : UpstreamCurlPlatform.Unix, TimeProvider.System, TimeSpan.FromSeconds(20));
            return await runner.RunAsync(1, SubstituteHostVariables(System.Text.Encoding.Latin1.GetBytes(testCase), "/rel/tests"), logDirectory.FullName.Replace('\\', '/'));
        }
        finally
        {
            DeleteLogDirectory(logDirectory);
        }
    }

    UpstreamCaseOutcome oneLiner = await RunPrecheckCase("%PERL -e \"print 'Test requires default test client host address' if('%CLIENTIP' ne '127.0.0.2');\"");
    Check(oneLiner.Kind == UpstreamCaseOutcomeKind.Skipped && oneLiner.Detail == "Test requires default test client host address", $"the runner interprets a %PERL -e precheck as the tool leaves it (got {oneLiner.Kind}: {oneLiner.Detail})");
    UpstreamCaseOutcome script = await RunPrecheckCase("%PERL %SRCDIR/libtest/test610.pl mkdir %LOGDIR/test610.dir");
    Check(!script.Detail.StartsWith("the harness does not interpret", StringComparison.Ordinal), $"the runner interprets a %PERL test610.pl precheck as the tool leaves it (got {script.Kind}: {script.Detail})");

    string Expand(string file) =>
        System.Text.Encoding.Latin1.GetString(ReplyEscapes.ExpandReplyHexEscapes(System.Text.Encoding.Latin1.GetBytes(file)));

    Check(Expand("<servercmd>\nREPLY PASS 230 logged\\x00 in\n</servercmd>") == "<servercmd>\nREPLY PASS 230 logged\0 in\n</servercmd>", "\\x00 in a REPLY line is a NUL byte (test2108)");
    Check(Expand("<servercmd>\nREPLY USER 331 \\x41\\x{42}\\x4 \\x5c\\x0d\\x0a!\n</servercmd>") == "<servercmd>\nREPLY USER 331 AB\u0004 \\\\\\r\\n!\n</servercmd>", "\\xHH, \\x{H} and \\xH expand; a backslash, CR or LF is left for the runner as \\\\, \\r, \\n");
    Check(Expand("<servercmd>\nREPLY PASS 230 a\\\\x41\\r\\n\\t\\@\n</servercmd>") == "<servercmd>\nREPLY PASS 230 a\\\\x41\\r\\n\\t\\@\n</servercmd>", "\\\\, \\r, \\n, \\t and \\@ are left for the runner, so \\\\x41 stays");
    Check(Expand("<servercmd>\nCAPA \\x41\n</servercmd>\n<data>\\x41</data>") == "<servercmd>\nCAPA \\x41\n</servercmd>\n<data>\\x41</data>", "only REPLY lines inside <servercmd> expand");
    Check(Expand("<servercmd>\nREPLYLF AUTH \\x2b\n</servercmd>") == "<servercmd>\nREPLYLF AUTH +\n</servercmd>", "a REPLYLF line expands as a REPLY line does (ftpserver.pl's REPLY(LF|) branch)");

    string[] disabledFile = ["# 1", "", "323", "  938 # SASL", "%if WinIDN", "165", "%endif", "%if win32", "%if !Unicode", "%if libidn2", "1560", "%else", "1561", "%endif", "1448", "%endif", "%endif"];
    string Disabled(params string[] features) =>
        string.Join(',', DisabledCases.Read(disabledFile, features.ToHashSet(StringComparer.Ordinal)).Order());
    Check(Disabled() == "323,938", "DISABLED: a listed number is disabled, a comment and a blank line are not, and a false %if hides its block");
    Check(Disabled("win32") == "323,938,1448,1561", "DISABLED: %if !<feature> holds without the feature, and %else takes the other branch");
    Check(Disabled("win32", "Unicode", "WinIDN") == "165,323,938", "DISABLED: nested blocks inside a false %if stay hidden");
    return failed ? 1 : 0;
}

// The commit of the checkout the app runs from, or "unknown" where git cannot tell.
static string ReadCommit()
{
    try
    {
        using Process git = Process.Start(new ProcessStartInfo("git", "rev-parse HEAD")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = AppContext.GetData("EntryPointFileDirectoryPath") as string ?? Environment.CurrentDirectory,
        })!;
        string commit = git.StandardOutput.ReadToEnd().Trim();
        git.WaitForExit();
        return git.ExitCode == 0 && commit.Length > 0 ? commit : "unknown";
    }
    catch (System.ComponentModel.Win32Exception)
    {
        return "unknown";
    }
}

// The tests folder %PWD and %SRCDIR name. An unquoted one holding a blank splits the command
// line (test3009, GF-0044), so then the release is copied to releaseCopy, which holds no blank
// when the log folder beside it holds none, and the copy's tests folder is named instead.
static string NameTestsFolder(string testsFolder, string releaseCopy)
{
    if (!testsFolder.Contains(' ', StringComparison.Ordinal))
    {
        return testsFolder;
    }

    CopyFolder(Path.GetDirectoryName(testsFolder)!, releaseCopy);
    return Path.Combine(releaseCopy, Path.GetFileName(testsFolder)).Replace('\\', '/');
}

// Copies a folder and everything under it, replacing what is already there.
static void CopyFolder(string source, string destination)
{
    foreach (string folder in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
    {
        Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, folder)));
    }

    Directory.CreateDirectory(destination);
    foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
    {
        File.Copy(file, Path.Combine(destination, Path.GetRelativePath(source, file)), overwrite: true);
    }
}

// A run that timed out may still hold a file open; the folder is left to the system then.
static void DeleteLogDirectory(DirectoryInfo logDirectory)
{
    try
    {
        logDirectory.Delete(recursive: true);
    }
    catch (IOException)
    {
    }
    catch (UnauthorizedAccessException)
    {
    }
}

// A copy of Curl.Conformance.UnitTests' InMemoryServerTcpDialer (internal there): dials every TCP
// connection TcpConnector opens into the case's in-memory server, the unspecified address failing
// to connect (test1293) and a refused connect reaching TcpConnector as the system reports one.
internal sealed class InMemoryServerTcpDialer(IConnector server) : ITcpDialer
{
    public async ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
    {
        if (endPoint.Address.Equals(IPAddress.Any) || endPoint.Address.Equals(IPAddress.IPv6Any))
        {
            throw new SocketException((int)SocketError.AddressNotAvailable);
        }

        ConnectResult connected = await server.ConnectAsync(new ConnectTarget(endPoint.Address.ToString(), endPoint.Port, false), cancellationToken);
        if (connected.IsConnectionRefused)
        {
            throw new SocketException((int)SocketError.ConnectionRefused);
        }

        IConnection connection = connected.Connection
            ?? throw new IOException($"The in-memory server refused the connection: {connected.ErrorMessage}");
        return new DialedTcpConnection(connection, connection.LocalEndPoint as IPEndPoint ?? new IPEndPoint(IPAddress.Loopback, 0));
    }

    public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
        DialAsync(endPoint, cancellationToken);

    public async ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken)
    {
        // A Unix socket has no port: the dial goes to %HTTPPORT, so a dial to %HTTPUNIXPATH reaches
        // the sws emulation, as upstream's http-unix server is sws (BL-2229, GF-0080).
        ConnectResult connected = await server.ConnectAsync(new ConnectTarget(address.Path, int.Parse(UpstreamCaseRunner.HttpPort, CultureInfo.InvariantCulture), false), cancellationToken);
        return connected.Connection
            ?? throw new IOException($"The in-memory server refused the connection: {connected.ErrorMessage}");
    }
}

// A copy of Curl.Conformance.UnitTests' LoopbackOnlyDnsResolver (internal there): an address literal
// is itself, localhost and every name under .localhost are ::1 and 127.0.0.1, ip6-localhost is ::1,
// and every other name does not resolve.
internal sealed class LoopbackOnlyDnsResolver : IDnsResolver
{
    public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken)
    {
        IReadOnlyList<IPAddress> addresses =
            IPAddress.TryParse(host.Trim('[', ']'), out IPAddress? literal) ? [literal]
            : string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase) ? [IPAddress.IPv6Loopback, IPAddress.Loopback]
            : string.Equals(host, "ip6-localhost", StringComparison.OrdinalIgnoreCase) ? [IPAddress.IPv6Loopback]
            : [];
        return ValueTask.FromResult(addresses);
    }
}

// The cases a release's tests/data/DISABLED lists, which upstream's runtests.pl does not run, so
// this tool skips them with Reason and the converter measures them excluded, disabled-upstream
// (BL-2027). The file is preprocessed as runtests.pl does: %if <feature>, %if !<feature>, %else
// and %endif nest and test the harness platform's features, as UpstreamTestConditionalLines does
// for a case; a kept line that starts with # (after spaces) is a comment, and any other kept line
// names the case of its first run of digits.
internal static class DisabledCases
{
    public const string Reason = "disabled upstream";

    public static IReadOnlySet<int> Read(IEnumerable<string> lines, IReadOnlySet<string> features)
    {
        HashSet<int> disabled = [];
        Stack<(bool Enclosing, bool Alternative)> open = new();
        bool show = true;
        foreach (string line in lines)
        {
            string trimmed = line.TrimStart(' ');
            if (trimmed.StartsWith("%if ", StringComparison.Ordinal))
            {
                string condition = new([.. trimmed[4..].TakeWhile(character => char.IsAsciiLetterOrDigit(character) || character is '!' or '_' or '-')]);
                bool holds = features.Contains(condition.TrimStart('!')) != condition.StartsWith('!');
                open.Push((show, show && !holds));
                show = show && holds;
            }
            else if (trimmed.StartsWith("%else", StringComparison.Ordinal) && open.Count > 0)
            {
                show = open.Peek().Alternative;
            }
            else if (trimmed.StartsWith("%endif", StringComparison.Ordinal) && open.Count > 0)
            {
                show = open.Pop().Enclosing;
            }
            else if (show && !trimmed.StartsWith('#') && FirstNumber(trimmed) is int number)
            {
                disabled.Add(number);
            }
        }

        return disabled;
    }

    private static int? FirstNumber(string line)
    {
        int start = line.AsSpan().IndexOfAnyInRange('0', '9');
        if (start < 0)
        {
            return null;
        }

        int end = start;
        while (end < line.Length && char.IsAsciiDigit(line[end]))
        {
            end++;
        }

        return int.TryParse(line.AsSpan(start, end - start), NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number : null;
    }
}

// Expands the Perl hex escapes \xHH and \x{H...} in the REPLY lines of a case's <servercmd>, as
// ftpserver.pl's eval "qq{...}" of the reply text does (test2108's "logged\x00 in" sends a real NUL,
// BL-2012). \r, \n, \t, \\ and any other backslash pair are left as written: the runner's
// LineProtocolServerCommands expands those itself, so a pair is copied whole and "\\x00" stays a
// backslash before x00; an expanded backslash, CR or LF (\x5c, \x0d, \x0a) is written as \\, \r or
// \n, so the runner expands it and the case's lines stay as they were.
internal static class ReplyEscapes
{
    public static byte[] ExpandReplyHexEscapes(byte[] testFile)
    {
        string text = System.Text.Encoding.Latin1.GetString(testFile);
        int start = text.IndexOf("<servercmd>", StringComparison.Ordinal);
        int end = start < 0 ? -1 : text.IndexOf("</servercmd>", start, StringComparison.Ordinal);
        if (end < 0 || !text.AsSpan(start, end - start).Contains("\\x", StringComparison.Ordinal))
        {
            return testFile;
        }

        string[] lines = text[start..end].Split('\n');
        for (int index = 0; index < lines.Length; index++)
        {
            if (lines[index].TrimStart().StartsWith("REPLY ", StringComparison.Ordinal) || lines[index].TrimStart().StartsWith("REPLYLF ", StringComparison.Ordinal))
            {
                lines[index] = ExpandHexEscapes(lines[index]);
            }
        }

        return System.Text.Encoding.Latin1.GetBytes(string.Concat(text.AsSpan(0, start), string.Join('\n', lines), text.AsSpan(end)));
    }

    // One REPLY line with its \xHH and \x{H...} escapes expanded (Perl takes up to two hex digits
    // after \x, none giving NUL, and any number inside braces); every other backslash pair is copied whole.
    private static string ExpandHexEscapes(string line)
    {
        System.Text.StringBuilder expanded = new();
        for (int index = 0; index < line.Length; index++)
        {
            if (line[index] != '\\' || index + 1 >= line.Length)
            {
                expanded.Append(line[index]);
                continue;
            }

            if (line[index + 1] != 'x')
            {
                expanded.Append(line, index, 2);
                index++;
                continue;
            }

            (string digits, int resume) = ReadHexDigits(line, index + 2);
            int value = digits.Length == 0 ? 0 : int.Parse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture) & 0xFF;
            expanded.Append(value switch { '\\' => "\\\\", '\r' => "\\r", '\n' => "\\n", _ => ((char)value).ToString() });
            index = resume - 1;
        }

        return expanded.ToString();
    }

    // The hex digits after \x at digitsStart - inside braces, or up to two bare ones - and the index after them.
    private static (string Digits, int Resume) ReadHexDigits(string line, int digitsStart)
    {
        if (digitsStart < line.Length && line[digitsStart] == '{' && line.IndexOf('}', digitsStart) is int close and > 0)
        {
            return (line[(digitsStart + 1)..close], close + 1);
        }

        int digitsEnd = digitsStart;
        while (digitsEnd < line.Length && digitsEnd - digitsStart < 2 && Uri.IsHexDigit(line[digitsEnd]))
        {
            digitsEnd++;
        }

        return (line[digitsStart..digitsEnd], digitsEnd);
    }
}

// The servers and certificate folder every case's runner gets (BL-2233), built once per run.
sealed record UpstreamServers(UpstreamSshServer Ssh, UpstreamHttp2Server Http2, UpstreamHttp3Server Http3, string CertificateDirectory);

// The ported libtest programs a <tool> case's program runs from, over the managed engine, as
// UpstreamConformanceTests.LibTests and CreateEngine give them (both internal there): every TCP dial reaches the
// case's in-memory servers, names resolve to loopback but test1592's host, whose lookup never answers, the case's
// <setenv> is the proxy environment, signing is at the epoch, NTLM is hand built, and under CURL_ENTROPY the
// WebSocket, Digest and MIME form values follow the debug build's forced sequence. lib670's pause is taken off the
// wall clock (ADR-1169).
internal static class MeasuredLibTests
{
    internal static readonly UpstreamLibTests Programs = new(
        new LibTestPrograms(LibTestPrograms.Ported.ProgramNames.Select(name => name == Lib670WithItsPauseSkipped.Name ? new Lib670WithItsPauseSkipped() : LibTestPrograms.Ported.Find(name)!)),
        CreateEngine);

    private static ICurlEngine CreateEngine(UpstreamCurlInvocation invocation) =>
        new ManagedCurlEngine(
            TimeProvider.System,
            createDispatcher: null,
            CurlEasyErrorText.Of,
            name => invocation.EnvironmentVariables.GetValueOrDefault(name),
            new EngineDialing(new InMemoryServerTcpDialer(invocation.Connector), new StalledLookupDnsResolver(new LoopbackOnlyDnsResolver(), TimeProvider.System), invocation.DatagramConnector, invocation.ConnectionListener, UsesHandBuiltNtlm: true, SuppliedSockets: invocation.SocketPairs),
            signingClock: SigningClockFor(invocation.EnvironmentVariables),
            webSocketRandomSource: WebSocketRandomSourceFor(invocation.EnvironmentVariables),
            standardInput: invocation.StandardInput,
            stopsFirstFtpTransferBeforePwd: invocation.EnvironmentVariables.ContainsKey("CURL_FTP_PWD_STOP"),
            createFormBoundary: invocation.EnvironmentVariables.GetValueOrDefault("CURL_ENTROPY") is { } entropy ? () => ForcedEntropyFormBoundary.Of(entropy) : null,
            standardError: invocation.StandardError);

    private static IWebSocketRandomSource? WebSocketRandomSourceFor(IReadOnlyDictionary<string, string> environment) =>
        environment.GetValueOrDefault("CURL_ENTROPY") is { } entropy ? new ForcedEntropyWebSocketRandomSource(entropy)
        : environment.ContainsKey("CURL_WS_FORCE_ZERO_MASK") ? new ZeroMaskWebSocketRandomSource()
        : null;

    // The signing time of upstream's debug build under CURL_FORCETIME: CURL_HTTPSIG_CREATED seconds after the epoch
    // when the case sets it (test5004), else the epoch itself.
    private static FixedClock SigningClockFor(IReadOnlyDictionary<string, string> environment) =>
        environment.GetValueOrDefault("CURL_HTTPSIG_CREATED") is { } created && long.TryParse(created, NumberStyles.None, CultureInfo.InvariantCulture, out long seconds)
            ? new FixedClock(DateTimeOffset.FromUnixTimeSeconds(seconds))
            : new FixedClock(DateTimeOffset.UnixEpoch);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    // Copy of UpstreamConformanceTests.Lib670WithItsPauseSkipped: lib670 (cases 670 to 673) over a PauseSkippingClock.
    private sealed class Lib670WithItsPauseSkipped : ILibTest
    {
        internal const string Name = "lib670";

        public string ProgramName => Name;

        public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken) =>
            new Lib670(new PauseSkippingClock()).RunAsync(context, cancellationToken);
    }

    // Copy of UpstreamConformanceTests.PauseSkippingClock: the system clock, but every reading after the first, the
    // moment lib670's pause began, is Lib670.PauseSeconds later.
    private sealed class PauseSkippingClock : TimeProvider
    {
        private int readings;

        public override long GetTimestamp() =>
            TimeProvider.System.GetTimestamp() + (Interlocked.Increment(ref readings) == 1 ? 0 : Lib670.PauseSeconds * TimestampFrequency);
    }
}
