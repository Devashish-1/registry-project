using Microsoft.AspNetCore.Mvc;
using Registry.Search;

namespace Registry.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SearchController : ControllerBase
{
    private readonly SearchService _search;
    public SearchController(SearchService search) => _search = search;

    [HttpPost]
    public async Task<IActionResult> Search([FromBody] SearchRequest req)
    {
        var results = await _search.SearchAsync(req.EvidenceId, req.Query);
        return Ok(new { count = results.Count, results });
    }
}

public record SearchRequest(Guid EvidenceId, string Query);
