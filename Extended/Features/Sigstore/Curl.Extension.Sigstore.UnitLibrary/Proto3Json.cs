using System.Globalization;
using System.Text.Json;

namespace Curl.Extension.Sigstore;

/// <summary>Reads the members of a protobuf message in its proto3 JSON form, where a field at its default value may be left out or be <c>null</c>.</summary>
internal static class Proto3Json
{
    /// <summary>Gives a member that may be left out.</summary>
    /// <param name="message">The message.</param>
    /// <param name="name">The member's name.</param>
    /// <returns>The member, or <see langword="null" /> when it is absent or <c>null</c>.</returns>
    public static JsonElement? MemberOf(JsonElement message, string name) =>
        message.TryGetProperty(name, out var member) && member.ValueKind != JsonValueKind.Null ? member : null;

    /// <summary>Gives a repeated field's items.</summary>
    /// <param name="message">The message.</param>
    /// <param name="name">The field's name.</param>
    /// <returns>The items; none when the field is absent or <c>null</c>.</returns>
    public static IEnumerable<JsonElement> ItemsOf(JsonElement message, string name) =>
        MemberOf(message, name) is { } items ? items.EnumerateArray() : [];

    /// <summary>Gives a <c>bytes</c> field.</summary>
    /// <param name="message">The message, or <see langword="null" /> when it is absent itself.</param>
    /// <param name="name">The field's name.</param>
    /// <returns>The bytes; none when the message or field is absent or <c>null</c>.</returns>
    public static byte[] BytesOf(JsonElement? message, string name) =>
        message is { } present && MemberOf(present, name) is { } bytes ? bytes.GetBytesFromBase64() : [];

    /// <summary>Gives a non-negative <c>int64</c> field, which proto3 JSON writes as a string; a JSON number is accepted too.</summary>
    /// <param name="message">The message.</param>
    /// <param name="name">The field's name.</param>
    /// <returns>The number; 0 when the field is absent or <c>null</c>.</returns>
    /// <exception cref="FormatException">The field is not a whole number from 0 up.</exception>
    public static long Int64Of(JsonElement message, string name)
    {
        if (MemberOf(message, name) is not { } number)
        {
            return 0;
        }

        return long.Parse(number.ValueKind == JsonValueKind.String ? number.GetString()! : number.GetRawText(), NumberStyles.None, CultureInfo.InvariantCulture);
    }
}
