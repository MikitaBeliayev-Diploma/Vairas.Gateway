namespace Vairas.Gateway.Tests.Security.Delegation;

/// <summary>
/// The Gateway enforces the shared ReadPreviewV1 / ConfirmedLessonActionsV1 policy (byte-identical copies checked by
/// McpServer/scripts/sync-policy.py) before proxying, without buffering bodies (checkBody: false).
/// </summary>
[Category("Unit")]
public sealed class DelegationPolicyTests
{
    private const string Chain = "{\"sub\":\"mcp-server\",\"act\":{\"sub\":\"chat-backend\"}}";
    private const string Lesson = "11111111-1111-4111-8111-111111111111";
    private readonly Guid school = Guid.NewGuid();

    private static string Exp(int minutes = 1) =>
        DateTimeOffset.UtcNow.AddMinutes(minutes).ToUnixTimeSeconds().ToString();

    private DefaultHttpContext Delegated(
        string owner,
        string scope,
        string path,
        string method = "GET",
        string? query = null,
        params (string Type, string Value)[] replace
    )
    {
        var claims = new Dictionary<string, string>
        {
            ["sub"] = Guid.NewGuid().ToString(),
            ["sid"] = Guid.NewGuid().ToString(),
            ["school_id"] = school.ToString(),
            ["scope"] = scope,
            ["vairas_delegation"] = ReadPreviewDelegation.Profile,
            ["aud"] = "vairas-" + owner,
            ["act"] = Chain,
            ["exp"] = Exp(),
        };
        foreach (var (type, value) in replace)
        {
            claims[type] = value;
        }

        var http = new DefaultHttpContext();
        http.Request.Method = method;
        http.Request.Path = path;
        if (query is not null)
        {
            http.Request.QueryString = new(query);
        }

        http.User = new(
            new ClaimsIdentity(
                claims.Where(c => c.Value is not null).Select(c => new Claim(c.Key, c.Value)),
                "synthetic"
            )
        );
        return http;
    }

    [TestCase("user-management", "mcp.context.read", "/api/v1/users/me", null)]
    [TestCase("school-management", "mcp.get_my_enrollments", "/api/v1/users/me/enrollments", null)]
    [TestCase("scheduling", "mcp.get_my_lessons", "/api/v1/users/me/lessons", "school")]
    [TestCase(
        "learning-tracking",
        "mcp.get_student_training_progress",
        "/api/v1/student-trainings/" + Lesson + "/progress",
        "school"
    )]
    public async Task Exact_read_routes_with_matching_scope_audience_and_school_are_admitted(
        string owner,
        string scope,
        string path,
        string? query
    )
    {
        var http = Delegated(owner, scope, path, query: query is null ? null : "?schoolId=" + school);
        Assert.That(await ReadPreviewDelegation.AllowedAsync(http, owner, false), Is.True);
        http.Request.Path = path + "/unpublished";
        Assert.That(await ReadPreviewDelegation.AllowedAsync(http, owner, false), Is.False);
    }

    [Test]
    public async Task Availability_is_bound_to_the_delegated_school_in_the_path()
    {
        Assert.That(await ReadPreviewDelegation.AllowedAsync(
                Delegated("scheduling", "mcp.find_available_lessons", $"/api/v1/schools/{school}/availability"),
                "scheduling",
                false
            ), Is.True);
        Assert.That(await ReadPreviewDelegation.AllowedAsync(
                Delegated("scheduling", "mcp.find_available_lessons", $"/api/v1/schools/{Guid.NewGuid()}/availability"),
                "scheduling",
                false
            ), Is.False);
    }

    [Test]
    public async Task Query_scoped_reads_require_exactly_one_matching_school()
    {
        const string path = "/api/v1/users/me/lessons";
        Assert.That(await ReadPreviewDelegation.AllowedAsync(
                Delegated("scheduling", "mcp.get_my_lessons", path),
                "scheduling",
                false
            ), Is.False);
        Assert.That(await ReadPreviewDelegation.AllowedAsync(
                Delegated("scheduling", "mcp.get_my_lessons", path, query: $"?schoolId={Guid.NewGuid()}"),
                "scheduling",
                false
            ), Is.False);
        Assert.That(await ReadPreviewDelegation.AllowedAsync(
                Delegated("scheduling", "mcp.get_my_lessons", path, query: $"?schoolId={school}&schoolId={school}"),
                "scheduling",
                false
            ), Is.False);
        Assert.That(await ReadPreviewDelegation.AllowedAsync(
                Delegated(
                    "scheduling",
                    "mcp.preview_lesson_rescheduling",
                    $"/api/v1/lessons/{Lesson}/rescheduling-previews",
                    "POST",
                    $"?schoolId={school}"
                ),
                "scheduling",
                false
            ), Is.True);
    }

