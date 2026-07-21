using System;
using System.Collections.Generic;

namespace Registry.Core.Models;

public class Case
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Investigator { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedAt { get; set; } = DateTime.UtcNow;
    
    // Relationships
    public List<Evidence> Evidences { get; set; } = new();
    public List<string> Tags { get; set; } = new();
}
