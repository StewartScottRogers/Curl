namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib2380.c</c>: upstream lowers <c>RLIMIT_FSIZE</c> to 50 bytes and checks that <c>curl_mfprintf</c> to the file
/// <c>argv[1]</c> fails on the second 49-byte line, but compiles that only where <c>getrlimit</c>, <c>setrlimit</c>,
/// <c>RLIMIT_FSIZE</c> and <c>SIGXFSZ</c> all exist. Windows has none of them, so this is the program as the Windows build of
/// curl ships it: <c>test()</c> does nothing and succeeds, as <see cref="Lib1587"/> does without OpenSSL. The .NET base
/// class library has no per-process file size limit to lower, so the check is not made on other platforms either.
/// </summary>
public sealed class Lib2380 : ILibTest
{
    /// <inheritdoc/>
    public string ProgramName => "lib2380";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken) =>
        Task.FromResult(LibTestResult.Success);
}