    [Test]
    public async Task Gateway_streams_booking_preview_bodies_and_leaves_body_binding_to_the_owner()
    {
        var http = Delegated("scheduling", "mcp.preview_lesson_booking", "/api/v1/lessons/booking-previews", "POST");
        Assert.That(await ReadPreviewDelegation.AllowedAsync(http, "scheduling", false), Is.True);
    }

    [TestCase("match", true)]
    [TestCase("other", false)]
    [TestCase("duplicate", false)]
    [TestCase("array", false)]
    [TestCase("oversized", false)]
    public async Task Owner_side_body_check_binds_booking_preview_to_the_delegated_school(string variant, bool expected)
    {
        var http = Delegated("scheduling", "mcp.preview_lesson_booking", "/api/v1/lessons/booking-previews", "POST");
        var body = variant switch
        {
            "match" => $"{{\"schoolId\":\"{school}\"}}",
            "other" => $"{{\"schoolId\":\"{Guid.NewGuid()}\"}}",
            "duplicate" => $"{{\"schoolId\":\"{school}\",\"schoolId\":\"{school}\"}}",
            "array" => "[]",
            _ => "{}",
        };
        http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        http.Request.ContentLength = variant == "oversized" ? 65537 : body.Length;
        Assert.That(await ReadPreviewDelegation.AllowedAsync(http, "scheduling", true), Is.EqualTo(expected));
        if (variant != "oversized")
        {
            Assert.That(http.Request.Body.Position, Is.EqualTo(0));
        }
    }

    [TestCase("scheduling", "/api/v1/practical-lessons")]
    [TestCase("scheduling", "/api/v1/practical-lessons/" + Lesson + "/rescheduling")]
    [TestCase("user-management", "/api/v1/users")]
    [TestCase("vehicle-management", "/api/v1/schools/" + Lesson + "/vehicles")]
    [TestCase("document-management", "/api/v1/documents")]
    public async Task Business_writes_and_unpublished_owners_are_denied_with_every_read_preview_scope(
        string owner,
        string path
    )
    {
        var http = Delegated(owner, string.Join(' ', ReadPreviewDelegation.Scopes), path, "POST");
        Assert.That(await ReadPreviewDelegation.AllowedAsync(http, owner, false), Is.False);
    }

    [TestCase("audience")]
    [TestCase("scope")]
    [TestCase("unknown-scope")]
    [TestCase("repeated-scope")]
    [TestCase("empty-scope")]
    [TestCase("expired")]
    [TestCase("profile")]
    [TestCase("direct-actor")]
    [TestCase("wrong-actor")]
    [TestCase("identity")]
    public async Task Invalid_delegations_are_denied(string variant)
    {
        (string, string) change = variant switch
        {
            "audience" => ("aud", "vairas-school-management"),
            "scope" => ("scope", "mcp.get_my_enrollments"),
            "unknown-scope" => ("scope", "mcp.get_my_lessons mcp.create_lesson_booking"),
            "repeated-scope" => ("scope", "mcp.get_my_lessons mcp.get_my_lessons"),
            "empty-scope" => ("scope", " "),
            "expired" => ("exp", Exp(-1)),
            "profile" => ("vairas_delegation", "ReadPreviewV2"),
            "direct-actor" => ("act", "{\"sub\":\"chat-backend\"}"),
            "wrong-actor" => ("act", "{\"sub\":\"mcp-server\",\"act\":{\"sub\":\"other\"}}"),
            _ => ("sub", Guid.Empty.ToString()),
        };
        var http = Delegated(
            "scheduling",
            "mcp.get_my_lessons",
            "/api/v1/users/me/lessons",
            query: "?schoolId=" + school,
            replace: change
        );
        Assert.That(await ReadPreviewDelegation.AllowedAsync(http, "scheduling", false), Is.False);
    }

    [Test]
    public async Task Duplicate_binding_claims_and_unauthenticated_marked_principals_are_denied()
    {
        var http = Delegated(
            "scheduling",
            "mcp.get_my_lessons",
            "/api/v1/users/me/lessons",
            query: "?schoolId=" + school
        );
        ((ClaimsIdentity)http.User.Identity!).AddClaim(new Claim("school_id", Guid.NewGuid().ToString()));
        Assert.That(await ReadPreviewDelegation.AllowedAsync(http, "scheduling", false), Is.False);
        var anonymous = new DefaultHttpContext
        {
            User = new(new ClaimsIdentity([new Claim("school_id", school.ToString())])),
        };
        Assert.That(await ReadPreviewDelegation.AllowedAsync(anonymous, "scheduling", false), Is.False);
    }

