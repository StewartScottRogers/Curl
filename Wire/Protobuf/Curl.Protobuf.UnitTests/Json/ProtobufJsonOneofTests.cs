namespace Curl.Protobuf.Json;

/// <summary>EXT-331: proto3 JSON may set only one field of a oneof.</summary>
[TestClass]
public sealed class ProtobufJsonOneofTests
{
    [TestMethod]
    [DataRow("""{"text":"x","number":1}""")]
    [DataRow("""{"number":0,"text":""}""")]
    public void Parse_TwoMembersOfOneOneof_IsRejected(string json) =>
        Assert.AreEqual(ProtobufJsonError.OneofAlreadySet, JsonTestTypes.ParseError("Presence", json));

    [TestMethod]
    [DataRow("""{"text":"x","number":null}""")]
    [DataRow("""{"number":null,"text":"x","count":1}""")]
    [DataRow("""{"text":"x","text":"y"}""")]
    public void Parse_OneMemberOfAOneofBesideNullOnes_IsRead(string json) =>
        Assert.AreEqual(ProtobufJsonError.None, JsonTestTypes.ParseError("Presence", json));
}
