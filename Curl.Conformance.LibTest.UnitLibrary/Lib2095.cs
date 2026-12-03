using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib2095.c</c> (curl 8.23.0): client authentication from memory. Given the URL <c>check</c>, it only asks whether
/// <c>CURLOPT_SSLCERT_BLOB</c> and then <c>CURLOPT_SSLKEY_BLOB</c> are supported, writing
/// <c>CURLOPT_SSLCERT_BLOB is not supported</c> or <c>CURLOPT_SSLKEY_BLOB is not supported</c> on stdout for the one that
/// is not and ending with its code. Otherwise it makes one verbose GET with headers, user agent
/// <c>CURLOPT_SSLCERT_BLOB</c>, of the URL: the CA file <c>libtest_arg2</c> as <c>CURLOPT_CAINFO_BLOB</c> (a file
/// that cannot be read sets nothing), the certificate file <c>libtest_arg3</c> as <c>CURLOPT_SSLCERT_BLOB</c> (a file
/// that cannot be read ends the program with <see cref="CurlCode.OutOfMemory"/>) and the key file <c>libtest_arg4</c> as
/// <c>CURLOPT_SSLKEY_BLOB</c> (a file that cannot be read sets nothing and the transfer goes on), each copied from the
/// file's bytes. The body and headers go to stdout; the program ends with the transfer's code.
/// </summary>
public sealed class Lib2095 : ILibTest
{
    /// <summary>The URL that asks only whether the blob options are supported.</summary>
    public const string CheckUrl = "check";

    /// <summary>The user agent the transfer sends.</summary>
    public const string UserAgent = "CURLOPT_SSLCERT_BLOB";

    /// <inheritdoc/>
    public string ProgramName => "lib2095";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken) =>
        LibTestRun.WithMacroLibraryAsync(context, (steps, library) => TestAsync(context, steps, library, cancellationToken));

    /// <summary>The program's body after <c>curl_global_init</c>, which upstream does not check.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <param name="cancellationToken">Stops the transfer.</param>
    /// <returns>A task that completes when the program reaches <c>curl_global_cleanup</c>.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static async ValueTask TestAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(library);
        steps.Result = context.Url == CheckUrl
            ? await CheckBlobOptionsAsync(context, library).ConfigureAwait(false)
            : await TransferWithBlobsAsync(context, library, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// <c>t2095_loadfile</c>: the bytes of <paramref name="path"/>.
    /// </summary>
    /// <param name="path">The file to read, or <see langword="null"/>.</param>
    /// <returns>The file's bytes, or <see langword="null"/> when there is no path or the file cannot be read.</returns>
    public static byte[]? LoadFile(string? path)
    {
        if (path is null)
        {
            return null;
        }

        try
        {
            return File.ReadAllBytes(path);
        }
        catch (SystemException)
        {
            // Whatever stops the file being read (missing, a directory, no permission, a malformed path): fopen fails.
            return null;
        }
    }

    private static async ValueTask<CurlCode> CheckBlobOptionsAsync(LibTestContext context, CurlLibrary library)
    {
        CurlEasy? easy = library.IsCleanedUp ? null : library.EasyInit();
        if (easy is null)
        {
            return CurlCode.Ok;
        }

        await using (easy.ConfigureAwait(false))
        {
            return CheckBlobOptions(context, easy.SetOption);
        }
    }

    /// <summary>
    /// The <c>check</c> branch: sets one byte as <c>CURLOPT_SSLCERT_BLOB</c> and, when that is accepted, as
    /// <c>CURLOPT_SSLKEY_BLOB</c>, naming on stdout the option that is not supported.
    /// </summary>
    /// <param name="context">The program's context.</param>
    /// <param name="setOption">Sets an option on the handle, answering its code.</param>
    /// <returns>The code of the last option set.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static CurlCode CheckBlobOptions(LibTestContext context, Func<CurlOption, object?, CurlCode> setOption)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(setOption);
        byte[] blob = "x"u8.ToArray();
        CurlCode result = setOption(CurlOption.SslcertBlob, blob);
        if (result != CurlCode.Ok)
        {
            WriteLine(context, "CURLOPT_SSLCERT_BLOB is not supported");
            return result;
        }

        result = setOption(CurlOption.SslkeyBlob, blob);
        if (result != CurlCode.Ok)
        {
            WriteLine(context, "CURLOPT_SSLKEY_BLOB is not supported");
        }

        return result;
    }

    private static async ValueTask<CurlCode> TransferWithBlobsAsync(LibTestContext context, CurlLibrary library, CancellationToken cancellationToken)
    {
        CurlEasy? easy = library.IsCleanedUp ? null : library.EasyInit();
        if (easy is null)
        {
            context.StandardError.Write("curl_easy_init() failed\n");
            return CurlCode.FailedInit;
        }

        await using (easy.ConfigureAwait(false))
        {
            CurlCode result = SetTransferOptions(context, easy.SetOption);
            return result == CurlCode.Ok ? await easy.PerformAsync(cancellationToken).ConfigureAwait(false) : result;
        }
    }

    /// <summary>
    /// The options of the transfer: verbose, headers, the URL, the user agent and the three blobs read from the files
    /// <c>libtest_arg2</c>, <c>libtest_arg3</c> and <c>libtest_arg4</c>.
    /// </summary>
    /// <param name="context">The program's context.</param>
    /// <param name="setOption">Sets an option on the handle, answering its code.</param>
    /// <returns>
    /// <see cref="CurlCode.Ok"/>, or the code of the certificate or key blob that was refused, or
    /// <see cref="CurlCode.OutOfMemory"/> when the certificate file cannot be read.
    /// </returns>
    private static CurlCode SetTransferOptions(LibTestContext context, Func<CurlOption, object?, CurlCode> setOption)
    {
        _ = setOption(CurlOption.Writefunction, (WriteCallback)(data => WriteOutput(context, data)));
        _ = setOption(CurlOption.Verbose, 1L);
        _ = setOption(CurlOption.Header, 1L);
        _ = setOption(CurlOption.Url, context.Url);
        _ = setOption(CurlOption.Useragent, UserAgent);
        if (LoadFile(context.Argument2) is { } authority)
        {
            _ = setOption(CurlOption.CainfoBlob, authority);
        }

        CurlCode result = SetBlobFromFile(setOption, CurlOption.SslcertBlob, context.Argument3, CurlCode.OutOfMemory);
        return result == CurlCode.Ok ? SetBlobFromFile(setOption, CurlOption.SslkeyBlob, context.Argument4, CurlCode.Ok) : result;
    }

    private static CurlCode SetBlobFromFile(Func<CurlOption, object?, CurlCode> setOption, CurlOption option, string? path, CurlCode whenUnreadable) =>
        LoadFile(path) is { } bytes ? setOption(option, bytes) : whenUnreadable;
    private static long WriteOutput(LibTestContext context, ReadOnlySpan<byte> data)
    {
        context.StandardOutput.Write(data);
        return data.Length;
    }

    private static void WriteLine(LibTestContext context, string text)
    {
        using StreamWriter writer = LibTestRun.StandardOutputWriter(context);
        writer.Write(text);
        writer.Write('\n');
    }
}
