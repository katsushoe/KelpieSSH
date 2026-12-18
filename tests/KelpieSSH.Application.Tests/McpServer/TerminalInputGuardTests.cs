using FluentAssertions;
using KelpieMCPServer;

namespace KelpieSSH.Application.Tests.McpServer;

public sealed class TerminalInputGuardTests
{
    [Theory]
    [InlineData("sudo rpm -Uvh /home/alma/build/akatsuki-php85-runtime-8.5.14-1.el10.x86_64.rpm\r")]
    [InlineData("rpm -e php\n")]
    [InlineData("sudo dnf -y install nginx\r")]
    [InlineData("yum update\r")]
    [InlineData("sudo -i\r")]
    [InlineData("sudo su -\r")]
    [InlineData("su -\r")]
    [InlineData("sudo grubby --set-default /boot/vmlinuz\r")]
    [InlineData("sudo reboot\r")]
    [InlineData("echo ok; shutdown -h now\r")]
    [InlineData("sudo systemctl restart nginx\r")]
    [InlineData("sudo systemctl --no-pager stop akatsuki-php85-fpm\r")]
    [InlineData("init 6\r")]
    [InlineData("sudo env LANG=C dnf remove php\r")]
    public void FindDeniedOperation_ShouldRefuseDangerousOperations(string input)
    {
        TerminalInputGuard.FindDeniedOperation(input).Should().NotBeNull();
    }

    [Theory]
    [InlineData("ls -la /var/www\r")]
    [InlineData("rpm -qa | grep php\r")]
    [InlineData("rpm -qi php\r")]
    [InlineData("rpm -V akatsuki-php85-runtime\r")]
    [InlineData("sudo systemctl status nginx\r")]
    [InlineData("systemctl is-active akatsuki-php85-fpm\r")]
    [InlineData("dnf list installed\r")]
    [InlineData("cat /var/log/reboot.log\r")]
    [InlineData("sha256sum akatsuki-php85-runtime-8.5.14-1.el10.x86_64.rpm\r")]
    [InlineData("\u001b[A")]
    [InlineData("")]
    public void FindDeniedOperation_ShouldAllowOrdinaryInput(string input)
    {
        TerminalInputGuard.FindDeniedOperation(input).Should().BeNull();
    }

    [Fact]
    public void ToAuditText_ShouldMaskSecretAssignmentsAndEscapeControlCharacters()
    {
        var text = TerminalInputGuard.ToAuditText("mysql --password=hunter2 -e 'select 1'\r", "$ ");

        text.Should().Contain("--password=***");
        text.Should().NotContain("hunter2");
        text.Should().Contain("\\r");
        text.Should().Contain("length=");
        text.Should().Contain("sha256=");
    }

    [Theory]
    [InlineData("[sudo] password for alma: ")]
    [InlineData("Enter passphrase for key '/home/alma/.ssh/id_ed25519':")]
    [InlineData("Password:")]
    public void ToAuditText_ShouldNotRecordInputTypedAtASecretPrompt(string screen)
    {
        var text = TerminalInputGuard.ToAuditText("correct horse battery staple\r", "$ sudo ls\n" + screen);

        text.Should().StartWith("[redacted: typed at a secret prompt]");
        text.Should().NotContain("correct horse");
    }

    [Fact]
    public void ToAuditText_ShouldTruncateLongInput()
    {
        var text = TerminalInputGuard.ToAuditText(new string('a', 2000), "$ ");

        text.Should().Contain("(truncated)");
        text.Should().Contain("length=2000");
    }
}
