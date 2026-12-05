namespace Curl.Conformance;

/// <summary>
/// What rtspd keeps in statics (<c>rtspd_prevbounce</c> with <c>rtspd_prevpartno</c>) across its connections: the
/// part a reply holding <c>swsbounce</c> answered, so the next request that picks it, on whichever connection,
/// gets the part after it (upstream test3233).
/// </summary>
internal sealed class RtspBounceMemory
{
    /// <summary>Gets or sets the part a reply holding <c>swsbounce</c> answered, or <see langword="null" /> when the last reply held none.</summary>
    public int? BouncedPart { get; set; }
}
