using System.Collections.Concurrent;
using Kelpie.Core;
using KelpieSSH.Application.Ssh;
using KelpieSSH.Infrastructure.Ssh;

namespace KelpieMCPServer;

/// <summary>
/// Keeps interactive SSH terminal sessions and their rendered screen buffers for MCP tools.
/// </summary>
public sealed class SshTerminalSessionManager : IAsyncDisposable
{
    private const int DefaultColumns = 120;
    private const int DefaultRows = 40;
    private const int DefaultPixelWidth = 1200;
    private const int DefaultPixelHeight = 800;
    private static readonly TimeSpan SendOutputTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan OutputIdleDelay = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan ReadInterval = TimeSpan.FromMilliseconds(50);

    private readonly ISshConnectionProfileCatalog _profileCatalog;
    private readonly IInteractiveShellSessionFactory _sessionFactory;
    private readonly ConcurrentDictionary<string, ManagedTerminalSession> _sessions = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Initializes a new instance of the <see cref="SshTerminalSessionManager"/> class.
    /// </summary>
    /// <param name="profileCatalog">The SSH profile catalog.</param>
    /// <param name="passwordProvider">The SSH password provider.</param>
    public SshTerminalSessionManager(
        ISshConnectionProfileCatalog profileCatalog,
        ISshPasswordProvider passwordProvider)
        : this(profileCatalog, new SshNetInteractiveShellSessionFactory(passwordProvider))
    {
    }

    internal SshTerminalSessionManager(
        ISshConnectionProfileCatalog profileCatalog,
        IInteractiveShellSessionFactory sessionFactory)
    {
        _profileCatalog = profileCatalog;
        _sessionFactory = sessionFactory;
    }

