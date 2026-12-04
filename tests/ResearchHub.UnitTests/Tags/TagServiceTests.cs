using Moq;
using ResearchHub.Application.Common;
using ResearchHub.Application.Tags;
using ResearchHub.Domain.Entities;
using Xunit;

namespace ResearchHub.UnitTests.Tags;

public class TagServiceTests
{
    private readonly Mock<ITagRepository> _tagRepository = new();
    private readonly Mock<IProjectRepository> _projectRepository = new();
    private readonly TagService _sut;

    public TagServiceTests()
    {
        _sut = new TagService(_tagRepository.Object, _projectRepository.Object);
    }

    [Fact]
    public async Task ListAsync_Member_ReturnsTagsAlphabeticallyWithTheirCounts()
    {
        var userId = Guid.NewGuid();
        var project = new ResearchProject("AI Research", "desc", userId);
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);
        _tagRepository.Setup(r => r.GetWithPaperCountsAsync(project.Id)).ReturnsAsync(new List<TagWithCount>
        {
            new(new Tag(project.Id, "zeta"), 2),
            new(new Tag(project.Id, "alpha"), 0),
            new(new Tag(project.Id, "mid"), 1),
        });

        var result = await _sut.ListAsync(project.Id, userId);

        Assert.Equal(new[] { "alpha:0", "mid:1", "zeta:2" }, result.Select(t => $"{t.Name}:{t.PaperCount}"));
    }

    [Fact]
    public async Task ListAsync_NonMember_ThrowsForbiddenAndNeverAsksForTags()
    {
        var project = new ResearchProject("AI Research", "desc", Guid.NewGuid());
        _projectRepository.Setup(r => r.GetByIdAsync(project.Id)).ReturnsAsync(project);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => _sut.ListAsync(project.Id, Guid.NewGuid()));

        _tagRepository.Verify(r => r.GetWithPaperCountsAsync(It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task ListAsync_UnknownProject_ThrowsKeyNotFound()
    {
        _projectRepository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>())).ReturnsAsync((ResearchProject?)null);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.ListAsync(Guid.NewGuid(), Guid.NewGuid()));
    }
}