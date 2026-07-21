using Microsoft.AspNetCore.Mvc;
using Registry.Database;

namespace Registry.API.Controllers;

[ApiController]
[Route("api/cases/{caseId}/findings")]
public class FindingsController : ControllerBase
{
    private readonly DatabaseManager _db;
    public FindingsController(DatabaseManager db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> GetFindings(Guid caseId)
    {
        var findings = await _db.GetFindingsAsync(caseId);
        return Ok(findings);
    }

    [HttpPost]
    public async Task<IActionResult> AddFinding(Guid caseId, [FromBody] AddFindingRequest req)
    {
        await _db.InsertFindingAsync(new
        {
            CaseId = caseId,
            req.Title,
            req.Description,
            Evidence = req.Evidence ?? "",
            RegistryPath = req.RegistryPath ?? "",
            HiveType = req.HiveType ?? "",
            Timestamp = DateTime.UtcNow.ToString("o"),
            req.Severity,
            Ioc = req.Ioc ?? "",
            MitreAttack = req.MitreAttack ?? "",
            Notes = req.Notes ?? ""
        });
        return Ok(new { message = "Finding saved" });
    }
}

public record AddFindingRequest(
    string Title, string Description, string Severity,
    string? Evidence, string? RegistryPath, string? HiveType,
    string? Ioc, string? MitreAttack, string? Notes);
