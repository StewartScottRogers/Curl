using Curl.Extended.Protocol.Amqp0.Wire;

namespace Curl.Extended.Protocol.Amqp0.Methods;

/// <summary>basic.nack (60.120, RabbitMQ's publisher-confirm extension): the delivery tag, the multiple bit that refuses every tag up to it, and the requeue bit.</summary>
internal sealed record Amqp0BasicNack(ulong DeliveryTag, bool Multiple, bool Requeue) : Amqp0Method
{
    /// <inheritdoc />
    public override ushort ClassId => 60;

    /// <inheritdoc />
    public override ushort MethodId => 120;

    /// <summary>Reads basic.nack's arguments.</summary>
    internal static Amqp0BasicNack ReadArguments(Amqp0Reader reader)
    {
        ulong deliveryTag = reader.ReadLongLong();
        bool[] bits = reader.ReadBits(2);
        return new(deliveryTag, bits[0], bits[1]);
    }

    /// <inheritdoc />
    protected override void WriteArguments(Amqp0Writer writer)
    {
        writer.WriteLongLong(DeliveryTag);
        writer.WriteBits(Multiple, Requeue);
    }
}
