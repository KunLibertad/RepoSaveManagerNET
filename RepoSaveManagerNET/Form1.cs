using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json.Nodes;
using static RepoSaveManagerNET.UiLanguage;

namespace RepoSaveManagerNET;

/// <summary>
/// Lists game saves and backups and coordinates opening, editing, and restoring them.
/// </summary>
public partial class Form1 : Form
{
    private enum SaveSource { Game, ManualBackup, AutomaticBackup }

    private sealed record SaveEntry(string Path, SaveSource Source, bool IsReadable)
    {
        public bool IsBackup => Source != SaveSource.Game;
    }

    private readonly ToolStripDropDownButton autoBackupStatus = new();
    private readonly ToolStripMenuItem autoBackupToggle = new();
    private readonly System.Windows.Forms.Timer refreshTimer = new() { Interval = 500 };
    private readonly ToolStripButton deleteButton = new();
    private readonly ToolStripButton aliasButton = new();
    private readonly ToolStripButton liveButton = new();
    private readonly ToolStripButton playButton = new() { Alignment = ToolStripItemAlignment.Right };
    private readonly ToolStripButton aboutButton = new() { Alignment = ToolStripItemAlignment.Right };
    private AutoBackupMonitor? autoBackup;
    private int displayedRevision;

    public Form1()
    {
        UiLanguage.Load();
        InitializeComponent();
        Icon = Program.WindowIcon;
        saves.Groups.Add(new ListViewGroup());
        saves.Groups.Add(new ListViewGroup());
        saves.Groups.Add(new ListViewGroup());
        status.ShowItemToolTips = true;
        autoBackupStatus.DropDownItems.Add(autoBackupToggle);
        autoBackupToggle.Click += async (_, _) => await ToggleAutoBackupAsync();
        status.Items.Add(autoBackupStatus);

        openButton.Image = FugueIcons.Get("folder-open");
        refreshButton.Image = FugueIcons.Get("arrow-circle-double");
        editButton.Image = FugueIcons.Get("document--pencil");
        backupButton.Image = FugueIcons.Get("database--plus");
        restoreButton.Image = FugueIcons.Get("arrow-return");
        deleteButton.Image = FugueIcons.Get("bin");
        deleteButton.Click += (_, _) => Run(DeleteSelected);
        toolbar.Items.Add(deleteButton);
        aliasButton.Click += (_, _) => Run(EditAlias);
        toolbar.Items.Add(aliasButton);
        liveButton.Click += (_, _) =>
        {
            using var dialog = new LiveEditDialog();
            dialog.ShowDialog(this);
        };
        toolbar.Items.Add(liveButton);
        playButton.Image = FugueIcons.Get("game");
        playButton.Click += (_, _) => LaunchGame();
        toolbar.Items.Add(playButton);
        aboutButton.Image = FugueIcons.Get("information");
        aboutButton.Click += (_, _) =>
        {
            using var dialog = new AboutDialog();
            dialog.ShowDialog(this);
        };
        toolbar.Items.Add(aboutButton);

        var languageMenu = new ToolStripDropDownButton { Image = FugueIcons.Get("globe") };
        foreach (var (code, name) in UiLanguage.Options)
        {
            var item = new ToolStripMenuItem(name) { Tag = code };
            item.Click += (_, _) => Run(() =>
            {
                if (Culture.Name == code)
                    return;

                UiLanguage.Select(code);
                ApplyLanguage(languageMenu);
                RefreshSaves();
            });
            languageMenu.DropDownItems.Add(item);
        }
        toolbar.Items.Add(new ToolStripSeparator());
        toolbar.Items.Add(languageMenu);
        ApplyLanguage(languageMenu);

        refreshTimer.Tick += (_, _) => RefreshFromMonitor();
        Load += (_, _) =>
        {
            if (AutoBackupPreference.Load())
                StartAutoBackup();
            Run(RefreshSaves);
        };
        Disposed += (_, _) =>
        {
            refreshTimer.Dispose();
            autoBackup?.Dispose();
        };
        refreshButton.Click += (_, _) => Run(RefreshSaves);
        openButton.Click += (_, _) => Run(OpenFile);
        editButton.Click += (_, _) => Run(EditSelected);
        backupButton.Click += (_, _) => Run(BackupSelected);
        restoreButton.Click += (_, _) => Run(RestoreSelected);
        saves.SelectedIndexChanged += (_, _) => UpdateActions();
        saves.ItemActivate += (_, _) => Run(EditSelected);
        UpdateActions();
    }

