using System.Net;
using Microsoft.Azure.Functions.Worker.Http;

namespace HumanOS.AzureFunctions.Api;

/// <summary>
/// Shared HTTP Range ("bytes=start-end") support for binary endpoints (audio/video) —
/// extracted from GetStructuredLearningIllustrationImageFunction's video-range fix
/// (2026-08-22) so every audio endpoint can return real 206 Partial Content responses
/// instead of always sending the full file. Without this, browsers can't determine
/// <audio>/<video> duration for formats that lack exact duration metadata up front
/// (most MP3s): Chrome issues a Range request to probe the end of the file to compute
/// duration, and a server that always answers 200 (ignoring Range) leaves duration
/// stuck at Infinity/NaN forever — the player never shows a time or lets you scrub.
/// </summary>
public static class HttpRangeSupport
{
    /// <summary>
    /// Writes either a 206 Partial Content response (when the request has a valid,
    /// single-range "Range" header) or a full 200 response — both with
    /// Accept-Ranges/Content-Length set so the browser can determine media duration
    /// and seek.
    /// </summary>
    public static async Task<HttpResponseData> WriteRangeableResponseAsync(
        HttpRequestData request,
        ReadOnlyMemory<byte> bytes,
        string contentType,
        string cacheControl,
        CancellationToken cancellationToken)
    {
        var rangeHeader = request.Headers.TryGetValues("Range", out var rangeValues) ? rangeValues.FirstOrDefault() : null;
        if (rangeHeader is not null && TryParseRange(rangeHeader, bytes.Length, out var start, out var end))
        {
            var slice = bytes.Slice(start, end - start + 1);
            var partial = request.CreateResponse(HttpStatusCode.PartialContent);
            partial.Headers.Add("Content-Type", contentType);
            partial.Headers.Add("Cache-Control", cacheControl);
            partial.Headers.Add("Accept-Ranges", "bytes");
            partial.Headers.Add("Content-Range", $"bytes {start}-{end}/{bytes.Length}");
            partial.Headers.Add("Content-Length", slice.Length.ToString());
            await partial.Body.WriteAsync(slice, cancellationToken);
            return partial;
        }

        var response = request.CreateResponse(HttpStatusCode.OK);
        response.Headers.Add("Content-Type", contentType);
        response.Headers.Add("Cache-Control", cacheControl);
        response.Headers.Add("Accept-Ranges", "bytes");
        response.Headers.Add("Content-Length", bytes.Length.ToString());
        await response.Body.WriteAsync(bytes, cancellationToken);
        return response;
    }

    /// <summary>Parses a single-range "bytes=start-end" Range header (the only form
    /// browsers send for media seeking/duration-probing) — returns false for anything
    /// else (multi-range, suffix-only, malformed) so the caller falls back to a full
    /// 200 response.</summary>
    private static bool TryParseRange(string rangeHeader, int totalLength, out int start, out int end)
    {
        start = 0;
        end = totalLength - 1;
        if (!rangeHeader.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase)) return false;

        var parts = rangeHeader["bytes=".Length..].Split('-');
        if (parts.Length != 2) return false;

        if (!string.IsNullOrEmpty(parts[0]) && !int.TryParse(parts[0], out start)) return false;
        if (!string.IsNullOrEmpty(parts[1]) && int.TryParse(parts[1], out var parsedEnd)) end = parsedEnd;

        end = Math.Min(end, totalLength - 1);
        return start >= 0 && start <= end;
    }
}
