using System.Text.Json;

namespace KelpieSSH.Application.Management;

/// <summary>
/// Classifies the KelpieMCPServer <c>/health</c> endpoint for the management tray's periodic status check,
/// as the Itoguruma and Moyai trays do: a quick HTTP probe, then the server process decides between
/// "not answering" and "stopped".
/// </summary>
public static class McpServerHealth
{
    /// <summary>
    /// The port KelpieMCPServer listens on. <c>kelpiemcp start</c> always passes this port, and the server does not
    /// read <c>Server.Port</c> from <c>kelpiemcp.json</c>, so the tray probes this port too.
    /// </summary>
    public const int ServerPort = 45432;

    /// <summary>How long the periodic probe waits for <c>/health</c>.</summary>
    public static TimeSpan ProbeTimeout { get; } = TimeSpan.FromSeconds(2);

    /// <summary>How often the tray checks the server state.</summary>
    public static TimeSpan PollInterval { get; } = TimeSpan.FromSeconds(15);

    /// <summary>The loopback health URL of the server.</summary>
    public static Uri HealthUri { get; } = new($"http://127.0.0.1:{ServerPort}/health");

    /// <summary>
    /// Maps a health response to a server state. Only a 200 response that names KelpieMCPServer counts as running,
    /// so another program on the same port is not mistaken for the server.
    /// </summary>
    /// <param name="statusCode">The HTTP status code, or <see langword="null"/> when no response arrived.</param>
    /// <param name="body">The response body, if any.</param>
    /// <param name="serverProcessExists">Whether this installation's server process is running.</param>
    public static McpServerState Classify(int? statusCode, string? body, bool serverProcessExists)
    {
        if (statusCode == 200 && NamesKelpieServer(body)) return McpServerState.Running;
        return serverProcessExists ? McpServerState.Unknown : McpServerState.Stopped;
    }

    private static bool NamesKelpieServer(string? body)
    {
        if (string.IsNullOrWhiteSpace(body)) return false;
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && TryGetProperty(document.RootElement, "name", out var name) && name.ValueKind == JsonValueKind.String
                && string.Equals(name.GetString(), "KelpieMCPServer", StringComparison.Ordinal);
        }
        catch (JsonException) { return false; }
    }

    private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }
}