    private void ApplyLanguage(ToolStripDropDownButton languageMenu)
    {
        Text = T("AppTitle");
        openButton.Text = T("Open");
        refreshButton.Text = T("Refresh");
        editButton.Text = T("Edit");
        backupButton.Text = T("Backup");
        restoreButton.Text = T("Restore");
        deleteButton.Text = T("DeleteSave");
        aliasButton.Text = T("EditAlias");
        liveButton.Text = T("LiveEdit");
        playButton.Text = T("LaunchGame");
        aboutButton.Text = T("About");
        autoBackupToggle.Text = T("AutoBackupToggle");
        languageMenu.Text = T("Language");
        foreach (ToolStripMenuItem item in languageMenu.DropDownItems)
            item.Checked = (string?)item.Tag == Culture.Name;

        saves.Groups[0].Header = T("GameSaves");
        saves.Groups[1].Header = T("Backups");
        saves.Groups[2].Header = T("AutoBackups");
        UpdateAutoBackupStatus();
        string[] columns = ["Slot", "Team", "Level", "Money", "Players", "Date", "Status"];
        for (int i = 0; i < columns.Length; i++)
            saves.Columns[i].Text = T(columns[i]);
    }

    private SaveEntry? Selected => saves.SelectedItems.Count == 1
        ? (SaveEntry?)saves.SelectedItems[0].Tag : null;

    private void UpdateActions()
    {
        SaveEntry? selected = Selected;
        editButton.Enabled = selected is { IsReadable: true } && selected.Source != SaveSource.AutomaticBackup;
        backupButton.Enabled = selected is { IsBackup: false, IsReadable: true };
        restoreButton.Enabled = selected is { IsBackup: true, IsReadable: true };
        deleteButton.Enabled = selected is not null;
        aliasButton.Enabled = selected is not null;
    }

    private void RefreshSaves()
    {
        // Rows are rebuilt from disk. Keep the selected path so the same file stays selected.
        string? selectedPath = Selected?.Path;
        var gamePaths = SaveFiles.GameSaves(SaveFiles.GameFolder)
            .OrderByDescending(File.GetLastWriteTime).ToArray();
        var backups = SaveFiles.Backups().OrderByDescending(File.GetCreationTime).ToArray();
        var automatic = SaveFiles.AutomaticBackups(SaveFiles.AutoBackupFolder)
            .OrderByDescending(File.GetLastWriteTime).ToArray();

        saves.BeginUpdate();
        try
        {
            saves.Items.Clear();
            foreach (string path in gamePaths)
                AddSave(path, SaveSource.Game);
            foreach (string path in backups)
                AddSave(path, SaveSource.ManualBackup);
            foreach (string path in automatic)
                AddSave(path, SaveSource.AutomaticBackup);
            foreach (ListViewItem item in saves.Items)
                if (((SaveEntry)item.Tag!).Path == selectedPath)
                    item.Selected = true;
        }
        finally
        {
            saves.EndUpdate();
            UpdateActions();
        }

        statusLabel.Text = gamePaths.Length == 0 && backups.Length == 0 && automatic.Length == 0
            ? T("Empty")
            : Format("Counts", gamePaths.Length, backups.Length + automatic.Length);
    }

    private void RefreshFromMonitor()
    {
        if (autoBackup is null)
            return;

        UpdateAutoBackupStatus();
        int revision = autoBackup.Revision;
        if (revision == displayedRevision)
            return;

        try
        {
            RefreshSaves();
            displayedRevision = revision;
        }
        catch (Exception error) when (SaveFiles.IsFileError(error))
        {
            // Disk contents changed during the refresh. The timer will retry.
        }
    }

