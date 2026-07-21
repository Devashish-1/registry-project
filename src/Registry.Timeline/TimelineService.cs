using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Dapper;
using Registry.Core.Models;
using Registry.Database;

namespace Registry.Timeline;

public class TimelineService
{
    private readonly DatabaseManager _dbManager;

    public TimelineService(DatabaseManager dbManager)
    {
        _dbManager = dbManager;
    }

    public async Task ExtractTimelineEventsAsync(Guid caseId, Guid evidenceId)
    {
        using var connection = _dbManager.GetConnection();
        await connection.OpenAsync();

        // 1. Get all registry keys with a last write time
        var keys = await connection.QueryAsync<dynamic>(@"
            SELECT Path, LastWriteTime, Name 
            FROM RegistryKeys 
            WHERE EvidenceId = @EvidenceId AND LastWriteTime IS NOT NULL
        ", new { EvidenceId = evidenceId.ToString() });

        using var transaction = await connection.BeginTransactionAsync();
        try
        {
            var insertQuery = @"
                INSERT INTO Timeline (Id, CaseId, Timestamp, Type, Source, Description, Path, Metadata)
                VALUES (@Id, @CaseId, @Timestamp, @Type, @Source, @Description, @Path, @Metadata)
            ";

            var events = new List<dynamic>();

            foreach (var key in keys)
            {
                DateTime lastWrite = DateTime.Parse(key.LastWriteTime);
                string path = key.Path;
                string name = key.Name;

                // Default Key Write Event
                events.Add(new {
                    Id = Guid.NewGuid().ToString(),
                    CaseId = caseId.ToString(),
                    Timestamp = lastWrite.ToString("o"),
                    Type = "Registry",
                    Source = "Key Modification",
                    Description = $"Registry key modified: {name}",
                    Path = path,
                    Metadata = "{}"
                });

                // Check for USBSTOR insertions
                if (path.Contains("CurrentControlSet\\Enum\\USBSTOR", StringComparison.OrdinalIgnoreCase) ||
                    path.Contains("CurrentControlSet\\Enum\\USB", StringComparison.OrdinalIgnoreCase))
                {
                    events.Add(new {
                        Id = Guid.NewGuid().ToString(),
                        CaseId = caseId.ToString(),
                        Timestamp = lastWrite.ToString("o"),
                        Type = "USB",
                        Source = "Device Connected",
                        Description = $"USB Device detected: {name}",
                        Path = path,
                        Metadata = "{}"
                    });
                }

                // Check for Service Installations
                if (path.Contains("CurrentControlSet\\Services\\", StringComparison.OrdinalIgnoreCase) && 
                    path.Split('\\').Length == 4) // Root service keys
                {
                    events.Add(new {
                        Id = Guid.NewGuid().ToString(),
                        CaseId = caseId.ToString(),
                        Timestamp = lastWrite.ToString("o"),
                        Type = "Service",
                        Source = "Service Created",
                        Description = $"Service key modified/created: {name}",
                        Path = path,
                        Metadata = "{}"
                    });
                }

                // Check for UserAssistexecutions
                if (path.Contains("Explorer\\UserAssist", StringComparison.OrdinalIgnoreCase))
                {
                    events.Add(new {
                        Id = Guid.NewGuid().ToString(),
                        CaseId = caseId.ToString(),
                        Timestamp = lastWrite.ToString("o"),
                        Type = "Program",
                        Source = "UserAssist Run",
                        Description = $"User program executed or GUI interaction logged at key: {name}",
                        Path = path,
                        Metadata = "{}"
                    });
                }
            }

            if (events.Count > 0)
            {
                await connection.ExecuteAsync(insertQuery, events, transaction);
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
}
