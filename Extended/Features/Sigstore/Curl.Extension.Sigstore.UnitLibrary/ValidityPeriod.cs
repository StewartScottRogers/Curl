namespace Curl.Extension.Sigstore;

/// <summary>When a trusted key or certificate authority was in use (protobuf-specs <c>TimeRange</c>): both ends are included.</summary>
/// <param name="Start">The first moment.</param>
/// <param name="End">The last moment.</param>
internal sealed record ValidityPeriod(DateTimeOffset Start, DateTimeOffset End)
{
    /// <summary>Gets the period without a start or an end.</summary>
    public static ValidityPeriod Always { get; } = new(DateTimeOffset.MinValue, DateTimeOffset.MaxValue);

    /// <summary>Tells whether <paramref name="time" /> is in the period.</summary>
    /// <param name="time">The moment.</param>
    /// <returns><see langword="true" /> when it is.</returns>
    public bool Contains(DateTimeOffset time) => time >= Start && time <= End;
}