    [Test]
    public async Task Ordinary_user_tokens_are_not_subject_to_the_delegation_policy()
    {
        var http = new DefaultHttpContext
        {
            User = new(new ClaimsIdentity([new Claim("sub", Guid.NewGuid().ToString())], "user")),
        };
        http.Request.Method = "POST";
        http.Request.Path = "/api/v1/practical-lessons";
        Assert.That(ReadPreviewDelegation.Marked(http.User), Is.False);
        Assert.That(await ReadPreviewDelegation.AllowedAsync(http, "scheduling", false), Is.True);
        var called = false;
        await ReadPreviewDelegation.EnforceAsync(
            http,
            _ =>
            {
                called = true;
                return Task.CompletedTask;
            },
            "scheduling",
            false
        );
        Assert.That(called, Is.True);
    }

    [Test]
    public async Task Denial_returns_problem_details_without_calling_the_proxy()
    {
        var http = Delegated("scheduling", "mcp.get_my_lessons", "/api/v1/practical-lessons", "POST");
        http.Response.Body = new MemoryStream();
        http.TraceIdentifier = "trace-1";
        var called = false;
        await ReadPreviewDelegation.EnforceAsync(
            http,
            _ =>
            {
                called = true;
                return Task.CompletedTask;
            },
            "scheduling",
            false
        );
        Assert.That(called, Is.False);
        Assert.That(http.Response.StatusCode, Is.EqualTo(403));
        Assert.That(http.Response.ContentType, Does.StartWith("application/problem+json"));
        http.Response.Body.Position = 0;
        using var problem = await JsonDocument.ParseAsync(http.Response.Body);
        Assert.That(problem.RootElement.GetProperty("code").GetString(), Is.EqualTo("DELEGATION_DENIED"));
        Assert.That(problem.RootElement.GetProperty("correlationId").GetString(), Is.EqualTo("trace-1"));
    }

    [Test]
    public void Route_and_resource_scope_tables_publish_only_read_preview_operations()
    {
        Assert.That(ReadPreviewDelegation.Scopes.Length, Is.EqualTo(8));
        Assert.That(ReadPreviewDelegation.Scopes, Does.Contain(ReadPreviewDelegation.ContextScope));
        Assert.That(ReadPreviewDelegation.RouteScope("scheduling", "DELETE", "/api/v1/users/me/lessons"), Is.Null);
        Assert.That(ReadPreviewDelegation.RouteScope("chat", "GET", "/api/v1/users/me"), Is.Null);
        Assert.That(ReadPreviewDelegation.RouteScope("scheduling", "GET", "/API/V1/USERS/ME/LESSONS/"), Is.EqualTo("mcp.get_my_lessons"));
        Assert.That(ReadPreviewDelegation.ResourceScopes("user-management"), Is.EqualTo(new[] { ReadPreviewDelegation.ContextScope }));
        Assert.That(ReadPreviewDelegation.ResourceScopes("school-management"), Is.EqualTo(new[] { "mcp.get_my_enrollments", "mcp.get_school_resources" }));
        Assert.That(ReadPreviewDelegation.ResourceScopes("vehicle-management"), Is.EqualTo(new[] { "mcp.get_school_resources" }));
        Assert.That(ReadPreviewDelegation.ResourceScopes("scheduling").Length, Is.EqualTo(4));
        Assert.That(ReadPreviewDelegation.ResourceScopes("learning-tracking"), Is.EqualTo(new[] { "mcp.get_student_training_progress" }));
        Assert.That(ReadPreviewDelegation.ResourceScopes("document-management"), Is.Empty);
    }

    // ConfirmedLessonActionsV1 execution tokens: only the exact confirmed command endpoint on Scheduling.
    private static readonly JsonElement Arguments = JsonSerializer.SerializeToElement(
        new
        {
            lessonId = Lesson,
            startsAt = "2026-11-26T09:00:00Z",
            minutes = 45,
        }
    );
    private static readonly JsonElement Sources = JsonSerializer.SerializeToElement(
        new { schoolRevision = 3, lessonVersion = 1 }
    );

    private LessonActionBinding Binding(string kind = "Booking") =>
        new(
            school,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            kind,
            new string('a', 64),
            LessonActions.Digest(kind, Arguments, Sources)
        );

