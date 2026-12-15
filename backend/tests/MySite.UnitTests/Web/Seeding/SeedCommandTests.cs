using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MySite.Application.Content.Seeding;
using MySite.Web.Seeding;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace MySite.UnitTests.Web.Seeding;

public sealed class SeedCommandTests
{
    private const string ValidContent = """
    {
      "profile": {
        "translations": {
          "ru": { "headline": "Заголовок", "about": "Текст" }
        }
      },
      "projects": []
    }
    """;

    [Fact]
    public async Task InvalidInputReturnsExitCodeOneAndDoesNotWrite()
    {
        var writer = Substitute.For<IContentSeedWriter>();
        var exitCode = await RunAsync("{", writer);

        Assert.Equal(1, exitCode);
        await writer.DidNotReceiveWithAnyArgs().SeedAsync(Arg.Any<ContentSeedPlan>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DbUpdateExceptionReturnsExitCodeTwo()
    {
        var writer = Substitute.For<IContentSeedWriter>();
        writer.SeedAsync(Arg.Any<ContentSeedPlan>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateException("value too long"));

        var exitCode = await RunAsync(ValidContent, writer);

        Assert.Equal(2, exitCode);
    }

    [Fact]
    public async Task DbExceptionReturnsExitCodeTwo()
    {
        var writer = Substitute.For<IContentSeedWriter>();
        writer.SeedAsync(Arg.Any<ContentSeedPlan>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new Npgsql.NpgsqlException("connection lost"));

        var exitCode = await RunAsync(ValidContent, writer);

        Assert.Equal(2, exitCode);
    }

    private static async Task<int> RunAsync(string json, IContentSeedWriter writer)
    {
        var file = Path.GetTempFileName();

        try
        {
            await File.WriteAllTextAsync(file, json, TestContext.Current.CancellationToken);
            var services = new ServiceCollection();
            services.AddSingleton<ISeedContentService>(new SeedContentService(writer));
            await using var provider = services.BuildServiceProvider();

            return await SeedCommand.RunAsync(
                provider, [SeedCommand.Verb, "--file", file], TestContext.Current.CancellationToken);
        }
        finally
        {
            File.Delete(file);
        }
    }
}
