namespace Curl.Extension.Abstractions;

/// <summary>
/// The options that change what a transfer sends or does, each of which an extension's URL scheme either understands or
/// refuses (ADR-2006). Options that only shape output or the connection are not here.
/// </summary>
[Flags]
public enum RequestOptions
{
    /// <summary>No option.</summary>
    None = 0,

    /// <summary><c>-d</c>, <c>--data-binary</c> or <c>--json</c>.</summary>
    Data = 1,

    /// <summary><c>-F</c>.</summary>
    Form = 2,

    /// <summary><c>-T</c>.</summary>
    UploadFile = 4,

    /// <summary><c>-I</c>.</summary>
    Head = 8,

    /// <summary><c>-X</c>.</summary>
    Method = 16,

    /// <summary><c>-H</c>.</summary>
    Header = 32,

    /// <summary><c>-z</c>.</summary>
    TimeCondition = 64,

    /// <summary><c>-a</c> with <c>-T</c>.</summary>
    Append = 128,

    /// <summary><c>-Q</c>.</summary>
    Quote = 256,

    /// <summary><c>-b</c> with a cookie string; a cookie file or jar is not counted.</summary>
    Cookie = 512,

    /// <summary><c>-u</c>, or a user name or password from a netrc file or the URL.</summary>
    Credentials = 1024,

    /// <summary><c>--oauth2-bearer</c>, or a token an extension option fetched.</summary>
    BearerToken = 2048,
}
