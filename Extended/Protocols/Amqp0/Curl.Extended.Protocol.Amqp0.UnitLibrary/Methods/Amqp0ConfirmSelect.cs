using Curl.Extended.Protocol.Amqp0.Wire;

namespace Curl.Extended.Protocol.Amqp0.Methods;

/// <summary>confirm.select (85.10, RabbitMQ's publisher-confirm extension): puts the channel in confirm mode; the nowait bit is never set, so the broker answers confirm.select-ok.</summary>
internal sealed record Amqp0ConfirmSelect(bool NoWait = false) : Amqp0Method
{
    /// <inheritdoc />
    public override ushort ClassId => 85;

    /// <inheritdoc />
    public override ushort MethodId => 10;

    /// <summary>Reads confirm.select's nowait bit.</summary>
    internal static Amqp0ConfirmSelect ReadArguments(Amqp0Reader reader) => new(reader.ReadBits(1)[0]);

    /// <inheritdoc />
    protected override void WriteArguments(Amqp0Writer writer) => writer.WriteBits(NoWait);
}
