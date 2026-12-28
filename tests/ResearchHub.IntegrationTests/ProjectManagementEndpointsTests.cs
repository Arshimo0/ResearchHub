using System.Net;
using System.Net.Http.Json;
using System.Text;
using ResearchHub.Application.Auth;
using ResearchHub.Application.Projects;
using ResearchHub.Domain.Enums;
using Xunit;

namespace ResearchHub.IntegrationTests;

public class ProjectManagementEndpointsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;

    public ProjectManagementEndpointsTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<AuthResult> RegisterAsync(string email)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "Manager", "SecurePass123!"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadJsonAsync<AuthResult>())!;
    }

    private void Authenticate(AuthResult auth) =>
        _client.DefaultRequestHeaders.Authorization = new("Bearer", auth.AccessToken);

    /// <summary>Creates a project owned by `owner` with `member` added as a plain member. Leaves `owner` signed in.</summary>
    private async Task<ProjectDto> CreateProjectWithMemberAsync(AuthResult owner, AuthResult member)
    {
        Authenticate(owner);
        var created = await _client.PostAsJsonAsync("/api/projects", new CreateProjectRequest("Managed", "desc"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var project = (await created.Content.ReadJsonAsync<ProjectDto>())!;

        var added = await _client.PostAsJsonAsync($"/api/projects/{project.Id}/members",
            new AddMemberRequest(member.User.Id, ProjectRole.Member));
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);

        return project;
    }

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    private Task<HttpResponseMessage> SetStatusAsync(Guid projectId, string status) =>
        _client.PatchAsync($"/api/projects/{projectId}/status", Json($$"""{"status":"{{status}}"}"""));

    private Task<HttpResponseMessage> SetRoleAsync(Guid projectId, Guid userId, string role) =>
        _client.PatchAsync($"/api/projects/{projectId}/members/{userId}", Json($$"""{"role":"{{role}}"}"""));

    private async Task<ProjectDto> GetProjectAsync(Guid projectId)
    {
        var response = await _client.GetAsync($"/api/projects/{projectId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadJsonAsync<ProjectDto>())!;
    }

    private static ProjectRole RoleOf(ProjectDto project, AuthResult person) =>
        project.Members.Single(m => m.UserId == person.User.Id).Role;

    [Fact]
    public async Task OwnerCanArchiveAProject_AndTheNewStatusShowsInTheDetailAndTheList()
    {
        var owner = await RegisterAsync("manage1-owner@example.com");
        var member = await RegisterAsync("manage1-member@example.com");
        var project = await CreateProjectWithMemberAsync(owner, member);

        var response = await SetStatusAsync(project.Id, "Archived");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ProjectStatus.Archived, (await response.Content.ReadJsonAsync<ProjectDto>())!.Status);
        Assert.Equal(ProjectStatus.Archived, (await GetProjectAsync(project.Id)).Status);

        var list = await _client.GetAsync("/api/projects");
        var summaries = (await list.Content.ReadJsonAsync<List<ProjectSummaryDto>>())!;
        Assert.Equal(ProjectStatus.Archived, summaries.Single(p => p.Id == project.Id).Status);
    }

    [Fact]
    public async Task APlainMemberCannotChangeTheStatus()
    {
        var owner = await RegisterAsync("manage2-owner@example.com");
        var member = await RegisterAsync("manage2-member@example.com");
        var project = await CreateProjectWithMemberAsync(owner, member);

        Authenticate(member);
        Assert.Equal(HttpStatusCode.Forbidden, (await SetStatusAsync(project.Id, "Archived")).StatusCode);

        Authenticate(owner);
        Assert.Equal(ProjectStatus.Active, (await GetProjectAsync(project.Id)).Status);
    }

    [Fact]
    public async Task APromotedMemberGainsOwnerRights()
    {
        var owner = await RegisterAsync("manage3-owner@example.com");
        var member = await RegisterAsync("manage3-member@example.com");
        var project = await CreateProjectWithMemberAsync(owner, member);

        Authenticate(member);
        Assert.Equal(HttpStatusCode.Forbidden, (await SetStatusAsync(project.Id, "Completed")).StatusCode);

        Authenticate(owner);
        var promote = await SetRoleAsync(project.Id, member.User.Id, "Owner");
        Assert.Equal(HttpStatusCode.OK, promote.StatusCode);
        Assert.Equal(ProjectRole.Owner, RoleOf((await promote.Content.ReadJsonAsync<ProjectDto>())!, member));

        Authenticate(member);
        Assert.Equal(HttpStatusCode.OK, (await SetStatusAsync(project.Id, "Completed")).StatusCode);
    }

    [Fact]
    public async Task TheLastOwnerCannotBeDemoted()
    {
        var owner = await RegisterAsync("manage4-owner@example.com");
        var member = await RegisterAsync("manage4-member@example.com");
        var project = await CreateProjectWithMemberAsync(owner, member);

        var response = await SetRoleAsync(project.Id, owner.User.Id, "Member");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("at least one owner", await response.Content.ReadAsStringAsync());
        Assert.Equal(ProjectRole.Owner, RoleOf(await GetProjectAsync(project.Id), owner));
    }

    [Fact]
    public async Task AnOwnerCanStepDownOnceAnotherOwnerExists_AndThenLosesOwnerRights()
    {
        var owner = await RegisterAsync("manage5-owner@example.com");
        var member = await RegisterAsync("manage5-member@example.com");
        var project = await CreateProjectWithMemberAsync(owner, member);

        Assert.Equal(HttpStatusCode.OK, (await SetRoleAsync(project.Id, member.User.Id, "Owner")).StatusCode);

        var stepDown = await SetRoleAsync(project.Id, owner.User.Id, "Member");
        Assert.Equal(HttpStatusCode.OK, stepDown.StatusCode);
        var after = (await stepDown.Content.ReadJsonAsync<ProjectDto>())!;
        Assert.Equal(ProjectRole.Member, RoleOf(after, owner));
        Assert.Equal(ProjectRole.Owner, RoleOf(after, member));

        // The former owner is still signed in, but is now an ordinary member.
        Assert.Equal(HttpStatusCode.Forbidden, (await SetStatusAsync(project.Id, "Archived")).StatusCode);
    }

    [Fact]
    public async Task APlainMemberCannotChangeRoles_NotEvenTheirOwn()
    {
        var owner = await RegisterAsync("manage6-owner@example.com");
        var member = await RegisterAsync("manage6-member@example.com");
        var project = await CreateProjectWithMemberAsync(owner, member);

        Authenticate(member);
        Assert.Equal(HttpStatusCode.Forbidden, (await SetRoleAsync(project.Id, member.User.Id, "Owner")).StatusCode);

        Authenticate(owner);
        Assert.Equal(ProjectRole.Member, RoleOf(await GetProjectAsync(project.Id), member));
    }

    [Fact]
    public async Task RejectsUnknownNames_AndRoleChangesForPeopleOutsideTheProject()
    {
        var owner = await RegisterAsync("manage7-owner@example.com");
        var member = await RegisterAsync("manage7-member@example.com");
        var outsider = await RegisterAsync("manage7-outsider@example.com");
        var project = await CreateProjectWithMemberAsync(owner, member);

        Assert.Equal(HttpStatusCode.BadRequest, (await SetStatusAsync(project.Id, "Frozen")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SetRoleAsync(project.Id, member.User.Id, "Boss")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SetRoleAsync(project.Id, outsider.User.Id, "Owner")).StatusCode);

        var unchanged = await GetProjectAsync(project.Id);
        Assert.Equal(ProjectStatus.Active, unchanged.Status);
        Assert.Equal(ProjectRole.Member, RoleOf(unchanged, member));
    }
}