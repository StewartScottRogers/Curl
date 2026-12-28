using System.Diagnostics.CodeAnalysis;
using System.Text;
using Curl.Protobuf.Descriptors;
using Curl.Protobuf.DynamicMessages;
using Curl.Protobuf.Json;

namespace Curl.Protobuf.UnitTests.Descriptors;

/// <summary>EXT-330: the <c>google/protobuf</c> well-known types are read without a copy of their files.</summary>
[TestClass]
public sealed class WellKnownProtoFilesTests
{
    [TestMethod]
    [DataRow("any", "Any")]
    [DataRow("api", "Api")]
    [DataRow("duration", "Duration")]
    [DataRow("empty", "Empty")]
    [DataRow("field_mask", "FieldMask")]
    [DataRow("source_context", "SourceContext")]
    [DataRow("struct", "Struct")]
    [DataRow("timestamp", "Timestamp")]
    [DataRow("type", "Type")]
    [DataRow("wrappers", "StringValue")]
    public void TryRead_AFileImportingAWellKnownTypeItHasNoCopyOf_ResolvesIt(string file, string message)
    {
        var source = $"syntax = \"proto3\"; package p; import \"google/protobuf/{file}.proto\"; message M {{ google.protobuf.{message} v = 1; }}";

        var read = ProtoFileSetReader.TryRead("q.proto", new Reader(("q.proto", source)), out var files, out var error);

        Assert.IsTrue(read, error?.Message);
        Assert.IsNotNull(new DynamicTypeCatalogue(files!.Files.Select(parsed => parsed.Descriptor)).GetMessageType("p.M"));
    }

    [TestMethod]
    public void TryRead_ACopyTheReaderHas_IsUsedInsteadOfTheBuiltInOne()
    {
        var reader = new Reader(
            ("q.proto", "syntax = \"proto3\"; import \"google/protobuf/empty.proto\"; message M { google.protobuf.Mine v = 1; }"),
            ("google/protobuf/empty.proto", "syntax = \"proto3\"; package google.protobuf; message Mine {}"));

        Assert.IsTrue(ProtoFileSetReader.TryRead("q.proto", reader, out _, out var error), error?.Message);
    }

    [TestMethod]
    public void TryRead_AnImportThatIsNoWellKnownType_IsStillMissing()
    {
        var reader = new Reader(("q.proto", "syntax = \"proto3\"; import \"google/protobuf/descriptor.proto\";"));

        Assert.IsFalse(ProtoFileSetReader.TryRead("q.proto", reader, out _, out var error));
        Assert.AreEqual(ProtoFileErrorKind.MissingImport, error!.Kind);
    }

    private sealed class Reader(params (string Path, string Text)[] files) : IProtoFileReader
    {
        public bool TryReadFile(string path, [NotNullWhen(true)] out string? text)
        {
            text = files.FirstOrDefault(file => file.Path == path).Text;
            return text is not null;
        }
    }
}
