using MySite.Application.Content;
using Xunit;

namespace MySite.UnitTests.Content;

public sealed class ProjectCursorTests
{
    private static readonly Guid Id = Guid.Parse("6f9619ff-8b86-d011-b42d-00c04fc964ff");

    [Fact]
    public void RoundTripsYearSortOrderAndId()
    {
        var cursor = new ProjectCursor(2024, 7, Id);

        var text = cursor.ToString();

        Assert.Equal($"2024:7:{Id}", text);
        Assert.True(ProjectCursor.TryParse(text, out var parsed));
        Assert.Equal(cursor, parsed);
        Assert.Equal(2024, parsed!.Year);
        Assert.Equal(7, parsed.SortOrder);
        Assert.Equal(Id, parsed.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("2024")]
    [InlineData("2024:7")]
    [InlineData("2024:7:")]
    [InlineData("2024::6f9619ff-8b86-d011-b42d-00c04fc964ff")]
    [InlineData("2024:7:6f9619ff-8b86-d011-b42d-00c04fc964ff:")]
    [InlineData("2024::7:6f9619ff-8b86-d011-b42d-00c04fc964ff")]
    [InlineData("2024:7:6f9619ff-8b86-d011-b42d-00c04fc964ff:extra")]
    [InlineData("year:7:6f9619ff-8b86-d011-b42d-00c04fc964ff")]
    [InlineData("2024:order:6f9619ff-8b86-d011-b42d-00c04fc964ff")]
    [InlineData("2024:7:not-a-guid")]
    public void RejectsMalformedCursor(string? value)
    {
        Assert.False(ProjectCursor.TryParse(value, out var cursor));
        Assert.Null(cursor);
    }
}
