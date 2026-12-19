namespace KelpieSSH.Application.Ssh;

/// <summary>
/// Represents the interactive terminal settings of an SSH profile.
/// </summary>
public sealed class SshConnectionTerminalOptions
{
    /// <summary>
    /// Gets or sets a value indicating whether interactive terminal sessions may be opened.
    /// Defaults to true for existing profiles.
    /// </summary>
    public bool Enabled { get; set; } = true;
}
