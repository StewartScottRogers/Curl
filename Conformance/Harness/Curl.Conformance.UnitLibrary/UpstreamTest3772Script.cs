using System.Text;

namespace Curl.Conformance;

/// <summary>
/// Interprets upstream's <c>tests/test3772.pl</c> (curl 8.24.0), which case 3772 runs as
/// <c>%SRCDIR/test3772.pl %CURL DESTINATION</c> to check that <c>--max-time</c> ends an upload that waits for
/// standard input, without running Perl.
/// </summary>
/// <remarks>
/// The script runs curl as <c>curl -q -sS --max-time 0.2 -T - file://DESTINATION</c> with its standard input a pipe
/// it holds open and never writes to, and exits with curl's exit code. Curl that honours the time limit ends the
/// wait itself (exit 28); one that stays blocked in <c>read()</c> is killed by the script's five second alarm, which
/// prints <c>curl was still waiting for stdin after 5 seconds</c> and exits 1. Here the held-open pipe is a stream
/// whose reads wait until it is released, and the alarm is a five second wait on the in-process curl, after which
/// the stream is released so that curl ends. Without a destination the script's <c>die</c> prints its usage and
/// exits 255.
/// </remarks>
internal sealed class UpstreamTest3772Script(TimeProvider timeProvider)
{
    private const int Die = 255;

    private static readonly TimeSpan Alarm = TimeSpan.FromSeconds(5);

    /// <summary>The file name of the upstream script this class interprets.</summary>
    public const string ScriptName = "test3772.pl";

    /// <summary>Runs curl with an upload from a standard input that never gives data, writing to the invocation's standard error.</summary>
    /// <param name="invocation">The command's words after the script: the curl program and the destination file.</param>
    /// <param name="runCurl">The in-process curl.</param>
    /// <returns>Curl's exit code, 1 when curl was still waiting after the alarm, or 255 when the destination is missing.</returns>
    public async Task<int> RunAsync(UpstreamCurlInvocation invocation, Func<UpstreamCurlInvocation, Task<int>> runCurl)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        ArgumentNullException.ThrowIfNull(runCurl);
        if (invocation.Arguments.Count < 2)
        {
            await invocation.StandardError.WriteAsync(Encoding.UTF8.GetBytes("Usage: test3772.pl curl destination\n"));
            return Die;
        }

        using HeldOpenInput input = new();
        UpstreamCurlInvocation curl = new(
            ["-q", "-sS", "--max-time", "0.2", "-T", "-", "file://" + invocation.Arguments[1]],
            invocation.StandardOutput,
            invocation.StandardError,
            input,
            invocation.Connector,
            invocation.DatagramConnector,
            invocation.EnvironmentVariables);
        Task<int> running = runCurl(curl);
        Task alarm = Task.Delay(Alarm, timeProvider);
        if (await Task.WhenAny(running, alarm) == running)
        {
            return await running;
        }

        input.Release();
        await running;
        await invocation.StandardError.WriteAsync(Encoding.UTF8.GetBytes("curl was still waiting for stdin after 5 seconds\n"));
        return 1;
    }

    // A pipe whose writer holds it open and writes nothing: every read waits, until the writer closes it.
    private sealed class HeldOpenInput : Stream
    {
        private readonly TaskCompletionSource released = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Release() => released.TrySetResult();

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await released.Task.WaitAsync(cancellationToken);
            return 0;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            Release();
            base.Dispose(disposing);
        }
    }
}
