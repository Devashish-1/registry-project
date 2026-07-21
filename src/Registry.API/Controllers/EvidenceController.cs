using Microsoft.AspNetCore.Mvc;
using Registry.CaseManager;
using Registry.Database;
using Registry.Timeline;
using Registry.IOC;
using Dapper;

namespace Registry.API.Controllers;

[ApiController]
[Route("api/cases/{caseId}/evidence")]
public class EvidenceController : ControllerBase
{
    private readonly CaseService _caseService;
    private readonly DatabaseManager _db;
    private readonly TimelineService _timeline;
    private readonly IocExtractor _ioc;

    public EvidenceController(CaseService caseService, DatabaseManager db, TimelineService timeline, IocExtractor ioc)
    {
        _caseService = caseService;
        _db = db;
        _timeline = timeline;
        _ioc = ioc;
    }

    [HttpGet]
    public async Task<IActionResult> GetEvidence(Guid caseId)
    {
        using var conn = _db.GetConnection();
        await conn.OpenAsync();
        var evidence = await conn.QueryAsync<dynamic>(
            "SELECT * FROM Evidence WHERE CaseId = @CaseId ORDER BY ImportedAt DESC",
            new { CaseId = caseId.ToString() });
        return Ok(evidence);
    }

    [HttpPost]
    public async Task<IActionResult> ImportEvidence(Guid caseId, [FromBody] ImportEvidenceRequest req)
    {
        try
        {
            // Load case first
            await _caseService.LoadCaseAsync(caseId);

            var evidence = await _caseService.ImportEvidenceAsync(caseId, req.FilePath, req.LogFilePaths);

            // Auto-build timeline after import
            try
            {
                await _timeline.ExtractTimelineEventsAsync(caseId, evidence.Id);
            }
            catch { /* Non-fatal - timeline can be rebuilt manually */ }

            return Ok(evidence);
        }
        catch (FileNotFoundException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message });
        }
    }
}

public record ImportEvidenceRequest(string FilePath, List<string>? LogFilePaths);
