using BasisPM.Core.Models;

namespace BasisPM.Core.Services;

public sealed class DependencyResolver
{
    public DependencyResolver(CatalogService catalogService)
    {
        ArgumentNullException.ThrowIfNull(catalogService);
    }

    public ResolutionResult Resolve(Catalog catalog, IEnumerable<(string Name, string Range)> requested)
    {
        var resolved = new Dictionary<string, CatalogPackageVersion>(StringComparer.Ordinal);
        var constraints = new Dictionary<string, List<(SemVerRange Range, string Spec, string Origin)>>(StringComparer.Ordinal);
        var missing = new List<string>();
        var conflicts = new List<string>();

        var queue = new Queue<(string Name, string Range, string Origin)>();
        foreach (var r in requested) queue.Enqueue((r.Name, r.Range, "(requested)"));

        while (queue.Count > 0)
        {
            var (name, rangeSpec, origin) = queue.Dequeue();
            SemVerRange range;
            try { range = SemVerRange.Parse(rangeSpec); }
            catch { conflicts.Add($"{name}: invalid range \"{rangeSpec}\" from {origin}"); continue; }

            if (!constraints.TryGetValue(name, out var packageConstraints))
                constraints[name] = packageConstraints = new List<(SemVerRange Range, string Spec, string Origin)>();
            packageConstraints.Add((range, rangeSpec, origin));

            var best = FindBestSatisfyingAll(catalog, name, packageConstraints.Select(c => c.Range));
            if (best is null)
            {
                var packageExists = catalog.Packages.ContainsKey(name);
                if (packageExists && packageConstraints.Count > 1)
                {
                    conflicts.Add($"{name}: no catalog version satisfies {Describe(packageConstraints)}");
                    continue;
                }

                missing.Add($"{name} {rangeSpec} (from {origin})");
                continue;
            }

            if (resolved.TryGetValue(name, out var existing) && string.Equals(existing.Version, best.Version, StringComparison.Ordinal))
                continue;

            resolved[name] = best;
            if (best.Dependencies is null) continue;
            foreach (var (depName, depRange) in best.Dependencies)
                queue.Enqueue((depName, depRange, $"{name}@{best.Version}"));
        }

        return new ResolutionResult(resolved, missing, conflicts);
    }

    private static CatalogPackageVersion? FindBestSatisfyingAll(Catalog catalog, string name, IEnumerable<SemVerRange> ranges)
    {
        if (!catalog.Packages.TryGetValue(name, out var package)) return null;
        var constraints = ranges.ToList();
        return package.Versions
            .Where(kv => SemVer.TryParse(kv.Key, out _))
            .Select(kv => (Version: SemVer.Parse(kv.Key), Entry: kv.Value))
            .Where(candidate => constraints.All(range => range.Satisfies(candidate.Version)))
            .OrderByDescending(candidate => candidate.Version)
            .Select(candidate => candidate.Entry)
            .FirstOrDefault();
    }

    private static string Describe(IEnumerable<(SemVerRange Range, string Spec, string Origin)> constraints) =>
        string.Join(", ", constraints.Select(c => $"{c.Spec} from {c.Origin}"));
}

public sealed record ResolutionResult(
    IReadOnlyDictionary<string, CatalogPackageVersion> Resolved,
    IReadOnlyList<string> Missing,
    IReadOnlyList<string> Conflicts)
{
    public bool Ok => Missing.Count == 0 && Conflicts.Count == 0;
}
