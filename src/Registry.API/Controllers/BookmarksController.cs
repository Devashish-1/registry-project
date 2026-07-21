using Microsoft.AspNetCore.Mvc;
using Registry.Database;

namespace Registry.API.Controllers;

[ApiController]
[Route("api/cases/{caseId}/bookmarks")]
public class BookmarksController : ControllerBase
{
    private readonly DatabaseManager _db;
    public BookmarksController(DatabaseManager db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> GetBookmarks(Guid caseId)
    {
        var bookmarks = await _db.GetBookmarksAsync(caseId);
        return Ok(bookmarks);
    }

    [HttpPost]
    public async Task<IActionResult> AddBookmark(Guid caseId, [FromBody] AddBookmarkRequest req)
    {
        await _db.InsertBookmarkAsync(new
        {
            CaseId = caseId,
            req.Name,
            Description = req.Description ?? "",
            Category = req.Category ?? "General",
            Tags = req.Tags ?? "",
            req.Path
        });
        return Ok(new { message = "Bookmark saved" });
    }
}

public record AddBookmarkRequest(string Name, string Path, string? Description, string? Category, string? Tags);
