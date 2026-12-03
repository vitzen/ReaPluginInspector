using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ReaPluginInspector.Models;
using ReaPluginInspector.Services.Interfaces;
using System.Runtime.InteropServices;

namespace ReaPluginInspector.Services;

public sealed class ReaPackResolverService : IReaPackResolverService
{
    private readonly Dictionary<string, ReaPackRepoInfo> _reposBySource = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ReaPackRepoInfo> _reposByRoot = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ReaPackRepoInfo> _reposByFileName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ReaPackRepoInfo> _reposByFileNameNoExt = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ReaPackRepoInfo> _reposByName = new(StringComparer.OrdinalIgnoreCase);
    private string? _reaperResourcePath;
    private bool _initialized;

    public void Initialize(string reaperResourcePath)
    {
        if (_initialized) return;
        _initialized = true;
        _reaperResourcePath = reaperResourcePath;

        var reaperPackDir = System.IO.Path.Combine(reaperResourcePath, "ReaPack");
        var iniPath = System.IO.Path.Combine(reaperResourcePath, "reapack.ini");

        System.Console.WriteLine($"[DEBUG ReaPack] Resource path: {reaperResourcePath}");
        System.Console.WriteLine($"[DEBUG ReaPack] ReaPack dir exists: {System.IO.Directory.Exists(reaperPackDir)}");
        System.Console.WriteLine($"[DEBUG ReaPack] reapack.ini exists: {System.IO.File.Exists(iniPath)}");

        // Parsing reapack.ini
        if (System.IO.File.Exists(iniPath))
        {
            ParseReaPackIni(iniPath);
            System.Console.WriteLine($"[DEBUG ReaPack] Parsed {_reposByName.Count} repos from reapack.ini");
        }

        // Parsing XML indexes
        if (System.IO.Directory.Exists(reaperPackDir))
        {
            var xmlFiles = System.IO.Directory.GetFiles(reaperPackDir, "*.xml", System.IO.SearchOption.AllDirectories);
            System.Console.WriteLine($"[DEBUG ReaPack] Found {xmlFiles.Length} XML files in ReaPack dir");
            foreach (var xmlFile in xmlFiles)
            {
                try { ParseIndexXml(xmlFile); }
                catch { /* skip broken indexes */ }
            }
            System.Console.WriteLine($"[DEBUG ReaPack] Total repos after XML: {_reposByName.Count}");
            System.Console.WriteLine($"[DEBUG ReaPack] Sources: {_reposBySource.Count}, Roots: {_reposByRoot.Count}, FileNames: {_reposByFileName.Count}");
        }

        // Indexing physical .jsfx files in Effects and ReaPack folders
        IndexJsxFiles(reaperResourcePath);
        System.Console.WriteLine($"[DEBUG ReaPack] After JSX indexing: FileNames: {_reposByFileName.Count}, NoExt: {_reposByFileNameNoExt.Count}");
    }

    public IReadOnlyDictionary<string, ReaPackRepoInfo> GetAllRepos() => _reposByName;

    public ReaPackRepoInfo? Resolve(string jsfxPath)
    {
        if (string.IsNullOrEmpty(jsfxPath)) return null;

        var normalized = NormalizePath(jsfxPath);
        System.Console.WriteLine($"[DEBUG ReaPack.Resolve] Trying: {normalized}");

        // Level 1: exact match of relative path from <source>
        if (_reposBySource.TryGetValue(normalized, out var repo))
        {
            System.Console.WriteLine($"[DEBUG ReaPack.Resolve] Level 1 match (exact path): {repo.Name}");
            return repo;
        }

        // Level 2: match first path segment (plugin folder) to repository name
        // Example: "Tukan/LA-2KAN S2 (Tukan)" → "Tukan" → repository "Tukan"
        var firstSlash = normalized.IndexOf('/');
        if (firstSlash > 0)
        {
            var rootFolder = normalized.Substring(0, firstSlash + 1);
            if (_reposByName.TryGetValue(rootFolder.TrimEnd('/'), out var repoByRootName))
            {
                System.Console.WriteLine($"[DEBUG ReaPack.Resolve] Level 2 match (root folder name {rootFolder}): {repoByRootName.Name}");
                return repoByRootName;
            }
        }

        // Level 2 (old): match by repository root folder (e.g., "Saike Tools/")
        var root = GetRootFolder(normalized);
        if (root != null && _reposByRoot.TryGetValue(root, out var repoByRoot))
        {
            System.Console.WriteLine($"[DEBUG ReaPack.Resolve] Level 2b match (root folder {root}): {repoByRoot.Name}");
            return repoByRoot;
        }

        // Level 3: match by filename
        var fileName = System.IO.Path.GetFileName(normalized);
        if (fileName != null && _reposByFileName.TryGetValue(fileName, out var repoByFile))
        {
            System.Console.WriteLine($"[DEBUG ReaPack.Resolve] Level 3 match (filename {fileName}): {repoByFile.Name}");
            return repoByFile;
        }

        // Level 3b: match by filename without extension
        var fileNameNoExt = System.IO.Path.GetFileNameWithoutExtension(normalized);
        if (fileNameNoExt != null && _reposByFileNameNoExt.TryGetValue(fileNameNoExt, out var repoByFileNoExt))
        {
            System.Console.WriteLine($"[DEBUG ReaPack.Resolve] Level 3b match (filename no ext {fileNameNoExt}): {repoByFileNoExt.Name}");
            return repoByFileNoExt;
        }

        // Level 4: read URL from .jsfx file header (as in Lua script extract_url_from_file)
        var physicalPath = FindPhysicalJsxFile(normalized);
        if (physicalPath != null)
        {
            System.Console.WriteLine($"[DEBUG ReaPack.Resolve] Found physical file: {physicalPath}");
            var fallbackUrl = ExtractUrlFromFile(physicalPath);
            if (fallbackUrl != null)
            {
                System.Console.WriteLine($"[DEBUG ReaPack.Resolve] Level 4 match (file header URL): {fallbackUrl}");
                return new ReaPackRepoInfo { Name = "Specified in file", IndexUrl = fallbackUrl };
            }
            System.Console.WriteLine($"[DEBUG ReaPack.Resolve] No URL found in file header");
        }

        System.Console.WriteLine($"[DEBUG ReaPack.Resolve] No match found for: {normalized}");
        return null;
    }

