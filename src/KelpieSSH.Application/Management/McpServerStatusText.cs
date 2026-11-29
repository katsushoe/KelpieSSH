namespace KelpieSSH.Application.Management;

/// <summary>Server state shown by the management tray.</summary>
public enum McpServerState
{
    /// <summary>The state could not be determined.</summary>
    Unknown,

    /// <summary>The server answered on its control pipe.</summary>
    Running,

    /// <summary>The server is not running for this installation.</summary>
    Stopped,
}

/// <summary>Interprets <c>kelpiemcp status</c> output for the management tray.</summary>
public static class McpServerStatusText
{
    private const string LegacyServiceMarker = "Legacy Windows Service";

    /// <summary>Maps the exit code and standard output of <c>kelpiemcp status</c> to a server state.</summary>
    public static McpServerState Parse(int exitCode, string? output)
    {
        if (exitCode != 0 || string.IsNullOrEmpty(output)) return McpServerState.Unknown;
        if (output.Contains("KelpieMCPServer: running", StringComparison.Ordinal)) return McpServerState.Running;
        if (output.Contains("KelpieMCPServer: stopped", StringComparison.Ordinal)) return McpServerState.Stopped;
        return McpServerState.Unknown;
    }

    /// <summary>Whether the status output reports a still-registered legacy Windows Service.</summary>
    public static bool HasLegacyService(string? output) =>
        output?.Contains(LegacyServiceMarker, StringComparison.Ordinal) == true;

    /// <summary>The disabled status line at the top of the MCP server submenu.</summary>
    public static string MenuLabel(McpServerState state) => state switch
    {
        McpServerState.Running => "状態: 実行中",
        McpServerState.Stopped => "状態: 停止中",
        _ => "状態: 不明",
    };

    /// <summary>The notification text for an explicit status check.</summary>
    public static string Describe(McpServerState state, string? output)
    {
        var text = state switch
        {
            McpServerState.Running => "MCPサーバーは実行中です。",
            McpServerState.Stopped => "MCPサーバーは停止しています。",
            _ => "MCPサーバーの状態を確認できませんでした。管理ログを確認してください。",
        };
        return HasLegacyService(output)
            ? text + "\n旧Windowsサービスが登録されたままです。管理者のターミナルで kelpiemcp service unregister を実行してください。"
            : text;
    }
}