    private void StartAutoBackup()
    {
        displayedRevision = 0;
        autoBackup = new AutoBackupMonitor(SaveFiles.GameFolder, SaveFiles.AutoBackupFolder);
        refreshTimer.Start();
        UpdateAutoBackupStatus();
    }

    private async Task ToggleAutoBackupAsync()
    {
        var monitor = autoBackup;
        try
        {
            AutoBackupPreference.Save(monitor is null);
            if (monitor is null)
            {
                StartAutoBackup();
                return;
            }

            // Finish the current capture before permitting a new monitor to start.
            refreshTimer.Stop();
            autoBackupStatus.Enabled = false;
            try
            {
                await monitor.StopAsync();
            }
            finally
            {
                autoBackup = null;
                if (!IsDisposed)
                {
                    autoBackupStatus.Enabled = true;
                    UpdateAutoBackupStatus();
                }
            }

            if (!IsDisposed)
                RefreshSaves();
        }
        catch (Exception error) when (SaveFiles.IsFileError(error))
        {
            if (!IsDisposed)
                MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void UpdateAutoBackupStatus()
    {
        autoBackupToggle.Checked = autoBackup is not null;
        var (text, hint) = autoBackup switch
        {
            null => ("AutoBackupOff", "AutoBackupOffHint"),
            { HasErrors: true } => ("AutoBackupDelayed", "AutoBackupDelayedHint"),
            _ => ("AutoBackupActive", "AutoBackupHint")
        };
        string label = T(text);
        if (autoBackupStatus.Text != label)
        {
            autoBackupStatus.Text = label;
            autoBackupStatus.ToolTipText = T(hint);
        }
    }

    private void AddSave(string path, SaveSource source)
    {
        string slot = Path.GetFileNameWithoutExtension(path);
        var row = new ListViewItem(SaveAliases.Get(path) ?? slot, saves.Groups[(int)source]);
        DateTime timestamp = source == SaveSource.ManualBackup ? File.GetCreationTime(path) : File.GetLastWriteTime(path);
        string date = timestamp.ToString("g", Culture);
        bool readable = false;
        try
        {
            SaveDocument document = SaveDocument.FromBytes(SaveFiles.ReadShared(path, out _));
            row.SubItems.AddRange([
                document.Value("teamName")?.ToString() ?? "—",
                document.Stats?["level"]?.ToString() ?? "—",
                document.Stats?["currency"]?.ToString() ?? "—",
                (document.Value("playerNames") as JsonObject)?.Count.ToString() ?? "—",
                date, T("Available")]);
            row.ToolTipText = SaveSummary.Tooltip(document, path);
            readable = true;
        }
        // Keep unreadable saves visible so the list can show which files could not be opened.
        catch (Exception error) when (SaveFiles.IsFileError(error))
        {
            row.SubItems.AddRange(["—", "—", "—", "—", date, T("ReadError")]);
            row.ToolTipText = error.Message;
        }

        row.Tag = new SaveEntry(path, source, readable);
        saves.Items.Add(row);
    }

    private void EditAlias()
    {
        if (Selected is not SaveEntry entry)
            return;

        using var dialog = new Form
        {
            Text = T("EditAlias"),
            Icon = Program.WindowIcon,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            ClientSize = new Size(420, 136),
            AutoScaleMode = AutoScaleMode.Font,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false
        };
        var input = new TextBox
        {
            Location = new Point(12, 56), Width = 396,
            Text = SaveAliases.Get(entry.Path) ?? "", MaxLength = SaveAliases.MaxLength
        };
        var save = new Button { Text = T("Save"), Location = new Point(212, 96), Width = 94, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = T("Cancel"), Location = new Point(314, 96), Width = 94, DialogResult = DialogResult.Cancel };
        dialog.Controls.AddRange([
            new Label { Text = T("AliasHint"), Location = new Point(12, 12), Size = new Size(396, 40) },
            input, save, cancel]);
        dialog.AcceptButton = save;
        dialog.CancelButton = cancel;
        dialog.ActiveControl = input;
        input.SelectAll();
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            SaveAliases.Set(entry.Path, input.Text);
            RefreshSaves();
        }
    }

    private void OpenFile()
    {
        using var dialog = new OpenFileDialog
        {
            Title = T("OpenTitle"),
            InitialDirectory = SaveFiles.GameFolder,
            Filter = T("SaveFilter") + " (*.es3)|*.es3"
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            bool isGameSave = SaveFiles.GameSaves(SaveFiles.GameFolder)
                .Contains(dialog.FileName, StringComparer.OrdinalIgnoreCase);
            Edit(new SaveEntry(dialog.FileName, isGameSave ? SaveSource.Game : SaveSource.ManualBackup, true));
        }
    }

    private void LaunchGame()
    {
        try
        {
            // Let Windows pass the Steam protocol URL to the registered Steam client.
            using var process = Process.Start(new ProcessStartInfo("steam://run/3241660") { UseShellExecute = true });
        }
        catch (Win32Exception error)
        {
            MessageBox.Show(this, T("LaunchGameFailed") + Environment.NewLine + error.Message,
                Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void EditSelected()
    {
        if (Selected is { IsReadable: true } entry && entry.Source != SaveSource.AutomaticBackup)
            Edit(entry);
    }

    private void Edit(SaveEntry entry)
    {
        using var editor = new SaveEditor(entry.Path, SaveDocument.Open(entry.Path), entry.IsBackup);
        if (editor.ShowDialog(this) == DialogResult.OK)
        {
            RefreshSaves();
            statusLabel.Text = T("Saved");
        }
    }

    private void BackupSelected()
    {
        if (Selected is not { IsBackup: false, IsReadable: true } entry)
            return;

        SaveFiles.Backup(entry.Path, SaveFiles.IsNested(entry.Path));
        RefreshSaves();
        statusLabel.Text = T("BackedUp");
    }

    private void RestoreSelected()
    {
        if (Selected is not { IsBackup: true, IsReadable: true } entry)
            return;

        string name = DisplayName(entry.Path);
        if (MessageBox.Show(this, Format("ConfirmRestore", name),
            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2)
            != DialogResult.Yes)
            return;

        SaveFiles.Restore(entry.Path, SaveFiles.GameFolder, SaveFiles.BackupFolder);
        RefreshSaves();
        statusLabel.Text = T("Restored");
    }

    private void DeleteSelected()
    {
        if (Selected is not SaveEntry entry)
            return;

        string name = DisplayName(entry.Path);
        string group = saves.Groups[(int)entry.Source].Header;
        string date = saves.SelectedItems[0].SubItems[5].Text;
        string message = Format("ConfirmDeleteSave", name, group, date);
        if (!entry.IsBackup)
            message += Environment.NewLine + T("DeleteGameCopies");

        if (MessageBox.Show(this, message, T("DeleteSave"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        DeleteEntry(entry);
        RefreshSaves();
        statusLabel.Text = T("SaveDeleted");
    }

    private static string DisplayName(string path)
    {
        string name = Path.GetFileName(path);
        return SaveAliases.Get(path) is { } alias ? Format("QualifiedField", alias, name) : name;
    }

    private void DeleteEntry(SaveEntry entry)
    {
        switch (entry.Source)
        {
            case SaveSource.Game:
                SaveFiles.DeleteGameSlot(entry.Path);
                break;
            case SaveSource.ManualBackup:
                File.Delete(entry.Path);
                break;
            case SaveSource.AutomaticBackup:
                SaveFiles.DeleteAutomaticBackup(SaveFiles.AutoBackupFolder, entry.Path);
                break;
        }
    }

    private void Run(Action action)
    {
        try
        {
            action();
        }
        catch (Exception error) when (SaveFiles.IsFileError(error))
        {
            MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