    private void IndexJsxFiles(string? reaperResourcePath)
    {
        if (string.IsNullOrEmpty(reaperResourcePath)) return;

        var searchDirs = new List<string>
        {
            System.IO.Path.Combine(reaperResourcePath, "Effects"),
            System.IO.Path.Combine(reaperResourcePath, "ReaPack"),
        };

        foreach (var dir in searchDirs)
        {
            if (!System.IO.Directory.Exists(dir)) continue;
            try
            {
                foreach (var file in System.IO.Directory.GetFiles(dir, "*.jsfx", System.IO.SearchOption.AllDirectories))
                {
                    var fileName = System.IO.Path.GetFileName(file);
                    var fileNameNoExt = System.IO.Path.GetFileNameWithoutExtension(file);
                    var relativePath = NormalizePath(System.IO.Path.GetRelativePath(reaperResourcePath, file));

                    // Searching for repository for this file by paths in cache
                    ReaPackRepoInfo? foundRepo = null;
                    if (_reposBySource.TryGetValue(relativePath, out var repoBySource))
                        foundRepo = repoBySource;
                    else
                    {
                        var root = GetRootFolder(relativePath);
                        if (root != null && _reposByRoot.TryGetValue(root, out var repoByRoot))
                            foundRepo = repoByRoot;
                    }

                    if (foundRepo != null)
                    {
                        if (!_reposByFileName.ContainsKey(fileName))
                            _reposByFileName[fileName] = foundRepo;
                        if (!_reposByFileNameNoExt.ContainsKey(fileNameNoExt))
                            _reposByFileNameNoExt[fileNameNoExt] = foundRepo;
                    }
                }
            }
            catch { /* ignore indexing errors */ }
        }
    }

    private string? FindPhysicalJsxFile(string jsfxPath)
    {
        // If file exists at specified path, return it
        if (System.IO.File.Exists(jsfxPath))
            return jsfxPath;

        // If path doesn't contain extension, try adding .jsfx
        if (!jsfxPath.EndsWith(".jsfx", StringComparison.OrdinalIgnoreCase) &&
            System.IO.File.Exists(jsfxPath + ".jsfx"))
            return jsfxPath + ".jsfx";

        // If REAPER resource path exists, search in Effects folder
        if (!string.IsNullOrEmpty(_reaperResourcePath))
        {
            var effectsDir = System.IO.Path.Combine(_reaperResourcePath, "Effects");
            if (System.IO.Directory.Exists(effectsDir))
            {
                // Direct path
                var fullPath = System.IO.Path.Combine(effectsDir, jsfxPath);
                if (System.IO.File.Exists(fullPath)) return fullPath;

                // With .jsfx added
                var fullPathWithExt = System.IO.Path.Combine(effectsDir, jsfxPath + ".jsfx");
                if (System.IO.File.Exists(fullPathWithExt)) return fullPathWithExt;

                // Recursive search by filename
                var fileName = System.IO.Path.GetFileName(jsfxPath);
                if (fileName != null)
                {
                    foreach (var file in System.IO.Directory.GetFiles(effectsDir, fileName, System.IO.SearchOption.AllDirectories))
                        return file;
                    // With .jsfx extension
                    foreach (var file in System.IO.Directory.GetFiles(effectsDir, fileName + ".jsfx", System.IO.SearchOption.AllDirectories))
                        return file;
                }
            }
        }

        return null;
    }

