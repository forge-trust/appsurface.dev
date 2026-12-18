// appsurface.dev progressive enhancement. Everything here is optional: the page is complete without it.
// Keep renderModule/renderProject in step with SiteCapabilities.cs, which renders the no-JS default.
(() => {
  "use strict";

  const escapeHtml = (text) =>
    text.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");

  // Deliberately small single-pass highlighters for the two shapes this page renders. Not general lexers.
  // One combined regex per language means a later rule can never match markup an earlier rule inserted.
  const span = (cls, text) => `<span class="${cls}">${escapeHtml(text)}</span>`;

  const csharpToken =
    /(\/\/[^\n]*)|\b(using|await|public|sealed|class|void)\b|\b(WebApp|IAppSurfaceWebModule|ModuleDependencyBuilder|StartupContext|IServiceCollection|IHostBuilder|(?!Add)\w+Module)\b/g;
  const highlightCSharp = (source) => {
    let html = "";
    let last = 0;
    for (const m of source.matchAll(csharpToken)) {
      html += escapeHtml(source.slice(last, m.index));
      html += m[1] ? span("c", m[1]) : m[2] ? span("k", m[2]) : span("t", m[3]);
      last = m.index + m[0].length;
    }
    return html + escapeHtml(source.slice(last));
  };

  const xmlToken = /(<\/?)([\w.]+)|("[^"\n]*")/g;
  const highlightXml = (source) => {
    let html = "";
    let last = 0;
    for (const m of source.matchAll(xmlToken)) {
      html += escapeHtml(source.slice(last, m.index));
      html += m[3] ? span("s", m[3]) : escapeHtml(m[1]) + span("k", m[2]);
      last = m.index + m[0].length;
    }
    return html + escapeHtml(source.slice(last));
  };

  const renderModule = (picks) => {
    const usings = [...new Set([...picks.map((p) => p.ns), "ForgeTrust.AppSurface.Core", "ForgeTrust.AppSurface.Web"])]
      .sort((a, b) => (a < b ? -1 : a > b ? 1 : 0));
    const modules = picks.filter((p) => p.module);
    const lines = usings.map((ns) => `using ${ns};`);
    lines.push("", "await WebApp<AppModule>.RunAsync(args);", "");
    lines.push("public sealed class AppModule : IAppSurfaceWebModule", "{");
    lines.push("    public void RegisterDependentModules(", "        ModuleDependencyBuilder builder)", "    {");
    if (modules.length === 0) lines.push("        // Add modules here as you adopt capabilities.");
    for (const p of modules) lines.push(`        builder.AddModule<${p.module}>();`);
    lines.push("    }", "");
    lines.push("    public void ConfigureServices(", "        StartupContext context, IServiceCollection services) { }", "");
    lines.push("    public void ConfigureHostBeforeServices(", "        StartupContext context, IHostBuilder builder) { }", "");
    lines.push("    public void ConfigureHostAfterServices(", "        StartupContext context, IHostBuilder builder) { }");
    lines.push("}", "");
    return lines.join("\n");
  };

  const renderProject = (picks) =>
    [
      '<Project Sdk="Microsoft.NET.Sdk.Web">',
      "  <PropertyGroup>",
      "    <TargetFramework>net10.0</TargetFramework>",
      "  </PropertyGroup>",
      "  <ItemGroup>",
      ...picks.map((p) => `    <PackageReference Include="${p.package}" />`),
      "  </ItemGroup>",
      "</Project>",
      "",
    ].join("\n");

  const summary = (picks) => {
    const previews = picks.filter((p) => p.preview).length;
    const text = `${picks.length} ${picks.length === 1 ? "package" : "packages"} · one module`;
    return previews === 0 ? text : `${text} · ${previews} in preview`;
  };

  const flash = (code) => {
    code.classList.remove("is-fresh");
    void code.offsetWidth; // restart the CSS animation
    code.classList.add("is-fresh");
  };

  const initComposer = (root) => {
    const inputs = [...root.querySelectorAll('input[name="cap"]')];
    const moduleOut = root.querySelector('[data-out="module"]');
    const projectOut = root.querySelector('[data-out="csproj"]');
    const meta = root.querySelector("[data-composer-meta]");

    const update = (animate) => {
      const picks = inputs
        .filter((i) => i.checked)
        .map((i) => ({
          ns: i.dataset.ns,
          module: i.dataset.module || null,
          package: i.dataset.package,
          preview: !!i.closest(".pick").querySelector(".tag"),
        }));
      moduleOut.innerHTML = highlightCSharp(renderModule(picks));
      projectOut.innerHTML = highlightXml(renderProject(picks));
      meta.textContent = summary(picks);
      if (animate) {
        flash(moduleOut);
        flash(projectOut);
      }
    };

    inputs.forEach((i) => i.addEventListener("change", () => update(true)));
    update(false);

    // WAI-ARIA tabs: arrow keys move between tabs, Enter/Space/click selects.
    const tabs = [...root.querySelectorAll('[role="tab"]')];
    const select = (tab) => {
      for (const t of tabs) {
        const on = t === tab;
        t.setAttribute("aria-selected", String(on));
        t.tabIndex = on ? 0 : -1;
        document.getElementById(t.getAttribute("aria-controls")).hidden = !on;
      }
    };
    tabs.forEach((tab, index) => {
      tab.addEventListener("click", () => select(tab));
      tab.addEventListener("keydown", (event) => {
        const step = event.key === "ArrowRight" ? 1 : event.key === "ArrowLeft" ? -1 : 0;
        if (!step) return;
        const next = tabs[(index + step + tabs.length) % tabs.length];
        select(next);
        next.focus();
        event.preventDefault();
      });
    });

    root.querySelector("[data-copy-panel]")?.addEventListener("click", (event) => {
      const panel = root.querySelector('[role="tabpanel"]:not([hidden]) code');
      copy(panel.textContent, event.currentTarget);
    });
  };

  const copy = async (text, button) => {
    const label = button.querySelector("[data-copy-label]") || button;
    const original = label.textContent;
    try {
      await navigator.clipboard.writeText(text);
      label.textContent = "Copied";
    } catch {
      label.textContent = "Press ⌘C";
    }
    button.classList.add("is-copied");
    setTimeout(() => {
      label.textContent = original;
      button.classList.remove("is-copied");
    }, 1600);
  };

  const formatBytes = (bytes) =>
    bytes < 1024 ? `${bytes} B` : bytes < 1024 * 1024 ? `${(bytes / 1024).toFixed(1)} KB` : `${(bytes / 1048576).toFixed(2)} MB`;

  // Report what this page load cost, from the browser's own Resource Timing entries.
  // Cross-origin resources without Timing-Allow-Origin report 0 bytes; this page loads none.
  const measure = () => {
    const nav = performance.getEntriesByType("navigation")[0];
    const resources = performance.getEntriesByType("resource");
    if (!nav) return;
    const size = (e) => e.transferSize || e.encodedBodySize || 0;
    const set = (key, value) => {
      const el = document.querySelector(`[data-perf="${key}"]`);
      if (el) el.textContent = value;
    };
    set("requests", String(1 + resources.length));
    set("bytes", formatBytes(size(nav) + resources.reduce((sum, e) => sum + size(e), 0)));
    set("js", formatBytes(resources.filter((e) => e.initiatorType === "script").reduce((sum, e) => sum + size(e), 0)));
    set("dcl", `${Math.round(nav.domContentLoadedEventEnd)} ms`);
  };

  // Reveal sections as they scroll in. Respect reduced motion by doing nothing.
  const initReveal = () => {
    if (matchMedia("(prefers-reduced-motion: reduce)").matches || !("IntersectionObserver" in window)) return;
    const targets = document.querySelectorAll(".section__head, .card, .composer, .meter, .versions");
    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) {
            entry.target.classList.add("is-in");
            observer.unobserve(entry.target);
          }
        }
      },
      { rootMargin: "0px 0px -10% 0px" }
    );
    targets.forEach((t) => {
      t.classList.add("reveal");
      observer.observe(t);
    });
  };

  // Cards get a soft highlight that follows the pointer (see .card::before in site.css).
  const initCardGlow = () => {
    document.querySelectorAll(".card").forEach((card) =>
      card.addEventListener("pointermove", (event) => {
        const box = card.getBoundingClientRect();
        card.style.setProperty("--mx", `${event.clientX - box.left}px`);
        card.style.setProperty("--my", `${event.clientY - box.top}px`);
      })
    );
  };

  const start = () => {
    initCardGlow();
    document.querySelectorAll("[data-composer]").forEach(initComposer);
    document.querySelectorAll("[data-copy]").forEach((b) =>
      b.addEventListener("click", () => copy(b.dataset.copy, b))
    );
    initReveal();
    if (document.readyState === "complete") setTimeout(measure, 0);
    else addEventListener("load", () => setTimeout(measure, 0), { once: true });
  };

  if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", start, { once: true });
  else start();
})();
