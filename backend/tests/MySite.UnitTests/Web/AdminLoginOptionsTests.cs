using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MySite.Web;
using MySite.Web.Configuration;
using Xunit;

namespace MySite.UnitTests.Web;

public sealed class AdminLoginOptionsTests
{
    [Fact]
    public void LoginAttemptsDefaultToTenPerMinute()
    {
        Assert.Equal(10, BuildOptions(new Dictionary<string, string?>(StringComparer.Ordinal)).LoginAttemptsPerMinute);
    }

    [Fact]
    public void LoginAttemptsAreBoundFromTheAdminSection()
    {
        var options = BuildOptions(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Admin:LoginAttemptsPerMinute"] = "3"
        });

        Assert.Equal(3, options.LoginAttemptsPerMinute);
    }

    private static AdminLoginOptions BuildOptions(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddWebDependencies(configuration);
        using var provider = services.BuildServiceProvider();

        return provider.GetRequiredService<IOptions<AdminLoginOptions>>().Value;
    }
}
