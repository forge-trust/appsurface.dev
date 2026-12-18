using System.Text;

namespace AppSurface.Site;

/// <summary>
/// The capabilities offered by the home page composer, and the server-side rendering of its default output.
/// </summary>
/// <remarks>
/// <para>
/// Package IDs, module types, and namespaces must match the published AppSurface packages exactly, because the composer
/// shows readers code they will copy. When AppSurface renames a module, update this table. The site build compiles
/// against those packages, so the module types are checked by <see cref="ModuleTypes"/> at build time.
/// </para>
/// <para>
/// <c>wwwroot/js/site.js</c> re-renders the same output in the browser from the <c>data-*</c> attributes on each
/// checkbox. Keep <see cref="RenderModule"/> and <see cref="RenderProject"/> in step with <c>renderModule</c> and
/// <c>renderProject</c> there. Without JavaScript, readers see the default selection rendered here.
/// </para>
/// </remarks>
public static class SiteCapabilities
{
    /// <summary>
    /// Gets every composer capability, in display order.
    /// </summary>
    public static IReadOnlyList<SiteCapability> All { get; } =
    [
        new("web", "Web", "Hosting, routing, static files, and the module pipeline.",
            "ForgeTrust.AppSurface.Web", Module: null, "ForgeTrust.AppSurface.Web", Required: true, OnByDefault: true),
        new("razorwire", "RazorWire", "Update part of a server-rendered page after a form post. Export the site to static files.",
            "ForgeTrust.RazorWire", "RazorWireWebModule", "ForgeTrust.RazorWire", OnByDefault: true),
        new("docs", "Docs", "Markdown guides and C# API reference harvested from your repository.",
            "ForgeTrust.AppSurface.Docs", "AppSurfaceDocsWebModule", "ForgeTrust.AppSurface.Docs", OnByDefault: true),
        new("config", "Config", "Strongly typed configuration that modules read without scattering lookups.",
            "ForgeTrust.AppSurface.Config", "AppSurfaceConfigModule", "ForgeTrust.AppSurface.Config"),
        new("caching", "Caching", "Consistent memoization and cache policies over Microsoft.Extensions.Caching.Memory.",
            "ForgeTrust.AppSurface.Caching", "AppSurfaceCachingModule", "ForgeTrust.AppSurface.Caching"),
        new("auth", "Auth", "Keep your ASP.NET Core authorization policies. Modules get one shared request auth context.",
            "ForgeTrust.AppSurface.Auth.AspNetCore", "AppSurfaceAspNetCoreAuthModule", "ForgeTrust.AppSurface.Auth.AspNetCore"),
        new("observability", "Observability", "OpenTelemetry logs, traces, and metrics sent to Aspire or any OTLP collector.",
            "ForgeTrust.AppSurface.Observability", "AppSurfaceObservabilityModule", "ForgeTrust.AppSurface.Observability", PreviewOnly: true),
        new("durable", "Durable", "Background jobs stored in PostgreSQL, with saved results you can inspect.",
            "ForgeTrust.AppSurface.Durable.PostgreSql", "AppSurfaceDurablePostgreSqlModule", "ForgeTrust.AppSurface.Durable.PostgreSql", PreviewOnly: true),
        new("flow", "Flow", "Typed, long-running processes that can wait for an approval.",
            "ForgeTrust.AppSurface.Flow", "AppSurfaceFlowModule", "ForgeTrust.AppSurface.Flow"),
    ];

    /// <summary>
    /// Gets the module types the composer names that this site can reference, proving their names compile.
    /// </summary>
    /// <remarks>
    /// Only modules from packages this site already references are listed. Adding a package reference just for this check
    /// would make the canary build pull in packages the site does not use.
    /// </remarks>
    public static IReadOnlyList<Type> ModuleTypes { get; } =
    [
        typeof(ForgeTrust.RazorWire.RazorWireWebModule),
        typeof(ForgeTrust.AppSurface.Docs.AppSurfaceDocsWebModule),
        typeof(ForgeTrust.AppSurface.Caching.AppSurfaceCachingModule),
    ];