    /// <summary>
    /// Opens a terminal session and returns the initial rendered screen snapshot.
    /// </summary>
    /// <param name="profileName">The SSH profile name.</param>
    /// <param name="columns">The terminal columns.</param>
    /// <param name="rows">The terminal rows.</param>
    /// <param name="pixelWidth">The terminal pixel width.</param>
    /// <param name="pixelHeight">The terminal pixel height.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The opened terminal snapshot.</returns>
    public async Task<SshTerminalSnapshotResult> OpenAsync(
        string profileName,
        int columns = DefaultColumns,
        int rows = DefaultRows,
        int pixelWidth = DefaultPixelWidth,
        int pixelHeight = DefaultPixelHeight,
        CancellationToken cancellationToken = default)
    {
        var profile = ResolveProfile(profileName);
        if (!profile.TerminalEnabled)
        {
            KpLog.Warn($"MCP terminal session refused: terminal is disabled for the profile. profile={profile.Name}");
            throw new InvalidOperationException(
                $"Interactive terminal is disabled for SSH profile: {profile.Name}. Use the dedicated operations instead.");
        }

        var safeColumns = Math.Clamp(columns, 20, 300);
        var safeRows = Math.Clamp(rows, 5, 100);
        var safePixelWidth = Math.Max(1, pixelWidth);
        var safePixelHeight = Math.Max(1, pixelHeight);
        var handle = CreateHandle();
        var session = _sessionFactory.Create(profile);
        var screen = new TerminalScreenBuffer(safeColumns, safeRows);

        try
        {
            var initialOutput = await session.ConnectAsync(
                safeColumns,
                safeRows,
                safePixelWidth,
                safePixelHeight,
                cancellationToken);
            screen.Write(initialOutput);
            var managed = new ManagedTerminalSession(
                handle,
                profile.Name,
                session,
                screen,
                DateTimeOffset.UtcNow);
            _sessions[handle] = managed;
            KpLog.Info($"MCP terminal session opened. profile={profile.Name}, handle={handle}");
            return managed.CreateSnapshot(initialOutput);
        }
        catch
        {
            await session.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Sends raw input to an open terminal session and returns the updated screen snapshot.
    /// </summary>
    /// <param name="handle">The terminal session handle.</param>
    /// <param name="input">The raw terminal input.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The updated terminal snapshot.</returns>
    public async Task<SshTerminalSnapshotResult> SendAsync(
        string handle,
        string input,
        CancellationToken cancellationToken = default)
    {
        var session = ResolveSession(handle);
        if (string.IsNullOrEmpty(input))
        {
            return await SnapshotAsync(handle, cancellationToken);
        }

        var screenBeforeInput = string.Join("\n", session.Screen.Capture().Lines);
        var auditText = TerminalInputGuard.ToAuditText(input, screenBeforeInput);
        var deniedOperation = TerminalInputGuard.FindDeniedOperation(input);
        if (deniedOperation is not null)
        {
            KpLog.Warn($"MCP terminal input refused. profile={session.ProfileName}, handle={handle}, reason={deniedOperation}, input={auditText}");
            throw new InvalidOperationException(
                $"Terminal input was refused ({deniedOperation}). Use the dedicated KelpieSSH operation for this change; "
                + "it applies the allowlist, checks and confirmation. Input was not sent.");
        }

        KpLog.Info($"MCP terminal input sent. profile={session.ProfileName}, handle={handle}, input={auditText}");
        await session.Shell.WriteAsync(input, cancellationToken);
        var output = await ReadAndApplyOutputUntilIdleAsync(session, cancellationToken);
        KpLog.Info($"MCP terminal input result. profile={session.ProfileName}, handle={handle}, outputLength={output.Length}, connected={session.Shell.IsConnected}");
        return session.CreateSnapshot(output);
    }

    /// <summary>
    /// Reads available output and returns the current terminal screen snapshot.
    /// </summary>
    /// <param name="handle">The terminal session handle.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The current terminal snapshot.</returns>
    public async Task<SshTerminalSnapshotResult> SnapshotAsync(
        string handle,
        CancellationToken cancellationToken = default)
    {
        var session = ResolveSession(handle);
        var output = await ReadAndApplyAvailableOutputAsync(session, cancellationToken);
        return session.CreateSnapshot(output);
    }

    /// <summary>
    /// Closes a terminal session.
    /// </summary>
    /// <param name="handle">The terminal session handle.</param>
    /// <returns>The close result.</returns>
    public async Task<SshTerminalCloseResult> CloseAsync(string handle)
    {
        if (string.IsNullOrWhiteSpace(handle))
        {
            throw new InvalidOperationException("SSH terminal session handle is required.");
        }

        if (!_sessions.TryRemove(handle, out var session))
        {
            return new SshTerminalCloseResult(handle, string.Empty, false, "session-not-found");
        }

        await session.Shell.DisposeAsync();
        KpLog.Info($"MCP terminal session closed. profile={session.ProfileName}, handle={handle}");
        return new SshTerminalCloseResult(handle, session.ProfileName, true, string.Empty);
    }

    /// <summary>
    /// Gets the SSH profile name for an open terminal session.
    /// </summary>
    /// <param name="handle">The terminal session handle.</param>
    /// <param name="profileName">The resolved SSH profile name.</param>
    /// <returns><c>true</c> when the session exists.</returns>
    public bool TryGetProfileName(string handle, out string profileName)
    {
        profileName = string.Empty;
        if (string.IsNullOrWhiteSpace(handle))
        {
            return false;
        }

        if (!_sessions.TryGetValue(handle, out var session))
        {
            return false;
        }

        profileName = session.ProfileName;
        return true;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        foreach (var handle in _sessions.Keys.ToArray())
        {
            await CloseAsync(handle);
        }
    }

    private async Task<string> ReadAndApplyOutputUntilIdleAsync(
        ManagedTerminalSession session,
        CancellationToken cancellationToken)
    {
        var output = new System.Text.StringBuilder();
        var started = DateTimeOffset.UtcNow;
        var lastDataAt = DateTimeOffset.UtcNow;

        while (DateTimeOffset.UtcNow - started < SendOutputTimeout)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var currentOutput = await ReadAndApplyAvailableOutputAsync(session, cancellationToken);
            if (!string.IsNullOrEmpty(currentOutput))
            {
                output.Append(currentOutput);
                lastDataAt = DateTimeOffset.UtcNow;
                continue;
            }

            if (output.Length > 0 && DateTimeOffset.UtcNow - lastDataAt >= OutputIdleDelay)
            {
                break;
            }

            await Task.Delay(ReadInterval, cancellationToken);
        }

        return output.ToString();
    }

    private async Task<string> ReadAndApplyAvailableOutputAsync(
        ManagedTerminalSession session,
        CancellationToken cancellationToken)
    {
        var output = await session.Shell.ReadAvailableOutputAsync(cancellationToken);
        session.Screen.Write(output);
        return output;
    }

    private SshConnectionProfile ResolveProfile(string profileName)
    {
        if (string.IsNullOrWhiteSpace(profileName))
        {
            throw new InvalidOperationException("SSH profile name is required.");
        }

        if (_profileCatalog.TryGet(profileName, out var profile))
        {
            return profile;
        }

        throw new InvalidOperationException($"SSH profile was not found: {profileName}");
    }

    private ManagedTerminalSession ResolveSession(string handle)
    {
        if (string.IsNullOrWhiteSpace(handle))
        {
            throw new InvalidOperationException("SSH terminal session handle is required.");
        }

        if (_sessions.TryGetValue(handle, out var session))
        {
            return session;
        }

        throw new InvalidOperationException($"SSH terminal session was not found: {handle}");
    }

    private static string CreateHandle()
    {
        return "term-" + Guid.NewGuid().ToString("N")[..12];
    }

    private sealed record ManagedTerminalSession(
        string Handle,
        string ProfileName,
        IInteractiveShellSession Shell,
        TerminalScreenBuffer Screen,
        DateTimeOffset StartedAtUtc)
    {
        public SshTerminalSnapshotResult CreateSnapshot(string rawOutput)
        {
            var snapshot = Screen.Capture();
            return new SshTerminalSnapshotResult(
                Handle,
                ProfileName,
                snapshot.Columns,
                snapshot.Rows,
                snapshot.CursorRow,
                snapshot.CursorColumn,
                snapshot.Lines,
                string.Join(Environment.NewLine, snapshot.Lines),
                rawOutput,
                Shell.IsConnected,
                StartedAtUtc,
                DateTimeOffset.UtcNow);
        }
    }
}

internal interface IInteractiveShellSession : IAsyncDisposable
{
    bool IsConnected { get; }

