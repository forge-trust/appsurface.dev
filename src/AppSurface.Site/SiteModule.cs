using ForgeTrust.AppSurface.Core;
using ForgeTrust.AppSurface.Docs;
using ForgeTrust.AppSurface.Web;
using Microsoft.AspNetCore.Routing;

namespace AppSurface.Site;

/// <summary>
/// Root module for appsurface.dev: application-owned marketing pages plus the packaged AppSurface Docs module.
/// </summary>
/// <remarks>
/// <para>
/// The site consumes only public NuGet packages, so every build is also a canary for the pinned AppSurface release.
/// AppSurface Docs runs with versioning on: <c>/docs</c> serves the newest stable release archive,
/// <c>/docs/v/{version}</c> serves exact releases, and <c>/docs/next</c> harvests a checkout of AppSurface
/// <c>main</c> named by <c>AppSurfaceDocs:Source:RepositoryRoot</c>.
/// </para>
/// <para>
/// Harvest policy (include globs, exclusions) is owned by the AppSurface repository. When
/// <c>Site:DocsHarvestSettingsPath</c> points at a JSON file, its <c>AppSurfaceDocs:Harvest</c> section is layered beneath
/// this site's own configuration. Point it at the AppSurface repository's root <c>appsettings.json</c>: that is the file
/// <c>appsurface docs export</c> loads, because it uses the repository as the host content root. Do not use the
/// standalone project's <c>appsettings.json</c>; its narrower include globs leave links to unharvested Markdown in
/// <c>/docs/next</c>, and the static export then fails with <c>RWEXPORT004</c>.
/// </para>
/// </remarks>
public sealed class SiteModule : IAppSurfaceWebModule
{
    /// <inheritdoc />
    public bool IncludeAsApplicationPart => true;

    /// <inheritdoc />
    public void ConfigureServices(StartupContext context, IServiceCollection services)
    {
        services.AddSingleton<DocsReleaseCatalog>();
    }

    /// <inheritdoc />
    public void RegisterDependentModules(ModuleDependencyBuilder builder)
    {
        builder.AddModule<AppSurfaceDocsWebModule>();
    }

    /// <inheritdoc />
    public void ConfigureHostBeforeServices(StartupContext context, IHostBuilder builder)
    {
        builder.ConfigureAppConfiguration(
            (_, configuration) =>
            {
                var harvestSettingsPath = configuration.Build()["Site:DocsHarvestSettingsPath"];
                if (string.IsNullOrWhiteSpace(harvestSettingsPath))
                {
                    return;
                }

                var fullPath = Path.GetFullPath(harvestSettingsPath);
                if (!File.Exists(fullPath))
                {
                    throw new FileNotFoundException(
                        "Site:DocsHarvestSettingsPath does not name an existing JSON file.",
                        fullPath);
                }

                // Insert first so this site's appsettings, environment variables, and arguments still win.
                var harvestSettings = new ConfigurationBuilder().AddJsonFile(fullPath, optional: false).Build();
                var docsOnly = harvestSettings.GetSection("AppSurfaceDocs:Harvest")
                    .AsEnumerable(makePathsRelative: false)
                    .Where(pair => pair.Value is not null);
                configuration.Sources.Insert(
                    0,
                    new Microsoft.Extensions.Configuration.Memory.MemoryConfigurationSource
                    {
                        InitialData = docsOnly
                    });
            });
    }

    /// <inheritdoc />
    public void ConfigureHostAfterServices(StartupContext context, IHostBuilder builder)
    {
    }

    /// <inheritdoc />
    public void ConfigureWebApplication(StartupContext context, IApplicationBuilder app)
    {
    }

    /// <inheritdoc />
    public void ConfigureEndpoints(StartupContext context, IEndpointRouteBuilder endpoints)
    {
        endpoints.MapControllers();
    }
}
