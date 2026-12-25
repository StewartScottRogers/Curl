namespace Curl.Extension.Abstractions.Certificates;

/// <summary>
/// Carries a certificate check's refusal of a DNS resolver's own server to the transfer whose host name that resolver
/// was looking up (ADR-1703). A resolver answers a refused server with no addresses, so the transfer's connect ends with
/// <c>Could not resolve host</c> and no reason. The transfer's connector and datagram connector run their connect inside
/// <see cref="NamedInFailureOfAsync{TResult}" />; a check that refuses a chain during it can only be judging a connection
/// the connect needed first, and its refusal is added to the failure's message.
/// </summary>
internal sealed class ResolverCertificateRefusal
{
    // The connect a check runs inside, if any. It follows the asynchronous flow because IDnsResolver, between the two, has no place for a refusal.
    private static readonly AsyncLocal<ResolverCertificateRefusal?> EnclosingConnect = new();

    private string? _firstRefusal;

    /// <summary>Notes a refusal for the connect it happened inside; does nothing outside one, as for a transfer's own server.</summary>
    /// <param name="option">The option whose check refused.</param>
    /// <param name="refusal">The check's message.</param>
    internal static void Note(ExtensionOption option, string refusal)
    {
        if (EnclosingConnect.Value is { } connect)
        {
            string optionName = $"--{option.Name}";
            string named = refusal.StartsWith(optionName, StringComparison.Ordinal) ? refusal : $"{optionName}: {refusal}";
            Interlocked.CompareExchange(ref connect._firstRefusal, named, null);
        }
    }

    /// <summary>Runs a connect and adds the refusal of its resolver's server, if one was noted during it, to a name that did not resolve.</summary>
    /// <typeparam name="TResult">The connect's result.</typeparam>
    /// <param name="connect">Runs the connect.</param>
    /// <param name="failureOf">Gives the result's exit code and message.</param>
    /// <param name="withMessage">Gives the result with another message.</param>
    /// <returns>The connect's result, its message naming the option whose check refused the resolver's server.</returns>
    internal static async ValueTask<TResult> NamedInFailureOfAsync<TResult>(Func<ValueTask<TResult>> connect, Func<TResult, (CurlExitCode ExitCode, string? Message)> failureOf, Func<TResult, string, TResult> withMessage)
    {
        ResolverCertificateRefusal enclosing = new();
        EnclosingConnect.Value = enclosing;
        TResult result = await connect().ConfigureAwait(false);
        (CurlExitCode exitCode, string? message) = failureOf(result);
        return enclosing._firstRefusal is { } refusal && exitCode is (CurlExitCode.CouldntResolveHost or CurlExitCode.CouldntResolveProxy)
            ? withMessage(result, $"{message} (DNS resolver refused: {refusal})")
            : result;
    }
}
