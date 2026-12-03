using System.Collections.ObjectModel;

namespace ReaPluginInspector.Models;

public enum PluginType
{
    VST,
    VST3,
    AU,
    CLAP,
    JSFX
}

public class PluginUsageInfo
{
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public int Count { get; set; }
    public ObservableCollection<string> Tracks { get; } = new();
    public bool IsJs => Type.Equals("JSFX", System.StringComparison.OrdinalIgnoreCase);
    public string TracksJoined => string.Join("\n", Tracks);
}
