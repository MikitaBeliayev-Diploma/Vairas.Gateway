namespace Vairas.Gateway.Tests.Api;

[Category("Integration")]
public sealed class ProxyTests : GatewayTests
{
    private static HttpRequestMessage Request(HttpMethod method, string path, string? token = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (token is not null)
        {
            request.Headers.Authorization = new("Bearer", token);
        }

        return request;
    }

    [Test]
    public async Task Every_public_operation_routes_to_its_owner_over_real_HTTP()
    {
        await using var gateway = await World.StartGatewayAsync();
        Assert.That(World.Routes, Is.Not.Empty);
        foreach (var route in World.Routes)
        {
            var path = Regex.Replace(route.Path, "\\{[^}]+\\}", _ => Guid.NewGuid().ToString());
            using var request = Request(
                new(route.Method),
                path,
                route.Anonymous ? null : World.Token("vairas-" + route.Service)
            );
            using var response = await gateway.Client.SendAsync(request);
            Assert.That(
                response.IsSuccessStatusCode,
                Is.True,
                $"{route.Id}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}"
            );
            Assert.That(response.Headers.GetValues("X-Upstream").Single(), Is.EqualTo(route.Service));
        }
    }

    [TestCase("/internal/v1/sessions/validate")]
    [TestCase("/internal/v1/delegated/documents")]
    [TestCase("/connect/token")]
    [TestCase("/api/v1/chat/unpublished-operation")]
    [TestCase("/mcp")]
    [TestCase("/api/v1/schools/anything/unpublished-operation")]
    public async Task Private_and_unknown_paths_are_never_forwarded(string path)
    {
        await using var gateway = await World.StartGatewayAsync();
        using var response = await gateway.Client.PostAsync(path, null);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(response.Headers.Contains("X-Upstream"), Is.False);
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/problem+json"));
    }

