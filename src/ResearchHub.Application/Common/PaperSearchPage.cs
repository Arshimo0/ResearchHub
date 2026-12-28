using ResearchHub.Domain.Entities;

namespace ResearchHub.Application.Common;

/// <summary>One page of search matches, and how many papers match in all.</summary>
public record PaperSearchPage(IReadOnlyList<ResearchPaper> Items, int Total);