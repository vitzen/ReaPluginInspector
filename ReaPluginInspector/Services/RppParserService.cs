using System.Text;
using ReaPluginInspector.Models;
using ReaPluginInspector.Services.Interfaces;

namespace ReaPluginInspector.Services;

public sealed class RppParserService : IRppParserService
{
    private static readonly HashSet<string> PluginTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "VST", "VST3", "AU", "CLAP", "JS"
    };

    private static readonly HashSet<string> ChainTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "MASTERFXCHAIN", "FXCHAIN", "FXCHAIN_REC", "TAKEFX"
    };

    public ProjectScanResult Parse(string projectPath, ScanMode mode)
    {
        var result = new ProjectScanResult
        {
            ProjectPath = projectPath,
            ProjectName = System.IO.Path.GetFileNameWithoutExtension(projectPath),
            ProjectDirectory = System.IO.Path.GetDirectoryName(projectPath) ?? string.Empty,
            Mode = mode
        };

        var stack = new Stack<string>();
        string? currentTrackName = null;
        string? currentItemName = null;
        string? currentChain = null;

        using var reader = new System.IO.StreamReader(projectPath);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0) continue;

            // Closing tag >
            if (trimmed == ">")
            {
                if (stack.Count > 0)
                {
                    var tag = stack.Pop();
                    if (tag.Equals("TRACK", System.StringComparison.OrdinalIgnoreCase))
                        currentTrackName = null;
                    if (tag.Equals("ITEM", System.StringComparison.OrdinalIgnoreCase))
                        currentItemName = null;
                    if (ChainTags.Contains(tag))
                        currentChain = null;
                }
                continue;
            }

            // Multiline opening tag: <TAGNAME ...
            if (trimmed.StartsWith("<") && !trimmed.EndsWith(">"))
            {
                var tagName = GetTagName(trimmed);
                if (tagName != null)
                {
                    stack.Push(tagName);

                    if (tagName.Equals("MASTERFXCHAIN", System.StringComparison.OrdinalIgnoreCase))
                        currentChain = "Master FX";
                    else if (tagName.Equals("FXCHAIN", System.StringComparison.OrdinalIgnoreCase))
                        currentChain = "Track FX";
                    else if (tagName.Equals("FXCHAIN_REC", System.StringComparison.OrdinalIgnoreCase))
                        currentChain = "Input FX";
                    else if (tagName.Equals("TAKEFX", System.StringComparison.OrdinalIgnoreCase))
                        currentChain = "Take FX";

                    var pluginType = GetPluginType(tagName);
                    if (pluginType != null)
                    {
                        var name = GetQuotedString(trimmed);
                        if (name != null)
                            AddPlugin(result, mode, pluginType, name, name, currentChain, currentTrackName, currentItemName);
                        else
                        {
                            // For unquoted paths like "JS loser/TimeDelayer """, extract unquoted path
                            // trimmed starts with "<JS ..." so skip both '<' and tagName
                            var afterTag = trimmed.Substring(1 + tagName.Length).Trim();
                            var spaceIndex = afterTag.IndexOf(' ');
                            var unquotedPath = spaceIndex >= 0 ? afterTag.Substring(0, spaceIndex).Trim() : afterTag.Trim();
                            if (!string.IsNullOrEmpty(unquotedPath))
                                AddPlugin(result, mode, pluginType, unquotedPath, unquotedPath, currentChain, currentTrackName, currentItemName);
                        }
                    }
                }
                continue;
            }

            // Single-line tag: <TAG ...>
            if (trimmed.StartsWith("<") && trimmed.EndsWith(">"))
            {
                var inner = trimmed.AsSpan(1, trimmed.Length - 2).Trim().ToString();
                var firstWord = GetFirstWord(inner);

                if (ChainTags.Contains(firstWord))
                {
                    stack.Push(firstWord);
                    currentChain = firstWord switch
                    {
                        "MASTERFXCHAIN" => "Master FX",
                        "FXCHAIN" => "Track FX",
                        "FXCHAIN_REC" => "Input FX",
                        "TAKEFX" => "Take FX",
                        _ => currentChain
                    };
                    continue;
                }

                var pluginType = GetPluginType(firstWord);
                if (pluginType != null)
                {
                    var name = GetQuotedString(inner);
                    if (name != null)
                        AddPlugin(result, mode, pluginType, name, name, currentChain, currentTrackName, currentItemName);
                    else
                    {
                        // For JS tags without quotes like "JS loser/TimeDelayer """, extract unquoted path
                        var rest = inner.Substring(firstWord.Length).Trim();
                        var spaceIndex = rest.IndexOf(' ');
                        var unquotedPath = spaceIndex >= 0 ? rest.Substring(0, spaceIndex).Trim() : rest.Trim();
                        if (!string.IsNullOrEmpty(unquotedPath))
                            AddPlugin(result, mode, pluginType, unquotedPath, unquotedPath, currentChain, currentTrackName, currentItemName);
                    }
                    continue;
                }

                // NAME inside TRACK
                if (firstWord.Equals("NAME", System.StringComparison.OrdinalIgnoreCase) &&
                    stack.Contains("TRACK") && currentTrackName == null)
                {
                    currentTrackName = GetQuotedString(inner);
                    continue;
                }

                continue;
            }

            // Regular line inside block: NAME "..." or Base64 data (skip)
            if (stack.Contains("TRACK") && currentTrackName == null &&
                trimmed.StartsWith("NAME ", System.StringComparison.OrdinalIgnoreCase))
            {
                currentTrackName = GetQuotedString(trimmed[5..].Trim());
                continue;
            }

            // Action markers: MARKER ... "!_..."
            if (trimmed.StartsWith("MARKER ", System.StringComparison.OrdinalIgnoreCase) &&
                mode == ScanMode.AllPlugins)
            {
                var marker = ParseActionMarker(trimmed);
                if (marker != null)
                    result.ActionMarkers.Add(marker);
            }
        }

        return result;
    }

    public IEnumerable<string> GetSupportedExtensions() => new[] { ".rpp", ".rpp-bak" };

    private static string? GetTagName(string line)
    {
        var span = line.AsSpan();
        var i = 1;
        while (i < span.Length && char.IsWhiteSpace(span[i])) i++;
        var start = i;
        while (i < span.Length && !char.IsWhiteSpace(span[i]) && span[i] != '>' && span[i] != '"') i++;
        if (start == i) return null;
        return span[start..i].ToString();
    }

    private static string? GetFirstWord(string s)
    {
        var i = 0;
        while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        var start = i;
        while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] != '"') i++;
        if (start == i) return null;
        return s[start..i];
    }

    private static string? GetPluginType(string? tagName)
    {
        if (tagName == null) return null;
        return PluginTypes.Contains(tagName) ? tagName.ToUpperInvariant() : null;
    }

    private static bool IsChainTag(string tag) => ChainTags.Contains(tag);

    private static string? GetQuotedString(string s)
    {
        var start = s.IndexOf('"');
        if (start < 0) return null;
        var sb = new StringBuilder();
        var i = start + 1;
        while (i < s.Length)
        {
            if (s[i] == '\\' && i + 1 < s.Length)
            {
                sb.Append(s[i + 1]);
                i += 2;
                continue;
            }
            if (s[i] == '"') break;
            sb.Append(s[i]);
            i++;
        }
        return sb.Length > 0 ? sb.ToString() : null;
    }

    private static ActionMarkerInfo? ParseActionMarker(string line)
    {
        var marker = new ActionMarkerInfo();
        var quoted = GetQuotedString(line);
        if (quoted == null) return null;
        marker.Name = quoted;

        var parts = line.Split(' ');
        if (parts.Length >= 2 && double.TryParse(parts[1], System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var time))
            marker.Time = time;

        marker.Command = quoted;
        return marker;
    }

    private static void AddPlugin(ProjectScanResult result, ScanMode mode, string pluginType,
        string name, string path, string? chain, string? trackName, string? itemName)
    {
        bool isJs = pluginType.Equals("JSFX", StringComparison.OrdinalIgnoreCase) ||
                    pluginType.Equals("JS", StringComparison.OrdinalIgnoreCase);

        if (isJs && mode == ScanMode.OnlyJsPlugins)
        {
            AddJsPlugin(result, name, path, chain, trackName, itemName);
            return;
        }

        if (!isJs && mode == ScanMode.AllPlugins)
        {
            AddMainPlugin(result, pluginType, name, path, chain, trackName, itemName);
        }

        if (isJs && mode == ScanMode.AllPlugins)
        {
            AddJsPlugin(result, name, path, chain, trackName, itemName);
        }
    }

    private static void AddMainPlugin(ProjectScanResult result, string type, string name, string path,
        string? chain, string? trackName, string? itemName)
    {
        var trackLabel = BuildTrackLabel(chain, trackName, itemName);
        var existing = result.MainPlugins.FirstOrDefault(p =>
            p.Name.Equals(name, StringComparison.OrdinalIgnoreCase) &&
            p.Type.Equals(type, StringComparison.OrdinalIgnoreCase));

        if (existing == null)
        {
            var info = new PluginUsageInfo
            {
                Name = name,
                Type = type,
                Path = path,
                Count = 1
            };
            info.Tracks.Add(trackLabel);
            result.MainPlugins.Add(info);
        }
        else
        {
            existing.Count++;
            if (!existing.Tracks.Contains(trackLabel))
                existing.Tracks.Add(trackLabel);
        }
    }

    private static void AddJsPlugin(ProjectScanResult result, string name, string path,
        string? chain, string? trackName, string? itemName)
    {
        var trackLabel = BuildTrackLabel(chain, trackName, itemName);
        var existing = result.JsPlugins.FirstOrDefault(p =>
            p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        if (existing == null)
        {
            var info = new PluginUsageInfo
            {
                Name = name,
                Type = "JSFX",
                Path = path,
                Count = 1
            };
            info.Tracks.Add(trackLabel);
            result.JsPlugins.Add(info);
        }
        else
        {
            existing.Count++;
            if (!existing.Tracks.Contains(trackLabel))
                existing.Tracks.Add(trackLabel);
        }
    }

    private static string BuildTrackLabel(string? chain, string? trackName, string? itemName)
    {
        if (chain == null) return "Unknown";
        if (chain.Equals("Master FX", StringComparison.OrdinalIgnoreCase))
            return "Master FX";
        if (chain.Equals("Track FX", StringComparison.OrdinalIgnoreCase))
            return trackName != null ? $"{trackName} - Track FX" : "Track FX";
        if (chain.Equals("Input FX", StringComparison.OrdinalIgnoreCase))
            return trackName != null ? $"{trackName} - Input FX" : "Input FX";
        if (chain.Equals("Take FX", StringComparison.OrdinalIgnoreCase))
        {
            var itemPart = itemName != null ? $"Item '{itemName}'" : "Item";
            return trackName != null ? $"{trackName} / {itemPart} - Take FX" : $"{itemPart} - Take FX";
        }
        return chain;
    }
}
