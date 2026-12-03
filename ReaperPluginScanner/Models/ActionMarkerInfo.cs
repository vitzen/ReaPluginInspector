namespace ReaperPluginScanner.Models;

public class ActionMarkerInfo
{
    public double Time { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Command { get; set; } = string.Empty;
    public bool IsScript => Name.StartsWith("!", System.StringComparison.OrdinalIgnoreCase);
}
