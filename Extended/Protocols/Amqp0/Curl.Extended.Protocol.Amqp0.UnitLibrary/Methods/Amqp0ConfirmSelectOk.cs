using Curl.Extended.Protocol.Amqp0.Wire;

namespace Curl.Extended.Protocol.Amqp0.Methods;

/// <summary>confirm.select-ok (85.11): no arguments.</summary>
internal sealed record Amqp0ConfirmSelectOk : Amqp0Method
{
    /// <inheritdoc />
    public override ushort ClassId => 85;

    /// <inheritdoc />
    public override ushort MethodId => 11;

    /// <inheritdoc />
    protected override void WriteArguments(Amqp0Writer writer)
    {
    }
}