    private static string? ExtractUrlFromFile(string filePath)
    {
        try
        {
            if (!System.IO.File.Exists(filePath)) return null;
            var linesRead = 0;
            foreach (var line in System.IO.File.ReadLines(filePath))
            {
                linesRead++;
                if (linesRead > 60) break;
                var match = Regex.Match(line, @"(https?://[\w%.\-_~:/?#\[\]@!$&'()*+,;=]+)");
                if (match.Success)
                    return match.Value;
            }
        }
        catch { /* ignore read errors */ }
        return null;
    }

    public IEnumerable<ReaPackRepoInfo> ResolveAll(IEnumerable<string> jsfxPaths)
    {
        var found = new List<ReaPackRepoInfo>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in jsfxPaths)
        {
            var repo = Resolve(path);
            if (repo != null && seen.Add(repo.Name))
                found.Add(repo);
        }
        return found;
    }

    private void ParseReaPackIni(string iniPath)
    {
        foreach (var rawLine in System.IO.File.ReadAllLines(iniPath))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("[") || line.StartsWith("#") || line.StartsWith(";"))
                continue;

            // Format: Name = URL  or  Name|URL
            string? name = null;
            string? url = null;

            var eqIndex = line.IndexOf('=');
            if (eqIndex >= 0)
            {
                name = line[..eqIndex].Trim();
                url = line[(eqIndex + 1)..].Trim();
            }
            else
            {
                var pipeIndex = line.IndexOf('|');
                if (pipeIndex >= 0)
                {
                    name = line[..pipeIndex].Trim();
                    url = line[(pipeIndex + 1)..].Trim();
                }
            }

            if (name != null && url != null && Uri.IsWellFormedUriString(url, UriKind.Absolute))
                _reposByName[name] = new ReaPackRepoInfo { Name = name, IndexUrl = url };
        }
    }

    private void ParseIndexXml(string xmlPath)
    {
        var doc = XDocument.Load(xmlPath);
        var index = doc.Root;
        if (index == null) return;

        var indexName = index.Attribute("name")?.Value
                        ?? System.IO.Path.GetFileNameWithoutExtension(xmlPath);

        var repo = _reposByName.GetValueOrDefault(indexName)
                   ?? new ReaPackRepoInfo { Name = indexName, IndexUrl = string.Empty };

        // Extract repository URL from first <source> (as in Lua script)
        if (string.IsNullOrEmpty(repo.IndexUrl))
        {
            var firstSourceUrl = index.Descendants("source")
                .Select(s => s.Value?.Trim())
                .FirstOrDefault(u => !string.IsNullOrEmpty(u) && Uri.IsWellFormedUriString(u, UriKind.Absolute));
            if (firstSourceUrl != null)
                repo.IndexUrl = firstSourceUrl;
        }

        foreach (var source in index.Descendants("source"))
        {
            var sourceUrl = source.Value?.Trim();
            if (string.IsNullOrEmpty(sourceUrl) || !Uri.IsWellFormedUriString(sourceUrl, UriKind.Absolute))
                continue;

            // Extract relative path from URL (as in Lua script)
            // Example URL: https://github.com/JoepVanlier/JSFX/raw/abc123/Abyss/saike_abyss.jsfx
            // Relative path: Abyss/saike_abyss.jsfx
            var relPath = ExtractRelativePathFromUrl(sourceUrl);
            if (relPath != null)
            {
                var normalized = NormalizePath(relPath);
                repo.Sources.Add(normalized);

                if (!_reposBySource.ContainsKey(normalized))
                    _reposBySource[normalized] = repo;

                var root = GetRootFolder(normalized);
                if (root != null && !_reposByRoot.ContainsKey(root))
                    _reposByRoot[root] = repo;

                var fileName = System.IO.Path.GetFileName(normalized);
                if (fileName != null && !_reposByFileName.ContainsKey(fileName))
                    _reposByFileName[fileName] = repo;
            }
        }

        if (!_reposByName.ContainsKey(indexName))
            _reposByName[indexName] = repo;
    }

    private static string? ExtractRelativePathFromUrl(string url)
    {
        try
        {
            var uri = new Uri(url);
            var path = uri.AbsolutePath;
            if (path.StartsWith("/"))
                path = path.Substring(1);
            var parts = path.Split('/');
            // Looking for raw/ segment and take everything after it
            for (var i = 0; i < parts.Length - 1; i++)
            {
                if (parts[i].Equals("raw", StringComparison.OrdinalIgnoreCase) ||
                    parts[i].Equals("blob", StringComparison.OrdinalIgnoreCase))
                {
                    var rel = string.Join("/", parts, i + 2, parts.Length - i - 2);
                    if (!string.IsNullOrEmpty(rel))
                        return rel;
                }
            }
            // Fallback: take last 2 segments (folder/file)
            if (parts.Length >= 3)
                return string.Join("/", parts, parts.Length - 2, 2);
            return path;
        }
        catch
        {
            return null;
        }
    }

    private static string NormalizePath(string path)
    {
        return path.Replace('\\', '/').TrimEnd('/');
    }

    private static string? GetRootFolder(string normalizedPath)
    {
        var slash = normalizedPath.IndexOf('/');
        return slash > 0 ? normalizedPath[..(slash + 1)] : null;
    }
}
