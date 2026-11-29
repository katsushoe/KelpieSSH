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
    [InlineData(McpServerState.Running, "状態: 実行中")]
    [InlineData(McpServerState.Stopped, "状態: 停止中")]
    [InlineData(McpServerState.Unknown, "状態: 不明")]
    public void MenuLabel_ShouldNameTheState(McpServerState state, string expected)
    {
        McpServerStatusText.MenuLabel(state).Should().Be(expected);
    }
}
