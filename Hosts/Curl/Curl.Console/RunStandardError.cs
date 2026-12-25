namespace Curl.Console;

/// <summary>
/// The run's standard error as the extensions see it: <see cref="Writer" />, which the extension hooks are lent
/// (ADR-1635), and <see cref="Redirected" />, for the programs extension handlers start (BL-7351). The composition needs
/// it before the runner exists, and it must follow the runner's <c>--stderr</c> (BL-7340), so the runner is given to it
/// once built (<see cref="Following" />); no hook or handler runs before that.
/// </summary>
internal sealed class RunStandardError
{
    private CurlCommandRunner? followed;

    public RunStandardError() => Writer = new CurrentStandardErrorWriter(() => followed!.CurrentStandardError);

    /// <summary>Gets the writer over <see cref="CurlCommandRunner.CurrentStandardError" /> as it stands at each write.</summary>
    public TextWriter Writer { get; }

    /// <summary>Gives where <c>--stderr</c> has sent standard error, or <see langword="null" /> while it is the process's own.</summary>
    /// <returns><see cref="CurlCommandRunner.RedirectedStandardError" /> as it stands now.</returns>
    public Stream? Redirected() => followed!.RedirectedStandardError;

    /// <summary>Makes <see cref="Writer" /> write where <paramref name="runner" /> writes its standard error.</summary>
    /// <param name="runner">The run's runner.</param>
    /// <returns><paramref name="runner" />.</returns>
    public CurlCommandRunner Following(CurlCommandRunner runner)
    {
        followed = runner;
        return runner;
    }
}
