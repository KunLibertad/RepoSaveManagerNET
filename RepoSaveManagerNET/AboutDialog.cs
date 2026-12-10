using System.Reflection;
using static RepoSaveManagerNET.UiLanguage;

namespace RepoSaveManagerNET;

internal sealed class AboutDialog : Form
{
    private readonly Bitmap logo = Program.WindowIcon.ToBitmap();

    public AboutDialog()
    {
        Text = T("About");
        Icon = Program.WindowIcon;
        AutoScaleMode = AutoScaleMode.Font;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var layout = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(18),
            Dock = DockStyle.Fill
        };
        var header = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        header.Controls.Add(new PictureBox { Image = logo, Size = new Size(40, 40), SizeMode = PictureBoxSizeMode.Zoom });
        string? version = typeof(AboutDialog).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion.Split('+')[0];
        header.Controls.Add(new Label
        {
            Text = Format("AboutVersion", version ?? "—"),
            AutoSize = true,
            Margin = new Padding(8, 12, 0, 0)
        });
        layout.Controls.Add(header);
        AddText(layout, Format("AboutAuthor", "Marco Antonio Guerrero Lopez (A.K.A. KunLibertad)"));
        AddText(layout, T("AboutGame"));
        AddText(layout, T("AboutFugue"));
        AddText(layout, T("AboutLicense"));

        var close = new Button { Text = T("AboutClose"), AutoSize = true, DialogResult = DialogResult.Cancel };
        layout.Controls.Add(close);
        Controls.Add(layout);
        AcceptButton = CancelButton = close;
    }

    private static void AddText(FlowLayoutPanel layout, string text)
    {
        layout.Controls.Add(new Label
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(410, 0),
            Margin = new Padding(3, 8, 3, 5)
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            logo.Dispose();
        base.Dispose(disposing);
    }
}
