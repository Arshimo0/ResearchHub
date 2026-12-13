using ResearchHub.Domain.Enums;

namespace ResearchHub.Application.Projects;

public record ChangeProjectStatusRequest(ProjectStatus Status);