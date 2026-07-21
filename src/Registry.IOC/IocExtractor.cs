using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Dapper;
using Registry.Database;

namespace Registry.IOC;

public class ExtractedIoc
{
    public string Type { get; set; } = string.Empty; // e.g. IPv4, URL, Email, Hash, Executable
    public string Value { get; set; } = string.Empty;
    public string RegistryPath { get; set; } = string.Empty;
    public string ValueName { get; set; } = string.Empty;
}

public class IocExtractor
{
    private readonly DatabaseManager _dbManager;

    // Compiled regexes for performance
    private static readonly Regex Ipv4Regex = new(@"\b(?:[0-9]{1,3}\.){3}[0-9]{1,3}\b", RegexOptions.Compiled);
    private static readonly Regex EmailRegex = new(@"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Z|a-z]{2,}\b", RegexOptions.Compiled);
    private static readonly Regex UrlRegex = new(@"\bhttps?://[A-Za-z0-9+&@#/%?=~_|!:,.;]*[A-Za-z0-9+&@#/%=~_|]", RegexOptions.Compiled);
    private static readonly Regex Hash32Regex = new(@"\b[a-fA-F0-9]{32}\b", RegexOptions.Compiled); // MD5
    private static readonly Regex Hash64Regex = new(@"\b[a-fA-F0-9]{64}\b", RegexOptions.Compiled); // SHA256
    private static readonly Regex ExecutableRegex = new(@"\b[\w\-.]+\.(?:exe|dll|sys|bat|ps1)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public IocExtractor(DatabaseManager dbManager)
    {
        _dbManager = dbManager;
    }

    public async Task<List<ExtractedIoc>> ExtractIocsAsync(Guid evidenceId)
    {
        var list = new List<ExtractedIoc>();

        using var connection = _dbManager.GetConnection();
        await connection.OpenAsync();

        // Get all values for this evidence
        var records = await connection.QueryAsync<dynamic>(@"
            SELECT v.Name, v.DataAsString, k.Path 
            FROM RegistryValues v
            JOIN RegistryKeys k ON v.KeyId = k.Id
            WHERE k.EvidenceId = @EvidenceId AND v.DataAsString IS NOT NULL
        ", new { EvidenceId = evidenceId.ToString() });

        foreach (var r in records)
        {
            string data = r.DataAsString;
            string path = r.Path;
            string name = r.Name;

            if (string.IsNullOrEmpty(data))
                continue;

            // Extract IPs
            foreach (Match match in Ipv4Regex.Matches(data))
            {
                if (IsValidIp(match.Value))
                {
                    list.Add(new ExtractedIoc { Type = "IPv4", Value = match.Value, RegistryPath = path, ValueName = name });
                }
            }

            // Extract Emails
            foreach (Match match in EmailRegex.Matches(data))
            {
                list.Add(new ExtractedIoc { Type = "Email", Value = match.Value, RegistryPath = path, ValueName = name });
            }

            // Extract URLs
            foreach (Match match in UrlRegex.Matches(data))
            {
                list.Add(new ExtractedIoc { Type = "URL", Value = match.Value, RegistryPath = path, ValueName = name });
            }

            // Extract MD5 Hashes
            foreach (Match match in Hash32Regex.Matches(data))
            {
                list.Add(new ExtractedIoc { Type = "MD5 Hash", Value = match.Value, RegistryPath = path, ValueName = name });
            }

            // Extract SHA256 Hashes
            foreach (Match match in Hash64Regex.Matches(data))
            {
                list.Add(new ExtractedIoc { Type = "SHA256 Hash", Value = match.Value, RegistryPath = path, ValueName = name });
            }

            // Extract Executables
            foreach (Match match in ExecutableRegex.Matches(data))
            {
                list.Add(new ExtractedIoc { Type = "Executable", Value = match.Value, RegistryPath = path, ValueName = name });
            }
        }

        return list;
    }

    private bool IsValidIp(string ip)
    {
        var parts = ip.Split('.');
        if (parts.Length != 4) return false;
        foreach (var p in parts)
        {
            if (!byte.TryParse(p, out _)) return false;
        }
        return true;
    }
}
