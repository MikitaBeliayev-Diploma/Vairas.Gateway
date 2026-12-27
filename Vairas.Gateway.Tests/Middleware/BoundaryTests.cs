namespace Vairas.Gateway.Tests.Middleware;

[Category("Unit")]
public sealed class BoundaryTests
{
    [TestCase(ForwarderError.RequestTimedOut, false, 504)]
    [TestCase(ForwarderError.RequestCanceled, true, 504)]
    [TestCase(ForwarderError.NoAvailableDestinations, false, 503)]
    [TestCase(ForwarderError.Request, false, 502)]
    public void Transport_failures_have_stable_status_codes(ForwarderError error, bool deadline, int expected)
    {
        var result = Failure(error).Classify(deadline);
        Assert.That(result.Status, Is.EqualTo(expected));
    }

    [TestCase(400, "INVALID_REQUEST")]
    [TestCase(413, "REQUEST_TOO_LARGE")]
    public void Client_body_errors_are_preserved_through_nested_proxy_exceptions(int status, string code)
    {
        var error = Failure(
            ForwarderError.RequestBodyClient,
            new IOException("Copy failed.", new BadHttpRequestException("Client body rejected.", status))
        );
        Assert.That(error.Classify(false), Is.EqualTo((status, code)));
    }

    [Test]
    public async Task Nonlocal_cleartext_is_denied_and_does_not_reach_the_proxy()
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        var http = Context(services);
        http.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.10");
        var reached = false;
        var boundary = new RequestBoundaryMiddleware(
            _ =>
            {
                reached = true;
                return Task.CompletedTask;
            },
            NullLogger<RequestBoundaryMiddleware>.Instance
        );
        await boundary.InvokeAsync(http);
        Assert.That(reached, Is.False);
        Assert.That(http.Response.StatusCode, Is.EqualTo(403));
    }

    [TestCase("bad correlation value")]
    [TestCase("")]
    public async Task Invalid_correlation_is_replaced_and_unhandled_errors_have_safe_ProblemDetails(string value)
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        var http = Context(services);
        http.Request.Headers["X-Correlation-ID"] = value;
        var boundary = new RequestBoundaryMiddleware(
            _ => throw new InvalidOperationException("secret exception detail"),
            NullLogger<RequestBoundaryMiddleware>.Instance
        );
        await boundary.InvokeAsync(http);
        Assert.That(http.Response.StatusCode, Is.EqualTo(500));
        Assert.That(Guid.TryParse(http.Items["CorrelationId"]?.ToString(), out _), Is.True);
        http.Response.Body.Position = 0;
        var json = await JsonDocument.ParseAsync(http.Response.Body);
        Assert.That(json.RootElement.GetProperty("code").GetString(), Is.EqualTo("GATEWAY_FAILURE"));
        Assert.That(json.RootElement.GetRawText(), Does.Not.Contain("secret exception detail"));
    }

    [Test]
    public async Task Cancelled_clients_are_not_given_a_new_error_response()
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        var http = Context(services);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        http.RequestAborted = cancelled.Token;
        var boundary = new RequestBoundaryMiddleware(
            _ => throw new OperationCanceledException(),
            NullLogger<RequestBoundaryMiddleware>.Instance
        );
        await boundary.InvokeAsync(http);
        Assert.That(http.Response.Body.Length, Is.EqualTo(0));
    }

    private static DefaultHttpContext Context(IServiceProvider services)
    {
        var http = new DefaultHttpContext { RequestServices = services };
        http.Connection.RemoteIpAddress = IPAddress.Loopback;
        http.Request.Path = "/api/v1/users/me";
        http.Response.Body = new MemoryStream();
        return http;
    }

    private static IForwarderErrorFeature Failure(ForwarderError error, Exception? exception = null)
    {
        return Mock.Of<IForwarderErrorFeature>(feature => feature.Error == error && feature.Exception == exception);
    }
}
