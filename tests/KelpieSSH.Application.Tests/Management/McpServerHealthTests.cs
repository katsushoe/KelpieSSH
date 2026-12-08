using FluentAssertions;
using KelpieSSH.Application.Management;
namespace KelpieSSH.Application.Tests.Management;

public sealed class McpServerHealthTests
{
    private const string ServerBody = "{\"status\":\"ok\",\"name\":\"KelpieMCPServer\",\"mcpEndpoint\":\"/mcp\"}";

    [Theory]
    [InlineData(200, ServerBody, false, McpServerState.Running)]
    [InlineData(200, ServerBody, true, McpServerState.Running)]
    [InlineData(200, "{\"Name\":\"KelpieMCPServer\"}", true, McpServerState.Running)]
    [InlineData(200, "{\"name\":\"OtherServer\"}", false, McpServerState.Stopped)]
    [InlineData(200, "{\"name\":\"OtherServer\"}", true, McpServerState.Unknown)]
    [InlineData(200, "not json", true, McpServerState.Unknown)]
    [InlineData(200, "[]", false, McpServerState.Stopped)]
    [InlineData(503, ServerBody, true, McpServerState.Unknown)]
    [InlineData(null, null, true, McpServerState.Unknown)]
    [InlineData(null, null, false, McpServerState.Stopped)]
    public void Classify_ShouldNeedTheServerNameAndFallBackToTheProcess(int? statusCode, string? body, bool processExists, McpServerState expected)
    {
        McpServerHealth.Classify(statusCode, body, processExists).Should().Be(expected);
    }

    [Fact]
    public void HealthUri_ShouldUseThePortThatKelpiemcpStartPasses()
    {
        // kelpiemcp start always passes 45432 and the server ignores Server.Port in kelpiemcp.json.
        McpServerHealth.ServerPort.Should().Be(45432);
        McpServerHealth.HealthUri.Should().Be(new Uri("http://127.0.0.1:45432/health"));
    }

    [Fact]
    public void Probe_ShouldBeShortAndPollLikeTheMoyaiTray()
    {
        McpServerHealth.ProbeTimeout.Should().Be(TimeSpan.FromSeconds(2));
        McpServerHealth.PollInterval.Should().Be(TimeSpan.FromSeconds(15));
    }
}