    [Test]
    public async Task Wrong_method_returns_405_and_does_not_reach_owner()
    {
        await using var gateway = await World.StartGatewayAsync();
        using var response = await gateway.Client.DeleteAsync("/api/v1/users/me");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.MethodNotAllowed));
        Assert.That(response.Headers.Contains("X-Upstream"), Is.False);
    }

    [TestCase("missing")]
    [TestCase("expired")]
    [TestCase("wrong-audience")]
    [TestCase("workload")]
    [TestCase("subject")]
    [TestCase("empty-subject")]
    [TestCase("session")]
    [TestCase("empty-session")]
    [TestCase("no-session")]
    [TestCase("issuer")]
    [TestCase("unsigned")]
    [TestCase("signature")]
    [TestCase("duplicate-subject")]
    [TestCase("no-expiry")]
    [TestCase("algorithm")]
    public async Task Invalid_user_tokens_are_rejected_before_proxying(string invalid)
    {
        await using var gateway = await World.StartGatewayAsync();
        using var otherKey = RSA.Create(2048);
        var token = invalid switch
        {
            "missing" => null,
            "expired" => World.Token(expires: DateTime.UtcNow.AddMinutes(-1)),
            "wrong-audience" => World.Token("vairas-school-management"),
            "workload" => World.Token("vairas-user-management-internal", subject: "notifications", noSession: true),
            "subject" => World.Token(subject: "invalid"),
            "empty-subject" => World.Token(subject: Guid.Empty.ToString()),
            "session" => World.Token(session: "invalid"),
            "empty-session" => World.Token(session: Guid.Empty.ToString()),
            "no-session" => World.Token(noSession: true),
            "issuer" => World.Token(issuer: "https://other.invalid"),
            "unsigned" => "eyJhbGciOiJub25lIn0.eyJzdWIiOiJmb28ifQ.",
            "signature" => World.Token(key: otherKey),
            "duplicate-subject" => World.Token(duplicateSubject: true),
            "no-expiry" => World.Token(noExpiry: true),
            "algorithm" => World.Token(algorithm: SecurityAlgorithms.RsaSha512),
            _ => throw new InvalidOperationException(),
        };
        using var request = Request(HttpMethod.Get, "/api/v1/users/me", token);
        using var response = await gateway.Client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(response.Headers.WwwAuthenticate.Single().Scheme, Is.EqualTo("Bearer"));
        Assert.That(response.Headers.Contains("X-Upstream"), Is.False);
        Assert.That(
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString(),
            Is.EqualTo("AUTHENTICATION_REQUIRED")
        );
    }

    [Test]
    public async Task JWKS_refresh_accepts_new_key_and_retains_old_key()
    {
        await using var gateway = await World.StartGatewayAsync();
        var old = World.Token();
        using var before = await gateway.Client.SendAsync(Request(HttpMethod.Get, "/api/v1/users/me", old));
        Assert.That(before.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var newToken = World.Token(key: World.RotateKey());
        HttpStatusCode status = 0;
        for (var attempt = 0; attempt < 15; attempt++)
        {
            using var response = await gateway.Client.SendAsync(Request(HttpMethod.Get, "/api/v1/users/me", newToken));
            status = response.StatusCode;
            if (status == HttpStatusCode.OK)
            {
                break;
            }

            await Task.Delay(100);
        }
        Assert.That(status, Is.EqualTo(HttpStatusCode.OK));
        using var after = await gateway.Client.SendAsync(Request(HttpMethod.Get, "/api/v1/users/me", old));
        Assert.That(after.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task Body_query_bearer_idempotency_and_correlation_survive_but_spoofed_headers_do_not()
    {
        await using var gateway = await World.StartGatewayAsync();
        var token = World.Token();
        using var request = Request(HttpMethod.Put, "/api/v1/users/me?name=one%20two&tag=a&tag=b", token);
        request.Content = new StringContent("{\"name\":\"Synthetic\"}", Encoding.UTF8, "application/json");
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        request.Headers.Add("X-Correlation-ID", "synthetic-flow-1");
        foreach (
            var header in new[]
            {
                "X-User-Authorization",
                "X-User-Id",
                "X-Actor-Id",
                "X-Identity-Id",
                "X-School-Id",
                "X-Membership-Id",
                "X-Permission-Name",
                "X-Http-Method-Override",
                "X-Http-Method",
                "X-Method-Override",
                "Forwarded",
                "X-Forwarded-For",
                "X-Forwarded-Proto",
                "X-Forwarded-Host",
                "X-Forwarded-Prefix",
            }
        )
        {
            request.Headers.Add(header, "spoof");
        }

        using var response = await gateway.Client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var echo = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(echo.GetProperty("method").GetString(), Is.EqualTo("PUT"));
        Assert.That(echo.GetProperty("query").GetString(), Is.EqualTo("?name=one%20two&tag=a&tag=b"));
        Assert.That(
            Encoding.UTF8.GetString(Convert.FromBase64String(echo.GetProperty("body").GetString()!)),
            Is.EqualTo("{\"name\":\"Synthetic\"}")
        );
        var headers = echo.GetProperty("headers")
            .EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.GetString(), StringComparer.OrdinalIgnoreCase);
        Assert.That(headers["Authorization"], Is.EqualTo("Bearer " + token));
        Assert.That(headers["Idempotency-Key"], Is.EqualTo(request.Headers.GetValues("Idempotency-Key").Single()));
        Assert.That(headers["X-Correlation-ID"], Is.EqualTo("synthetic-flow-1"));
        Assert.That(response.Headers.GetValues("X-Correlation-ID").Single(), Is.EqualTo("synthetic-flow-1"));
        Assert.That(headers.Any(h => h.Value == "spoof"), Is.False);
    }

    [Test]
    public async Task Owner_ProblemDetails_and_cookies_are_preserved()
    {
        await using var gateway = await World.StartGatewayAsync();
        using var problem = await gateway.Client.SendAsync(
            Request(HttpMethod.Get, "/api/v1/users/me?simulate=problem", World.Token())
        );
        Assert.That(problem.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(
            await problem.Content.ReadAsStringAsync(),
            Is.EqualTo("{\"status\":409,\"code\":\"OWNER_CONFLICT\",\"detail\":\"Unchanged owner response\"}")
        );
        using var cookies = await gateway.Client.PostAsync("/api/v1/auth/oidc/requests?simulate=cookies", null);
        Assert.That(
            cookies.Headers.GetValues("Set-Cookie").Single(),
            Is.EqualTo("oidc=opaque; path=/; secure; httponly; samesite=lax")
        );
        Assert.That(cookies.Headers.Location?.ToString(), Is.EqualTo("https://localhost:7000/api/v1/users/me"));
        using var empty = await gateway.Client.SendAsync(
            Request(HttpMethod.Get, "/api/v1/users/me?simulate=empty", World.Token())
        );
        Assert.That(empty.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(await empty.Content.ReadAsByteArrayAsync(), Is.Empty);
    }

    [TestCase("127.0.0.1", "198.51.100.20")]
    [TestCase("192.0.2.10", "127.0.0.1")]
    public async Task Forwarded_client_IP_is_accepted_only_from_an_explicitly_trusted_proxy(
        string proxy,
        string expectedClient
    )
    {
        await using var gateway = await World.StartGatewayAsync(new() { ["Gateway:TrustedProxies:0"] = proxy });
        using var request = Request(HttpMethod.Get, "/api/v1/users/me", World.Token());
        request.Headers.Add("X-Forwarded-For", "198.51.100.20");
        request.Headers.Add("X-Forwarded-Proto", "https");
        request.Headers.Add("X-Forwarded-Host", "localhost");
        using var response = await gateway.Client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var echo = await response.Content.ReadFromJsonAsync<JsonElement>();
        var headers = echo.GetProperty("headers")
            .EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.GetString(), StringComparer.OrdinalIgnoreCase);
        Assert.That(headers["X-Forwarded-For"], Is.EqualTo(expectedClient));
    }

    [TestCase("http://localhost:4200", true)]
    [TestCase("https://untrusted.invalid", false)]
    public async Task CORS_preflight_and_responses_have_only_gateway_policy(string origin, bool allowed)
    {
        await using var gateway = await World.StartGatewayAsync();
        using var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/v1/users/me");
        preflight.Headers.Add("Origin", origin);
        preflight.Headers.Add("Access-Control-Request-Method", "PUT");
        preflight.Headers.Add("Access-Control-Request-Headers", "authorization,content-type,idempotency-key");
        using var preflightResponse = await gateway.Client.SendAsync(preflight);
        Assert.That(preflightResponse.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(preflightResponse.Headers.Contains("Access-Control-Allow-Origin"), Is.EqualTo(allowed));
        using var request = Request(HttpMethod.Get, "/api/v1/users/me?simulate=cors", World.Token());
        request.Headers.Add("Origin", origin);
        using var response = await gateway.Client.SendAsync(request);
        Assert.That(response.Headers.Contains("Access-Control-Allow-Origin"), Is.EqualTo(allowed));
        if (allowed)
        {
            Assert.That(response.Headers.GetValues("Access-Control-Allow-Origin").Single(), Is.EqualTo(origin));
            Assert.That(response.Headers.GetValues("Access-Control-Allow-Credentials").Single(), Is.EqualTo("true"));
        }
    }

    [Test]
    public async Task Auth_limit_is_per_IP_and_cannot_be_bypassed_with_forwarded_headers()
    {
        await using var gateway = await World.StartGatewayAsync(
            new() { ["Gateway:AuthenticationRequestsPerMinute"] = "1" }
        );
        using var first = await gateway.Client.PostAsync("/api/v1/auth/login", null);
        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var request = Request(HttpMethod.Post, "/api/v1/auth/refresh");
        request.Headers.Add("X-Forwarded-For", "1.2.3.4");
        using var response = await gateway.Client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        Assert.That(response.Headers.RetryAfter, Is.Not.Null);
        Assert.That(response.Headers.Contains("X-Upstream"), Is.False);
    }

    [Test]
    public async Task User_limit_uses_validated_identity_across_routes_but_isolates_users()
    {
        await using var gateway = await World.StartGatewayAsync(new() { ["Gateway:UserRequestsPerMinute"] = "1" });
        using var first = await gateway.Client.SendAsync(Request(HttpMethod.Get, "/api/v1/users/me", World.Token()));
        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var limited = await gateway.Client.SendAsync(
            Request(HttpMethod.Get, "/api/v1/users/me/enrollments", World.Token("vairas-school-management"))
        );
        Assert.That(limited.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        using var second = await gateway.Client.SendAsync(
            Request(HttpMethod.Get, "/api/v1/users/me", World.Token(identity: Guid.NewGuid()))
        );
        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task Global_IP_limit_also_covers_failed_authentication_and_health_stays_available()
    {
        await using var gateway = await World.StartGatewayAsync(new() { ["Gateway:IpRequestsPerMinute"] = "1" });
        using var first = await gateway.Client.GetAsync("/api/v1/users/me");
        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        using var limited = await gateway.Client.GetAsync("/api/v1/users/me");
        Assert.That(limited.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        using var live = await gateway.Client.GetAsync("/health/live");
        Assert.That(live.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var ready = await gateway.Client.GetAsync("/health/ready");
        Assert.That(ready.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task Platform_workloads_are_not_counted_per_address_but_their_users_are_still_limited_individually()
    {
        // Chat Backend and MCP Server relay many users from one address: the per-address quota must not become a shared quota.
        await using var gateway = await World.StartGatewayAsync(
            new()
            {
                ["Gateway:IpRequestsPerMinute"] = "1",
                ["Gateway:UserRequestsPerMinute"] = "2",
                ["Gateway:WorkloadAddresses:0"] = "127.0.0.1",
                ["Gateway:WorkloadAddresses:1"] = "::1",
            }
        );
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        foreach (var user in new[] { first, second, first, second })
        {
            using var ok = await gateway.Client.SendAsync(
                Request(HttpMethod.Get, "/api/v1/users/me", World.Token(identity: user))
            );
            Assert.That(ok.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }
        using var limited = await gateway.Client.SendAsync(
            Request(HttpMethod.Get, "/api/v1/users/me", World.Token(identity: first))
        );
        Assert.That(limited.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
    }

    [Test]
    public async Task Unavailable_owner_returns_502_without_disabling_other_routes()
    {
        await using var gateway = await World.StartGatewayAsync(
            new() { ["Gateway:Services:user-management:Address"] = "http://127.0.0.1:1/" }
        );
        using var response = await gateway.Client.SendAsync(Request(HttpMethod.Get, "/api/v1/users/me", World.Token()));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadGateway));
        Assert.That(
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString(),
            Is.EqualTo("UPSTREAM_FAILURE")
        );
        using var other = await gateway.Client.SendAsync(
            Request(HttpMethod.Get, "/api/v1/users/me/enrollments", World.Token("vairas-school-management"))
        );
        Assert.That(other.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var ready = await gateway.Client.GetAsync("/health/ready");
        Assert.That(ready.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task Deadline_returns_504_and_cancels_upstream()
    {
        await using var gateway = await World.StartGatewayAsync(new() { ["Gateway:ApiTimeoutSeconds"] = "1" });
        using var response = await gateway.Client.SendAsync(
            Request(HttpMethod.Get, "/api/v1/users/me?simulate=slow", World.Token())
        );
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.GatewayTimeout));
        Assert.That(
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString(),
            Is.EqualTo("UPSTREAM_TIMEOUT")
        );
        for (var i = 0; i < 20 && !World.Cancelled.Contains("slow"); i++)
        {
            await Task.Delay(50);
        }

        Assert.That(World.Cancelled, Does.Contain("slow"));
    }

    [Test]
    public async Task Client_abort_cancels_upstream_without_retry()
    {
        await using var gateway = await World.StartGatewayAsync();
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        Assert.CatchAsync<OperationCanceledException>(() =>
            gateway.Client.SendAsync(
                Request(HttpMethod.Get, "/api/v1/users/me?simulate=cancel", World.Token()),
                cts.Token
            )
        );
        for (var i = 0; i < 20 && !World.Cancelled.Contains("cancel"); i++)
        {
            await Task.Delay(50);
        }

        Assert.That(World.Cancelled, Does.Contain("cancel"));
    }

    [Test]
    public async Task Multipart_and_download_preserve_bytes_media_type_and_filename()
    {
        await using var gateway = await World.StartGatewayAsync();
        using var form = new MultipartFormDataContent("synthetic-boundary");
        var data = RandomNumberGenerator.GetBytes(2 * 1024 * 1024);
        form.Add(new ByteArrayContent(data), "file", "synthetic.pdf");
        var serialized = await form.ReadAsByteArrayAsync();
        using var upload = Request(
            HttpMethod.Post,
            $"/api/v1/schools/{Guid.NewGuid()}/document-files",
            World.Token("vairas-document-management")
        );
        upload.Content = form;
        using var result = await gateway.Client.SendAsync(upload);
        Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var body = await result.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(body.GetProperty("size").GetInt64(), Is.EqualTo(serialized.Length));
        Assert.That(
            body.GetProperty("sha256").GetString(),
            Is.EqualTo(Convert.ToHexString(SHA256.HashData(serialized)))
        );
        Assert.That(body.GetProperty("contentType").GetString(), Is.EqualTo(form.Headers.ContentType?.ToString()));
        using var download = await gateway.Client.SendAsync(
            Request(
                HttpMethod.Get,
                $"/api/v1/document-downloads/{Guid.NewGuid()}?schoolId={Guid.NewGuid()}",
                World.Token("vairas-document-management")
            )
        );
        Assert.That(await download.Content.ReadAsByteArrayAsync(), Is.EqualTo(GatewayWorld.Download));
        Assert.That(download.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/pdf"));
        Assert.That(download.Content.Headers.ContentDisposition?.FileName, Is.EqualTo("synthetic.pdf"));
    }

    [Test]
    public async Task Upload_above_21_MiB_is_rejected()
    {
        await using var gateway = await World.StartGatewayAsync();
        using var request = Request(
            HttpMethod.Post,
            $"/api/v1/schools/{Guid.NewGuid()}/document-files",
            World.Token("vairas-document-management")
        );
        request.Content = new ByteArrayContent(new byte[21 * 1024 * 1024 + 1]);
        using var response = await gateway.Client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge));
    }

    [Test]
    public async Task Chunked_upload_cannot_bypass_the_request_body_limit()
    {
        await using var gateway = await World.StartGatewayAsync();
        using var request = Request(
            HttpMethod.Post,
            $"/api/v1/schools/{Guid.NewGuid()}/document-files",
            World.Token("vairas-document-management")
        );
        request.Content = new ChunkedContent(21 * 1024 * 1024 + 1);
        using var response = await gateway.Client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge));
    }

    [Test]
    public async Task Diagnostics_do_not_log_credentials_payload_or_query_secrets()
    {
        var logs = new CaptureLogs();
        await using var gateway = await World.StartGatewayAsync(logs: logs);
        using var request = Request(HttpMethod.Post, "/api/v1/auth/login?code=secret-query-marker");
        request.Headers.Add("Cookie", "oidc=secret-cookie-marker");
        request.Headers.Authorization = new("Bearer", World.Token());
        request.Content = new StringContent("{\"password\":\"secret-body-marker\"}");
        using var response = await gateway.Client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var output = string.Join('\n', logs.Messages);
        Assert.That(output, Does.Contain("authentication"));
        foreach (
            var secret in new[]
            {
                "secret-query-marker",
                "secret-cookie-marker",
                "secret-body-marker",
                request.Headers.Authorization.Parameter!,
            }
        )
        {
            Assert.That(output, Does.Not.Contain(secret));
        }
    }
}
