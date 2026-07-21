using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Dapper;
using Registry.Core.Models;
using Registry.Database;
using Registry.Parser;

namespace Registry.CaseManager;

public class CaseService
{
    private readonly DatabaseManager _dbManager;
    private Case? _currentCase;

    public Case? CurrentCase => _currentCase;

    public CaseService(DatabaseManager dbManager)
    {
        _dbManager = dbManager;
    }

    public async Task<Case> CreateCaseAsync(string name, string investigator, string description)
    {
        var newCase = new Case
        {
            Id = Guid.NewGuid(),
            Name = name,
            Investigator = investigator,
            Description = description,
            CreatedAt = DateTime.UtcNow,
            ModifiedAt = DateTime.UtcNow
        };

        using var connection = _dbManager.GetConnection();
        await connection.OpenAsync();
        
        await connection.ExecuteAsync(@"
            INSERT INTO Cases (Id, Name, Investigator, Description, CreatedAt, ModifiedAt, Tags)
            VALUES (@Id, @Name, @Investigator, @Description, @CreatedAt, @ModifiedAt, @Tags)
        ", new {
            Id = newCase.Id.ToString(),
            newCase.Name,
            newCase.Investigator,
            newCase.Description,
            CreatedAt = newCase.CreatedAt.ToString("o"),
            ModifiedAt = newCase.ModifiedAt.ToString("o"),
            Tags = string.Join(",", newCase.Tags)
        });

