namespace RepoSaveManagerNET;

partial class Form1
{
    private ToolStrip toolbar = null!;
    private ToolStripButton openButton = null!;
    private ToolStripButton refreshButton = null!;
    private ToolStripButton editButton = null!;
    private ToolStripButton backupButton = null!;
    private ToolStripButton restoreButton = null!;
    private ListView saves = null!;
    private StatusStrip status = null!;
    private ToolStripStatusLabel statusLabel = null!;

    private void InitializeComponent()
    {
        toolbar = new ToolStrip();
        openButton = new ToolStripButton();
        refreshButton = new ToolStripButton();
        editButton = new ToolStripButton();
        backupButton = new ToolStripButton();
        restoreButton = new ToolStripButton();
        saves = new ListView();
        status = new StatusStrip();
        statusLabel = new ToolStripStatusLabel();
        SuspendLayout();

        toolbar.GripStyle = ToolStripGripStyle.Hidden;
        toolbar.Items.AddRange([openButton, refreshButton, new ToolStripSeparator(),
            editButton, backupButton, restoreButton]);

        saves.Dock = DockStyle.Fill;
        saves.View = View.Details;
        saves.FullRowSelect = true;
        saves.MultiSelect = false;
        saves.HideSelection = false;
        saves.ShowItemToolTips = true;
        saves.Columns.Add("", 245);
        saves.Columns.Add("", 145);
        saves.Columns.Add("", 65);
        saves.Columns.Add("", 75);
        saves.Columns.Add("", 85);
        saves.Columns.Add("", 165);
        saves.Columns.Add("", 110);

        status.Items.Add(statusLabel);
        statusLabel.Spring = true;
        statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        Controls.Add(saves);
        Controls.Add(status);
        Controls.Add(toolbar);

        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(930, 490);
        MinimumSize = new Size(720, 330);
        StartPosition = FormStartPosition.CenterScreen;
        ResumeLayout(performLayout: true);
    }
}
