namespace Curl.Extended.Protocol.Memcached.Url;

/// <summary>How a command's successful reply is laid out.</summary>
internal enum MemcachedReplyForm
{
    /// <summary>One fixed line, such as <c>STORED</c>.</summary>
    Line,

    /// <summary>A <c>VALUE</c> line, the value and <c>END</c>.</summary>
    Value,

    /// <summary>The new number on a line.</summary>
    Number,

    /// <summary><c>VERSION</c> and the server's version on a line.</summary>
    Version,

    /// <summary><c>STAT</c> lines and <c>END</c>.</summary>
    Statistics,
}
