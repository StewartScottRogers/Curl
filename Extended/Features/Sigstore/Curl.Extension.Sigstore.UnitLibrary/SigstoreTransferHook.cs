using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.Sigstore;

/// <summary>
/// The <c>--sigstore-bundle</c> transfer hook (ADR-1101). It runs curl's transfer with the body held back, the headers
/// written as they arrive, and writes the body only when <see cref="SigstoreVerification" /> passes it. A body that fails
/// is not written and the transfer fails with exit code 60; a transfer that fails itself is returned as it is.
/// </summary>
/// <param name="expectation">The bundle, identity, issuer and roots the user gave.</param>
internal sealed class SigstoreTransferHook(SigstoreExpectation expectation) : ITransferHook
{
    /// <summary>Gets what the download is verified against.</summary>
    public SigstoreExpectation Expectation => expectation;

    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next)
    {
        if (expectation.BundlePath is not { } bundlePath)
        {
            return TransferResult.Failure(CurlExitCode.FailedInit, $"{expectation.CompanionsGiven} needs --sigstore-bundle");
        }

        if (!expectation.IsComplete)
        {
            return TransferResult.Failure(CurlExitCode.FailedInit, SigstoreExpectation.BundleNeedsCompanions);
        }

        if (await ReadBundleAsync(bundlePath, context.CancellationToken) is not { } bundle)
        {
            return TransferResult.Failure(CurlExitCode.ReadError, $"--sigstore-bundle: {bundlePath} is not a readable Sigstore bundle");
        }

        if (await ReadTrustedRootAsync(context.CancellationToken) is not { } trustedRoot)
        {
            return TransferResult.Failure(CurlExitCode.ReadError, $"--sigstore-trusted-root: {expectation.TrustedRootPath} is not a readable Sigstore trusted root");
        }

        if (expectation.RootPath is not { } rootPath)
        {
            return await VerifiedTransferAsync(context, next, bundle, trustedRoot);
        }

        return ReadRoots(rootPath) is { Count: > 0 } roots
            ? await VerifiedTransferAsync(context, next, bundle, trustedRoot with { CertificateAuthorities = [new(roots, ValidityPeriod.Always)] })
            : TransferResult.Failure(CurlExitCode.ReadError, $"--sigstore-root: {rootPath} holds no readable PEM certificate");
    }

    private async Task<TransferResult> VerifiedTransferAsync(ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next, SigstoreBundle bundle, SigstoreTrustedRoot trustedRoot)
    {
        using MemoryStream body = new();
        var result = await next(context.WithOutputs(body, context.HeaderOutput, context.DumpHeaderOutput));
        if (!result.IsSuccess || IsFollowedRedirect(context, result))
        {
            return result;
        }

        if (SigstoreVerification.FailureOf(body.GetBuffer().AsSpan(0, (int)body.Length), bundle, trustedRoot, expectation.Identity!, expectation.Issuer) is { } failure)
        {
            return TransferResult.Failure(CurlExitCode.PeerFailedVerification, $"--sigstore-bundle: {failure}", result.BytesTransferred);
        }

        body.Position = 0;
        await body.CopyToAsync(context.Output, context.CancellationToken);
        return result;
    }

    // With -L the redirect follower calls the hook once per hop; only the last response's body is the output, so a followed hop's body is dropped unjudged (BL-5149).
    private static bool IsFollowedRedirect(ITransferContext context, TransferResult result) =>
        context.Http is { FollowRedirects: true } http && MayFollowAnother(http) && IsRedirect(result);

    private static bool MayFollowAnother(Curl.Protocol.Abstractions.HttpRequestOptions http) =>
        http.MaxRedirects < 0 || http.RedirectsFollowed < http.MaxRedirects;

    private static bool IsRedirect(TransferResult result) =>
        result.Report is { ResponseCode: >= 300 and < 400, RedirectUrl: not null };

    private static async Task<SigstoreBundle?> ReadBundleAsync(string bundlePath, CancellationToken cancellationToken) =>
        await ReadFileAsync(bundlePath, cancellationToken) is { } json ? SigstoreBundle.Parse(json) : null;

    private async Task<SigstoreTrustedRoot?> ReadTrustedRootAsync(CancellationToken cancellationToken)
    {
        if (expectation.TrustedRootPath is not { } path)
        {
            return SigstoreTrustedRoot.PublicRekorOnly;
        }

        return await ReadFileAsync(path, cancellationToken) is { } json ? SigstoreTrustedRoot.Parse(json) : null;
    }

    private static async Task<byte[]?> ReadFileAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            return await File.ReadAllBytesAsync(path, cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    private static X509Certificate2Collection? ReadRoots(string path)
    {
        try
        {
            X509Certificate2Collection roots = [];
            roots.ImportFromPemFile(path);
            return roots;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or CryptographicException)
        {
            return null;
        }
    }
}
