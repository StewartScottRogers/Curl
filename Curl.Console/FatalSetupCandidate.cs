using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// A transfer of a <c>-Z</c> run's first batch that is set up to fail fatally (exit 43 or 48) once it connects: an
/// <c>rtsp</c> transfer given a <c>Session</c> <c>-H</c> header or a <c>telnet</c> one given an unknown <c>-t</c>
/// option.
/// </summary>
/// <param name="NoteBatchSetUp">
/// Notes every transfer of the batch in the <c>--libcurl</c> source, in set-up order, as curl has written them all
/// before any is performed.
/// </param>
/// <param name="Perform">
/// Performs the transfer. Gives its failure when it failed fatally, otherwise <see langword="null" />, with what
/// reports it.
/// </param>
internal sealed record FatalSetupCandidate(
    Func<Task> NoteBatchSetUp,
    Func<Task<(TransferResult? FatalFailure, Func<Task> Report)>> Perform);
