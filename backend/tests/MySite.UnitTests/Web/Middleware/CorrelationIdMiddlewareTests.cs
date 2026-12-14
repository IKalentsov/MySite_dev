using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using MySite.Web.Middleware;
using Xunit;

namespace MySite.UnitTests.Web.Middleware;

public sealed class CorrelationIdMiddlewareTests
{
    [Theory]
    [InlineData("6f9619ff-8b86-d011-b42d-00c04fc964ff")]
    [InlineData("abc-123_XYZ.9")]
    [InlineData("a")]
    public async Task KeepsAnInboundIdOfTheAcceptedFormatInResponseAndLogScope(string id)
    {
        var result = await InvokeAsync(id);

        Assert.Equal(id, result.HeaderValue);
        Assert.Equal(id, result.ScopeValue);
    }

    [Fact]
    public async Task KeepsAnInboundIdAtTheMaximumLengthOfSixtyFour()
    {
        var id = new string('a', 64);

        var result = await InvokeAsync(id);

        Assert.Equal(id, result.HeaderValue);
        Assert.Equal(id, result.ScopeValue);
    }

    [Fact]
    public async Task GeneratesAnIdWhenTheHeaderIsAbsent()
    {
        var result = await InvokeAsync(includeHeader: false);

        AssertGenerated(result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("line\nbreak")]
    [InlineData("carriage\rreturn")]
    [InlineData("tab\tcharacter")]
    [InlineData("nul\0character")]
    [InlineData("space in id")]
    [InlineData("abc:def")]
    [InlineData("abc;def")]
    [InlineData("abc/def")]
    [InlineData("abc,def")]
    [InlineData("quote\"id")]
    [InlineData("percent%id")]
    [InlineData("кириллица")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task ReplacesAHeaderWithUnsafeCharactersOrExcessiveLengthWithAGeneratedId(string raw)
    {
        var result = await InvokeAsync(raw);

        AssertGenerated(result);
        Assert.False(string.Equals(raw, result.HeaderValue, StringComparison.Ordinal));
        Assert.False(string.Equals(raw, result.ScopeValue, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReplacesMultipleHeaderValuesWithAGeneratedId()
    {
        var raw = new StringValues(["id-one", "id-two"]);

        var result = await InvokeAsync(raw);

        AssertGenerated(result);
        Assert.False(string.Equals("id-one", result.HeaderValue, StringComparison.Ordinal));
        Assert.False(string.Equals("id-two", result.HeaderValue, StringComparison.Ordinal));
        Assert.False(string.Equals("id-one, id-two", result.HeaderValue, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SetsTheResponseHeaderEvenWhenTheRestOfThePipelineThrows()
    {
        var context = new DefaultHttpContext();
        var logger = new ScopeRecordingLogger();
        var middleware = new CorrelationIdMiddleware(
            _ => Task.FromException(new InvalidOperationException("downstream failure")), logger);

        await Assert.ThrowsAsync<InvalidOperationException>(() => middleware.InvokeAsync(context));

        var headerValue = AssertHeader(context);
        AssertGeneratedValue(headerValue);
        Assert.Equal(headerValue, ReadScopeValue(logger));
    }

    private static async Task<InvocationResult> InvokeAsync(StringValues values)
    {
        return await InvokeAsync(values, includeHeader: true);
    }

    private static async Task<InvocationResult> InvokeAsync(string raw)
    {
        return await InvokeAsync(new StringValues(raw), includeHeader: true);
    }

    private static async Task<InvocationResult> InvokeAsync(bool includeHeader)
    {
        return await InvokeAsync(StringValues.Empty, includeHeader);
    }

    private static async Task<InvocationResult> InvokeAsync(StringValues values, bool includeHeader)
    {
        var context = new DefaultHttpContext();

        if (includeHeader)
        {
            context.Request.Headers[CorrelationIdMiddleware.HeaderName] = values;
        }

        var logger = new ScopeRecordingLogger();
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask, logger);

        await middleware.InvokeAsync(context);

        var headerValue = AssertHeader(context);
        return new InvocationResult(headerValue, ReadScopeValue(logger));
    }

    private static string AssertHeader(HttpContext context)
    {
        Assert.True(context.Response.Headers.ContainsKey(CorrelationIdMiddleware.HeaderName));
        var headerValue = context.Response.Headers[CorrelationIdMiddleware.HeaderName].ToString();
        Assert.False(string.IsNullOrWhiteSpace(headerValue));
        return headerValue;
    }

    private static string ReadScopeValue(ScopeRecordingLogger logger)
    {
        var scope = Assert.Single(logger.Scopes);
        var state = Assert.IsType<Dictionary<string, object>>(scope);
        var value = Assert.IsType<string>(state["correlationId"]);
        return value;
    }

    private static void AssertGenerated(InvocationResult result)
    {
        AssertGeneratedValue(result.HeaderValue);
        Assert.Equal(result.HeaderValue, result.ScopeValue);
    }

    private static void AssertGeneratedValue(string value)
    {
        Assert.True(Guid.TryParse(value, out _), $"Expected a generated GUID, got '{value}'.");
    }

    private sealed record InvocationResult(string HeaderValue, string ScopeValue);

    private sealed class ScopeRecordingLogger : ILogger<CorrelationIdMiddleware>
    {
        public List<object?> Scopes { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            Scopes.Add(state);
            return NoopDisposable.Instance;
        }

        public bool IsEnabled(LogLevel logLevel) => false;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
        }

        private sealed class NoopDisposable : IDisposable
        {
            public static NoopDisposable Instance { get; } = new();

            public void Dispose()
            {
            }
        }
    }
}
