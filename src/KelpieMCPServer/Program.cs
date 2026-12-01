using KelpieMCPServer;
using Kelpie.Core;
using KelpieSSH.Application.Ssh;
using KelpieSSH.Infrastructure.Ssh;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

if (!KelpieRuntimePathOverrideParser.TryParse(args, out var commandArgs, out var runtimePathOverrides, out var runtimePathError))
{
    Console.Error.WriteLine(runtimePathError);
    Environment.ExitCode = 2;
    return;
}

KelpieRuntimePaths.SetOverrides(runtimePathOverrides);
args = commandArgs;

if (McpServerCliOptions.IsHelpRequested(args))
{
    Console.WriteLine(McpServerCliOptions.HelpText);
    return;
}

McpServerStartupOptions startupOptions;
try
{
    startupOptions = McpServerCliOptions.ParseStartupOptions(args);
}
catch (ArgumentException ex)
{
    Console.Error.WriteLine(ex.Message);
    Console.Error.WriteLine("Use --help for usage information.");
    Environment.ExitCode = 2;
    return;
}

var runtimeBaseDirectory = ResolveRuntimeBaseDirectory(args);
KpLogSetup.Configure(
    runtimeBaseDirectory,
    "kelpiemcp.log",
    KelpieRuntimePaths.KelpieMcpConfigFileName,
    "kelpiemcp");
KpLog.Info("KelpieMCPServer starting.");

// KelpieMCPServer runs only as a process of the signed-in user. A legacy service registration would run it
// under another identity shared by every installation, so refuse instead of serving from that identity.
if (Microsoft.Extensions.Hosting.WindowsServices.WindowsServiceHelpers.IsWindowsService())
{
    KpLog.Err("KelpieMCPServer was started as a Windows Service, which is no longer supported. Remove it with: kelpiemcp service unregister");
    Environment.ExitCode = 3;
    return;
}

