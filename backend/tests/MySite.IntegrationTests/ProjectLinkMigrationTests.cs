using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace MySite.IntegrationTests;

[Collection(PostgresCollectionDefinition.Name)]
public sealed class ProjectLinkMigrationTests(PostgresContainerFixture fixture)
{
    [Fact]
    public async Task UpgradePreservesContentAndComputesTheDigestOnBackfillAndUpdate()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var context = fixture.CreateContext();
        // A separate database in the test container keeps the shared schema at the latest version.
        context.Database.SetConnectionString(new NpgsqlConnectionStringBuilder(fixture.ConnectionString)
        {
            Database = "migration_" + Guid.NewGuid().ToString("N")
        }.ConnectionString);
        await context.Database.MigrateAsync("20261215215422_AdminSessionUpdatedAtAndProfileSingleton", ct);
        var id = Guid.NewGuid();
        var translation = Guid.NewGuid();
        var item = Guid.NewGuid();
        const string Original = @"https://example.com/проект?path=\123";
        await context.Database.ExecuteSqlAsync($"""
            INSERT INTO projects (id, link, year, sort_order, is_published, created_at_utc, updated_at_utc)
            VALUES ({id}, {Original}, 2026, 1, true, now(), now());
            INSERT INTO project_translations (id, project_id, locale, title, summary)
            VALUES ({translation}, {id}, 'ru', 'Проект', 'Описание');
            INSERT INTO project_stack_items (id, project_id, name, position)
            VALUES ({item}, {id}, 'C#', 0);
            """, ct);

        await context.Database.MigrateAsync(ct);
        var project = await context.Projects.Include(p => p.Translations).Include(p => p.Stack).SingleAsync(ct);
        Assert.Equal(id, project.Id);
        Assert.Equal(Original, project.Link);
        Assert.Equal(translation, Assert.Single(project.Translations).Id);
        Assert.Equal(item, Assert.Single(project.Stack).Id);
        var digest = context.Entry(project).Property<byte[]>("LinkDigest");
        Assert.Equal(SHA256.HashData(Encoding.UTF8.GetBytes(Original)), digest.CurrentValue);

        var changed = "https://example.com/" + RandomNumberGenerator.GetHexString(8192);
        project.ChangeLink(changed);
        await context.SaveChangesAsync(ct);
        Assert.Equal(SHA256.HashData(Encoding.UTF8.GetBytes(changed)), digest.CurrentValue);
    }
}
