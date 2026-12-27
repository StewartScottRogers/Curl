namespace Curl.Extended.Protocol.Memcached.Url;

/// <summary>What one command takes in its URL and with it, and what answers it.</summary>
/// <param name="Kind">The command.</param>
/// <param name="Name">Its name, in the URL and on the wire.</param>
/// <param name="PathParts">How many path segments follow the name: the key, and for some the number.</param>
/// <param name="TakesData">Whether it stores the data of <c>-d</c> or <c>-T</c>.</param>
/// <param name="TakesFlags">Whether its query may give <c>flags</c>.</param>
/// <param name="TakesExpTime">Whether its query may give <c>exptime</c>.</param>
/// <param name="NeedsExpTime">Whether its query must give <c>exptime</c>.</param>
/// <param name="ReplyForm">How its successful reply is laid out.</param>
/// <param name="SuccessLine">The line that answers it, for <see cref="MemcachedReplyForm.Line" />.</param>
internal sealed record MemcachedCommandShape(
    MemcachedCommandKind Kind,
    string Name,
    int PathParts,
    bool TakesData = false,
    bool TakesFlags = false,
    bool TakesExpTime = false,
    bool NeedsExpTime = false,
    MemcachedReplyForm ReplyForm = MemcachedReplyForm.Line,
    string SuccessLine = "")
{
    private static readonly Dictionary<string, MemcachedCommandShape> ByName = new MemcachedCommandShape[]
    {
        new(MemcachedCommandKind.Get, "get", 1, ReplyForm: MemcachedReplyForm.Value),
        new(MemcachedCommandKind.Gat, "gat", 1, TakesExpTime: true, NeedsExpTime: true, ReplyForm: MemcachedReplyForm.Value),
        new(MemcachedCommandKind.Set, "set", 1, TakesData: true, TakesFlags: true, TakesExpTime: true, SuccessLine: "STORED"),
        new(MemcachedCommandKind.Add, "add", 1, TakesData: true, TakesFlags: true, TakesExpTime: true, SuccessLine: "STORED"),
        new(MemcachedCommandKind.Replace, "replace", 1, TakesData: true, TakesFlags: true, TakesExpTime: true, SuccessLine: "STORED"),
        new(MemcachedCommandKind.Append, "append", 1, TakesData: true, SuccessLine: "STORED"),
        new(MemcachedCommandKind.Prepend, "prepend", 1, TakesData: true, SuccessLine: "STORED"),
        new(MemcachedCommandKind.Delete, "delete", 1, SuccessLine: "DELETED"),
        new(MemcachedCommandKind.Incr, "incr", 2, ReplyForm: MemcachedReplyForm.Number),
        new(MemcachedCommandKind.Decr, "decr", 2, ReplyForm: MemcachedReplyForm.Number),
        new(MemcachedCommandKind.Touch, "touch", 1, TakesExpTime: true, NeedsExpTime: true, SuccessLine: "TOUCHED"),
        new(MemcachedCommandKind.FlushAll, "flush_all", 0, SuccessLine: "OK"),
        new(MemcachedCommandKind.Version, "version", 0, ReplyForm: MemcachedReplyForm.Version),
        new(MemcachedCommandKind.Stats, "stats", 0, ReplyForm: MemcachedReplyForm.Statistics),
    }.ToDictionary(shape => shape.Name, StringComparer.Ordinal);

    /// <summary>Gives the shape of the command named <paramref name="name"/>, or <see langword="null"/> when there is none.</summary>
    internal static MemcachedCommandShape? Of(string name) => ByName.GetValueOrDefault(name);
}
