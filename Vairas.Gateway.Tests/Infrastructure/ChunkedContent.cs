namespace Vairas.Gateway.Tests.Infrastructure;

/// <summary>A request body of the given size that is sent without a Content-Length header.</summary>
public sealed class ChunkedContent(int size) : HttpContent
{
    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        await stream.WriteAsync(new byte[size]);
    }

    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }
}
