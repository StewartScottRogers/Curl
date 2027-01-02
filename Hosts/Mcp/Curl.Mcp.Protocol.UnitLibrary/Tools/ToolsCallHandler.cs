using System.Globalization;
using System.Text.Json;
using Curl.Mcp.Protocol.JsonRpc;
using Curl.Mcp.Protocol.Model;
using Curl.Mcp.Protocol.Server;

namespace Curl.Mcp.Protocol.Tools;

/// <summary>
/// Answers <c>tools/call</c>: finds the tool by <c>name</c> and runs it with the request's <c>arguments</c>
/// object (an empty object when absent). A missing <c>name</c>, an unknown tool or <c>arguments</c> that is
/// not an object is a -32602 error; a tool's failure result is passed through with <c>isError</c> true; an
/// exception a tool throws becomes the tool-error result <c>An error occurred invoking '&lt;name&gt;'.</c>,
/// as the SDK 2.2.0 server answered, unless it is the cancellation of the request. A call that runs past the
/// time limit is cancelled, abandoned and answered with a tool error; while the guard says the tools are off
/// line, no tool runs and its text is the tool error (ADR-2073).
/// </summary>
public sealed class ToolsCallHandler : IMcpMethodHandler, IMcpClientListener
{
    /// <summary>The time a tool call may take when none is given: 300 seconds.</summary>
    public static readonly TimeSpan DefaultTimeLimit = TimeSpan.FromSeconds(300);

    private readonly TimeSpan _timeLimit;

    private readonly TimeProvider _timeProvider;

    private readonly IMcpToolCallGuard? _guard;
    private static readonly JsonElement EmptyArguments = JsonDocument.Parse("{}").RootElement.Clone();

    private readonly McpServerRegistry _registry;

    private readonly Action<string> _logFailure;

    /// <summary>Initializes a new instance of the <see cref="ToolsCallHandler" /> class.</summary>
    /// <param name="registry">The registry the called tool is found in.</param>
    /// <param name="logFailure">Receives one line for each exception a tool throws, whose text the client never sees.</param>
    /// <param name="timeLimit">The time one call may take; <see cref="DefaultTimeLimit" /> when <see langword="null" />.</param>
    /// <param name="timeProvider">The clock the time limit is measured on; the system's when <see langword="null" />.</param>
    /// <param name="guard">Takes the tools off line and counts failed calls; <see langword="null" /> for neither.</param>
    public ToolsCallHandler(McpServerRegistry registry, Action<string> logFailure, TimeSpan? timeLimit = null, TimeProvider? timeProvider = null, IMcpToolCallGuard? guard = null)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(logFailure);
        _registry = registry;
        _logFailure = logFailure;
        _timeLimit = timeLimit ?? DefaultTimeLimit;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _guard = guard;
    }

    /// <inheritdoc />
    public string Method => "tools/call";

    /// <inheritdoc />
    public void IdentifyClient(string client) => _guard?.IdentifyClient(client);

    /// <inheritdoc />
    public async ValueTask<JsonElement> HandleAsync(JsonElement? parameters, CancellationToken cancellationToken)
    {
        string name = ReadName(parameters);
        IMcpTool tool = _registry.FindTool(name)
            ?? throw new McpProtocolException(JsonRpcErrorCodes.InvalidParams, $"Unknown tool: '{name}'");
        JsonElement arguments = ReadArguments(parameters!.Value);
        McpToolCallResult result = _guard?.OffLineText is { } offLine
            ? McpToolCallResult.Error(offLine)
            : await CallToolAsync(tool, arguments, cancellationToken).ConfigureAwait(false);
        return JsonSerializer.SerializeToElement(result, McpModelJsonContext.Default.McpToolCallResult);
    }

    private static string ReadName(JsonElement? parameters)
    {
        if (parameters is { ValueKind: JsonValueKind.Object } value
            && value.TryGetProperty("name", out JsonElement name)
            && name.ValueKind == JsonValueKind.String)
        {
            return name.GetString()!;
        }

        throw new McpProtocolException(JsonRpcErrorCodes.InvalidParams, "The tools/call request needs a name string in its params.");
    }

    private static JsonElement ReadArguments(JsonElement parameters)
    {
        if (!parameters.TryGetProperty("arguments", out JsonElement arguments) || arguments.ValueKind == JsonValueKind.Null)
        {
            return EmptyArguments;
        }

        return arguments.ValueKind == JsonValueKind.Object
            ? arguments
            : throw new McpProtocolException(JsonRpcErrorCodes.InvalidParams, "The tools/call arguments must be a JSON object.");
    }

    private async ValueTask<McpToolCallResult> CallToolAsync(IMcpTool tool, JsonElement arguments, CancellationToken cancellationToken)
    {
        using CancellationTokenSource abandon = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        CancellationToken token = abandon.Token;

        // On its own thread-pool task, so a tool that blocks before it returns cannot hold the time limit up.
        Task<McpToolCallResult> call = Task.Run(() => tool.CallAsync(arguments, token).AsTask(), CancellationToken.None);
        try
        {
            return await call.WaitAsync(_timeLimit, _timeProvider, CancellationToken.None).ConfigureAwait(false);
        }
        catch (TimeoutException) when (!call.IsCompleted)
        {
            await abandon.CancelAsync().ConfigureAwait(false);
            return AbandonedCall(tool, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            _guard?.RecordFailure();
            _logFailure($"The tool '{tool.Name}' threw {exception.GetType().FullName}: {exception.Message}");
            return McpToolCallResult.Error($"An error occurred invoking '{tool.Name}'.");
        }
    }

    private McpToolCallResult AbandonedCall(IMcpTool tool, CancellationToken cancellationToken)
    {
        string text = string.Create(
            CultureInfo.InvariantCulture,
            $"The tool '{tool.Name}' did not finish within {_timeLimit.TotalSeconds} seconds and was abandoned; it may still be running.");
        _guard?.RecordFailure();
        _logFailure(text);

        // A request the client has cancelled gets no response, late or not.
        cancellationToken.ThrowIfCancellationRequested();
        return McpToolCallResult.Error(text);
    }
}
