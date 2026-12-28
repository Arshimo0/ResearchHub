using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResearchHub.Application.Tags;

namespace ResearchHub.API.Controllers;

[Authorize]
[Route("api/projects/{projectId:guid}/tags")]
public class TagsController : ApiControllerBase
{
    private readonly TagService _tagService;

    public TagsController(TagService tagService)
    {
        _tagService = tagService;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProjectTagDto>>> List(Guid projectId)
    {
        var result = await _tagService.ListAsync(projectId, CurrentUserId);
        return Ok(result);
    }
}