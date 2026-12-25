namespace Curl.Extended.Protocol.Kafka.Wire;

/// <summary>
/// One partition's answer: its <c>error_code</c>, an offset (Produce's <c>base_offset</c>, Fetch's
/// <c>high_watermark</c>, ListOffsets' <c>offset</c>) and, for Fetch, its <c>records</c>. A throttled Fetch response with no partition has only
/// <c>throttle_time_ms</c> in <c>ThrottleMilliseconds</c>, which is 0 for every partition's answer.
/// </summary>
internal sealed record KafkaPartitionResponse(short ErrorCode, long Offset, ReadOnlyMemory<byte> Records, int ThrottleMilliseconds = 0);
