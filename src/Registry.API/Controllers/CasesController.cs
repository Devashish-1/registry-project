using Microsoft.AspNetCore.Mvc;
using Registry.CaseManager;
using Registry.Core.Models;
using Registry.Database;
using Dapper;

namespace Registry.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CasesController : ControllerBase
{
    private readonly CaseService _caseService;
    private readonly DatabaseManager _db;

    public CasesController(CaseService caseService, DatabaseManager db)
    {
        _caseService = caseService;
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> GetAllCases()
    {
        using var conn = _db.GetConnection();
        await conn.OpenAsync();
        var cases = await conn.QueryAsync<dynamic>("SELECT Id, Name, Investigator, Description, CreatedAt, ModifiedAt FROM Cases ORDER BY ModifiedAt DESC");
        return Ok(cases);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetCase(Guid id)
    {
        var c = await _caseService.LoadCaseAsync(id);
        if (c == null) return NotFound();
        return Ok(c);
    }

    [HttpPost]
    public async Task<IActionResult> CreateCase([FromBody] CreateCaseRequest req)
    {
        var c = await _caseService.CreateCaseAsync(req.Name, req.Investigator, req.Description);
        return CreatedAtAction(nameof(GetCase), new { id = c.Id }, c);
    }

    [HttpGet("{id}/stats")]
    public async Task<IActionResult> GetCaseStats(Guid id)
    {
        using var conn = _db.GetConnection();
        await conn.OpenAsync();
        var evidenceCount = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Evidence WHERE CaseId = @CaseId", new { CaseId = id.ToString() });
        var keyCount = await conn.ExecuteScalarAsync<long>(
            "SELECT COUNT(*) FROM RegistryKeys rk JOIN Evidence e ON rk.EvidenceId = e.Id WHERE e.CaseId = @CaseId",
            new { CaseId = id.ToString() });
        var timelineCount = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Timeline WHERE CaseId = @CaseId", new { CaseId = id.ToString() });
        var findingCount = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Findings WHERE CaseId = @CaseId", new { CaseId = id.ToString() });
        var bookmarkCount = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Bookmarks WHERE CaseId = @CaseId", new { CaseId = id.ToString() });

        return Ok(new { evidenceCount, keyCount, timelineCount, findingCount, bookmarkCount });
    }
}

public record CreateCaseRequest(string Name, string Investigator, string Description);
