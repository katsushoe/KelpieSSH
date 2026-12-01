namespace KelpieMCPTray;

/// <summary>Keeps the status light in color on the disabled status line, as the Moyai tray does.</summary>
internal sealed class StatusMenuRenderer : ToolStripProfessionalRenderer
{
    internal const string StatusItemName = "serverStatusItem";

    protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
    {
        if (e.Item.Name == StatusItemName && e.Image is not null)
            e.Graphics.DrawImage(e.Image, e.ImageRectangle);
        else base.OnRenderItemImage(e);
    }
}