        _currentCase = newCase;
        return newCase;
    }

    public async Task<Case?> LoadCaseAsync(Guid caseId)
    {
        using var connection = _dbManager.GetConnection();
        await connection.OpenAsync();

        var caseRecord = await connection.QuerySingleOrDefaultAsync<dynamic>(
            "SELECT * FROM Cases WHERE Id = @Id", new { Id = caseId.ToString() });

        if (caseRecord == null)
            return null;

        var loadedCase = new Case
        {
            Id = Guid.Parse((string)caseRecord.Id),
            Name = caseRecord.Name,
            Investigator = caseRecord.Investigator,
            Description = caseRecord.Description,
            CreatedAt = DateTime.Parse((string)caseRecord.CreatedAt),
            ModifiedAt = DateTime.Parse((string)caseRecord.ModifiedAt),
            Tags = string.IsNullOrEmpty((string)caseRecord.Tags) ? new List<string>() : ((string)caseRecord.Tags).Split(',').ToList()
        };

        // Load evidence
        var evidenceRecords = await connection.QueryAsync<dynamic>(
            "SELECT * FROM Evidence WHERE CaseId = @CaseId", new { CaseId = loadedCase.Id.ToString() });

        foreach (var ev in evidenceRecords)
        {
            loadedCase.Evidences.Add(new Evidence
            {
                Id = Guid.Parse((string)ev.Id),
                CaseId = loadedCase.Id,
                FilePath = ev.FilePath,
                FileName = ev.FileName,
                HiveType = (HiveType)(long)ev.HiveType,
                SHA256 = ev.SHA256,
                ImportedAt = DateTime.Parse((string)ev.ImportedAt),
                FileSize = ev.FileSize,
                OwnerSid = ev.OwnerSid,
                MachineName = ev.MachineName
            });
        }

        _currentCase = loadedCase;
        return loadedCase;
    }

    public async Task<Evidence> ImportEvidenceAsync(Guid caseId, string filePath, List<string>? logFilePaths = null)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"Evidence file not found: {filePath}");

        var fileInfo = new FileInfo(filePath);
        string fileName = fileInfo.Name;
        string sha256Val = CalculateSHA256(filePath);
        HiveType type = DetectHiveType(fileName);

        // Load base hive file
        var hiveFile = new HiveFile(filePath);

        // Recover transactions if logs are provided
        if (logFilePaths != null && logFilePaths.Count > 0)
        {
            foreach (var logPath in logFilePaths)
            {
                if (File.Exists(logPath))
                {
                    var log = new TransactionLog(logPath);
                    log.Apply(hiveFile);
                }
            }
        }

        // Parse registry structures
        var parser = new RegistryParser(hiveFile);
        var parsedHive = parser.Parse();

        // Extract metadata based on hive type
        string machineName = "";
        string ownerSid = "";
        string osVersion = "";

        if (type == HiveType.SYSTEM)
        {
            // Find machine name
            var compNameKey = parsedHive.Keys.FirstOrDefault(k => 
                k.Path.EndsWith("Control\\ComputerName\\ComputerName", StringComparison.OrdinalIgnoreCase) ||
                k.Path.EndsWith("Control\\ComputerName\\ActiveComputerName", StringComparison.OrdinalIgnoreCase));
            
            if (compNameKey != null && parsedHive.KeyValuesMap.TryGetValue(compNameKey.Id, out var vals))
            {
                var compVal = vals.FirstOrDefault(v => v.Name.Equals("ComputerName", StringComparison.OrdinalIgnoreCase));
                if (compVal != null)
                {
                    machineName = compVal.DataAsString;
                }
            }
        }
        else if (type == HiveType.SOFTWARE)
        {
            // Find OS Version
            var cvKey = parsedHive.Keys.FirstOrDefault(k => 
                k.Path.EndsWith("Microsoft\\Windows NT\\CurrentVersion", StringComparison.OrdinalIgnoreCase));
            
            if (cvKey != null && parsedHive.KeyValuesMap.TryGetValue(cvKey.Id, out var vals))
            {
                var prodVal = vals.FirstOrDefault(v => v.Name.Equals("ProductName", StringComparison.OrdinalIgnoreCase));
                var buildVal = vals.FirstOrDefault(v => v.Name.Equals("CurrentBuild", StringComparison.OrdinalIgnoreCase));
                if (prodVal != null)
                {
                    osVersion = prodVal.DataAsString + (buildVal != null ? $" (Build {buildVal.DataAsString})" : "");
                }
            }
        }

        var evidence = new Evidence
        {
            Id = Guid.NewGuid(),
            CaseId = caseId,
            FilePath = filePath,
            FileName = fileName,
            HiveType = type,
            SHA256 = sha256Val,
            ImportedAt = DateTime.UtcNow,
            FileSize = fileInfo.Length,
            OwnerSid = ownerSid,
            MachineName = string.IsNullOrEmpty(machineName) ? (string.IsNullOrEmpty(osVersion) ? "" : osVersion) : machineName
        };

        // Update parsed records with correct EvidenceId
        foreach (var key in parsedHive.Keys)
        {
            key.EvidenceId = evidence.Id;
        }

        using var connection = _dbManager.GetConnection();
        await connection.OpenAsync();

        // Save evidence record
        await connection.ExecuteAsync(@"
            INSERT INTO Evidence (Id, CaseId, FilePath, FileName, HiveType, SHA256, ImportedAt, FileSize, OwnerSid, MachineName)
            VALUES (@Id, @CaseId, @FilePath, @FileName, @HiveType, @SHA256, @ImportedAt, @FileSize, @OwnerSid, @MachineName)
        ", new {
            Id = evidence.Id.ToString(),
            CaseId = evidence.CaseId.ToString(),
            evidence.FilePath,
            evidence.FileName,
            HiveType = (int)evidence.HiveType,
            evidence.SHA256,
            ImportedAt = evidence.ImportedAt.ToString("o"),
            evidence.FileSize,
            evidence.OwnerSid,
            evidence.MachineName
        });

        // Bulk insert keys, values, and build search index
        await _dbManager.InsertRegistryKeysAndValuesAsync(evidence.Id, parsedHive.Keys, parsedHive.Values);

        if (_currentCase != null && _currentCase.Id == caseId)
        {
            _currentCase.Evidences.Add(evidence);
        }

        return evidence;
    }

    private string CalculateSHA256(string filePath)
    {
        using var sha256 = System.Security.Cryptography.SHA256.Create();
        using var stream = File.OpenRead(filePath);
        var hash = sha256.ComputeHash(stream);
        return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
    }

    private HiveType DetectHiveType(string fileName)
    {
        string upper = fileName.ToUpperInvariant();
        if (upper.Contains("SYSTEM")) return HiveType.SYSTEM;
        if (upper.Contains("SOFTWARE")) return HiveType.SOFTWARE;
        if (upper.Contains("SAM")) return HiveType.SAM;
        if (upper.Contains("SECURITY")) return HiveType.SECURITY;
        if (upper.Contains("DEFAULT")) return HiveType.DEFAULT;
        if (upper.Contains("NTUSER")) return HiveType.NTUSER;
        if (upper.Contains("USRCLASS")) return HiveType.USRCLASS;
        if (upper.Contains("AMCACHE")) return HiveType.AMCACHE;
        if (upper.Contains("SYSCACHE")) return HiveType.SYSCACHE;
        return HiveType.Unknown;
    }
}
