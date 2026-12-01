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

/// <summary>Whether the running server has read the current configuration file.</summary>
public enum McpConfigurationState
{
    /// <summary>The server or configuration timestamps are unavailable.</summary>
    Unknown,

    /// <summary>The configuration was last written before the running server started.</summary>
    Applied,

    /// <summary>The configuration changed after the server started; a restart applies it.</summary>
    RestartRequired,

    /// <summary>The server is not running; the next start reads the current configuration.</summary>
    NotRunning,
}

/// <summary>Interprets <c>kelpiemcp status</c> output for the management tray.</summary>
public static class McpServerStatusText
{
    /// <summary>
    /// Compares the configuration write time with the server start time. The server reads
    /// <c>kelpiemcp.json</c> only at startup, so a later write is not applied until a restart.
    /// </summary>
    public static McpConfigurationState Configuration(McpServerState state, DateTimeOffset? serverStartedUtc, DateTimeOffset? configurationWrittenUtc)
    {
        if (state == McpServerState.Stopped) return McpConfigurationState.NotRunning;
        if (state != McpServerState.Running || serverStartedUtc is null || configurationWrittenUtc is null) return McpConfigurationState.Unknown;
        return configurationWrittenUtc > serverStartedUtc ? McpConfigurationState.RestartRequired : McpConfigurationState.Applied;
    }

    /// <summary>The disabled configuration line of the tray menu.</summary>
    public static string ConfigurationLabel(McpConfigurationState state) => state switch
    {
        McpConfigurationState.Applied => "設定はサーバーに反映済みです",
        McpConfigurationState.RestartRequired => "設定の変更はサーバーの再起動後に反映されます",
        McpConfigurationState.NotRunning => "設定は次回のサーバー起動時に反映されます",
        _ => "設定の反映状況は不明です",
    };

    /// <summary>The disabled status line of the MCP server submenu, including the server version when known.</summary>
    public static string ServerLabel(McpServerState state, string? version)
    {
        var text = state switch
        {
            McpServerState.Running => "MCPサーバー: 稼働中",
            McpServerState.Stopped => "MCPサーバー: 停止中",
            _ => "MCPサーバー: 状態不明",
        };
        return string.IsNullOrWhiteSpace(version) ? text : text + " (" + version + ")";
    }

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