try
{
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

builder.Configuration.Sources.Clear();
var configFilePath = KelpieRuntimePaths.GetConfigFilePath(runtimeBaseDirectory, KelpieRuntimePaths.KelpieMcpConfigFileName);
var trustStorePath = Path.Combine(KelpieRuntimePaths.GetDataDirectory(runtimeBaseDirectory), KelpieRuntimePaths.KelpieMcpTrustStoreFileName);
VerifyConfigurationTrust(configFilePath, trustStorePath, ResolveReloadConfig(args));
builder.Configuration.AddJsonFile(
    configFilePath,
    optional: true,
    reloadOnChange: false);

var controlPipeName = builder.Configuration["Server:ControlPipeName"];

if (string.IsNullOrWhiteSpace(controlPipeName))
{
    KpLog.Err("Server:ControlPipeName is not configured.");
    Console.Error.WriteLine("Server:ControlPipeName is not configured.");
    Environment.ExitCode = 2;
    return;
}

var serverUrl = startupOptions.ServerUrl;
var profilesDirectory = KelpieRuntimePaths.GetProfilesDirectory(runtimeBaseDirectory);
var reloadProfileNames = ResolveReloadProfileNames(args);

builder.WebHost.UseUrls(serverUrl);

builder.Logging.AddConsole(options =>
{
    options.LogToStandardErrorThreshold = LogLevel.Trace;
});

builder.Services.AddSingleton(new KelpieServerControlOptions(controlPipeName));
builder.Services.AddSingleton(startupOptions);
builder.Services.AddSingleton(KelpieProfileOperationsOptions.FromConfiguration(builder.Configuration));
var profileCatalog = new ReloadingSshConnectionProfileCatalog(
    profilesDirectory,
    trustStorePath,
    reloadProfileNames);
foreach (var error in profileCatalog.ProfileLoadErrors)
{
    KpLog.Warn($"SSH profile load error. profile={error.ProfileName}, reason={error.Reason}, message={error.Message}");
}

builder.Services.AddSingleton(profileCatalog);
builder.Services.AddSingleton<ISshConnectionProfileCatalog>(serviceProvider =>
    serviceProvider.GetRequiredService<ReloadingSshConnectionProfileCatalog>());
builder.Services.AddSingleton(CommandProcessingProviderCatalog.CreateDefault());
builder.Services.AddSingleton(ServiceConfigPathsProviderCatalog.CreateDefault());
builder.Services.AddSingleton<IWebPublicFileProvider, WebPublicFileProvider>();
builder.Services.AddSingleton<WebBulkTransferStore>();
builder.Services.AddSingleton<ServerDeploymentStore>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<LifecycleToolFilter>();
if (builder.Configuration.GetSection("Lifecycle").Exists())
{
    var lifecycle = builder.Configuration.GetSection("Lifecycle").Get<LifecycleOptions>()!;
    lifecycle.Validate();
    var replay = new Moyai.ProviderAuthentication.SqliteAssertionReplayCache(
        new(lifecycle.ReplayDatabasePath));
    await replay.InitializeAsync();
    var journal = new LifecycleDeploymentStore(lifecycle.DeploymentDatabasePath);
    await journal.InitializeAsync();
    builder.Services.AddSingleton(lifecycle);
    builder.Services.AddSingleton(journal);
    builder.Services.AddSingleton<Moyai.ProviderAuthentication.IAssertionValidator>(
        new Moyai.ProviderAuthentication.Es256AssertionValidator(
            new Moyai.ProviderAuthentication.FileAssertionTrustStore(lifecycle.TrustBundlePath),
            replay, new(lifecycle.Issuer), LifecycleContract.Capability));
}
builder.Services.AddSingleton<IKelpieSecretStore, InMemoryKelpieSecretStore>();
builder.Services.AddSingleton<IKelpieEnvironmentOverrideStore, InMemoryKelpieEnvironmentOverrideStore>();
builder.Services.AddSingleton<ISshPasswordSessionStore, InMemorySshPasswordSessionStore>();
builder.Services.AddSingleton<ISshPasswordProvider>(serviceProvider =>
    serviceProvider.GetRequiredService<ISshPasswordSessionStore>());
builder.Services.AddSingleton<SshTerminalSessionManager>();
builder.Services.AddSingleton<TargetInventoryCache>();
builder.Services.AddSingleton<ISshCommandRunner, SshNetCommandRunner>();
builder.Services.AddSingleton<IHostRebootStore>(new FileHostRebootStore(
    Path.Combine(KelpieRuntimePaths.GetDataDirectory(runtimeBaseDirectory), "host-reboots")));
builder.Services.AddSingleton<HostRebootService>();
builder.Services.AddSingleton<ISshFileExporter>(serviceProvider => new SshNetFileExporter(
    serviceProvider.GetRequiredService<ISshPasswordProvider>(),
    Path.Combine(KelpieRuntimePaths.GetDataDirectory(runtimeBaseDirectory), "exports")));
builder.Services.AddSingleton(serviceProvider => new SshCommandService(
    serviceProvider.GetRequiredService<IReadOnlyCollection<ICommandProcessingProvider>>(),
    serviceProvider.GetRequiredService<ISshCommandRunner>(),
    serviceProvider.GetRequiredService<IKelpieEnvironmentOverrideStore>()));
builder.Services.AddSingleton<ControlPipeInstanceGuard>();
builder.Services.AddHostedService(serviceProvider =>
    serviceProvider.GetRequiredService<ControlPipeInstanceGuard>());
builder.Services.AddHostedService<NamedPipeShutdownService>();

builder.Services
    .AddMcpServer(options =>
    {
        options.ServerInstructions = KelpieMcpGuidance.ServerInstructions;
        options.ServerInfo = new()
        {
            Name = "KelpieSSH",
            Version = typeof(KelpieTools).Assembly.GetName().Version?.ToString() ?? "unknown",
        };
    })
    .WithHttpTransport(options =>
    {
        options.Stateless = true;
    })
    .WithRequestFilters(filters => filters.AddCallToolFilter(next => (request, cancellationToken) =>
        request.Services!.GetRequiredService<LifecycleToolFilter>().InvokeAsync(request, next, cancellationToken)))
    .WithToolsFromAssembly()
    .WithPromptsFromAssembly();

var app = builder.Build();

app.MapGet("/", () => Results.Text(
    "KelpieMCPServer is running.\nMCP endpoint: /mcp\nHealth endpoint: /health\n",
    "text/plain"));
app.MapGet("/health", () => Results.Json(new
{
    Status = "ok",
    Name = "KelpieMCPServer",
    McpEndpoint = "/mcp",
}));
app.MapMcp("/mcp");

app.Lifetime.ApplicationStarted.Register(() =>
{
    KpLog.Info("KelpieMCPServer has started.");
    if (!args.Contains("--no-tray", StringComparer.OrdinalIgnoreCase))
    {
        var binDirectory = KelpieRuntimePaths.GetBinDirectory(Path.GetDirectoryName(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar))!);
        try { KelpieTrayLauncher.TryStart(binDirectory, optional: true); }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception) { KpLog.Err("Optional tray launch failed.", ex); }
    }
    KpLog.Info($"KelpieMCPServer listening on {serverUrl}/mcp.");
});
app.Lifetime.ApplicationStopping.Register(() => KpLog.Info("KelpieMCPServer stopping."));
app.Lifetime.ApplicationStopped.Register(() =>
{
    KpLog.Info("KelpieMCPServer stopped.");
    KpLog.Flush();
});

