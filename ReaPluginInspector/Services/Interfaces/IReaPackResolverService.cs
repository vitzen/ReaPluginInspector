using System.Collections.Generic;
using ReaPluginInspector.Models;

namespace ReaPluginInspector.Services.Interfaces;

public interface IReaPackResolverService
{
    void Initialize(string reaperResourcePath);
    IReadOnlyDictionary<string, ReaPackRepoInfo> GetAllRepos();
    ReaPackRepoInfo? Resolve(string jsfxPath);
    IEnumerable<ReaPackRepoInfo> ResolveAll(IEnumerable<string> jsfxPaths);
}
