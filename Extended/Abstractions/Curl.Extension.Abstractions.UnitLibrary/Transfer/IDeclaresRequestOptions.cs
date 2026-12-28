namespace Curl.Extension.Abstractions;

/// <summary>
/// An extension's protocol handler naming the request options it understands. Composition refuses any other before the
/// handler runs (<see cref="UnderstoodRequestOptionRefusal" />).
/// </summary>
public interface IDeclaresRequestOptions
{
    /// <summary>Gets the options the handler sends, obeys or refuses with its own text.</summary>
    RequestOptions UnderstoodRequestOptions { get; }
}
