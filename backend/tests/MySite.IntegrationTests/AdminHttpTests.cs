using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MySite.Application.Admin;
using MySite.Contracts.Admin;
using MySite.Domain.Identity;
using Xunit;

namespace MySite.IntegrationTests;

/// <summary>
/// The admin HTTP contract through the real application host (routing, middleware, controllers,
/// authentication, rate limiting) and a real PostgreSQL database. No authentication is replaced or
/// bypassed: tokens come from the real sign-in endpoint, the same one the browser uses.
/// </summary>
[Collection(PostgresCollectionDefinition.Name)]
public sealed class AdminHttpTests : IAsyncLifetime
{
    private const string Password = "http-test-password-123";
    private const string NewPassword = "http-test-password-456";

    private static readonly string[] PublicPaths = ["/api/v1/home", "/api/v1/projects", "/health/live"];
    private static readonly string[] AdminStack = ["PostgreSQL", "C#"];
    private static readonly string[] SingleStack = ["C#"];
    private static readonly string[] InvalidStack = ["ok", " "];
    private static readonly string[] ChangedStack = ["changed"];
    private static readonly string[] CreateStack = ["C#", "PostgreSQL"];
    private static readonly string[] LoginPropertyNames = ["expiresAtUtc", "token"];

    private readonly PostgresContainerFixture _fixture;
    private WebApplicationFactory<Program>? _factory;
    private HttpClient? _client;

    public AdminHttpTests(PostgresContainerFixture fixture)
    {
        _fixture = fixture;
    }

