namespace Vairas.Gateway.Tests.Infrastructure;

public sealed record GatewayHandle(WebApplication App, HttpClient Client) : IAsyncDisposable
{
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await App.DisposeAsync();
    }
}
