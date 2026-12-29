namespace Curl.Protocol.Abstractions;

/// <summary>
/// An upload stream that is not itself a <see cref="FileStream" /> but says whether reading it waits on nothing but this
/// computer's memory and files, as a wrapper around one does (<see cref="StreamBody.IsContentAtHand" />, BL-7611). A stream
/// that is neither is taken to be one that may be silent, such as a libcurl read callback.
/// </summary>
public interface IContentAtHandSource
{
    /// <summary>Gets a value indicating whether a read of the stream waits on nothing but local memory and files.</summary>
    bool IsContentAtHand { get; }
}
