using ResearchHub.Application.Common;

namespace ResearchHub.Application.Tags;

public class TagService
{
    private readonly ITagRepository _tagRepository;
    private readonly IProjectRepository _projectRepository;

    public TagService(ITagRepository tagRepository, IProjectRepository projectRepository)
    {
        _tagRepository = tagRepository;
        _projectRepository = projectRepository;
    }

    public async Task<IReadOnlyList<ProjectTagDto>> ListAsync(Guid projectId, Guid currentUserId)
    {
        await _projectRepository.GetForMemberAsync(projectId, currentUserId);

        var tags = await _tagRepository.GetWithPaperCountsAsync(projectId);

        // Sorted here rather than in SQL: the database's collation orders text differently
        // from the ordinal order used for a paper's own tags.
        return tags
            .OrderBy(t => t.Tag.Name, StringComparer.Ordinal)
            .Select(t => new ProjectTagDto(t.Tag.Id, t.Tag.Name, t.PaperCount))
            .ToList();
    }
}