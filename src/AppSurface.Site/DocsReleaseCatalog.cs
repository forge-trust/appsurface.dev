using System.Text.Json;
using Microsoft.Extensions.Options;
using ForgeTrust.AppSurface.Docs;

namespace AppSurface.Site;

/// <summary>
/// Reads the AppSurface Docs version catalog so marketing pages can name the release that <c>/docs</c> serves.
/// </summary>
/// <remarks>
/// This is a read-only projection of the same <c>versions.json</c> the Docs module mounts. It does not validate
/// release manifests; the Docs module owns that and refuses unhealthy trees regardless of what this class reports.
/// A missing or unreadable catalog yields an empty list so local runs without hydrated releases still render.
/// </remarks>
public sealed class DocsReleaseCatalog
{
    private readonly Lazy<IReadOnlyList<DocsRelease>> releases;

    /// <summary>
    /// Initializes a new instance of the <see cref="DocsReleaseCatalog"/> class.
    /// </summary>
    /// <param name="options">The configured AppSurface Docs options, read for <c>Versioning:CatalogPath</c>.</param>
    /// <param name="environment">The host environment used to resolve a relative catalog path.</param>
    public DocsReleaseCatalog(IOptions<AppSurfaceDocsOptions> options, IHostEnvironment environment)
    {
        releases = new Lazy<IReadOnlyList<DocsRelease>>(
            () => Load(options.Value.Versioning?.CatalogPath, environment.ContentRootPath));
    }

    /// <summary>
    /// Gets the cataloged releases, newest first.
    /// </summary>
    public IReadOnlyList<DocsRelease> Releases => releases.Value;

    /// <summary>
    /// Gets the release that <c>/docs</c> serves, or <see langword="null"/> when none is recommended.
    /// </summary>
    public DocsRelease? Recommended => Releases.FirstOrDefault(release => release.IsRecommended);

    private static IReadOnlyList<DocsRelease> Load(string? catalogPath, string contentRoot)
    {
        if (string.IsNullOrWhiteSpace(catalogPath))
        {
            return [];
        }

        var fullPath = Path.IsPathRooted(catalogPath) ? catalogPath : Path.GetFullPath(catalogPath, contentRoot);
        if (!File.Exists(fullPath))
        {
            return [];
        }

        using var document = JsonDocument.Parse(File.ReadAllBytes(fullPath));
        var root = document.RootElement;
        var recommended = root.TryGetProperty("recommendedVersion", out var rec) && rec.ValueKind == JsonValueKind.String
            ? rec.GetString()
            : null;

        return root.GetProperty("versions")
            .EnumerateArray()
            .Select(version => version.GetProperty("version").GetString())
            .OfType<string>()
            .Select(version => new DocsRelease(
                version,
                version.Contains('-', StringComparison.Ordinal),
                string.Equals(version, recommended, StringComparison.Ordinal)))
            .ToArray();
    }
}

/// <summary>
/// One cataloged docs release.
/// </summary>
/// <param name="Version">The exact semantic version, which is also the <c>/docs/v/{version}</c> route segment.</param>
/// <param name="IsPrerelease">Whether the version carries a prerelease label.</param>
/// <param name="IsRecommended">Whether <c>/docs</c> serves this release.</param>
public sealed record DocsRelease(string Version, bool IsPrerelease, bool IsRecommended);
