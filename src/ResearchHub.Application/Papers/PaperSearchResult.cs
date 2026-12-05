namespace ResearchHub.Application.Papers;

public record PaperSearchResult(IReadOnlyList<PaperDto> Items, int Total, int Limit);