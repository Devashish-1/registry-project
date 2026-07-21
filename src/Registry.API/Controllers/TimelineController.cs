using Microsoft.AspNetCore.Mvc;
using Registry.Database;
using Registry.Timeline;

namespace Registry.API.Controllers;

[ApiController]
[Route("api/cases/{caseId}/timeline")]
public class TimelineController : ControllerBase
{
    private readonly DatabaseManager _db;
    private readonly TimelineService _timeline;

    public TimelineController(DatabaseManager db, TimelineService timeline)
    {
        _db = db;
        _timeline = timeline;
    }

    [HttpGet]
    public async Task<IActionResult> GetTimeline(Guid caseId)
    {
        var events = await _db.GetTimelineAsync(caseId);
        return Ok(events);
    }

    [HttpPost("rebuild")]
    public async Task<IActionResult> RebuildTimeline(Guid caseId, [FromBody] RebuildTimelineRequest req)
    {
        await _timeline.ExtractTimelineEventsAsync(caseId, req.EvidenceId);
        return Ok(new { message = "Timeline rebuilt successfully" });
    }
}

public record RebuildTimelineRequest(Guid EvidenceId);
