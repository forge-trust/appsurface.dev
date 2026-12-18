using Microsoft.AspNetCore.Mvc;

namespace AppSurface.Site.Controllers;

/// <summary>
/// Serves the appsurface.dev marketing pages. Documentation routes belong to the AppSurface Docs module.
/// </summary>
public sealed class HomeController(DocsReleaseCatalog catalog) : Controller
{
    /// <summary>
    /// Renders the home page.
    /// </summary>
    [HttpGet("/")]
    public IActionResult Index() => View(catalog);
}
