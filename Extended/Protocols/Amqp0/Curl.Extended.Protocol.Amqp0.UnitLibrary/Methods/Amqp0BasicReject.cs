using Curl.Extended.Protocol.Amqp0.Wire;

namespace Curl.Extended.Protocol.Amqp0.Methods;

/// <summary>basic.reject (60.90): the delivery tag and the requeue bit that puts the message back on its queue.</summary>
internal sealed record Amqp0BasicReject(ulong DeliveryTag, bool Requeue) : Amqp0Method
{
    /// <inheritdoc />
    public override ushort ClassId => 60;

    /// <inheritdoc />
    public override ushort MethodId => 90;

    /// <summary>Reads basic.reject's arguments.</summary>
    internal static Amqp0BasicReject ReadArguments(Amqp0Reader reader) =>
        new(reader.ReadLongLong(), reader.ReadBits(1)[0]);

    /// <inheritdoc />
    protected override void WriteArguments(Amqp0Writer writer)
    {
        writer.WriteLongLong(DeliveryTag);
        writer.WriteBits(Requeue);
    }
}
