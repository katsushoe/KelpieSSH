namespace KelpieMCPTray;

/// <summary>Read-only window with the details of the last server status check.</summary>
internal sealed class StatusForm : Form
{
    private readonly TextBox details = new()
    {
        Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, TabIndex = 0,
        Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
        Location = new Point(16, 16), Size = new Size(528, 284), AccessibleName = "KelpieMCPServerの状態",
    };

    internal StatusForm()
    {
        var close = new Button
        {
            Text = "閉じる", TabIndex = 1, UseVisualStyleBackColor = true,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right, Location = new Point(448, 316), Size = new Size(96, 28),
        };
        close.Click += (_, _) => Close();
        Text = "KelpieMCPServerの状態";
        Icon = TrayIcons.Application;
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(560, 360);
        MinimumSize = new Size(480, 260);
        StartPosition = FormStartPosition.CenterScreen;
        CancelButton = close;
        Controls.Add(details);
        Controls.Add(close);
    }

    internal void ShowDetails(string text)
    {
        details.Text = text.ReplaceLineEndings(Environment.NewLine);
        details.SelectionStart = 0;
        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
    }
}