    private static ClaimsPrincipal Execution(
        LessonActionBinding b,
        string actor = Chain,
        params (string Type, string Value)[] replace
    )
    {
        var claims = new Dictionary<string, string>
        {
            ["vairas_delegation"] = LessonActions.Profile,
            [LessonActions.Claim] = JsonSerializer.Serialize(b, LessonActions.Json),
            ["act"] = actor,
            ["sub"] = b.IdentityId.ToString("D"),
            ["sid"] = b.SessionId.ToString("D"),
            ["school_id"] = b.SchoolId.ToString("D"),
            ["scope"] = LessonActions.Scope(b.Kind),
            ["exp"] = Exp(),
            ["aud"] = "vairas-scheduling",
        };
        foreach (var (type, value) in replace)
        {
            claims[type] = value;
        }

        return new(new ClaimsIdentity(claims.Select(c => new Claim(c.Key, c.Value)), "synthetic"));
    }

    private static DefaultHttpContext ExecutionRequest(
        ClaimsPrincipal user,
        string path,
        LessonAction? body = null,
        string? key = null
    )
    {
        var http = new DefaultHttpContext { User = user };
        http.Request.Method = "POST";
        http.Request.Path = path;
        if (body is not null)
        {
            http.Request.Body = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(body, LessonActions.Json));
        }

        if (key is not null)
        {
            http.Request.Headers["Idempotency-Key"] = key;
        }

