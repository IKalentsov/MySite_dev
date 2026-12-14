using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using MySite.Application.Content;
using MySite.Contracts.Content;
using MySite.Domain.Content;
using MySite.Web.Controllers;
using Xunit;

namespace MySite.IntegrationTests;

/// <summary>
/// The HTTP contract of the content controller without a host: status codes, the validation
/// problem documents, default and capped page sizes, and the parsed locale and cursor that reach
/// the use case. The use case is real and only its repository is a recording fake.
/// </summary>
public sealed class ContentControllerTests
{
    private static readonly ServiceProvider ProblemDetailsServices = CreateProblemDetailsServices();

    [Fact]
    public async Task HomeWithoutQueryUsesRussianAndTheDefaultPageSizeOfTwenty()
    {
        var items = Items(21);
        var repository = new FakeContentRepository(items);
        var controller = CreateController(repository);

        var result = await controller.GetHome(null, null, null, TestContext.Current.CancellationToken);

        var home = AssertOk(result);
        Assert.Equal(Locale.Ru, repository.RequestedLocale);
        Assert.Null(repository.RequestedCursor);
        Assert.Equal(20, repository.RequestedPageSize);
        Assert.Equal(20, home.Projects.Items.Count);
        Assert.True(home.Projects.HasMore);
        Assert.Equal(items[19].Cursor.ToString(), home.Projects.NextCursor);
        Assert.Null(home.Profile);
    }

    [Fact]
    public async Task HomePageSizeAboveMaximumIsCappedAtOneHundred()
    {
        var items = Items(101);
        var repository = new FakeContentRepository(items);
        var controller = CreateController(repository);

        var result = await controller.GetHome(null, null, 101, TestContext.Current.CancellationToken);

        var home = AssertOk(result);
        Assert.Equal(100, repository.RequestedPageSize);
        Assert.Equal(100, home.Projects.Items.Count);
        Assert.True(home.Projects.HasMore);
        Assert.Equal(items[99].Cursor.ToString(), home.Projects.NextCursor);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    public async Task PageSizeAtTheAcceptedBoundaryIsUsedAsIs(int pageSize)
    {
        var items = Items(101);
        var repository = new FakeContentRepository(items);
        var controller = CreateController(repository);

        var result = await controller.GetProjects(null, null, pageSize, TestContext.Current.CancellationToken);

        var page = AssertOk(result);
        Assert.Equal(pageSize, repository.RequestedPageSize);
        Assert.Equal(pageSize, page.Items.Count);
        Assert.Equal(items[pageSize - 1].Cursor.ToString(), page.NextCursor);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public async Task ExplicitNonPositivePageSizeOnHomeIsRejectedWith400(int pageSize)
    {
        var repository = new FakeContentRepository(Items(1));
        var controller = CreateController(repository);

        var result = await controller.GetHome(null, null, pageSize, TestContext.Current.CancellationToken);

        AssertValidationProblem(result, "pageSize");
        Assert.Equal(0, repository.Calls);
    }

    [Fact]
    public async Task NegativePageSizeOnProjectsIsRejectedWith400()
    {
        var repository = new FakeContentRepository(Items(1));
        var controller = CreateController(repository);

        var result = await controller.GetProjects(null, null, -5, TestContext.Current.CancellationToken);

        AssertValidationProblem(result, "pageSize");
        Assert.Equal(0, repository.Calls);
    }

    [Theory]
    [InlineData("de")]
    [InlineData("fr")]
    [InlineData("russian")]
    public async Task UnknownLocaleIsRejectedWith400BeforeTheUseCaseRuns(string locale)
    {
        var repository = new FakeContentRepository(Items(1));
        var controller = CreateController(repository);

        var homeResult = await controller.GetHome(locale, null, null, TestContext.Current.CancellationToken);

        AssertValidationProblem(homeResult, "locale");
        Assert.Equal(0, repository.Calls);

        var projectsResult = await controller.GetProjects(
            locale, null, null, TestContext.Current.CancellationToken);

        AssertValidationProblem(projectsResult, "locale");
        Assert.Equal(0, repository.Calls);
    }

    [Theory]
    [InlineData("not-a-cursor")]
    [InlineData("2026:6f9619ff-8b86-d011-b42d-00c04fc964ff")]
    [InlineData("2026:x:6f9619ff-8b86-d011-b42d-00c04fc964ff")]
    [InlineData("2026:1:not-a-guid")]
    public async Task MalformedCursorIsRejectedWith400BeforeTheUseCaseRuns(string cursor)
    {
        var repository = new FakeContentRepository(Items(1));
        var controller = CreateController(repository);

        var homeResult = await controller.GetHome(null, cursor, null, TestContext.Current.CancellationToken);

        AssertValidationProblem(homeResult, "cursor");
        Assert.Equal(0, repository.Calls);

        var projectsResult = await controller.GetProjects(
            null, cursor, null, TestContext.Current.CancellationToken);

        AssertValidationProblem(projectsResult, "cursor");
        Assert.Equal(0, repository.Calls);
    }

    [Fact]
    public async Task ProjectsPassesTheResolvedLocaleCursorAndPageSizeToTheUseCase()
    {
        var items = Items(3);
        var repository = new FakeContentRepository(items);
        var controller = CreateController(repository);
        var id = Guid.Parse("6f9619ff-8b86-d011-b42d-00c04fc964ff");

        var result = await controller.GetProjects(
            "en", $"2024:7:{id}", 2, TestContext.Current.CancellationToken);

        var page = AssertOk(result);
        Assert.Equal(Locale.En, repository.RequestedLocale);
        Assert.Equal(new ProjectCursor(2024, 7, id), repository.RequestedCursor);
        Assert.Equal(2, repository.RequestedPageSize);
        Assert.Equal(2, page.Items.Count);
        Assert.True(page.HasMore);
        Assert.Equal(items[1].Cursor.ToString(), page.NextCursor);
    }

    [Fact]
    public async Task EmptyResultIsAnOkResponseForBothProjectBearingEndpoints()
    {
        var repository = new FakeContentRepository([]);
        var controller = CreateController(repository);

        var projects = AssertOk(await controller.GetProjects(
            null, null, null, TestContext.Current.CancellationToken));
        Assert.Empty(projects.Items);
        Assert.Null(projects.NextCursor);
        Assert.False(projects.HasMore);

        var home = AssertOk(await controller.GetHome(
            null, null, null, TestContext.Current.CancellationToken));
        Assert.Null(home.Profile);
        Assert.Empty(home.Projects.Items);
        Assert.Null(home.Projects.NextCursor);
        Assert.False(home.Projects.HasMore);
    }

    private static ContentController CreateController(IContentRepository repository)
    {
        var controller = new ContentController(new ContentService(repository))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { RequestServices = ProblemDetailsServices }
            }
        };

        return controller;
    }

