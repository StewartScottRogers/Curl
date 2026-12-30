using System.Globalization;
using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Extension.Composition;
using Curl.Protocol.Abstractions;
using Libcurl.Mime;
using Libcurl.Options;

namespace Curl.Console;

// Performing an attempt through the easy handle.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Sets what stays the same for every attempt of the transfer on its easy handle: on the hooks, the option
    /// group's easy options less what <c>curl_easy_setopt</c> sets (<see cref="EasySetoptsFromCommandLine.KeptOnHooks" />);
    /// through <c>curl_easy_setopt</c>, the transfer URL as <c>CURLOPT_URL</c> and every behaviour, transfer (with the
    /// transfer's <c>-T</c> upload), network, TLS, authentication, proxy, HTTP and protocol option the command line sets
    /// (ADR-0631, ADR-0642, ADR-0652), and the <c>-F</c> form as <c>CURLOPT_MIMEPOST</c> when
    /// <see cref="CurlMimeFromFormBody" /> can build it; then the tool's own settings,
    /// and the run's diagnostic log, which the handle's <c>-Y</c>/<c>-y</c> and <c>-m</c> watchdogs write to.
    /// </summary>
    /// <param name="easy">The transfer's easy handle.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="attempt">What each attempt is built from.</param>
    /// <returns><see langword="null" />, or the transfer's failure when libcurl refused a <c>curl_easy_setopt</c> call.</returns>
    private TransferResult? SetUpToolEasy(ToolEasyHandle easy, CommandLineOptions options, TransferAttemptPieces attempt)
    {
        Api.Options.EasyOptions groups = EasyOptionsFromCommandLine.EasyOptionsOf(options, url: null) with { Transfer = attempt.Transfer };
        // Never freed here: libcurl reads a CURLOPT_MIMEPOST structure at each perform and posts nothing once it is
        // freed (ADR-0675), and the tool keeps its form until the transfer ends, as curl's tool frees it at cleanup.
        CurlMime? form = CurlMimeFromFormBody.Of(engine.MimeInit, groups.Http.MimePost);
        Api.Options.EasyOptions hooks = EasySetoptsFromCommandLine.KeptOnHooks(groups);
        hooks = hooks with { Network = hooks.Network with { HostProtocolNames = ExtensionListing.Schemes(EnvironmentVariables) } };
        easy.Hooks.Options = form is null ? hooks : hooks with { Http = hooks.Http with { MimePost = null } };

        // CURLOPT_URL takes any string, so its answer is always CURLE_OK.
        _ = easy.Easy.SetOption(CurlOption.Url, StyledHeaderBaseUrl(attempt.Url));
        easy.Hooks.ToolSettings = EasyOptionsFromCommandLine.TransferSettingsOf(options, attempt.Url);
        easy.Hooks.Host = EasyTransferHost.Library with { DiagnosticLog = diagnosticLog };
        return easy.SetOptions([.. easySetoptsOf(groups), .. FormSetoptOf(form)], ParsesAsNtlmBuild);
    }

    /// <summary>
    /// The <c>CURLOPT_MIMEPOST</c> call for the transfer's <c>-F</c> form, after the option groups' calls; none when
    /// there is no form or it stays on the hooks.
    /// </summary>
    /// <param name="form">The built form, or <see langword="null" />.</param>
    /// <returns>The call, or none.</returns>
    private static EasySetopt[] FormSetoptOf(CurlMime? form) => form is null ? [] : [new EasySetopt(CurlOption.Mimepost, form)];

    /// <summary>
    /// Performs one attempt through <paramref name="easy" /> (ADR-0552, BL-2394): hands it the attempt's
    /// outputs, inputs and transfer URL, the running transfer's events and progress, and the runner's follower and
    /// context factory, calls <see cref="Libcurl.Easy.CurlEasy.PerformAsync" /> (<c>curl_easy_perform</c>) for a serial
    /// transfer, or <see cref="ParallelTransferMulti.PerformAsync" /> through the run's multi handle for a <c>-Z</c> one
    /// (ADR-0628), whose engine transfer builds the attempt's context and starts its watchdogs itself, and takes the
    /// attempt's whole result back from the hooks.
    /// </summary>
    /// <param name="easy">The transfer's easy handle, set up by <see cref="SetUpToolEasy" />.</param>
    /// <param name="follower">Performs the attempt, following redirects under <c>-L</c>.</param>
    /// <param name="attempt">What the attempt is built from.</param>
    /// <param name="resumeFrom">The <c>-C</c> offset the attempt resumes from, or <see langword="null" />.</param>
    /// <returns>The attempt's result.</returns>
    private async Task<TransferResult> PerformThroughEasyAsync(ToolEasyHandle easy, RedirectFollower follower, TransferAttemptPieces attempt, long? resumeFrom)
    {
        RunningTransferState state = Running;
        state.KeptEtag = null;
        IToolEasyTransfer hooks = easy.Hooks;
        hooks.ToolOutputs = attempt.Outputs();
        hooks.ToolInputs = attempt.Inputs(resumeFrom) with { Url = attempt.Url };
        (ITransferEvents events, CancellationToken abortToken) = EventsAndAbortTokenOf(state);
        hooks.ToolEvents = new EngineToolTransferEvents(events, state, ConnectionIdTakerFor(state));
        hooks.ToolProgress = new EngineToolTransferProgress(state.Progress, abortToken);
        hooks.ToolDispatch = new EngineToolTransferDispatch(follower, transferContextFactory);
        _ = parallelRun is null
            ? await easy.Easy.PerformAsync(CancellationToken.None).ConfigureAwait(false)
            : await parallelRun.Transfers!.PerformAsync(easy.Easy, abortToken).ConfigureAwait(false);
        return hooks.LastResult!;
    }

    /// <summary>
    /// Gives the events an attempt reports to and the token that aborts it: under <c>-Z</c> the transfer's events
    /// watched for its connecting (<see cref="ConnectWatchingTransferEvents" />) and for a follow-up request being sent
    /// (<see cref="FollowUpRequestReportingTransferEvents" />), and its own part in the
    /// <c>--fail-early</c> abort (<see cref="ParallelRun.AbortOf" />).
    /// </summary>
    /// <param name="state">The running transfer.</param>
    /// <returns>The events and the token.</returns>
    private (ITransferEvents Events, CancellationToken AbortToken) EventsAndAbortTokenOf(RunningTransferState state)
    {
        if (parallelRun is null)
        {
            return (state.Events, state.AbortToken);
        }

        ParallelTransferAbort abort = parallelRun.AbortOf(state);
        ParallelHostQueue hosts = parallelRun.Hosts;
        ITransferEvents watched = new ConnectWatchingTransferEvents(state.Events, abort);
        return (new FollowUpRequestReportingTransferEvents(watched, () => StartTransfersFreedByAFollowUp(hosts)), abort.Token);
    }

    /// <summary>Starts the <c>-Z</c> transfers that a transfer's follow-up request stops holding for their host.</summary>
    /// <param name="hosts">The run's host queue.</param>
    private static void StartTransfersFreedByAFollowUp(ParallelHostQueue hosts)
    {
        hosts.NoteFollowUpRequestSent();
        hosts.StartReleased();
    }

    /// <summary>Tells whether <paramref name="scheme" /> is <c>http</c> or <c>https</c>.</summary>
    /// <param name="scheme">The scheme, in lower case.</param>
    /// <returns><see langword="true" /> for <c>http</c> and <c>https</c>.</returns>
    private static bool IsHttpScheme(string scheme) => scheme is "http" or "https";
}
