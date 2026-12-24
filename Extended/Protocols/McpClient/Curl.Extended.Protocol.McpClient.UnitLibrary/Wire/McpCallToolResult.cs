namespace Curl.Extended.Protocol.McpClient.Wire;

/// <summary>A CallToolResult ("Server Features &gt; Tools &gt; Tool Result" and "Error Handling").</summary>
/// <param name="Content">The result's content items, in order.</param>
/// <param name="IsError">Whether the tool reported a tool execution error; <see langword="false"/> when absent.</param>
/// <param name="StructuredContentJson">The result's <c>structuredContent</c> object as its JSON ("Structured Content"), or
/// <see langword="null"/> when it has none.</param>
public sealed record McpCallToolResult(IReadOnlyList<McpContent> Content, bool IsError, string? StructuredContentJson = null);
