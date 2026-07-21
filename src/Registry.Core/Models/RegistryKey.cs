using System;
using System.Collections.Generic;

namespace Registry.Core.Models;

public class RegistryKey
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EvidenceId { get; set; }
    
    // The relative offset in the hive file
    public long Offset { get; set; }
    
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public DateTime? LastWriteTime { get; set; }
    
    public int SubKeyCount { get; set; }
    public int ValueCount { get; set; }
    public bool IsDeleted { get; set; }
    
    // Relationships
    public Guid? ParentId { get; set; }
    
    // Typically these are loaded on demand from the DB or parser, 
    // but kept here for convenience.
    public List<RegistryValue> Values { get; set; } = new();
    public List<RegistryKey> SubKeys { get; set; } = new();
}
