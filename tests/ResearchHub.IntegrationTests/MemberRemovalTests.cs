using System.Net;
using System.Net.Http.Json;
using ResearchHub.Application.Auth;
using ResearchHub.Application.Projects;
using ResearchHub.Application.ResearchTasks;
using ResearchHub.Domain.Enums;
using Xunit;

namespace ResearchHub.IntegrationTests;

public class MemberRemovalTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;

    public MemberRemovalTests(CustomWebApplicationFactory factory)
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

    private async Task AddMemberAsync(Guid projectId, AuthResult person)
    {
        var response = await _client.PostAsJsonAsync($"/api/projects/{projectId}/members",
            new AddMemberRequest(person.User.Id, ProjectRole.Member));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<ResearchTaskDto> CreateTaskAsync(Guid projectId, string title, AuthResult? assignee = null)
    {
        var response = await _client.PostAsJsonAsync($"/api/projects/{projectId}/tasks",
            new CreateResearchTaskRequest(title, "desc", TaskPriority.Medium, null, null, assignee?.User.Id));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadJsonAsync<ResearchTaskDto>())!;
    }

    private async Task SetStatusAsync(Guid taskId, ResearchTaskStatus status)
    {
        var response = await _client.PatchAsJsonAsync($"/api/tasks/{taskId}/status",
            new ChangeResearchTaskStatusRequest(status));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<List<ResearchTaskDto>> ListTasksAsync(Guid projectId)
    {
        var response = await _client.GetAsync($"/api/projects/{projectId}/tasks");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadJsonAsync<List<ResearchTaskDto>>())!;
    }

    [Fact]
    public async Task RemovingAMember_FreesTheirUnfinishedTasksInThatProject_AndNothingElse()
    {
        var owner = await RegisterAsync("remove1-owner@example.com", "Owner");
        var leaving = await RegisterAsync("remove1-leaving@example.com", "Leaving");
        var staying = await RegisterAsync("remove1-staying@example.com", "Staying");

        Authenticate(owner);
        var projectA = await CreateProjectAsync("Project A");
        var projectB = await CreateProjectAsync("Project B");
        await AddMemberAsync(projectA.Id, leaving);
        await AddMemberAsync(projectA.Id, staying);
        await AddMemberAsync(projectB.Id, leaving);

        await CreateTaskAsync(projectA.Id, "Open task", leaving);
        var inProgress = await CreateTaskAsync(projectA.Id, "Task in progress", leaving);
        var finished = await CreateTaskAsync(projectA.Id, "Finished task", leaving);
        await CreateTaskAsync(projectA.Id, "Staying's task", staying);
        await CreateTaskAsync(projectA.Id, "Nobody's task");
        await CreateTaskAsync(projectB.Id, "Task in project B", leaving);

        await SetStatusAsync(inProgress.Id, ResearchTaskStatus.InProgress);
        await SetStatusAsync(finished.Id, ResearchTaskStatus.Done);

        var removed = await _client.DeleteAsync($"/api/projects/{projectA.Id}/members/{leaving.User.Id}");
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        var projectAfter = (await removed.Content.ReadJsonAsync<ProjectDto>())!;
        Assert.DoesNotContain(projectAfter.Members, m => m.UserId == leaving.User.Id);

        var tasks = (await ListTasksAsync(projectA.Id)).ToDictionary(t => t.Title);

        // Unfinished work is freed, and keeps its progress.
        Assert.Null(tasks["Open task"].AssignedToUserId);
        Assert.Null(tasks["Open task"].AssignedToName);
        Assert.Null(tasks["Task in progress"].AssignedToUserId);
        Assert.Equal(ResearchTaskStatus.InProgress, tasks["Task in progress"].Status);

        // A finished task keeps its assignee as a record of who did the work.
        Assert.Equal(leaving.User.Id, tasks["Finished task"].AssignedToUserId);
        Assert.Equal("Leaving", tasks["Finished task"].AssignedToName);
        Assert.Equal(ResearchTaskStatus.Done, tasks["Finished task"].Status);

        // Nobody else's tasks are touched.
        Assert.Equal(staying.User.Id, tasks["Staying's task"].AssignedToUserId);
        Assert.Null(tasks["Nobody's task"].AssignedToUserId);

        // Still a member of Project B, so their task there is untouched.
        Assert.Equal(leaving.User.Id, (await ListTasksAsync(projectB.Id)).Single().AssignedToUserId);
    }

    [Fact]
    public async Task ARefusedRemoval_ChangesNothing_NotEvenTheTasks()
    {
        var owner = await RegisterAsync("remove2-owner@example.com", "Owner");

        Authenticate(owner);
        var project = await CreateProjectAsync("Solo Project");
        await CreateTaskAsync(project.Id, "Owner's task", owner);

        var refused = await _client.DeleteAsync($"/api/projects/{project.Id}/members/{owner.User.Id}");

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal(owner.User.Id, (await ListTasksAsync(project.Id)).Single().AssignedToUserId);
    }
}