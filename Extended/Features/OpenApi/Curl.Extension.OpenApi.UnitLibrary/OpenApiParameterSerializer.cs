using System.Buffers;

namespace Curl.Extension.OpenApi;

/// <summary>
/// Serializes a parameter's values by its <c>style</c> and <c>explode</c> (OpenAPI 3.1 §4.8.12.4, Style Values and
/// Style Examples). One value is a primitive; a name given more than once is an array.
/// </summary>
internal static class OpenApiParameterSerializer
{
    private static readonly SearchValues<char> LineEnds = SearchValues.Create("\r\n\0");
    private static readonly SearchValues<char> CookieDelimiters = SearchValues.Create(";\r\n\0");

    /// <summary>Gives the parameter as it goes in its place: a path segment, a query string piece, a header value or a cookie pair.</summary>
    /// <param name="parameter">The parameter.</param>
    /// <param name="values">Its values, in command-line order; at least one.</param>
    /// <returns>The serialized text.</returns>
    internal static string Serialize(OpenApiParameter parameter, IReadOnlyList<string> values) => parameter.In switch
    {
        "path" => Path(parameter, Encoded(values, false)),
        "query" => Query(parameter, Encoded(values, parameter.AllowReserved)),
        _ => Unencoded(parameter, values),
    };

    private static string[] Encoded(IReadOnlyList<string> values, bool allowReserved) =>
        [.. values.Select(value => OpenApiPercentEncoding.Encode(value, allowReserved))];

    private static string Unencoded(OpenApiParameter parameter, IReadOnlyList<string> values) => (parameter.In, parameter.Style) switch
    {
        ("header", "simple") => string.Join(',', Refusing(parameter, values, LineEnds, "CR, LF or NUL")),
        ("cookie", "form") => Pairs(parameter, parameter.Name, Refusing(parameter, values, CookieDelimiters, "\";\", CR, LF or NUL"), "; "),
        _ => throw Unsupported(parameter),
    };

    // A header or cookie goes as given, so a character that ends it would add a header or a cookie of its own.
    private static IReadOnlyList<string> Refusing(OpenApiParameter parameter, IReadOnlyList<string> values, SearchValues<char> refused, string named)
    {
        if (values.Append(parameter.Name).Any(text => text.AsSpan().ContainsAny(refused)))
        {
            throw OpenApiFailure.Of($"{parameter.In} parameter {parameter.Name} cannot hold {named}");
        }

        return values;
    }

    private static string Path(OpenApiParameter parameter, IReadOnlyList<string> values) => parameter.Style switch
    {
        "simple" => string.Join(',', values),
        "label" => "." + string.Join(parameter.Explode ? '.' : ',', values),
        "matrix" when parameter.Explode => string.Concat(values.Select(value => $";{parameter.Name}={value}")),
        "matrix" => $";{parameter.Name}={string.Join(',', values)}",
        _ => throw Unsupported(parameter),
    };

    private static string Query(OpenApiParameter parameter, IReadOnlyList<string> values)
    {
        string name = OpenApiPercentEncoding.Encode(parameter.Name, parameter.AllowReserved);
        return parameter.Style switch
        {
            "form" => Pairs(parameter, name, values, "&"),
            "spaceDelimited" when !parameter.Explode => $"{name}={string.Join("%20", values)}",
            "pipeDelimited" when !parameter.Explode => $"{name}={string.Join('|', values)}",
            "spaceDelimited" or "pipeDelimited" => Pairs(parameter, name, values, "&"),
            _ => throw Unsupported(parameter),
        };
    }

    private static string Pairs(OpenApiParameter parameter, string name, IReadOnlyList<string> values, string separator) =>
        parameter.Explode ? string.Join(separator, values.Select(value => $"{name}={value}")) : $"{name}={string.Join(',', values)}";

    private static Abstractions.Arguments.ArgumentExpansionException Unsupported(OpenApiParameter parameter) =>
        OpenApiFailure.Of($"parameter {parameter.Name} in {parameter.In} has style {parameter.Style}, which is not supported there");
}