    private static T AssertOk<T>(ActionResult<T> action)
    {
        var ok = Assert.IsType<OkObjectResult>(action.Result);
        Assert.Equal(StatusCodes.Status200OK, ok.StatusCode);
        return Assert.IsType<T>(ok.Value);
    }

    private static void AssertValidationProblem<T>(ActionResult<T> action, string key)
    {
        var objectResult = Assert.IsAssignableFrom<ObjectResult>(action.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, objectResult.StatusCode);
        var problem = Assert.IsType<ValidationProblemDetails>(objectResult.Value);
        Assert.True(problem.Errors.ContainsKey(key), $"Expected a validation error for '{key}'.");
        Assert.NotEmpty(problem.Errors[key]);
    }

    private static ServiceProvider CreateProblemDetailsServices()
    {
        var services = new ServiceCollection();
        services.AddControllers();
        services.AddProblemDetails();
        return services.BuildServiceProvider();
    }

    private static List<ProjectListItem> Items(int count)
    {
        var items = new List<ProjectListItem>(count);

        for (var index = 0; index < count; index++)
        {
            var id = new Guid(index, 0, 0, new byte[8]);
            var cursor = new ProjectCursor(2026, index, id);
            var project = new ProjectResponse(
                $"Project {index}", $"Summary {index}", ["stack"], $"https://example.com/{index}", 2026);
            items.Add(new ProjectListItem(project, cursor));
        }

        return items;
    }

    private sealed class FakeContentRepository : IContentRepository
    {
        private readonly IReadOnlyList<ProjectListItem> _items;

        public FakeContentRepository(IReadOnlyList<ProjectListItem> items)
        {
            _items = items;
        }

        public int Calls { get; private set; }

        public Locale? RequestedLocale { get; private set; }

        public ProjectCursor? RequestedCursor { get; private set; }

        public int? RequestedPageSize { get; private set; }

        public Task<OwnerProfile?> GetProfileAsync(CancellationToken cancellationToken) =>
            Task.FromResult<OwnerProfile?>(null);

        public Task<IReadOnlyList<ProjectListItem>> GetPublishedProjectsAsync(
            Locale locale, ProjectCursor? cursor, int pageSize, CancellationToken cancellationToken)
        {
            Calls++;
            RequestedLocale = locale;
            RequestedCursor = cursor;
            RequestedPageSize = pageSize;

            IReadOnlyList<ProjectListItem> page = _items.Take(pageSize + 1).ToList();
            return Task.FromResult(page);
        }
    }
}
