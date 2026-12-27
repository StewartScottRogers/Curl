namespace Curl.Extended.Protocol.Memcached.Url;

/// <summary>The commands a <c>memcached://</c> URL can name, one for each first path segment.</summary>
internal enum MemcachedCommandKind
{
    /// <summary><c>/get/&lt;key&gt;</c>.</summary>
    Get,

    /// <summary><c>/gat/&lt;key&gt;?exptime=</c>.</summary>
    Gat,

    /// <summary><c>/set/&lt;key&gt;</c>.</summary>
    Set,

    /// <summary><c>/add/&lt;key&gt;</c>.</summary>
    Add,

    /// <summary><c>/replace/&lt;key&gt;</c>.</summary>
    Replace,

    /// <summary><c>/append/&lt;key&gt;</c>.</summary>
    Append,

    /// <summary><c>/prepend/&lt;key&gt;</c>.</summary>
    Prepend,

    /// <summary><c>/delete/&lt;key&gt;</c>.</summary>
    Delete,

    /// <summary><c>/incr/&lt;key&gt;/&lt;number&gt;</c>.</summary>
    Incr,

    /// <summary><c>/decr/&lt;key&gt;/&lt;number&gt;</c>.</summary>
    Decr,

    /// <summary><c>/touch/&lt;key&gt;?exptime=</c>.</summary>
    Touch,

    /// <summary><c>/flush_all</c>.</summary>
    FlushAll,

    /// <summary><c>/version</c>.</summary>
    Version,

    /// <summary><c>/stats</c>.</summary>
    Stats,
}
