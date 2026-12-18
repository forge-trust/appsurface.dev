# appsurface.dev

The public home of [AppSurface](https://github.com/forge-trust/AppSurface): a marketing home page plus hosted,
versioned AppSurface documentation. It is an ordinary AppSurface Web app that consumes only public NuGet packages,
then exports to static files for GitHub Pages. Every build is also a canary for the pinned AppSurface release.

## What it serves

| Route | Source |
| --- | --- |
| `/` | This app's own Razor view (`src/AppSurface.Site/Views/Home/Index.cshtml`) |
| `/docs` | The newest **stable** AppSurface release's docs archive |
| `/docs/v/{version}` | Each published release's exact, checksum-pinned docs archive |
| `/docs/versions` | The version archive |
| `/docs/next` | AppSurface `main`, harvested live at build time and labeled unreleased |

Release archives are the `appsurface-docs-v{version}.tar.gz` assets on
[AppSurface GitHub releases](https://github.com/forge-trust/AppSurface/releases).
[`eng/hydrate-release-docs.sh`](eng/hydrate-release-docs.sh) downloads them, rejects unsafe archive entries, and
writes the `versions.json` catalog. The `AppSurfaceDocsWebModule` package verifies each archive against its catalog
pin before mounting it. A prerelease never becomes `/docs`; it stays reachable at `/docs/v/{version}`.

## Run locally

Prerequisites: the .NET SDK pinned in [`global.json`](global.json), and `gh` signed in (for downloading archives).

```bash
dotnet tool restore
```

```bash
eng/hydrate-release-docs.sh artifacts/docs-releases
```

```bash
git clone https://github.com/forge-trust/AppSurface ../AppSurface
```

```bash
AppSurfaceDocs__Source__RepositoryRoot=$PWD/../AppSurface \
Site__DocsHarvestSettingsPath=$PWD/../AppSurface/appsettings.json \
dotnet run --project src/AppSurface.Site --urls http://127.0.0.1:5311
```

`appsettings.json` points the catalog at `artifacts/docs-releases/versions.json`, relative to the project, which works
for `dotnet run`. `appsurface export` publishes the app into `bin/razorwire-export`, so set
`AppSurfaceDocs__Versioning__CatalogPath` to an absolute path when exporting.

## Export

```bash
AppSurfaceDocs__Versioning__CatalogPath=$PWD/artifacts/docs-releases/versions.json \
AppSurfaceDocs__Source__RepositoryRoot=$PWD/../AppSurface \
Site__DocsHarvestSettingsPath=$PWD/../AppSurface/appsettings.json \
dotnet tool run appsurface -- export \
  --project src/AppSurface.Site/AppSurface.Site.csproj \
  --output dist \
  --seeds deploy/seeds.txt \
  --publish-root-extras deploy/publish-root-extras.yml \
  --public-origin https://appsurface.dev
```

[`.github/workflows/site.yml`](.github/workflows/site.yml) runs the same steps in CI and deploys `main` to Pages. It
also runs daily, so `/docs/next` follows AppSurface `main` and new release archives appear without a commit here.

## Pitfalls

- **Harvest policy for `/docs/next`.** Use the AppSurface repository's root `appsettings.json`, which is what
  `appsurface docs export` loads. The standalone docs project's `appsettings.json` has narrower include globs, so
  links to Markdown it skips stay unresolved and the export fails with `RWEXPORT004`.
- **Pass settings as environment variables, not `--app-args`.** The CLI reads `--app-args --Some:Key=value` values
  that start with `--` as its own options and rejects them.
- **Older docs archives need a recent Docs package.** Archives from 0.1.0 and 0.2.0-preview.11 link `/docs.html` and
  `/css/site.gen.css` at the site root. AppSurface Docs rebases those into each mounted version starting with the
  release after 0.2.0-preview.15. With 0.2.0-preview.15 or earlier, the export fails with `RWEXPORT003` and
  `RWEXPORT004` on every mounted release page.
- **One AppSurface version.** `Directory.Packages.props` pins every AppSurface package through `AppSurfaceVersion`.
  Keep `dotnet-tools.json` on the same version so the exporter matches the runtime.

## Editing the home page

The composer's capability table lives in [`SiteCapabilities.cs`](src/AppSurface.Site/SiteCapabilities.cs), which
renders the no-JavaScript default. [`wwwroot/js/site.js`](src/AppSurface.Site/wwwroot/js/site.js) re-renders it in the
browser and must produce identical text. Package IDs and module types there are shown to readers as copyable code,
so keep them exact.

## License

The code in this repository is under the [MIT License](LICENSE). Copy any of it into your own AppSurface site.
MIT covers only the files in this repository. It does not cover:

- **AppSurface itself.** The `ForgeTrust.AppSurface.*` packages and the `appsurface` CLI this site uses are under
  [AppSurface's license](https://github.com/forge-trust/AppSurface/blob/main/LICENSE), the PolyForm Small Business
  License. Copying this site gets you the site's code under MIT. Using AppSurface itself is still under AppSurface's
  license.
- **The documentation it serves.** `/docs`, `/docs/v/{version}` and `/docs/next` come from AppSurface's release
  archives and its `main` branch at build time. They are not stored in this repository and stay under AppSurface's
  license.
- **Names and logos.** MIT does not grant trademark rights. "AppSurface", "Forge Trust" and the AppSurface logo
  (`src/AppSurface.Site/wwwroot/branding/`) identify Forge Trust's official site. Replace them before publishing a
  site of your own.
