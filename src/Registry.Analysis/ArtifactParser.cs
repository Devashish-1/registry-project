using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Dapper;
using Registry.Database;

namespace Registry.Analysis;

public class UserAssistEntry
{
    public string Path { get; set; } = string.Empty;
    public int RunCount { get; set; }
    public DateTime? LastRun { get; set; }
}

public class BamEntry
{
    public string Path { get; set; } = string.Empty;
    public DateTime? ExecutionTime { get; set; }
}

public class UsbEntry
{
    public string DeviceId { get; set; } = string.Empty;
    public string FriendlyName { get; set; } = string.Empty;
    public DateTime? LastConnected { get; set; }
}

public class ServiceEntry
{
    public string Name { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;
    public string StartType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public class RunEntry
{
    public string Name { get; set; } = string.Empty;
    public string Command { get; set; } = string.Empty;
    public string RegistryPath { get; set; } = string.Empty;
}

public class ArtifactParser
{
    private readonly DatabaseManager _dbManager;

    public ArtifactParser(DatabaseManager dbManager)
    {
        _dbManager = dbManager;
    }

    public async Task<List<UserAssistEntry>> ParseUserAssistAsync(Guid evidenceId)
    {
        var entries = new List<UserAssistEntry>();

        using var connection = _dbManager.GetConnection();
        await connection.OpenAsync();

        var records = await connection.QueryAsync<dynamic>(@"
            SELECT v.Name, v.Data, k.Path 
            FROM RegistryValues v
            JOIN RegistryKeys k ON v.KeyId = k.Id
            WHERE k.EvidenceId = @EvidenceId AND k.Path LIKE '%UserAssist%' AND v.Name != '(Default)'
        ", new { EvidenceId = evidenceId.ToString() });

        foreach (var r in records)
        {
            string encryptedName = r.Name;
            byte[] data = r.Data;

            if (data == null || data.Length < 72)
                continue;

            string decryptedName = Rot13(encryptedName);
            int runCount = BitConverter.ToInt32(data, 4);
            long fileTime = BitConverter.ToInt64(data, 60);

            DateTime? lastRun = null;
            if (fileTime > 0)
            {
                try { lastRun = DateTime.FromFileTimeUtc(fileTime); } catch { }
            }

            entries.Add(new UserAssistEntry
            {
                Path = decryptedName,
                RunCount = runCount,
                LastRun = lastRun
            });
        }

        return entries.OrderByDescending(e => e.LastRun).ToList();
    }

    public async Task<List<BamEntry>> ParseBamAsync(Guid evidenceId)
    {
        var entries = new List<BamEntry>();

        using var connection = _dbManager.GetConnection();
        await connection.OpenAsync();

        var records = await connection.QueryAsync<dynamic>(@"
            SELECT v.Name, v.Data 
            FROM RegistryValues v
            JOIN RegistryKeys k ON v.KeyId = k.Id
            WHERE k.EvidenceId = @EvidenceId AND k.Path LIKE '%Services\bam\State\UserSettings%'
        ", new { EvidenceId = evidenceId.ToString() });

        foreach (var r in records)
        {
            string exePath = r.Name;
            byte[] data = r.Data;

            if (data == null || data.Length < 8)
                continue;

            long fileTime = BitConverter.ToInt64(data, 0);
            DateTime? execTime = null;
            if (fileTime > 0)
            {
                try { execTime = DateTime.FromFileTimeUtc(fileTime); } catch { }
            }

            entries.Add(new BamEntry
            {
                Path = exePath,
                ExecutionTime = execTime
            });
        }

        return entries.OrderByDescending(e => e.ExecutionTime).ToList();
    }

    public async Task<List<UsbEntry>> ParseUsbDevicesAsync(Guid evidenceId)
    {
        var entries = new List<UsbEntry>();

        using var connection = _dbManager.GetConnection();
        await connection.OpenAsync();

        var records = await connection.QueryAsync<dynamic>(@"
            SELECT k.Name AS DeviceId, k.LastWriteTime, k.Path
            FROM RegistryKeys k
            WHERE k.EvidenceId = @EvidenceId AND k.Path LIKE '%Enum\USBSTOR\%'
        ", new { EvidenceId = evidenceId.ToString() });

        // Let's get friendly names if any
        foreach (var r in records)
        {
            string path = r.Path;
            string deviceId = r.DeviceId;
            DateTime? lastWrite = string.IsNullOrEmpty((string)r.LastWriteTime) ? null : DateTime.Parse((string)r.LastWriteTime);

            // Re-query child values for friendly name
            var friendlyVal = await connection.QueryFirstOrDefaultAsync<string>(@"
                SELECT v.DataAsString 
                FROM RegistryValues v
                JOIN RegistryKeys k ON v.KeyId = k.Id
                WHERE k.Path LIKE @Path AND v.Name = 'FriendlyName'
            ", new { Path = path + "%" });

            entries.Add(new UsbEntry
            {
                DeviceId = deviceId,
                FriendlyName = friendlyVal ?? "Generic USB Device",
                LastConnected = lastWrite
            });
        }

        return entries.OrderByDescending(e => e.LastConnected).ToList();
    }

    public async Task<List<ServiceEntry>> ParseServicesAsync(Guid evidenceId)
    {
        var entries = new List<ServiceEntry>();

        using var connection = _dbManager.GetConnection();
        await connection.OpenAsync();

        // Query all subkeys of CurrentControlSet\Services
        var services = await connection.QueryAsync<dynamic>(@"
            SELECT Id, Name, Path
            FROM RegistryKeys
            WHERE EvidenceId = @EvidenceId AND Path LIKE '%System\CurrentControlSet\Services\%'
        ", new { EvidenceId = evidenceId.ToString() });

        // Filter for immediate subkeys of Services (depth = services path depth + 1)
        var rootServices = services.Where(s => {
            string path = s.Path;
            int slashCount = path.Count(f => f == '\\');
            return slashCount == 3 || slashCount == 4; // SYSTEM\ControlSet001\Services\ServiceName
        }).ToList();

        foreach (var s in rootServices)
        {
            string keyId = s.Id;
            string name = s.Name;

            var vals = (await connection.QueryAsync<dynamic>(
                "SELECT Name, DataAsString FROM RegistryValues WHERE KeyId = @KeyId", new { KeyId = keyId }))
                .ToDictionary(v => (string)v.Name, v => (string)v.DataAsString);

            string imagePath = vals.TryGetValue("ImagePath", out var img) ? img : "Unknown";
            string description = vals.TryGetValue("Description", out var desc) ? desc : "";
            string startVal = vals.TryGetValue("Start", out var st) ? st : "";

            string startType = startVal switch
            {
                "0" => "Boot Start",
                "1" => "System Start",
                "2" => "Auto Start",
                "3" => "Demand Start",
                "4" => "Disabled",
                _ => $"Unknown ({startVal})"
            };

            entries.Add(new ServiceEntry
            {
                Name = name,
                ImagePath = imagePath,
                StartType = startType,
                Description = description
            });
        }

        return entries.OrderBy(e => e.Name).ToList();
    }

    public async Task<List<RunEntry>> ParseRunKeysAsync(Guid evidenceId)
    {
        var entries = new List<RunEntry>();

        using var connection = _dbManager.GetConnection();
        await connection.OpenAsync();

        var records = await connection.QueryAsync<dynamic>(@"
            SELECT v.Name, v.DataAsString, k.Path 
            FROM RegistryValues v
            JOIN RegistryKeys k ON v.KeyId = k.Id
            WHERE k.EvidenceId = @EvidenceId AND k.Path LIKE '%CurrentVersion\Run%'
        ", new { EvidenceId = evidenceId.ToString() });

        foreach (var r in records)
        {
            entries.Add(new RunEntry
            {
                Name = r.Name,
                Command = r.DataAsString,
                RegistryPath = r.Path
            });
        }

        return entries;
    }

    private static string Rot13(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        char[] array = input.ToCharArray();
        for (int i = 0; i < array.Length; i++)
        {
            char number = array[i];
            if (number >= 'a' && number <= 'z')
            {
                if (number > 'm')
                {
                    number -= (char)13;
                }
                else
                {
                    number += (char)13;
                }
            }
            else if (number >= 'A' && number <= 'Z')
            {
                if (number > 'M')
                {
                    number -= (char)13;
                }
                else
                {
                    number += (char)13;
                }
            }
            array[i] = number;
        }
        return new string(array);
    }
}
