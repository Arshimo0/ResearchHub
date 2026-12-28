using System.Net;
using System.Net.Http.Json;
using ResearchHub.Application.Auth;
using ResearchHub.Application.Papers;
using ResearchHub.Application.Projects;
using ResearchHub.Application.Tags;
using Xunit;

namespace ResearchHub.IntegrationTests;

public class TagsEndpointsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;

    public TagsEndpointsTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<AuthResult> RegisterAsync(string email)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "Tag Tester", "SecurePass123!"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadJsonAsync<AuthResult>())!;
    }

    private void Authenticate(AuthResult auth) =>
        _client.DefaultRequestHeaders.Authorization = new("Bearer", auth.AccessToken);

    private async Task<ProjectDto> CreateProjectAsync(string name)
    {
        var response = await _client.PostAsJsonAsync("/api/projects", new CreateProjectRequest(name, "desc"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadJsonAsync<ProjectDto>())!;
    }

    private async Task<PaperDto> CreatePaperAsync(Guid projectId, string title, params string[] tags)
    {
        var response = await _client.PostAsJsonAsync($"/api/projects/{projectId}/papers",
            new CreatePaperRequest(title, "Authors", "abstract", null, null, null, tags));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadJsonAsync<PaperDto>())!;
    }

    private async Task<List<ProjectTagDto>> ListTagsAsync(Guid projectId)
    {
        var response = await _client.GetAsync($"/api/projects/{projectId}/tags");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadJsonAsync<List<ProjectTagDto>>())!;
    }

    private static IEnumerable<string> Summaries(IEnumerable<ProjectTagDto> tags) =>
        tags.Select(t => $"{t.Name}:{t.PaperCount}");

    [Fact]
    public async Task ListsTheProjectsTagsAlphabetically_WithHowManyPapersUseEach()
    {
        Authenticate(await RegisterAsync("tags1@example.com"));
        var project = await CreateProjectAsync("Tag Project");

        var first = await CreatePaperAsync(project.Id, "Paper A", "transformers", "nlp");
        await CreatePaperAsync(project.Id, "Paper B", "nlp");
        await CreatePaperAsync(project.Id, "Paper C");

        var tags = await ListTagsAsync(project.Id);

        Assert.Equal(new[] { "nlp:2", "transformers:1" }, Summaries(tags));
        Assert.Equal(first.Tags.Single(t => t.Name == "nlp").Id, tags[0].Id);
    }

    [Fact]
    public async Task ATagNoPaperUsesAnymoreStaysListed_WithACountOfZero()
    {
        Authenticate(await RegisterAsync("tags2@example.com"));
        var project = await CreateProjectAsync("Tag Project");
        var paper = await CreatePaperAsync(project.Id, "Paper A", "transformers", "nlp");
        var transformers = paper.Tags.Single(t => t.Name == "transformers");

        var removed = await _client.DeleteAsync($"/api/papers/{paper.Id}/tags/{transformers.Id}");
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);

        Assert.Equal(new[] { "nlp:1", "transformers:0" }, Summaries(await ListTagsAsync(project.Id)));
    }

    [Fact]
    public async Task OnlyShowsTheTagsOfTheRequestedProject()
    {
        Authenticate(await RegisterAsync("tags3@example.com"));
        var projectA = await CreateProjectAsync("Project A");
        var projectB = await CreateProjectAsync("Project B");
        await CreatePaperAsync(projectA.Id, "Paper A", "alpha");
        await CreatePaperAsync(projectB.Id, "Paper B", "beta", "alpha");

        Assert.Equal(new[] { "alpha:1" }, Summaries(await ListTagsAsync(projectA.Id)));
        Assert.Equal(new[] { "alpha:1", "beta:1" }, Summaries(await ListTagsAsync(projectB.Id)));
    }

    [Fact]
    public async Task RefusesNonMembers_UnknownProjects_AndAnonymousCallers()
    {
        var owner = await RegisterAsync("tags4-owner@example.com");
        var outsider = await RegisterAsync("tags4-outsider@example.com");

        Authenticate(owner);
        var project = await CreateProjectAsync("Private Project");

        Authenticate(outsider);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"/api/projects/{project.Id}/tags")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{Guid.NewGuid()}/tags")).StatusCode);

        _client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync($"/api/projects/{project.Id}/tags")).StatusCode);
    }
}