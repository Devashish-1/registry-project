using Microsoft.AspNetCore.Mvc;
using Registry.Database;

namespace Registry.API.Controllers;

[ApiController]
[Route("api/evidence/{evidenceId}")]
public class KeysController : ControllerBase
{
    private readonly DatabaseManager _db;

    public KeysController(DatabaseManager db) => _db = db;

    [HttpGet("keys")]
    public async Task<IActionResult> GetRootKeys(Guid evidenceId)
    {
        var keys = await _db.GetRootKeysAsync(evidenceId);
        return Ok(keys);
    }

    [HttpGet("keys/{parentId}/children")]
    public async Task<IActionResult> GetSubKeys(Guid evidenceId, Guid parentId)
    {
        var keys = await _db.GetSubKeysAsync(parentId);
        return Ok(keys);
    }

    [HttpGet("keys/{keyId}/values")]
    public async Task<IActionResult> GetValues(Guid evidenceId, Guid keyId)
    {
        var values = await _db.GetValuesAsync(keyId);
        // Return without raw binary Data to keep JSON clean
        return Ok(values.Select(v => new
        {
            v.Id,
            v.KeyId,
            v.Name,
            Type = v.Type.ToString(),
            v.DataAsString,
            v.IsDeleted,
            v.Offset,
            HexDump = v.Data != null ? BitConverter.ToString(v.Data.Take(256).ToArray()).Replace("-", " ") : ""
        }));
    }

    [HttpGet("deleted-keys")]
    public async Task<IActionResult> GetDeletedKeys(Guid evidenceId)
    {
        var keys = await _db.GetDeletedKeysAsync(evidenceId);
        return Ok(keys);
    }
}
