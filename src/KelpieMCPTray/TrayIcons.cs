using System.Runtime.InteropServices;
using KelpieSSH.Application.Management;

namespace KelpieMCPTray;

/// <summary>Loads the embedded KelpieMCPServer icon and derives the tray state variants.</summary>
internal static class TrayIcons
{
    private const string ResourceName = "KelpieMCPTray.Icon.ico";

    /// <summary>The application icon for windows (32 px).</summary>
    internal static Icon Application { get; } = Load(new Size(32, 32));

    private static readonly Icon Base = Load(SystemInformation.SmallIconSize);
    private static readonly Icon RunningIcon = WithBadge(Color.FromArgb(46, 204, 64));
    private static readonly Icon StoppedIcon = WithBadge(Color.FromArgb(150, 150, 150));

    /// <summary>Returns the shared tray icon for a server state; the instances live for the process lifetime.</summary>
    internal static Icon For(McpServerState state) => state switch
    {
        McpServerState.Running => RunningIcon,
        McpServerState.Stopped => StoppedIcon,
        _ => Base,
    };

    private static Icon Load(Size size)
    {
        using var stream = typeof(TrayIcons).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("The KelpieMCPServer icon resource is missing.");
        return new Icon(stream, size);
    }

    private static Icon WithBadge(Color color)
    {
        var size = SystemInformation.SmallIconSize;
        using var bitmap = new Bitmap(size.Width, size.Height);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            graphics.DrawIcon(Base, new Rectangle(Point.Empty, size));
            var diameter = Math.Max(6, size.Width * 7 / 16);
            var badge = new Rectangle(size.Width - diameter, size.Height - diameter, diameter - 1, diameter - 1);
            using var fill = new SolidBrush(color);
            using var outline = new Pen(Color.White, Math.Max(1f, size.Width / 16f));
            graphics.FillEllipse(fill, badge);
            graphics.DrawEllipse(outline, badge);
        }

        var handle = bitmap.GetHicon();
        try
        {
            using var temporary = Icon.FromHandle(handle);
            return (Icon)temporary.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);
}