await app.RunAsync();
}
catch (Exception ex)
{
    KpLog.Err("KelpieMCPServer startup failed.", ex);
    Console.Error.WriteLine(McpServerStartupFailureFormatter.Format(ex));
    Environment.ExitCode = 1;
}
finally
{
    KpLog.Flush();
}

static string ResolveRuntimeBaseDirectory(string[] args)
{
    for (var index = 0; index < args.Length; index++)
    {
        var arg = args[index];
        if (string.Equals(arg, "--runtime-base", StringComparison.OrdinalIgnoreCase)
            && index + 1 < args.Length
            && !string.IsNullOrWhiteSpace(args[index + 1]))
        {
            return Path.GetFullPath(args[index + 1]);
        }

        const string prefix = "--runtime-base=";
        if (arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            var value = arg[prefix.Length..];
            if (!string.IsNullOrWhiteSpace(value))
            {
                return Path.GetFullPath(value);
            }
        }
    }

    return Environment.CurrentDirectory;
}

static bool ResolveReloadConfig(string[] args)
{
    return args.Any(arg => string.Equals(arg, "--reload-config", StringComparison.OrdinalIgnoreCase));
}

static IReadOnlyCollection<string> ResolveReloadProfileNames(string[] args)
{
    var reloadProfileNames = new List<string>();
    const string prefix = "--reload-profile:";
    foreach (var arg in args)
    {
        if (!arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            continue;
        }

        var profileName = arg[prefix.Length..].Trim();
        if (!string.IsNullOrWhiteSpace(profileName))
        {
            reloadProfileNames.Add(profileName);
        }
    }

    return reloadProfileNames
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();
}

static void VerifyConfigurationTrust(string configFilePath, string trustStorePath, bool reloadConfig)
{
    if (!File.Exists(configFilePath))
    {
        return;
    }

    var trustStore = SshProfileTrustStore.Load(trustStorePath);
    var trustStoreChanged = VerifyCreatorPathHash(trustStore);
    var currentHash = SshProfileTrustStore.ComputeFileHash(configFilePath);
    if (reloadConfig || !trustStore.TryGetConfigHash(out var trustedHash))
    {
        trustStore.SetConfigHash(currentHash);
        trustStore.Save(trustStorePath);
        return;
    }

    if (!string.Equals(currentHash, trustedHash, StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException(
            "MCP server configuration hash does not match trusted baseline. Start with --reload-config to accept the current configuration.");
    }

    if (trustStoreChanged)
    {
        trustStore.Save(trustStorePath);
    }
}

static bool VerifyCreatorPathHash(SshProfileTrustStore trustStore)
{
    var executablePath = Environment.ProcessPath ?? AppContext.BaseDirectory;
    var currentCreatorPathHash = SshProfileTrustStore.ComputePathHash(executablePath);
    if (!trustStore.TryGetCreatorPathHash(out var trustedCreatorPathHash))
    {
        trustStore.SetCreatorPathHashIfMissing(currentCreatorPathHash);
        return true;
    }

    if (!string.Equals(currentCreatorPathHash, trustedCreatorPathHash, StringComparison.OrdinalIgnoreCase))
    {
        KpLog.Warn("MCP trust store creator path hash differs from current executable path hash.");
    }

    return false;
}
