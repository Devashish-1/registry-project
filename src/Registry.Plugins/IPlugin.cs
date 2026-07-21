using System;
using System.Collections.Generic;

namespace Registry.Plugins;

public interface IPlugin
{
    string Name { get; }
    string Description { get; }
    string Version { get; }
    string Author { get; }

    void Load();
    void Unload();
    
    // Core analysis hook
    object Analyze(Guid evidenceId, object databaseConnection);
    
    // Timeline contribution hook
    IEnumerable<object> Timeline(Guid evidenceId, object databaseConnection);
    
    // Dashboard display details
    string DashboardView(Guid evidenceId, object databaseConnection);
}
