using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using Registry.Database;

namespace Registry.UI;

public partial class RegistryTreeItem : ObservableObject
{
    private readonly DatabaseManager _dbManager;
    private bool _hasLoadedSubKeys = false;

    public Guid Id { get; }
    public string Name { get; }
    public string Path { get; }
    public bool IsDeleted { get; }
    
    public DateTime? LastWriteTime { get; }
    public long Offset { get; }
    public int SubKeyCount { get; }
    public int ValueCount { get; }

    [ObservableProperty]
    private bool isExpanded;

    public ObservableCollection<RegistryTreeItem> SubKeys { get; } = new();

    public RegistryTreeItem(
        Guid id, 
        string name, 
        string path, 
        bool isDeleted, 
        int subKeyCount, 
        int valueCount, 
        DateTime? lastWriteTime, 
        long offset, 
        DatabaseManager dbManager)
    {
        Id = id;
        Name = name;
        Path = path;
        IsDeleted = isDeleted;
        SubKeyCount = subKeyCount;
        ValueCount = valueCount;
        LastWriteTime = lastWriteTime;
        Offset = offset;
        _dbManager = dbManager;

        // If there are subkeys, add a dummy item to show expansion arrow
        if (subKeyCount > 0)
        {
            SubKeys.Add(null!); 
        }
    }

    // Handles lazy loading of child keys
    public async Task LoadSubKeysAsync()
    {
        if (_hasLoadedSubKeys) return;
        _hasLoadedSubKeys = true;

        SubKeys.Clear();
        var subKeys = await _dbManager.GetSubKeysAsync(Id);
        
        foreach (var key in subKeys)
        {
            SubKeys.Add(new RegistryTreeItem(
                key.Id,
                key.Name,
                key.Path,
                key.IsDeleted,
                key.SubKeyCount,
                key.ValueCount,
                key.LastWriteTime,
                key.Offset,
                _dbManager
            ));
        }
    }

    partial void OnIsExpandedChanged(bool value)
    {
        if (value)
        {
            _ = LoadSubKeysAsync();
        }
    }
}