    /// <summary>
    /// Renders the root module file for a selection.
    /// </summary>
    /// <param name="selected">The selected capabilities, in display order.</param>
    /// <returns>Plain C# source text.</returns>
    public static string RenderModule(IEnumerable<SiteCapability> selected)
    {
        var picks = selected.ToArray();
        var usings = picks.Select(c => c.Namespace)
            .Append("ForgeTrust.AppSurface.Core")
            .Append("ForgeTrust.AppSurface.Web")
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);

        var source = new StringBuilder();
        foreach (var ns in usings)
        {
            source.Append("using ").Append(ns).Append(";\n");
        }

        source.Append("\nawait WebApp<AppModule>.RunAsync(args);\n\n");
        source.Append("public sealed class AppModule : IAppSurfaceWebModule\n{\n");
        source.Append("    public void RegisterDependentModules(\n        ModuleDependencyBuilder builder)\n    {\n");
        var modules = picks.Where(c => c.Module is not null).ToArray();
        if (modules.Length == 0)
        {
            source.Append("        // Add modules here as you adopt capabilities.\n");
        }

        foreach (var cap in modules)
        {
            source.Append("        builder.AddModule<").Append(cap.Module).Append(">();\n");
        }

        source.Append("    }\n\n");
        source.Append("    public void ConfigureServices(\n        StartupContext context, IServiceCollection services) { }\n\n");
        source.Append("    public void ConfigureHostBeforeServices(\n        StartupContext context, IHostBuilder builder) { }\n\n");
        source.Append("    public void ConfigureHostAfterServices(\n        StartupContext context, IHostBuilder builder) { }\n");
        source.Append("}\n");
        return source.ToString();
    }

    /// <summary>
    /// Renders the project file for a selection.
    /// </summary>
    /// <param name="selected">The selected capabilities, in display order.</param>
    /// <returns>Plain MSBuild XML text.</returns>
    public static string RenderProject(IEnumerable<SiteCapability> selected)
    {
        var source = new StringBuilder();
        source.Append("<Project Sdk=\"Microsoft.NET.Sdk.Web\">\n");
        source.Append("  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n  </PropertyGroup>\n");
        source.Append("  <ItemGroup>\n");
        foreach (var cap in selected)
        {
            source.Append("    <PackageReference Include=\"").Append(cap.Package).Append("\" />\n");
        }

        source.Append("  </ItemGroup>\n</Project>\n");
        return source.ToString();
    }

    /// <summary>
    /// Summarizes a selection for the composer status line.
    /// </summary>
    /// <param name="selected">The selected capabilities.</param>
    /// <returns>A short human-readable summary.</returns>
    public static string Summary(IEnumerable<SiteCapability> selected)
    {
        var picks = selected.ToArray();
        var previews = picks.Count(c => c.PreviewOnly);
        var text = $"{picks.Length} {(picks.Length == 1 ? "package" : "packages")} · one module";
        return previews == 0 ? text : $"{text} · {previews} in preview";
    }
}

/// <summary>
/// One capability a reader can toggle in the home page composer.
/// </summary>
/// <param name="Key">Stable identifier used in markup.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">One-sentence description of what the capability gives an app.</param>
/// <param name="Package">The NuGet package ID.</param>
/// <param name="Module">The module type to add, or <see langword="null"/> when the root module covers it.</param>
/// <param name="Namespace">The namespace that declares <paramref name="Module"/>.</param>
/// <param name="Required">Whether the capability is always on.</param>
/// <param name="OnByDefault">Whether the capability starts selected.</param>
/// <param name="PreviewOnly">Whether the package has no stable release yet.</param>
public sealed record SiteCapability(
    string Key,
    string Name,
    string Description,
    string Package,
    string? Module,
    string Namespace,
    bool Required = false,
    bool OnByDefault = false,
    bool PreviewOnly = false);
