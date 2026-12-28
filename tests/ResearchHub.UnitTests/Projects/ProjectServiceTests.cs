using Moq;
using ResearchHub.Application.Common;
using ResearchHub.Application.Projects;
using ResearchHub.Domain.Entities;
using ResearchHub.Domain.Enums;
using Xunit;

namespace ResearchHub.UnitTests.Projects;

public class ProjectServiceTests
{
    private readonly Mock<IProjectRepository> _projectRepository = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly ProjectService _sut;
    private readonly Mock<IUserRepository> _userRepository = new();
    private readonly Mock<IResearchTaskRepository> _taskRepository = new();
    public ProjectServiceTests()
    {
        _userRepository
            .Setup(r => r.GetByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>()))
            .ReturnsAsync(new List<User>());

        _taskRepository
            .Setup(r => r.GetOpenAssignedToAsync(It.IsAny<Guid>(), It.IsAny<Guid>()))
            .ReturnsAsync(new List<ResearchTask>());

        _sut = new ProjectService(
            _projectRepository.Object,
            _unitOfWork.Object,
            new CreateProjectRequestValidator(),
            new UpdateProjectRequestValidator(),
            new AddMemberRequestValidator(),
            _userRepository.Object,
            new ChangeProjectStatusRequestValidator(),
            new ChangeMemberRoleRequestValidator(),
            _taskRepository.Object);
    }

    [Fact]
    public async Task CreateAsync_CreatesProjectWithCallerAsOwner()
    {
        var ownerId = Guid.NewGuid();

        var result = await _sut.CreateAsync(new CreateProjectRequest("AI Research", "desc"), ownerId);

        Assert.Equal("AI Research", result.Name);
        Assert.Single(result.Members);
        Assert.Equal(ownerId, result.Members.First().UserId);
        Assert.Equal(ProjectRole.Owner, result.Members.First().Role);
        _projectRepository.Verify(r => r.AddAsync(It.IsAny<ResearchProject>()), Times.Once);
    }

    [Fact]
    public async Task GetByIdAsync_NonExistentProject_ThrowsKeyNotFoundException()
    {
        _projectRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((ResearchProject?)null);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            _sut.GetByIdAsync(Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public async Task GetByIdAsync_NonMember_ThrowsForbiddenAccessException()
    {
        var project = new ResearchProject("AI Research", "desc", Guid.NewGuid());
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            _sut.GetByIdAsync(project.Id, Guid.NewGuid())); // random user, not a member
    }

    [Fact]
    public async Task GetByIdAsync_Member_ReturnsProject()
    {
        var ownerId = Guid.NewGuid();
        var project = new ResearchProject("AI Research", "desc", ownerId);
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);

        var result = await _sut.GetByIdAsync(project.Id, ownerId);

        Assert.Equal(project.Id, result.Id);
    }

    [Fact]
    public async Task UpdateAsync_NonOwnerMember_ThrowsForbiddenAccessException()
    {
        var ownerId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var project = new ResearchProject("AI Research", "desc", ownerId);
        project.AddMember(memberId, ProjectRole.Member);
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            _sut.UpdateAsync(project.Id, new UpdateProjectRequest("New Name", "New desc"), memberId));
    }

    [Fact]
    public async Task UpdateAsync_Owner_UpdatesSuccessfully()
    {
        var ownerId = Guid.NewGuid();
        var project = new ResearchProject("AI Research", "desc", ownerId);
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);

        var result = await _sut.UpdateAsync(project.Id, new UpdateProjectRequest("New Name", "New desc"), ownerId);

        Assert.Equal("New Name", result.Name);
    }

    [Fact]
    public async Task DeleteAsync_NonOwner_ThrowsForbiddenAccessException()
    {
        var ownerId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var project = new ResearchProject("AI Research", "desc", ownerId);
        project.AddMember(memberId, ProjectRole.Member);
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            _sut.DeleteAsync(project.Id, memberId));

        _projectRepository.Verify(r => r.RemoveWithContentsAsync(It.IsAny<ResearchProject>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_Owner_RemovesProject()
    {
        var ownerId = Guid.NewGuid();
        var project = new ResearchProject("AI Research", "desc", ownerId);
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);

        await _sut.DeleteAsync(project.Id, ownerId);

        _projectRepository.Verify(r => r.RemoveWithContentsAsync(project), Times.Once);

    }

    [Fact]
    public async Task AddMemberAsync_NonOwner_ThrowsForbiddenAccessException()
    {
        var ownerId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var project = new ResearchProject("AI Research", "desc", ownerId);
        project.AddMember(memberId, ProjectRole.Member);
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            _sut.AddMemberAsync(project.Id, new AddMemberRequest(Guid.NewGuid(), ProjectRole.Member), memberId));
    }

    [Fact]
    public async Task RemoveMemberAsync_LastOwner_PropagatesDomainException()
    {
        var ownerId = Guid.NewGuid();
        var project = new ResearchProject("AI Research", "desc", ownerId);
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);

        await Assert.ThrowsAsync<ResearchHub.Domain.Exceptions.CannotRemoveLastOwnerException>(() =>
            _sut.RemoveMemberAsync(project.Id, ownerId, ownerId));
    }
    [Fact]
    public async Task CreateAsync_NameTooLong_ThrowsValidationExceptionAndSavesNothing()
    {
        var request = new CreateProjectRequest(new string('a', 201), "desc");

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() =>
            _sut.CreateAsync(request, Guid.NewGuid()));

        Assert.Contains("name", ex.Errors.Keys);
        _projectRepository.Verify(r => r.AddAsync(It.IsAny<ResearchProject>()), Times.Never);
    }
    [Fact]
    public async Task GetMyProjectsAsync_ReturnsSummariesWithCallersRoleAndMemberCount()
    {
        var ownerId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var project = new ResearchProject("AI Research", "desc", ownerId);
        project.AddMember(memberId, ProjectRole.Member);
        _projectRepository.Setup(r => r.GetByMemberUserIdAsync(memberId))
            .ReturnsAsync(new List<ResearchProject> { project });

        var result = await _sut.GetMyProjectsAsync(memberId);

        var summary = Assert.Single(result);
        Assert.Equal(ProjectRole.Member, summary.MyRole);
        Assert.Equal(2, summary.MemberCount);
    }
    [Fact]
    public async Task GetByIdAsync_IncludesMemberDisplayNames()
    {
        var owner = new User("olivia@example.com", "Olivia", "hash");
        var project = new ResearchProject("AI Research", "desc", owner.Id);
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);
        _userRepository.Setup(r => r.GetByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>()))
            .ReturnsAsync(new List<User> { owner });

        var result = await _sut.GetByIdAsync(project.Id, owner.Id);

        Assert.Equal("Olivia", result.Members.Single().DisplayName);
    }
    [Fact]
    public async Task ChangeStatusAsync_Owner_ChangesTheStatusAndSaves()
    {
        var ownerId = Guid.NewGuid();
        var project = new ResearchProject("AI Research", "desc", ownerId);
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);

        var result = await _sut.ChangeStatusAsync(
            project.Id, new ChangeProjectStatusRequest(ProjectStatus.Archived), ownerId);

        Assert.Equal(ProjectStatus.Archived, result.Status);
        _unitOfWork.Verify(u => u.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task ChangeStatusAsync_NonOwner_ThrowsForbiddenAndLeavesTheStatusAlone()
    {
        var ownerId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var project = new ResearchProject("AI Research", "desc", ownerId);
        project.AddMember(memberId, ProjectRole.Member);
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            _sut.ChangeStatusAsync(project.Id, new ChangeProjectStatusRequest(ProjectStatus.Archived), memberId));

        Assert.Equal(ProjectStatus.Active, project.Status);
        _unitOfWork.Verify(u => u.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task ChangeStatusAsync_UndefinedStatus_ThrowsValidationException()
    {
        var ex = await Assert.ThrowsAsync<RequestValidationException>(() =>
            _sut.ChangeStatusAsync(Guid.NewGuid(), new ChangeProjectStatusRequest((ProjectStatus)99), Guid.NewGuid()));

        Assert.Contains("status", ex.Errors.Keys);
    }

    [Fact]
    public async Task ChangeStatusAsync_UnknownProject_ThrowsKeyNotFound()
    {
        _projectRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((ResearchProject?)null);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            _sut.ChangeStatusAsync(Guid.NewGuid(), new ChangeProjectStatusRequest(ProjectStatus.Completed), Guid.NewGuid()));
    }

    [Fact]
    public async Task ChangeMemberRoleAsync_OwnerPromotesAMember_Succeeds()
    {
        var ownerId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var project = new ResearchProject("AI Research", "desc", ownerId);
        project.AddMember(memberId, ProjectRole.Member);
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);

        var result = await _sut.ChangeMemberRoleAsync(
            project.Id, memberId, new ChangeMemberRoleRequest(ProjectRole.Owner), ownerId);

        Assert.Equal(ProjectRole.Owner, result.Members.Single(m => m.UserId == memberId).Role);
        _unitOfWork.Verify(u => u.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task ChangeMemberRoleAsync_NonOwner_ThrowsForbidden()
    {
        var ownerId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var project = new ResearchProject("AI Research", "desc", ownerId);
        project.AddMember(memberId, ProjectRole.Member);
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            _sut.ChangeMemberRoleAsync(project.Id, memberId, new ChangeMemberRoleRequest(ProjectRole.Owner), memberId));

        Assert.Equal(ProjectRole.Member, project.Members.Single(m => m.UserId == memberId).ProjectRole);
        _unitOfWork.Verify(u => u.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task ChangeMemberRoleAsync_DemotingTheLastOwner_ThrowsAndSavesNothing()
    {
        var ownerId = Guid.NewGuid();
        var project = new ResearchProject("AI Research", "desc", ownerId);
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);

        await Assert.ThrowsAsync<ResearchHub.Domain.Exceptions.CannotRemoveLastOwnerException>(() =>
            _sut.ChangeMemberRoleAsync(project.Id, ownerId, new ChangeMemberRoleRequest(ProjectRole.Member), ownerId));

        Assert.Equal(ProjectRole.Owner, project.Members.Single().ProjectRole);
        _unitOfWork.Verify(u => u.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task ChangeMemberRoleAsync_AnOwnerCanStepDownWhenAnotherOwnerExists()
    {
        var ownerId = Guid.NewGuid();
        var secondOwnerId = Guid.NewGuid();
        var project = new ResearchProject("AI Research", "desc", ownerId);
        project.AddMember(secondOwnerId, ProjectRole.Owner);
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);

        var result = await _sut.ChangeMemberRoleAsync(
            project.Id, ownerId, new ChangeMemberRoleRequest(ProjectRole.Member), ownerId);

        Assert.Equal(ProjectRole.Member, result.Members.Single(m => m.UserId == ownerId).Role);
        Assert.Equal(ProjectRole.Owner, result.Members.Single(m => m.UserId == secondOwnerId).Role);
    }

    [Fact]
    public async Task ChangeMemberRoleAsync_SomeoneWhoIsNotAMember_ThrowsInvalidOperation()
    {
        var ownerId = Guid.NewGuid();
        var project = new ResearchProject("AI Research", "desc", ownerId);
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _sut.ChangeMemberRoleAsync(project.Id, Guid.NewGuid(), new ChangeMemberRoleRequest(ProjectRole.Owner), ownerId));

        _unitOfWork.Verify(u => u.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task ChangeMemberRoleAsync_UndefinedRole_ThrowsValidationException()
    {
        var ex = await Assert.ThrowsAsync<RequestValidationException>(() =>
            _sut.ChangeMemberRoleAsync(Guid.NewGuid(), Guid.NewGuid(), new ChangeMemberRoleRequest((ProjectRole)99), Guid.NewGuid()));

        Assert.Contains("role", ex.Errors.Keys);
    }
    [Fact]
    public async Task RemoveMemberAsync_UnassignsTheRemovedMembersOpenTasks_AndSavesOnce()
    {
        var ownerId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var project = new ResearchProject("AI Research", "desc", ownerId);
        project.AddMember(memberId, ProjectRole.Member);
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);

        var first = new ResearchTask(project.Id, "Read paper", "desc", TaskPriority.Medium, ownerId);
        var second = new ResearchTask(project.Id, "Write summary", "desc", TaskPriority.Low, ownerId);
        first.AssignTo(memberId);
        second.AssignTo(memberId);
        _taskRepository
            .Setup(r => r.GetOpenAssignedToAsync(project.Id, memberId))
            .ReturnsAsync(new List<ResearchTask> { first, second });

        var result = await _sut.RemoveMemberAsync(project.Id, memberId, ownerId);

        Assert.Null(first.AssignedToUserId);
        Assert.Null(second.AssignedToUserId);
        Assert.DoesNotContain(result.Members, m => m.UserId == memberId);
        _unitOfWork.Verify(u => u.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task RemoveMemberAsync_WhenTheDomainRefuses_NeverTouchesTasksOrSaves()
    {
        var ownerId = Guid.NewGuid();
        var project = new ResearchProject("AI Research", "desc", ownerId);
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);

        await Assert.ThrowsAsync<ResearchHub.Domain.Exceptions.CannotRemoveLastOwnerException>(() =>
            _sut.RemoveMemberAsync(project.Id, ownerId, ownerId));

        _taskRepository.Verify(r => r.GetOpenAssignedToAsync(It.IsAny<Guid>(), It.IsAny<Guid>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(), Times.Never);
    }
}