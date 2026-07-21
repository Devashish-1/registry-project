using System;

namespace Registry.Core.Models;

public class Finding
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CaseId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
    public string RegistryPath { get; set; } = string.Empty;
    public string HiveType { get; set; } = string.Empty;
    public string Timestamp { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;
    public string Ioc { get; set; } = string.Empty;
    public string MitreAttack { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
}
