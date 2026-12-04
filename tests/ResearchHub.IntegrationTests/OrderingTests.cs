using System.Net;
using System.Net.Http.Json;
using ResearchHub.Application.Auth;
using ResearchHub.Application.Papers;
using ResearchHub.Application.Projects;
using ResearchHub.Domain.Enums;
using Xunit;

namespace ResearchHub.IntegrationTests;

public class OrderingTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;

    public OrderingTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<AuthResult> RegisterAsync(string email, string displayName)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, displayName, "SecurePass123!"));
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

    [Fact]
    public async Task ProjectPapers_AreListedNewestFirst()
    {
        Authenticate(await RegisterAsync("order1@example.com", "Owner"));
        var project = await CreateProjectAsync("Ordering");

        // Keys are random GUIDs, so a query with no ORDER BY would come back in an arbitrary order.
        var titles = Enumerable.Range(1, 6).Select(i => $"Paper {i}").ToList();
        foreach (var title in titles)
        {
            var created = await _client.PostAsJsonAsync($"/api/projects/{project.Id}/papers",
                new CreatePaperRequest(title, "Authors", "abstract", null, null, null, null));
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        }

        var response = await _client.GetAsync($"/api/projects/{project.Id}/papers");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var papers = (await response.Content.ReadJsonAsync<List<PaperDto>>())!;

        Assert.Equal(Enumerable.Reverse(titles), papers.Select(p => p.Title));
    }

    [Fact]
    public async Task ProjectMembers_AreListedInTheOrderTheyJoined()
    {
        var owner = await RegisterAsync("order2@example.com", "Owner");
        var joiners = new List<AuthResult>();
        for (var i = 1; i <= 5; i++)
            joiners.Add(await RegisterAsync($"order2-member{i}@example.com", $"Member {i}"));

        Authenticate(owner);
        var project = await CreateProjectAsync("Ordering");

        foreach (var joiner in joiners)
        {
            var add = await _client.PostAsJsonAsync($"/api/projects/{project.Id}/members",
                new AddMemberRequest(joiner.User.Id, ProjectRole.Member));
            Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        }

        var response = await _client.GetAsync($"/api/projects/{project.Id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var loaded = (await response.Content.ReadJsonAsync<ProjectDto>())!;

        var expected = new[] { "Owner" }.Concat(joiners.Select(j => j.User.DisplayName));
        Assert.Equal(expected, loaded.Members.Select(m => m.DisplayName));
    }
}