    Task<string> ConnectAsync(
        int columns,
        int rows,
        int pixelWidth,
        int pixelHeight,
        CancellationToken cancellationToken = default);

    Task WriteAsync(string input, CancellationToken cancellationToken = default);

    Task<string> ReadAvailableOutputAsync(CancellationToken cancellationToken = default);
}

internal interface IInteractiveShellSessionFactory
{
    IInteractiveShellSession Create(SshConnectionProfile profile);
}

internal sealed class SshNetInteractiveShellSessionFactory : IInteractiveShellSessionFactory
{
    private readonly ISshPasswordProvider _passwordProvider;

    public SshNetInteractiveShellSessionFactory(ISshPasswordProvider passwordProvider)
    {
        _passwordProvider = passwordProvider;
    }

    public IInteractiveShellSession Create(SshConnectionProfile profile)
    {
        return new SshNetInteractiveShellSessionAdapter(
            new SshNetInteractiveShellSession(profile, _passwordProvider));
    }
}

internal sealed class SshNetInteractiveShellSessionAdapter : IInteractiveShellSession
{
    private readonly SshNetInteractiveShellSession _session;

    public SshNetInteractiveShellSessionAdapter(SshNetInteractiveShellSession session)
    {
        _session = session;
    }

    public bool IsConnected => _session.IsConnected;

    public Task<string> ConnectAsync(
        int columns,
        int rows,
        int pixelWidth,
        int pixelHeight,
        CancellationToken cancellationToken = default)
    {
        return _session.ConnectAsync(columns, rows, pixelWidth, pixelHeight, cancellationToken);
    }

    public Task WriteAsync(string input, CancellationToken cancellationToken = default)
    {
        return _session.WriteAsync(input, cancellationToken);
    }

    public Task<string> ReadAvailableOutputAsync(CancellationToken cancellationToken = default)
    {
        return _session.ReadAvailableOutputAsync(cancellationToken);
    }

    public ValueTask DisposeAsync()
    {
        return _session.DisposeAsync();
    }
}

/// <summary>
/// Represents the current terminal screen returned by MCP terminal tools.
/// </summary>
public sealed record SshTerminalSnapshotResult(
    string Handle,
    string ProfileName,
    int Columns,
    int Rows,
    int CursorRow,
    int CursorColumn,
    string[] Lines,
    string Text,
    string RawOutput,
    bool Connected,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset CapturedAtUtc);

/// <summary>
/// Represents the result of closing a terminal session.
/// </summary>
public sealed record SshTerminalCloseResult(
    string Handle,
    string ProfileName,
    bool Closed,
    string Error);
