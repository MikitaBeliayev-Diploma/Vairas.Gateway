namespace Vairas.Gateway.ServiceTests.Infrastructure;

/// <summary>Sends a call of Document Management to the owner application that listens on that port in production.</summary>
public sealed class OwnerRoutingHandler(EnvironmentFixture owners) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var target = request.RequestUri!.Port switch
        {
            7100 => owners.Auth,
            7001 => owners.Users,
            7200 => owners.Client,
            _ => throw new InvalidOperationException("Unexpected owner."),
        };
        using var copy = new HttpRequestMessage(request.Method, request.RequestUri);
        foreach (var header in request.Headers)
        {
            copy.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        if (request.Content is not null)
        {
            copy.Content = new ByteArrayContent(await request.Content.ReadAsByteArrayAsync(ct));
            foreach (var header in request.Content.Headers)
            {
                copy.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }
        return await target.SendAsync(copy, ct);
    }
}
