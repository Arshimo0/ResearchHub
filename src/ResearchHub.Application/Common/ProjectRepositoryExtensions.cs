using ResearchHub.Domain.Entities;

namespace ResearchHub.Application.Common;

public static class ProjectRepositoryExtensions
{
    /// <summary>
    /// Loads a project for a user who must be a member of it. Throws KeyNotFoundException (404)
    /// if there is no such project, and ForbiddenAccessException (403) if the user is not a member.
    /// </summary>
    public static async Task<ResearchProject> GetForMemberAsync(
        this IProjectRepository projects, Guid projectId, Guid userId)
    {
        var project = await projects.GetByIdAsync(projectId)
            ?? throw new KeyNotFoundException("Project not found.");

        if (!project.Members.Any(m => m.UserId == userId))
            throw new ForbiddenAccessException("You are not a member of this project.");

        return project;
    }
}