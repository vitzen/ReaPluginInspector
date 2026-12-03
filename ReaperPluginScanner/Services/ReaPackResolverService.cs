using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ReaperPluginScanner.Models;
using ReaperPluginScanner.Services.Interfaces;
using System.Runtime.InteropServices;

namespace ReaperPluginScanner.Services;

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

        // Парсинг reapack.ini
        if (System.IO.File.Exists(iniPath))
            ParseReaPackIni(iniPath);

        // Парсинг XML-индексов
        if (System.IO.Directory.Exists(reaperPackDir))
        {
            foreach (var xmlFile in System.IO.Directory.GetFiles(reaperPackDir, "*.xml", System.IO.SearchOption.AllDirectories))
            {
                try { ParseIndexXml(xmlFile); }
                catch { /* пропускаем битые индексы */ }
            }
        }

        // Индексируем физические файлы .jsfx в папке Effects и ReaPack
        IndexJsxFiles(reaperResourcePath);
    }

    public IReadOnlyDictionary<string, ReaPackRepoInfo> GetAllRepos() => _reposByName;

    public ReaPackRepoInfo? Resolve(string jsfxPath)
    {
        if (string.IsNullOrEmpty(jsfxPath)) return null;

        var normalized = NormalizePath(jsfxPath);

        // Уровень 1: точное совпадение относительного пути из <source>
        if (_reposBySource.TryGetValue(normalized, out var repo))
            return repo;

        // Уровень 2: совпадение по корневой папке репозитория (например, "Saike Tools/")
        var root = GetRootFolder(normalized);
        if (root != null && _reposByRoot.TryGetValue(root, out var repoByRoot))
            return repoByRoot;

        // Уровень 3: совпадение по имени файла
        var fileName = System.IO.Path.GetFileName(normalized);
        if (fileName != null && _reposByFileName.TryGetValue(fileName, out var repoByFile))
            return repoByFile;

        // Уровень 3b: совпадение по имени файла без расширения
        var fileNameNoExt = System.IO.Path.GetFileNameWithoutExtension(normalized);
        if (fileNameNoExt != null && _reposByFileNameNoExt.TryGetValue(fileNameNoExt, out var repoByFileNoExt))
            return repoByFileNoExt;

        // Уровень 4: чтение URL из заголовка .jsfx файла (как в Lua-скрипте extract_url_from_file)
        var physicalPath = FindPhysicalJsxFile(normalized);
        if (physicalPath != null)
        {
            var fallbackUrl = ExtractUrlFromFile(physicalPath);
            if (fallbackUrl != null)
                return new ReaPackRepoInfo { Name = "Указано в файле", IndexUrl = fallbackUrl };
        }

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

                    // Ищем репозиторий для этого файла по путям в кэше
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
            catch { /* игнорируем ошибки индексации */ }
        }
    }

    private string? FindPhysicalJsxFile(string jsfxPath)
    {
        // Если файл существует по указанному пути, возвращаем его
        if (System.IO.File.Exists(jsfxPath))
            return jsfxPath;

        // Если путь не содержит расширения, попробуем добавить .jsfx
        if (!jsfxPath.EndsWith(".jsfx", StringComparison.OrdinalIgnoreCase) &&
            System.IO.File.Exists(jsfxPath + ".jsfx"))
            return jsfxPath + ".jsfx";

        // Если есть путь к ресурсам REAPER, поищем в папке Effects
        if (!string.IsNullOrEmpty(_reaperResourcePath))
        {
            var effectsDir = System.IO.Path.Combine(_reaperResourcePath, "Effects");
            if (System.IO.Directory.Exists(effectsDir))
            {
                // Прямой путь
                var fullPath = System.IO.Path.Combine(effectsDir, jsfxPath);
                if (System.IO.File.Exists(fullPath)) return fullPath;

                // С добавлением .jsfx
                var fullPathWithExt = System.IO.Path.Combine(effectsDir, jsfxPath + ".jsfx");
                if (System.IO.File.Exists(fullPathWithExt)) return fullPathWithExt;

                // Рекурсивный поиск по имени файла
                var fileName = System.IO.Path.GetFileName(jsfxPath);
                if (fileName != null)
                {
                    foreach (var file in System.IO.Directory.GetFiles(effectsDir, fileName, System.IO.SearchOption.AllDirectories))
                        return file;
                    // С расширением .jsfx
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
        catch { /* игнорируем ошибки чтения */ }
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

            // Формат: Name = URL  или  Name|URL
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

        foreach (var source in index.Elements("source"))
        {
            var sourceName = source.Attribute("name")?.Value;
            if (sourceName == null) continue;

            var normalized = NormalizePath(sourceName);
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

        if (!_reposByName.ContainsKey(indexName))
            _reposByName[indexName] = repo;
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
