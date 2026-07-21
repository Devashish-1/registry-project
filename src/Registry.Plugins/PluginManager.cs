using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace Registry.Plugins;

public class PluginManager
{
    private readonly List<IPlugin> _plugins = new();
    public IReadOnlyList<IPlugin> Plugins => _plugins;

    public void LoadPlugins(string pluginsDirectory)
    {
        if (!Directory.Exists(pluginsDirectory))
        {
            Directory.CreateDirectory(pluginsDirectory);
            return;
        }

        var dllFiles = Directory.GetFiles(pluginsDirectory, "*.dll");
        foreach (var dll in dllFiles)
        {
            try
            {
                var assembly = Assembly.LoadFrom(dll);
                foreach (var type in assembly.GetTypes())
                {
                    if (typeof(IPlugin).IsAssignableFrom(type) && !type.IsInterface && !type.IsAbstract)
                    {
                        if (Activator.CreateInstance(type) is IPlugin plugin)
                        {
                            plugin.Load();
                            _plugins.Add(plugin);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading plugin {dll}: {ex.Message}");
            }
        }
    }

    public void UnloadPlugins()
    {
        foreach (var plugin in _plugins)
        {
            try
            {
                plugin.Unload();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error unloading plugin {plugin.Name}: {ex.Message}");
            }
        }
        _plugins.Clear();
    }
}
