using System.Collections.Generic;

namespace ReaperPluginScanner.Models;

public class ReaPackRepoInfo
{
    public string Name { get; set; } = string.Empty;
    public string IndexUrl { get; set; } = string.Empty;
    public ICollection<string> Sources { get; } = new List<string>();
}
