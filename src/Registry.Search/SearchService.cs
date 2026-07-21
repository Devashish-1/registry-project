using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Dapper;
using Registry.Core.Models;
using Registry.Database;

namespace Registry.Search;

public class SearchResult
{
    public string Path { get; set; } = string.Empty;
    public string ValueName { get; set; } = string.Empty;
    public string ValueType { get; set; } = string.Empty;
    public string DataAsString { get; set; } = string.Empty;
    public bool IsDeleted { get; set; }
    public long Offset { get; set; }
}

public class SearchService
{
    private readonly DatabaseManager _dbManager;

    public SearchService(DatabaseManager dbManager)
    {
        _dbManager = dbManager;
    }

    public async Task<List<SearchResult>> SearchAsync(Guid evidenceId, string queryText)
    {
        var parameters = new DynamicParameters();
        parameters.Add("EvidenceId", evidenceId.ToString());

        string sql = @"
            SELECT v.Name AS ValueName, k.Path, v.Type, v.DataAsString, v.IsDeleted, v.Offset
            FROM RegistryValues v
            JOIN RegistryKeys k ON v.KeyId = k.Id
            WHERE k.EvidenceId = @EvidenceId
        ";

        if (string.IsNullOrWhiteSpace(queryText))
        {
            // If empty search, return empty list or top 100 values
            sql += " LIMIT 200";
            using var conn = _dbManager.GetConnection();
            await conn.OpenAsync();
            var res = await conn.QueryAsync<dynamic>(sql, parameters);
            return res.Select(MapToSearchResult).ToList();
        }

        var terms = queryText.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var ftsTerms = new List<string>();

        foreach (var term in terms)
        {
            if (term.Contains(":"))
            {
                var parts = term.Split(':', 2);
                string key = parts[0].ToLowerInvariant();
                string val = parts[1];

                if (key == "path")
                {
                    sql += " AND k.Path LIKE @Path";
                    parameters.Add("Path", $"%{val}%");
                }
                else if (key == "value")
                {
                    sql += " AND v.Name LIKE @ValueName";
                    parameters.Add("ValueName", $"%{val}%");
                }
                else if (key == "type")
                {
                    sql += " AND v.Type = @ValueType";
                    if (Enum.TryParse<RegistryValueType>(val, true, out var typeEnum))
                    {
                        parameters.Add("ValueType", (int)typeEnum);
                    }
                    else
                    {
                        parameters.Add("ValueType", -1);
                    }
                }
                else if (key == "deleted")
                {
                    bool isDel = val.Equals("true", StringComparison.OrdinalIgnoreCase);
                    sql += " AND v.IsDeleted = @IsDeleted";
                    parameters.Add("IsDeleted", isDel ? 1 : 0);
                }
                else if (key == "contains")
                {
                    sql += " AND v.DataAsString LIKE @Contains";
                    parameters.Add("Contains", $"%{val}%");
                }
            }
            else
            {
                ftsTerms.Add(term);
            }
        }

        if (ftsTerms.Count > 0)
        {
            // SQLite FTS5 MATCH clause
            // Escape double quotes to prevent syntax errors
            string ftsMatch = string.Join(" AND ", ftsTerms.Select(t => $"\"{t.Replace("\"", "\"\"")}\""));
            sql += " AND v.Id IN (SELECT ValueId FROM RegistryValuesSearch WHERE RegistryValuesSearch MATCH @FtsQuery)";
            parameters.Add("FtsQuery", ftsMatch);
        }

        sql += " LIMIT 500"; // Cap at 500 results for UI performance

        using var connection = _dbManager.GetConnection();
        await connection.OpenAsync();
        
        var results = await connection.QueryAsync<dynamic>(sql, parameters);
        return results.Select(MapToSearchResult).ToList();
    }

    private SearchResult MapToSearchResult(dynamic r)
    {
        return new SearchResult
        {
            Path = r.Path,
            ValueName = r.ValueName,
            ValueType = ((RegistryValueType)(long)r.Type).ToString(),
            DataAsString = r.DataAsString ?? string.Empty,
            IsDeleted = (long)r.IsDeleted != 0,
            Offset = (long)r.Offset
        };
    }
}
