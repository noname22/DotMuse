using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace DotPilot.Core.Abstractions;

public enum DotPilotUriKind
{
    Window,
    SolutionFile
}

public sealed class DotPilotUri
{
    private const string Scheme = "dotpilot";
    private const string WindowsHost = "windows";
    private const string SolutionHost = "solution";

    public DotPilotUriKind Kind { get; }
    public string Path { get; }
    public int CaretLine { get; }
    public int CaretColumn { get; }
    public int ScrollLine { get; }
    public int ScrollColumn { get; }

    private DotPilotUri(
        DotPilotUriKind kind,
        string path,
        int caretLine = 0,
        int caretColumn = 0,
        int scrollLine = 0,
        int scrollColumn = 0)
    {
        Kind = kind;
        Path = path;
        CaretLine = caretLine;
        CaretColumn = caretColumn;
        ScrollLine = scrollLine;
        ScrollColumn = scrollColumn;
    }

    public static DotPilotUri Window(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new DotPilotUri(DotPilotUriKind.Window, name);
    }

    public static DotPilotUri SolutionFile(
        string path,
        int caretLine = 0,
        int caretColumn = 0,
        int scrollLine = 0,
        int scrollColumn = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        // Normalize path separators to forward slashes
        var normalizedPath = path.Replace('\\', '/');
        return new DotPilotUri(
            DotPilotUriKind.SolutionFile,
            normalizedPath,
            caretLine,
            caretColumn,
            scrollLine,
            scrollColumn);
    }

    public static DotPilotUri Parse(string uriString)
    {
        if (!TryParse(uriString, out var result))
            throw new FormatException($"Invalid DotPilot URI: {uriString}");
        return result!;
    }

    public static bool TryParse(string? uriString, [NotNullWhen(true)] out DotPilotUri? result)
    {
        result = null;

        if (string.IsNullOrWhiteSpace(uriString))
            return false;

        if (!Uri.TryCreate(uriString, UriKind.Absolute, out var uri))
            return false;

        if (!uri.Scheme.Equals(Scheme, StringComparison.OrdinalIgnoreCase))
            return false;

        var host = uri.Host;
        var path = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));

        if (string.IsNullOrEmpty(path))
            return false;

        if (host.Equals(WindowsHost, StringComparison.OrdinalIgnoreCase))
        {
            result = new DotPilotUri(DotPilotUriKind.Window, path);
            return true;
        }

        if (host.Equals(SolutionHost, StringComparison.OrdinalIgnoreCase))
        {
            var queryParams = ParseQueryString(uri.Query);

            var caretLine = GetIntParam(queryParams, "caret-line");
            var caretColumn = GetIntParam(queryParams, "caret-column");
            var scrollLine = GetIntParam(queryParams, "scroll-line");
            var scrollColumn = GetIntParam(queryParams, "scroll-column");

            result = new DotPilotUri(
                DotPilotUriKind.SolutionFile,
                path,
                caretLine,
                caretColumn,
                scrollLine,
                scrollColumn);
            return true;
        }

        return false;
    }

    public override string ToString()
    {
        var sb = new StringBuilder();
        sb.Append(Scheme);
        sb.Append("://");

        if (Kind == DotPilotUriKind.Window)
        {
            sb.Append(WindowsHost);
            sb.Append('/');
            sb.Append(EncodePathSegment(Path));
        }
        else
        {
            sb.Append(SolutionHost);
            sb.Append('/');
            sb.Append(EncodePath(Path));

            var queryParams = new List<string>();

            if (CaretLine != 0)
                queryParams.Add($"caret-line={CaretLine}");

            if (CaretColumn != 0)
                queryParams.Add($"caret-column={CaretColumn}");

            if (ScrollLine != 0)
                queryParams.Add($"scroll-line={ScrollLine}");

            if (ScrollColumn != 0)
                queryParams.Add($"scroll-column={ScrollColumn}");

            if (queryParams.Count > 0)
            {
                sb.Append('?');
                sb.Append(string.Join('&', queryParams));
            }
        }

        return sb.ToString();
    }

    private static Dictionary<string, string> ParseQueryString(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrEmpty(query))
            return result;

        var queryString = query.TrimStart('?');
        var pairs = queryString.Split('&', StringSplitOptions.RemoveEmptyEntries);

        foreach (var pair in pairs)
        {
            var parts = pair.Split('=', 2);
            if (parts.Length == 2)
            {
                var key = Uri.UnescapeDataString(parts[0]);
                var value = Uri.UnescapeDataString(parts[1]);
                result[key] = value;
            }
        }

        return result;
    }

    private static int GetIntParam(Dictionary<string, string> queryParams, string key)
    {
        if (queryParams.TryGetValue(key, out var value) && int.TryParse(value, out var result))
            return result;
        return 0;
    }

    private static string EncodePath(string path)
    {
        // Encode each segment individually, keeping slashes readable
        var segments = path.Split('/');
        return string.Join('/', segments.Select(EncodePathSegment));
    }

    private static string EncodePathSegment(string segment)
    {
        // URL encode the segment but don't encode safe characters
        return Uri.EscapeDataString(segment);
    }
}