        return http;
    }

    [TestCase("Booking", "/api/v1/lessons/confirmed-bookings")]
    [TestCase("Rescheduling", "/api/v1/lessons/confirmed-reschedulings")]
    public async Task Confirmed_execution_reaches_only_its_exact_scheduling_command(string kind, string path)
    {
        var b = Binding(kind);
        Assert.That(await ReadPreviewDelegation.AllowedAsync(ExecutionRequest(Execution(b), path), "scheduling", false), Is.True);
        Assert.That(await ReadPreviewDelegation.AllowedAsync(
                ExecutionRequest(Execution(b), "/api/v1/practical-lessons"),
                "scheduling",
                false
            ), Is.False);
        Assert.That(await ReadPreviewDelegation.AllowedAsync(ExecutionRequest(Execution(b), path), "school-management", false), Is.False);
        Assert.That(await ReadPreviewDelegation.AllowedAsync(
                ExecutionRequest(Execution(b, replace: ("aud", "vairas-gateway")), path),
                "scheduling",
                false
            ), Is.False);
    }

    [Test]
    public async Task Owner_side_execution_body_must_equal_the_signed_binding_and_operation()
    {
        var b = Binding();
        const string path = "/api/v1/lessons/confirmed-bookings";
        var exact = new LessonAction(b, Arguments, Sources);
        Assert.That(await ReadPreviewDelegation.AllowedAsync(
                ExecutionRequest(Execution(b), path, exact, b.OperationId.ToString("D")),
                "scheduling",
                true
            ), Is.True);
        Assert.That(await ReadPreviewDelegation.AllowedAsync(
                ExecutionRequest(Execution(b), path, exact, Guid.NewGuid().ToString("D")),
                "scheduling",
                true
            ), Is.False);
        var swapped = exact with { Binding = b with { PreviewId = Guid.NewGuid() } };
        Assert.That(await ReadPreviewDelegation.AllowedAsync(
                ExecutionRequest(Execution(b), path, swapped, b.OperationId.ToString("D")),
                "scheduling",
                true
            ), Is.False);
        var tampered = exact with
        {
            Arguments = JsonSerializer.SerializeToElement(
                new
                {
                    lessonId = Lesson,
                    startsAt = "2026-11-27T09:00:00Z",
                    minutes = 45,
                }
            ),
        };
        Assert.That(await ReadPreviewDelegation.AllowedAsync(
                ExecutionRequest(Execution(b), path, tampered, b.OperationId.ToString("D")),
                "scheduling",
                true
            ), Is.False);
    }

    [Test]
    public void Lesson_action_names_scopes_and_schemas_are_stable()
    {
        Assert.That(LessonActions.Tool("Booking"), Is.EqualTo("create_lesson_booking"));
        Assert.That(LessonActions.Scope("Rescheduling"), Is.EqualTo("mcp.reschedule_lesson_booking"));
        Assert.Throws<InvalidOperationException>(() => LessonActions.Tool("Cancellation"));
        Assert.That(LessonActions.InputSchema.GetProperty("required").GetArrayLength(), Is.EqualTo(3));
        Assert.That(LessonActions
                .OutputSchema.GetProperty("properties")
                .GetProperty("status")
                .GetProperty("enum")
                .EnumerateArray()
                .Select(x => x.GetString()), Is.EqualTo(new string?[] { "Committed", "Rejected", "Unknown" }));
        Assert.That(LessonActions.IsExecution(Execution(Binding())), Is.True);
        Assert.That(LessonActions.IsExecution(new ClaimsPrincipal(new ClaimsIdentity())), Is.False);
    }

    [Test]
    public void Command_hash_is_canonical_and_rejects_ambiguous_json()
    {
        using var a = JsonDocument.Parse("{\"b\":[1,true,null,\"x\"],\"a\":{\"d\":false,\"c\":-2}}");
        using var b = JsonDocument.Parse("{\"a\":{\"c\":-2,\"d\":false},\"b\":[1,true,null,\"x\"]}");
        Assert.That(LessonActions.Hash(b.RootElement), Is.EqualTo(LessonActions.Hash(a.RootElement)));
        Assert.That(LessonActions.Hash(a.RootElement), Does.Match("^[0-9a-f]{64}$"));
        using var order = JsonDocument.Parse("{\"b\":[\"x\",1],\"a\":{}}");
        Assert.That(LessonActions.Hash(JsonDocument.Parse("{\"b\":[1,\"x\"],\"a\":{}}").RootElement), Is.Not.EqualTo(LessonActions.Hash(order.RootElement)));
        foreach (var json in new[] { "{\"a\":1,\"a\":2}", "{\"n\":1.5}", "{\"n\":9007199254740992}" })
        {
            using var bad = JsonDocument.Parse(json);
            Assert.Throws<InvalidOperationException>(() => LessonActions.Hash(bad.RootElement));
        }
    }

    [TestCase("valid", true)]
    [TestCase("empty-id", false)]
    [TestCase("upper-digest", false)]
    [TestCase("short-digest", false)]
    [TestCase("command", false)]
    [TestCase("arguments", false)]
    [TestCase("kind", false)]
    public void Validate_accepts_only_a_self_consistent_binding(string variant, bool valid)
    {
        var b = Binding();
        var action = variant switch
        {
            "empty-id" => new LessonAction(b with { SessionId = Guid.Empty }, Arguments, Sources),
            "upper-digest" => new LessonAction(b with { ActionDigest = new string('A', 64) }, Arguments, Sources),
            "short-digest" => new LessonAction(b with { ActionDigest = "abc" }, Arguments, Sources),
            "command" => new LessonAction(b with { CommandDigest = new string('b', 64) }, Arguments, Sources),
            "arguments" => new LessonAction(
                b with
                {
                    CommandDigest = LessonActions.Digest("Booking", JsonSerializer.SerializeToElement(1), Sources),
                },
                JsonSerializer.SerializeToElement(1),
                Sources
            ),
            "kind" => new LessonAction(
                b with
                {
                    Kind = "Cancellation",
                    CommandDigest = LessonActions.Digest("Cancellation", Arguments, Sources),
                },
                Arguments,
                Sources
            ),
            _ => new LessonAction(b, Arguments, Sources),
        };
        if (valid)
        {
            LessonActions.Validate(action);
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() => LessonActions.Validate(action));
        }
    }

    [Test]
    public void Parse_binds_execution_to_the_exact_actor_chain_depth_and_identity()
    {
        var b = Binding();
        Assert.That(LessonActions.Parse(Execution(b), 2), Is.EqualTo(b));
        Assert.That(LessonActions.Parse(Execution(b, "{\"sub\":\"chat-backend\"}"), 1), Is.EqualTo(b));
        Assert.Throws<InvalidOperationException>(() => LessonActions.Parse(Execution(b), 1));
        Assert.Throws<InvalidOperationException>(() => LessonActions.Parse(Execution(b), 3));
        foreach (
            var change in new (string, string)[]
            {
                ("vairas_delegation", "ReadPreviewV1"),
                ("sub", Guid.NewGuid().ToString()),
                ("sid", Guid.NewGuid().ToString()),
                ("school_id", Guid.NewGuid().ToString()),
                ("scope", "mcp.reschedule_lesson_booking"),
                ("exp", Exp(-1)),
                ("exp", "soon"),
            }
        )
        {
            Assert.Throws<InvalidOperationException>(() => LessonActions.Parse(Execution(b, replace: change), 2));
        }

        var weak = b with { ActionDigest = "x" };
        Assert.Throws<InvalidOperationException>(() => LessonActions.Parse(Execution(weak), 2));
    }
}
