using System.Text.Encodings.Web;
using System.Xml.Linq;

namespace Yunost.Web.Features;

public static class SiteSeo
{
    public static void MapSiteSeo(this WebApplication app)
    {
        var publicUrl = GetPublicUrl(app.Configuration["Seo:PublicOrigin"]);
        var template = app.Environment.WebRootFileProvider.GetFileInfo("index.html");
        using var reader = new StreamReader(template.CreateReadStream());
        var publicTags = "";
        if (publicUrl is not null)
        {
            var url = HtmlEncoder.Default.Encode(publicUrl);
            publicTags = $"""
                <link rel="canonical" href="{url}">
                <meta property="og:url" content="{url}">
                <meta property="og:image" content="{url}assets/images/logo.webp">
                <meta property="og:image:alt" content="Логотип педагогического отряда «Юность»">
                """;
        }
        var html = reader.ReadToEnd().Replace("<!-- public-seo -->", publicTags, StringComparison.Ordinal);
        string[] readMethods = ["GET", "HEAD"];
        IResult Index(HttpContext context)
        {
            if (publicUrl is null)
                context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
            return Results.Content(html, "text/html; charset=utf-8");
        }
        app.MapMethods("/", readMethods, Index);
        app.MapMethods("/index.html", readMethods, Index);

        var robots = "User-agent: *\nDisallow: /api/\n";
        if (publicUrl is not null)
            robots += $"Sitemap: {publicUrl}sitemap.xml\n";
        app.MapMethods("/robots.txt", readMethods, () => Results.Text(robots));

        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var sitemap = new XElement(ns + "urlset", new XElement(ns + "url", new XElement(ns + "loc", publicUrl)));
        app.MapMethods("/sitemap.xml", readMethods, () => publicUrl is null
            ? Results.NotFound()
            : Results.Content(sitemap.ToString(), "application/xml; charset=utf-8"));

        if (publicUrl is null && app.Configuration.GetValue<bool>("Seo:EnableSitemapPreview"))
        {
            var preview = new XElement(ns + "urlset",
                new XElement(ns + "url", new XElement(ns + "loc", "https://yunost.localhost/")));
            app.MapMethods("/sitemap-preview.xml", readMethods, (HttpContext context) =>
            {
                context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
                return Results.Content(preview.ToString(), "application/xml; charset=utf-8");
            });
        }
    }

    private static string? GetPublicUrl(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps ||
            url.HostNameType != UriHostNameType.Dns || !url.IsDefaultPort || url.AbsolutePath != "/" ||
            url.UserInfo.Length != 0 || url.Query.Length != 0 || url.Fragment.Length != 0)
            return null;

        var host = url.IdnHost.TrimEnd('.');
        if (!host.Contains('.') || host is "example.com" or "example.org" or "example.net" ||
            new[] { ".localhost", ".local", ".example", ".test", ".invalid", ".internal", ".example.com", ".example.org", ".example.net" }
                .Any(suffix => host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)))
            return null;

        return $"https://{host}/";
    }
}