    public async ValueTask InitializeAsync()
    {
        await _fixture.ResetAsync();
        _factory = CreateFactory(1000);
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            AllowAutoRedirect = false
        });
    }

    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
    }

    [Fact]
    public async Task AnonymousCanNeitherReadNorWriteAdminResourcesAndPublicStaysOpen()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = Guid.NewGuid();
        var requests = new (HttpMethod Method, string Path, object? Body)[]
        {
            (HttpMethod.Get, "/api/v1/admin/session", null),
            (HttpMethod.Delete, "/api/v1/admin/session", null),
            (HttpMethod.Get, "/api/v1/admin/profile", null),
            (HttpMethod.Put, "/api/v1/admin/profile", new { translations = new Dictionary<string, object?>(StringComparer.Ordinal) { ["ru"] = new { headline = "x", about = "y" } } }),
            (HttpMethod.Get, "/api/v1/admin/projects", null),
            (HttpMethod.Post, "/api/v1/admin/projects", new { link = "https://example.com/x", year = 2026, sortOrder = 1, stack = Array.Empty<string>(), translations = new Dictionary<string, object?>(StringComparer.Ordinal) { ["ru"] = new { title = "x", summary = "y" } } }),
            (HttpMethod.Get, $"/api/v1/admin/projects/{id}", null),
            (HttpMethod.Put, $"/api/v1/admin/projects/{id}", new { link = "https://example.com/x", year = 2026, sortOrder = 1, isPublished = true, stack = Array.Empty<string>(), translations = new Dictionary<string, object?>(StringComparer.Ordinal) { ["ru"] = new { title = "x", summary = "y" } } }),
            (HttpMethod.Delete, $"/api/v1/admin/projects/{id}", null)
        };

        foreach (var (method, path, body) in requests)
        {
            var response = await SendAsync(method, path, token: null, body: body);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            await AssertProblemAsync(response, 401, ct);
            Assert.DoesNotContain("stack", await response.Content.ReadAsStringAsync(ct), StringComparison.OrdinalIgnoreCase);
        }

        foreach (var path in PublicPaths)
        {
            var response = await _client!.GetAsync(new Uri(path, UriKind.Relative), ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var publicProfile = await _client!.GetAsync(new Uri("/api/v1/profile", UriKind.Relative), ct);
        Assert.True(publicProfile.StatusCode is HttpStatusCode.OK or HttpStatusCode.NoContent);

        var login = await _client.PostAsJsonAsync("/api/v1/admin/session", new { password = "wrong-password-value" }, ct);
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        await using var context = _fixture.CreateContext();
        Assert.Equal(0, await context.Set<AdminSession>().CountAsync(ct));
    }

    [Fact]
    public async Task SignInReturnsOnlyATokenAndExpiryAndTheTokenOpensAdminApi()
    {
        var ct = TestContext.Current.CancellationToken;
        await SetPasswordAsync(Password);

        var wrong = await _client!.PostAsJsonAsync("/api/v1/admin/session", new { password = "wrong-password-value" }, ct);
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        await AssertProblemAsync(wrong, 401, ct);
        var wrongText = await wrong.Content.ReadAsStringAsync(ct);
        Assert.DoesNotContain(Password, wrongText, StringComparison.Ordinal);
        Assert.DoesNotContain("hash", wrongText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("salt", wrongText, StringComparison.OrdinalIgnoreCase);

        var login = await _client!.PostAsJsonAsync("/api/v1/admin/session", new { password = Password }, ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var loginText = await login.Content.ReadAsStringAsync(ct);
        using var loginJson = JsonDocument.Parse(loginText);
        Assert.Equal(LoginPropertyNames, loginJson.RootElement.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);
        var token = loginJson.RootElement.GetProperty("token").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));
        Assert.True(token.Length >= 40);
        var expiresAtUtc = loginJson.RootElement.GetProperty("expiresAtUtc").GetDateTime();
        var now = DateTime.UtcNow;
        Assert.InRange(expiresAtUtc, now.AddHours(2), now.AddHours(4));
        Assert.DoesNotContain(Password, loginText, StringComparison.Ordinal);
        Assert.DoesNotContain("hash", loginText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("salt", loginText, StringComparison.OrdinalIgnoreCase);

        var session = await SendAsync(HttpMethod.Get, "/api/v1/admin/session", token);
        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
        using var sessionJson = JsonDocument.Parse(await session.Content.ReadAsStringAsync(ct));
        Assert.Equal(expiresAtUtc, sessionJson.RootElement.GetProperty("expiresAtUtc").GetDateTime());

        var projects = await SendAsync(HttpMethod.Get, "/api/v1/admin/projects", token);
        Assert.Equal(HttpStatusCode.OK, projects.StatusCode);
        var projectsText = await projects.Content.ReadAsStringAsync(ct);
        using var projectsJson = JsonDocument.Parse(projectsText);
        Assert.True(projectsJson.RootElement.TryGetProperty("items", out var items));
        Assert.Equal(0, items.GetArrayLength());
        Assert.DoesNotContain(token, projectsText, StringComparison.Ordinal);
        Assert.DoesNotContain(Password, projectsText, StringComparison.Ordinal);

        await using var context = _fixture.CreateContext();
        var sessionRow = await context.Set<AdminSession>().AsNoTracking().SingleAsync(ct);
        Assert.False(string.Equals(token, sessionRow.TokenHash, StringComparison.Ordinal));
        Assert.Equal(64, sessionRow.TokenHash.Length);
        var account = await context.OwnerAccounts.AsNoTracking().SingleAsync(ct);
        Assert.False(string.Equals(Password, account.PasswordHash, StringComparison.Ordinal));
        Assert.False(string.Equals(Password, account.PasswordSalt, StringComparison.Ordinal));
    }

    [Fact]
    public async Task MissingPasswordIsRejectedWithoutCreatingASession()
    {
        var ct = TestContext.Current.CancellationToken;
        await SetPasswordAsync(Password);

        foreach (var body in new object[] { new { password = (string?)null }, new { } })
        {
            var response = await _client!.PostAsJsonAsync("/api/v1/admin/session", body, ct);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            await AssertProblemAsync(response, 401, ct);
        }

        await using var context = _fixture.CreateContext();
        Assert.Equal(0, await context.Set<AdminSession>().CountAsync(ct));
    }

    [Fact]
    public async Task LogoutRevokesTheSessionOnTheServer()
    {
        var ct = TestContext.Current.CancellationToken;
        await SetPasswordAsync(Password);
        var token = await SignInAsync();

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, "/api/v1/admin/session", token)).StatusCode);

        var logout = await SendAsync(HttpMethod.Delete, "/api/v1/admin/session", token);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        var after = await SendAsync(HttpMethod.Get, "/api/v1/admin/session", token);
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
        await AssertProblemAsync(after, 401, ct);

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, "/api/v1/admin/projects", token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Delete, "/api/v1/admin/session", token)).StatusCode);

        await using var context = _fixture.CreateContext();
        Assert.Equal(0, await context.Set<AdminSession>().CountAsync(ct));
    }

    [Fact]
    public async Task ExpiredForgedAndMalformedTokensAreRejectedLikeUnknownOnes()
    {
        var ct = TestContext.Current.CancellationToken;
        await SetPasswordAsync(Password);
        var validToken = await SignInAsync();

        var forged = await SendAsync(HttpMethod.Get, "/api/v1/admin/projects", "forged-session-token");
        Assert.Equal(HttpStatusCode.Unauthorized, forged.StatusCode);
        await AssertProblemAsync(forged, 401, ct);

        using var bearer = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/projects");
        bearer.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-real-token");
        var bearerResponse = await _client!.SendAsync(bearer, ct);
        Assert.Equal(HttpStatusCode.Unauthorized, bearerResponse.StatusCode);

        using var basic = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/projects");
        basic.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes("owner:password")));
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.SendAsync(basic, ct)).StatusCode);

        using var emptyBearer = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/projects");
        emptyBearer.Headers.TryAddWithoutValidation("Authorization", "Bearer ");
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.SendAsync(emptyBearer, ct)).StatusCode);

        // A session row that exists but is past its absolute expiry is rejected the same way.
        const string ExpiredToken = "expired-session-token-value";
        await using (var context = _fixture.CreateContext())
        {
            var account = await context.OwnerAccounts.AsNoTracking().SingleAsync(ct);
            var now = DateTime.UtcNow;
            var expired = AdminSession.Create(
                account.Id, HashToken(ExpiredToken), now.AddHours(-13), now.AddHours(-1));
            context.Set<AdminSession>().Add(expired);
            await context.SaveChangesAsync(ct);
        }

        var expiredResponse = await SendAsync(HttpMethod.Get, "/api/v1/admin/projects", ExpiredToken);
        Assert.Equal(HttpStatusCode.Unauthorized, expiredResponse.StatusCode);
        await AssertProblemAsync(expiredResponse, 401, ct);

        // The valid token still works: the rejections above did not revoke it.
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, "/api/v1/admin/projects", validToken)).StatusCode);
    }

    [Fact]
    public async Task ChangingThePasswordRevokesTheExistingSessionAndOldPassword()
    {
        var ct = TestContext.Current.CancellationToken;
        await SetPasswordAsync(Password);
        var token = await SignInAsync();
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, "/api/v1/admin/projects", token)).StatusCode);

        await SetPasswordAsync(NewPassword);

        var revoked = await SendAsync(HttpMethod.Get, "/api/v1/admin/projects", token);
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
        await AssertProblemAsync(revoked, 401, ct);

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _client!.PostAsJsonAsync("/api/v1/admin/session", new { password = Password }, ct)).StatusCode);

        var freshLogin = await _client!.PostAsJsonAsync("/api/v1/admin/session", new { password = NewPassword }, ct);
        Assert.Equal(HttpStatusCode.OK, freshLogin.StatusCode);

        await using var context = _fixture.CreateContext();
        Assert.Equal(1, await context.OwnerAccounts.CountAsync(ct));
    }

    [Fact]
    public async Task AdminWritesAreReflectedPubliclyWhileDraftsStayHidden()
    {
        var ct = TestContext.Current.CancellationToken;
        await SetPasswordAsync(Password);
        var token = await SignInAsync();

        var missingProfile = await SendAsync(HttpMethod.Get, "/api/v1/admin/profile", token);
        Assert.Equal(HttpStatusCode.NotFound, missingProfile.StatusCode);
        await AssertProblemAsync(missingProfile, 404, ct);

        var saveProfile = await SendAsync(HttpMethod.Put, "/api/v1/admin/profile", token, new
        {
            translations = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["ru"] = new { headline = "Русский заголовок", about = "Русский текст" },
                ["en"] = new { headline = "English headline", about = "English about" }
            }
        });
        Assert.Equal(HttpStatusCode.OK, saveProfile.StatusCode);
        using (var json = JsonDocument.Parse(await saveProfile.Content.ReadAsStringAsync(ct)))
        {
            Assert.Equal("Русский заголовок", json.RootElement.GetProperty("translations").GetProperty("ru").GetProperty("headline").GetString());
            Assert.Equal("English headline", json.RootElement.GetProperty("translations").GetProperty("en").GetProperty("headline").GetString());
        }

        var publicHome = await _client!.GetFromJsonAsync<JsonElement>("/api/v1/home?locale=en", ct);
        Assert.Equal("English headline", publicHome.GetProperty("profile").GetProperty("headline").GetString());
        Assert.Equal("en", publicHome.GetProperty("profile").GetProperty("locale").GetString());

        var create = await SendAsync(HttpMethod.Post, "/api/v1/admin/projects", token, new
        {
            link = "https://example.com/admin-flow",
            year = 2026,
            sortOrder = 3,
            stack = CreateStack,
            translations = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["ru"] = new { title = "Русский проект", summary = "Русское описание" },
                ["en"] = new { title = "English project", summary = "English summary" }
            }
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var createdJson = JsonDocument.Parse(await create.Content.ReadAsStringAsync(ct));
        var created = createdJson.RootElement;
        var id = created.GetProperty("id").GetGuid();
        Assert.False(created.GetProperty("isPublished").GetBoolean());
        Assert.Contains($"/api/v1/admin/projects/{id}", create.Headers.Location?.ToString() ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal("https://example.com/admin-flow", created.GetProperty("link").GetString());

        // Draft is in the admin list but not on the public page.
        var listResponse = await SendAsync(HttpMethod.Get, "/api/v1/admin/projects", token);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var listJson = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync(ct));
        Assert.Equal(id, listJson.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid());
        listJson.Dispose();
        var publicDraft = await _client!.GetFromJsonAsync<JsonElement>("/api/v1/projects?locale=ru", ct);
        Assert.Equal(0, publicDraft.GetProperty("items").GetArrayLength());

        var publish = await SendAsync(HttpMethod.Put, $"/api/v1/admin/projects/{id}", token, new
        {
            link = "https://example.com/admin-flow",
            year = 2026,
            sortOrder = 3,
            isPublished = true,
            stack = AdminStack,
            translations = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["ru"] = new { title = "Русский проект", summary = "Русское описание" },
                ["en"] = new { title = "English project", summary = "English summary" }
            }
        });
        Assert.Equal(HttpStatusCode.OK, publish.StatusCode);
        using (var published = JsonDocument.Parse(await publish.Content.ReadAsStringAsync(ct)))
        {
            Assert.True(published.RootElement.GetProperty("isPublished").GetBoolean());
            Assert.Equal(AdminStack, published.RootElement.GetProperty("stack").EnumerateArray().Select(x => x.GetString()).ToArray(), StringComparer.Ordinal);
        }

        var publicEn = await _client!.GetFromJsonAsync<JsonElement>("/api/v1/projects?locale=en", ct);
        var publicItem = Assert.Single(publicEn.GetProperty("items").EnumerateArray());
        Assert.Equal("English project", publicItem.GetProperty("title").GetString());

        var withoutEnglish = await SendAsync(HttpMethod.Put, $"/api/v1/admin/projects/{id}", token, new
        {
            link = "https://example.com/admin-flow",
            year = 2026,
            sortOrder = 3,
            isPublished = true,
            stack = AdminStack,
            translations = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["ru"] = new { title = "Русский проект", summary = "Русское описание" }
            }
        });
        Assert.Equal(HttpStatusCode.OK, withoutEnglish.StatusCode);
        var fallback = await _client!.GetFromJsonAsync<JsonElement>("/api/v1/projects?locale=en", ct);
        Assert.Equal("Русский проект", Assert.Single(fallback.GetProperty("items").EnumerateArray()).GetProperty("title").GetString());

        var unpublish = await SendAsync(HttpMethod.Put, $"/api/v1/admin/projects/{id}", token, new
        {
            link = "https://example.com/admin-flow",
            year = 2026,
            sortOrder = 3,
            isPublished = false,
            stack = AdminStack,
            translations = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["ru"] = new { title = "Русский проект", summary = "Русское описание" }
            }
        });
        Assert.Equal(HttpStatusCode.OK, unpublish.StatusCode);
        Assert.Equal(0, (await _client!.GetFromJsonAsync<JsonElement>("/api/v1/projects?locale=ru", ct)).GetProperty("items").GetArrayLength());

        var delete = await SendAsync(HttpMethod.Delete, $"/api/v1/admin/projects/{id}", token);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, $"/api/v1/admin/projects/{id}", token)).StatusCode);
        Assert.Equal(0, (await _client!.GetFromJsonAsync<JsonElement>("/api/v1/projects?locale=ru", ct)).GetProperty("items").GetArrayLength());

        // Removing the English profile translation returns the public English page to Russian.
        var profileRuOnly = await SendAsync(HttpMethod.Put, "/api/v1/admin/profile", token, new
        {
            translations = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["ru"] = new { headline = "Только русский", about = "Русский текст" }
            }
        });
        Assert.Equal(HttpStatusCode.OK, profileRuOnly.StatusCode);
        var publicProfileEn = await _client!.GetFromJsonAsync<JsonElement>("/api/v1/profile?locale=en", ct);
        Assert.Equal("ru", publicProfileEn.GetProperty("locale").GetString());
        Assert.Equal("Только русский", publicProfileEn.GetProperty("headline").GetString());
    }

    [Fact]
    public async Task ConcurrentCreatesAndEditsRespectLongLinkUniqueness()
    {
        var ct = TestContext.Current.CancellationToken;
        await SetPasswordAsync(Password);
        var token = await SignInAsync();
        const string Path = "/api/v1/admin/projects";
        var link = "https://example.com/" + System.Security.Cryptography.RandomNumberGenerator.GetHexString(8192);
        var translations = new Dictionary<string, AdminProjectTranslation?>(StringComparer.Ordinal)
        {
            ["ru"] = new("Проект", "Описание")
        };
        var create = new CreateAdminProjectRequest(link, 2026, 1, SingleStack, translations);
        var results = await Task.WhenAll(
            SendAsync(HttpMethod.Post, Path, token, create),
            SendAsync(HttpMethod.Post, Path, token, create));
        using var created = Assert.Single(results, response => response.StatusCode == HttpStatusCode.Created);
        using var conflict = Assert.Single(results, response => response.StatusCode == HttpStatusCode.Conflict);
        await AssertValidationAsync(conflict, "link", ct);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();

        var other = await CreateProjectAsync(token, link + "b", "Второй");
        var update = new SaveAdminProjectRequest(link + "c", 2026, 1, true, SingleStack, translations);
        using var saved = await SendAsync(HttpMethod.Put, $"{Path}/{id}", token, update);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(id, (await saved.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid());
        var page = await _client!.GetFromJsonAsync<JsonElement>("/api/v1/projects?locale=ru", ct);
        Assert.Equal(update.Link, Assert.Single(page.GetProperty("items").EnumerateArray()).GetProperty("link").GetString());

        using var duplicate = await SendAsync(HttpMethod.Put, $"{Path}/{other}", token, update);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        await AssertValidationAsync(duplicate, "link", ct);
        Assert.NotEqual(id, await CreateProjectAsync(token, link, "Третий"));
    }

    [Fact]
    public async Task ValidationNotFoundAndConflictStatusesUseProblemDetailsAndChangeNothing()
    {
        var ct = TestContext.Current.CancellationToken;
        await SetPasswordAsync(Password);
        var token = await SignInAsync();

        var invalidProfile = await SendAsync(HttpMethod.Put, "/api/v1/admin/profile", token, new
        {
            translations = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["ru"] = new { headline = " ", about = "Текст" }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidProfile.StatusCode);
        await AssertValidationAsync(invalidProfile, "translations.ru.headline", ct);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, "/api/v1/admin/profile", token)).StatusCode);

        var invalidProject = await SendAsync(HttpMethod.Post, "/api/v1/admin/projects", token, new
        {
            link = "not-a-link",
            year = 2026,
            sortOrder = 1,
            stack = InvalidStack,
            translations = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["ru"] = new { title = "Проект", summary = "Описание" },
                ["en"] = new { title = "Only headline", summary = "" }
            }
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidProject.StatusCode);
        await AssertValidationAsync(invalidProject, "link", ct);
        await AssertValidationAsync(invalidProject, "stack[1]", ct);
        await AssertValidationAsync(invalidProject, "translations.en.summary", ct);

        var listResponse = await SendAsync(HttpMethod.Get, "/api/v1/admin/projects", token);
        using (var listJson = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync(ct)))
        {
            Assert.Equal(0, listJson.RootElement.GetProperty("items").GetArrayLength());
        }

        var first = await CreateProjectAsync(token, "https://example.com/a", "Первый");
        var second = await CreateProjectAsync(token, "https://example.com/b", "Второй");
        Assert.NotEqual(first, second);

        var conflict = await SendAsync(HttpMethod.Put, $"/api/v1/admin/projects/{second}", token, new
        {
            link = "https://example.com/a",
            year = 2026,
            sortOrder = 2,
            isPublished = true,
            stack = ChangedStack,
            translations = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["ru"] = new { title = "Изменённый", summary = "Описание" }
            }
        });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        await AssertValidationAsync(conflict, "link", ct);

        var duplicateCreate = await SendAsync(HttpMethod.Post, "/api/v1/admin/projects", token, new
        {
            link = "https://example.com/a",
            year = 2026,
            sortOrder = 1,
            stack = Array.Empty<string>(),
            translations = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["ru"] = new { title = "Дубликат", summary = "Описание" }
            }
        });
        Assert.True(
            duplicateCreate.StatusCode == HttpStatusCode.Conflict,
            await duplicateCreate.Content.ReadAsStringAsync(ct));
        await AssertValidationAsync(duplicateCreate, "link", ct);

        var secondResponse = await SendAsync(HttpMethod.Get, $"/api/v1/admin/projects/{second}", token);
        using (var secondJson = JsonDocument.Parse(await secondResponse.Content.ReadAsStringAsync(ct)))
        {
            Assert.Equal("https://example.com/b", secondJson.RootElement.GetProperty("link").GetString());
            Assert.False(secondJson.RootElement.GetProperty("isPublished").GetBoolean());
            Assert.Equal("Второй", secondJson.RootElement.GetProperty("translations").GetProperty("ru").GetProperty("title").GetString());
        }

        var unknown = Guid.NewGuid();
        foreach (var (method, body) in new (HttpMethod, object?)[]
        {
            (HttpMethod.Get, null),
            (HttpMethod.Delete, null),
            (HttpMethod.Put, new { link = "https://example.com/c", year = 2026, sortOrder = 1, isPublished = true, stack = Array.Empty<string>(), translations = new Dictionary<string, object?>(StringComparer.Ordinal) { ["ru"] = new { title = "x", summary = "y" } } })
        })
        {
            var response = await SendAsync(method, $"/api/v1/admin/projects/{unknown}", token, body);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            await AssertProblemAsync(response, 404, ct);
        }
    }

    [Fact]
    public async Task RepeatedSignInAttemptsAreRateLimitedOnTheServer()
    {
        var ct = TestContext.Current.CancellationToken;
        await SetPasswordAsync(Password);
        using var limitedFactory = CreateFactory(3);
        using var client = limitedFactory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("http://localhost") });

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var wrong = await client.PostAsJsonAsync("/api/v1/admin/session", new { password = "wrong-password-value" }, ct);
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        }

        var limited = await client.PostAsJsonAsync("/api/v1/admin/session", new { password = Password }, ct);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        await AssertProblemAsync(limited, 429, ct);
    }

    private WebApplicationFactory<Program> CreateFactory(int loginAttemptsPerMinute) =>
        new AdminTestFactory(_fixture.ConnectionString, loginAttemptsPerMinute);

    private sealed class AdminTestFactory : WebApplicationFactory<Program>
    {
        private readonly string _connectionString;
        private readonly int _loginAttemptsPerMinute;

        public AdminTestFactory(string connectionString, int loginAttemptsPerMinute)
        {
            _connectionString = connectionString;
            _loginAttemptsPerMinute = loginAttemptsPerMinute;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:DefaultConnection", _connectionString);
            builder.UseSetting(
                "Admin:LoginAttemptsPerMinute",
                _loginAttemptsPerMinute.ToString(CultureInfo.InvariantCulture));
        }
    }

    private async Task SetPasswordAsync(string password)
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        var account = scope.ServiceProvider.GetRequiredService<IAdminAccountService>();
        var result = await account.SetPasswordAsync(password, TestContext.Current.CancellationToken);
        Assert.True(result.Succeeded);
    }

    private async Task<string> SignInAsync()
    {
        var response = await _client!.PostAsJsonAsync(
            "/api/v1/admin/session", new { password = Password }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return json.RootElement.GetProperty("token").GetString()!;
    }

    private async Task<Guid> CreateProjectAsync(string token, string link, string title)
    {
        var response = await SendAsync(HttpMethod.Post, "/api/v1/admin/projects", token, new
        {
            link,
            year = 2026,
            sortOrder = 1,
            stack = SingleStack,
            translations = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["ru"] = new { title, summary = title + " описание" }
            }
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string path, string? token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await _client!.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, int status, CancellationToken ct)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        Assert.Equal(status, json.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("title").GetString()));
    }

    private static async Task AssertValidationAsync(HttpResponseMessage response, string key, CancellationToken ct)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        Assert.True(json.RootElement.TryGetProperty("errors", out var errors));
        Assert.True(errors.TryGetProperty(key, out var messages), $"Expected an error for '{key}'.");
        Assert.NotEqual(0, messages.GetArrayLength());
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
