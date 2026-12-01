using FluentAssertions;
using KelpieSSH.Application.Management;
namespace KelpieSSH.Application.Tests.Management;

public sealed class McpServerStatusTextTests
{
    [Theory]
    [InlineData(0, "KelpieMCPServer: running\nMCP URL: http://127.0.0.1:45432/mcp", McpServerState.Running)]
    [InlineData(0, "KelpieMCPServer: stopped\n", McpServerState.Stopped)]
    [InlineData(0, "KelpieMCPServer: stopped\nLegacy Windows Service KelpieMCPServer is still registered.", McpServerState.Stopped)]
    [InlineData(1, "KelpieMCPServer: running", McpServerState.Unknown)]
    [InlineData(0, "", McpServerState.Unknown)]
    [InlineData(0, "unexpected output", McpServerState.Unknown)]
    public void Parse_ShouldMapStatusOutput(int exitCode, string output, McpServerState expected)
    {
        McpServerStatusText.Parse(exitCode, output).Should().Be(expected);
    }

    [Fact]
    public void Describe_ShouldAskToRemoveARegisteredLegacyService()
    {
        var output = "KelpieMCPServer: stopped\nLegacy Windows Service KelpieMCPServer is still registered.";

        McpServerStatusText.HasLegacyService(output).Should().BeTrue();
        McpServerStatusText.Describe(McpServerState.Stopped, output).Should().Contain("kelpiemcp service unregister");
        McpServerStatusText.Describe(McpServerState.Running, "KelpieMCPServer: running").Should().NotContain("unregister");
    }

    [Theory]
    [InlineData(McpServerState.Running, -10, McpConfigurationState.Applied)]
    [InlineData(McpServerState.Running, 10, McpConfigurationState.RestartRequired)]
    [InlineData(McpServerState.Stopped, 10, McpConfigurationState.NotRunning)]
    [InlineData(McpServerState.Unknown, -10, McpConfigurationState.Unknown)]
    public void Configuration_ShouldCompareTheConfigurationWriteWithTheServerStart(McpServerState state, int writtenAfterStartSeconds, McpConfigurationState expected)
    {
        var started = new DateTimeOffset(2026, 11, 29, 9, 0, 0, TimeSpan.Zero);

        McpServerStatusText.Configuration(state, started, started.AddSeconds(writtenAfterStartSeconds)).Should().Be(expected);
    }

    [Fact]
    public void Configuration_ShouldBeUnknownWithoutTimestamps()
    {
        var now = DateTimeOffset.UtcNow;

        McpServerStatusText.Configuration(McpServerState.Running, null, now).Should().Be(McpConfigurationState.Unknown);
        McpServerStatusText.Configuration(McpServerState.Running, now, null).Should().Be(McpConfigurationState.Unknown);
        McpServerStatusText.ConfigurationLabel(McpConfigurationState.Applied).Should().Be("設定はサーバーに反映済みです");
        McpServerStatusText.ConfigurationLabel(McpConfigurationState.RestartRequired).Should().Contain("再起動後");
    }

    [Theory]
    [InlineData(McpServerState.Running, "0.4.1.0", "MCPサーバー: 稼働中 (0.4.1.0)")]
    [InlineData(McpServerState.Stopped, "0.4.1.0", "MCPサーバー: 停止中 (0.4.1.0)")]
    [InlineData(McpServerState.Unknown, null, "MCPサーバー: 状態不明")]
    public void ServerLabel_ShouldShowStateAndVersion(McpServerState state, string? version, string expected)
    {
        McpServerStatusText.ServerLabel(state, version).Should().Be(expected);
    }

    [Theory]
    [InlineData(McpServerState.Running, "状態: 実行中")]
    [InlineData(McpServerState.Stopped, "状態: 停止中")]
    [InlineData(McpServerState.Unknown, "状態: 不明")]
    public void MenuLabel_ShouldNameTheState(McpServerState state, string expected)
    {
        McpServerStatusText.MenuLabel(state).Should().Be(expected);
    }
}
