using ResearchHub.Domain.Entities;

namespace ResearchHub.Application.Common;

/// <summary>A tag together with how many papers carry it.</summary>
public record TagWithCount(Tag Tag, int PaperCount);