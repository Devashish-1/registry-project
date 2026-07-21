using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Dapper;
using Registry.Database;

namespace Registry.Analysis;

public enum DiffType
{
    AddedKey,
    DeletedKey,
    AddedValue,
    DeletedValue,
    ModifiedValue
}

public class DiffResult
{
    public DiffType Type { get; set; }
    public string Path { get; set; } = string.Empty;
    public string ValueName { get; set; } = string.Empty;
    public string DataA { get; set; } = string.Empty;
    public string DataB { get; set; } = string.Empty;
}

public class DiffEngine
{
    private readonly DatabaseManager _dbManager;

    public DiffEngine(DatabaseManager dbManager)
    {
        _dbManager = dbManager;
    }

    public async Task<List<DiffResult>> CompareHivesAsync(Guid evidenceIdA, Guid evidenceIdB)
    {
        var diffs = new List<DiffResult>();

        using var connection = _dbManager.GetConnection();
        await connection.OpenAsync();

        // 1. Get all keys for both hives
        var keysA = (await connection.QueryAsync<dynamic>(
            "SELECT Id, Path FROM RegistryKeys WHERE EvidenceId = @Id AND IsDeleted = 0", new { Id = evidenceIdA.ToString() }))
            .ToDictionary(k => (string)k.Path, k => (string)k.Id);

        var keysB = (await connection.QueryAsync<dynamic>(
            "SELECT Id, Path FROM RegistryKeys WHERE EvidenceId = @Id AND IsDeleted = 0", new { Id = evidenceIdB.ToString() }))
            .ToDictionary(k => (string)k.Path, k => (string)k.Id);

        // 2. Diff Keys
        foreach (var path in keysA.Keys)
        {
            if (!keysB.ContainsKey(path))
            {
                diffs.Add(new DiffResult { Type = DiffType.DeletedKey, Path = path });
            }
        }

        foreach (var path in keysB.Keys)
        {
            if (!keysA.ContainsKey(path))
            {
                diffs.Add(new DiffResult { Type = DiffType.AddedKey, Path = path });
            }
        }

        // 3. Diff Values for matching keys
        var commonPaths = keysA.Keys.Intersect(keysB.Keys).ToList();

        foreach (var path in commonPaths)
        {
            string keyIdA = keysA[path];
            string keyIdB = keysB[path];

            var valsA = (await connection.QueryAsync<dynamic>(
                "SELECT Name, Type, DataAsString FROM RegistryValues WHERE KeyId = @KeyId AND IsDeleted = 0", new { KeyId = keyIdA }))
                .ToDictionary(v => (string)v.Name, v => (type: (long)v.Type, data: (string)v.DataAsString));

            var valsB = (await connection.QueryAsync<dynamic>(
                "SELECT Name, Type, DataAsString FROM RegistryValues WHERE KeyId = @KeyId AND IsDeleted = 0", new { KeyId = keyIdB }))
                .ToDictionary(v => (string)v.Name, v => (type: (long)v.Type, data: (string)v.DataAsString));

            foreach (var valName in valsA.Keys)
            {
                if (!valsB.ContainsKey(valName))
                {
                    diffs.Add(new DiffResult { Type = DiffType.DeletedValue, Path = path, ValueName = valName, DataA = valsA[valName].data });
                }
                else
                {
                    var a = valsA[valName];
                    var b = valsB[valName];
                    if (a.type != b.type || a.data != b.data)
                    {
                        diffs.Add(new DiffResult { 
                            Type = DiffType.ModifiedValue, 
                            Path = path, 
                            ValueName = valName, 
                            DataA = a.data, 
                            DataB = b.data 
                        });
                    }
                }
            }

            foreach (var valName in valsB.Keys)
            {
                if (!valsA.ContainsKey(valName))
                {
                    diffs.Add(new DiffResult { Type = DiffType.AddedValue, Path = path, ValueName = valName, DataB = valsB[valName].data });
                }
            }
        }

        return diffs;
    }
}
