using System.Net;

namespace YokkoNeko.Broadcast;

// Only compiled resources on this allowlist can be served. A request path
// never resolves to a local file or a resource from the user's library.
internal static class OverlayFiles
{
    public static async Task Serve(HttpListenerResponse response, string path, CancellationToken token)
    {
        var asset = path switch
        {
            "/" => ("studio.html", "text/html; charset=utf-8"),
            "/overlay" => ("overlay.html", "text/html; charset=utf-8"),
            "/studio.css" => ("studio.css", "text/css"),
            "/overlay.css" => ("overlay.css", "text/css"),
            "/studio.js" => ("studio.js", "text/javascript; charset=utf-8"),
            "/overlay.js" => ("overlay.js", "text/javascript; charset=utf-8"),
            "/layout.js" => ("layout.js", "text/javascript; charset=utf-8"),
            "/language.js" => ("language.js", "text/javascript; charset=utf-8"),
            "/sample.js" => ("sample.js", "text/javascript; charset=utf-8"),
            "/seaside.png" => ("seaside.png", "image/png"),
            "/wordmark.svg" => ("wordmark.svg", "image/svg+xml"),
            "/outfit.ttf" => ("outfit.ttf", "font/ttf"),
            "/outfit-OFL.txt" => ("outfit-OFL.txt", "text/plain"),
            _ => default
        };
        if (asset.Item1 == null)
        {
            response.StatusCode = 404;
            return;
        }
        using var file = typeof(OverlayFiles).Assembly.GetManifestResourceStream("overlay/" + asset.Item1);
        if (file == null)
        {
            response.StatusCode = 404;
            return;
        }
        response.ContentType = asset.Item2;
        response.ContentLength64 = file.Length;
        await file.CopyToAsync(response.OutputStream, token).ConfigureAwait(false);
    }
}
