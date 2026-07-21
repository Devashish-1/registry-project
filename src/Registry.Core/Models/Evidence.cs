using System;

namespace Registry.Core.Models;

public enum HiveType
{
    Unknown,
    SYSTEM,
    SOFTWARE,
    SAM,
    SECURITY,
    DEFAULT,
    NTUSER,
    USRCLASS,
    AMCACHE,
    SYSCACHE
}

public class Evidence
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CaseId { get; set; }
    public string FilePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public HiveType HiveType { get; set; }
    public string SHA256 { get; set; } = string.Empty;
    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;
    public long FileSize { get; set; }
    
    // Additional metadata
    public string OwnerSid { get; set; } = string.Empty;
    public string MachineName { get; set; } = string.Empty;
}
