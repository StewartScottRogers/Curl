using Curl.Api.EngineContracts.Mime;
using Curl.Api.Options.Http;

namespace Libcurl.Mime;

/// <summary>
/// A MIME handle (<c>curl_mime</c>), created by <see cref="Global.CurlLibrary.MimeInit"/>
/// (<c>curl_mime_init</c>) over the engine's <see cref="IMimeBuilder"/> (ADR-0583): a multipart body
/// to set with <c>CURLOPT_MIMEPOST</c> or to nest in a part with <see cref="CurlMimePart.SetSubParts"/>.
/// <see cref="Dispose"/> is <c>curl_mime_free</c>; this handle and its parts used afterwards throw
/// <see cref="ObjectDisposedException"/>.
/// </summary>
public sealed class CurlMime : IDisposable
{
    private readonly IMimeBuilder builder;
    private readonly List<CurlMimePart> parts = [];
    private bool freed;

    /// <summary>Wraps <paramref name="builder"/>.</summary>
    /// <param name="builder">The engine's MIME builder.</param>
    internal CurlMime(IMimeBuilder builder) => this.builder = builder;

    /// <summary>Whether <see cref="Dispose"/> (<c>curl_mime_free</c>) has run.</summary>
    public bool IsFreed => freed;

    /// <summary>The engine's builder, for <see cref="CurlMimePart.SetSubParts"/>.</summary>
    /// <exception cref="ObjectDisposedException">The handle has been freed.</exception>
    internal IMimeBuilder Builder
    {
        get
        {
            ThrowIfFreed();
            return builder;
        }
    }

    /// <summary><c>curl_mime_addpart</c>: appends a new, empty part.</summary>
    /// <returns>The new part.</returns>
    /// <exception cref="ObjectDisposedException">The handle has been freed.</exception>
    public CurlMimePart AddPart()
    {
        CurlMimePart part = new(this, Builder.AddPart());
        parts.Add(part);
        return part;
    }

    /// <summary>
    /// <c>curl_mime_free</c>: frees the handle and its parts, calling the free callback of each part's
    /// <c>curl_mime_data_cb</c> data once, and frees the nested handles of its parts as well, level by level without
    /// recursion. A second call does nothing.
    /// </summary>
    public void Dispose()
    {
        Stack<CurlMime> pending = new([this]);
        while (pending.TryPop(out CurlMime? mime))
        {
            if (mime.freed)
            {
                continue;
            }

            mime.freed = true;
            foreach (CurlMimePart part in mime.parts)
            {
                CurlMime? nested = part.ReleaseContent();
                if (nested is not null)
                {
                    pending.Push(nested);
                }
            }
        }
    }

    /// <summary>
    /// Whether a part of this handle, or of a handle nested in one, is more than <paramref name="limit"/> levels deep, the
    /// handle itself being at <paramref name="depth"/>: libcurl's <c>mime_is_too_deep</c>, which answers
    /// <c>CURLE_TOO_LARGE</c> from <c>curl_easy_perform</c> and <c>curl_easy_duphandle</c>.
    /// </summary>
    /// <param name="depth">The depth of this handle's own parts.</param>
    /// <param name="limit"><c>MAX_MIME_LEVELS</c>.</param>
    /// <returns><see langword="true"/> when some part is deeper than the limit.</returns>
    internal bool IsTooDeep(int depth, int limit)
    {
        Stack<(CurlMime Mime, int Depth)> pending = new([(this, depth)]);
        while (pending.TryPop(out (CurlMime Mime, int Depth) next))
        {
            if (next.Depth > limit && next.Mime.parts.Count > 0)
            {
                return true;
            }

            foreach (CurlMime nested in next.Mime.LiveNestedHandles())
            {
                pending.Push((nested, next.Depth + 1));
            }
        }

        return false;
    }

    // The nested handles of this handle's parts that have not been freed.
    private IEnumerable<CurlMime> LiveNestedHandles() =>
        parts.Select(part => part.SubParts).OfType<CurlMime>().Where(nested => !nested.IsFreed);

    /// <summary>The body as the parts' setters have left it, which <c>CURLOPT_MIMEPOST</c> sends.</summary>
    /// <returns>The body.</returns>
    /// <exception cref="ObjectDisposedException">The handle has been freed.</exception>
    internal EasyMimeBody Build() => Builder.Build();

    /// <summary>Throws when the handle has been freed.</summary>
    /// <exception cref="ObjectDisposedException">The handle has been freed.</exception>
    internal void ThrowIfFreed() => ObjectDisposedException.ThrowIf(freed, this);
}
