using System.Text.Json;
using System.Text.Json.Nodes;
using static RepoSaveManagerNET.UiLanguage;

namespace RepoSaveManagerNET;

/// <summary>
/// Edits save fields and stages shop purchases before backing up and writing the save.
/// </summary>
internal sealed class SaveEditor : Form
{
    // Each list entry points back to its parent node so edits update the original JSON tree.
    private sealed record Field(
        string Path, JsonNode Parent, string? Key, int Index, SaveFieldDisplay Display)
    {
        public bool CanEdit => Display.Group == SaveFieldGroup.Gameplay;

        public JsonNode? Value
        {
            get => Key is null ? Parent[Index] : Parent[Key];
            set
            {
                if (Key is null)
                    Parent[Index] = value;
                else
                    Parent[Key] = value;
            }
        }
    }

    private readonly string path;
    private readonly SaveDocument document;
    private readonly bool isBackup;
    private readonly List<Field> fields = [];
    private readonly ListView values = new();
    private readonly ToolStripTextBox filter = new() { AutoSize = false, Width = 250 };
    private readonly ToolStripButton edit = new(T("EditValue") + "…") { Image = FugueIcons.Get("document--pencil") };
    private readonly ToolStripButton save = new(T("Save")) { Image = FugueIcons.Get("disk") };
    private bool dirty;

    public SaveEditor(string path, SaveDocument document, bool isBackup)
    {
        this.path = path;
        this.document = document;
        this.isBackup = isBackup;
        Text = Format("EditorTitle", Path.GetFileNameWithoutExtension(path));
        Icon = Program.WindowIcon;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1060, 520);
        MinimumSize = new Size(600, 320);
        AutoScaleMode = AutoScaleMode.Font;

        var toolbar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };
        var fieldSeparator = new ToolStripSeparator();
        var fieldSearchLabel = new ToolStripLabel(T("Search"));
        toolbar.Items.AddRange([save, edit, fieldSeparator, fieldSearchLabel, filter]);

        values.Dock = DockStyle.Fill;
        values.View = View.Details;
        values.FullRowSelect = true;
        values.MultiSelect = false;
        values.HideSelection = false;
        values.ShowItemToolTips = true;
        values.Groups.AddRange([
            new ListViewGroup(nameof(SaveFieldGroup.Gameplay), T("GameplayFields")),
            new ListViewGroup(nameof(SaveFieldGroup.Information), T("InformationFields")),
            new ListViewGroup(nameof(SaveFieldGroup.Technical), T("TechnicalFields"))]);
        values.Columns.Add(T("Field"), 375);
        values.Columns.Add(T("Value"), 120);
        values.Columns.Add(T("Type"), 105);
        values.Columns.Add(T("Description"), 430);

        var status = new StatusStrip();
        status.Items.Add(new ToolStripStatusLabel(path) { Spring = true, TextAlign = ContentAlignment.MiddleLeft });

        var tabs = new TabControl { Dock = DockStyle.Fill };
        var fieldsPage = new TabPage(T("FieldsTab"));
        fieldsPage.Controls.Add(values);
        tabs.TabPages.Add(fieldsPage);
        if (document.Value("dictionaryOfDictionaries") is JsonObject stats)
        {
            var shopPage = new ShopCatalogPage(stats);
            shopPage.Changed += (_, _) =>
            {
                MarkDirty();
                RebuildFields();
            };
            tabs.TabPages.Add(shopPage);
            tabs.SelectedIndexChanged += (_, _) =>
            {
                bool showingFields = tabs.SelectedTab == fieldsPage;
                edit.Visible = fieldSeparator.Visible = fieldSearchLabel.Visible = filter.Visible = showingFields;
                if (tabs.SelectedTab == shopPage)
                    shopPage.RefreshItems();
            };
        }

        Controls.Add(tabs);
        Controls.Add(status);
        Controls.Add(toolbar);

        filter.TextChanged += (_, _) => RefreshFields();
        values.SelectedIndexChanged += (_, _) => edit.Enabled = SelectedField?.CanEdit == true;
        values.ItemActivate += (_, _) => EditSelected();
        edit.Click += (_, _) => EditSelected();
        save.Click += (_, _) => SaveChanges();
        FormClosing += ConfirmClose;
        RebuildFields();
        save.Enabled = false;
    }

    private void RebuildFields()
    {
        fields.Clear();
        CollectFields(document.Root, [], "", document.Value("playerNames") as JsonObject);
        RefreshFields();
    }

    private void MarkDirty()
    {
        dirty = true;
        save.Enabled = true;
    }

    private Field? SelectedField => values.SelectedItems.Count == 1
        ? values.SelectedItems[0].Tag as Field : null;

    private void CollectFields(JsonNode node, string[] keys, string prefix, JsonObject? playerNames)
    {
        if (node is JsonObject obj)
        {
            foreach (var pair in obj)
            {
                // ES3 uses this key to store serialization metadata.
                if (pair.Key == "__type")
                    continue;
                string name = prefix.Length == 0 ? pair.Key : $"{prefix} / {pair.Key}";
                AddField(pair.Value, obj, pair.Key, -1, [.. keys, pair.Key], name, playerNames);
            }
        }
        else if (node is JsonArray array)
        {
            for (int index = 0; index < array.Count; index++)
                AddField(array[index], array, null, index, [.. keys, $"[{index}]"],
                    $"{prefix} [{index}]", playerNames);
        }
    }

    private void AddField(
        JsonNode? value, JsonNode parent, string? key, int index, string[] keys, string path, JsonObject? playerNames)
    {
        if (value is JsonObject or JsonArray)
            CollectFields(value, keys, path, playerNames);
        else
            fields.Add(new Field(path, parent, key, index, SaveFieldDisplay.Describe(keys, path, playerNames)));
    }

    private static JsonValueKind KindOf(JsonNode? node) => node?.GetValueKind() ?? JsonValueKind.Null;

    private void RefreshFields(Field? selected = null)
    {
        string query = filter.Text.Trim();
        values.BeginUpdate();
        try
        {
            values.Items.Clear();
            foreach (Field field in fields)
            {
                string value = field.Value?.ToString() ?? "null";
                SaveFieldDisplay display = field.Display;
                if (Culture.CompareInfo.IndexOf(display.Name, query, System.Globalization.CompareOptions.IgnoreCase) < 0
                    && Culture.CompareInfo.IndexOf(display.Description, query, System.Globalization.CompareOptions.IgnoreCase) < 0
                    && !field.Path.Contains(query, StringComparison.OrdinalIgnoreCase)
                    && !value.Contains(query, StringComparison.OrdinalIgnoreCase))
                    continue;

                var row = new ListViewItem([display.Name, value, TypeName(KindOf(field.Value)), display.Description])
                {
                    Group = values.Groups[display.Group.ToString()],
                    Tag = field,
                    ToolTipText = display.Description + Environment.NewLine + field.Path
                };
                values.Items.Add(row);
                if (field == selected)
                {
                    row.Selected = true;
                    row.Focused = true;
                }
            }
        }
        finally
        {
            values.EndUpdate();
            if (values.SelectedItems.Count == 1)
                values.SelectedItems[0].EnsureVisible();
            edit.Enabled = SelectedField?.CanEdit == true;
        }
    }

    private static string TypeName(JsonValueKind kind) => kind switch
    {
        JsonValueKind.String => T("String"),
        JsonValueKind.Number => T("Number"),
        JsonValueKind.True or JsonValueKind.False => T("Boolean"),
        _ => T("Null")
    };

    private void EditSelected()
    {
        if (SelectedField is not { CanEdit: true } field)
            return;

        JsonValueKind kind = KindOf(field.Value);
        if (kind == JsonValueKind.Null)
        {
            MessageBox.Show(this, T("NullError"),
                Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new Form
        {
            Text = T("EditValue"),
            Icon = Program.WindowIcon,
            ClientSize = new Size(560, 185),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedSingle,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            AutoScaleMode = AutoScaleMode.Font
        };
        var label = new Label
        {
            Text = field.Display.Name + Environment.NewLine + field.Display.Description,
            Location = new Point(12, 12),
            Size = new Size(536, 76)
        };
        var input = new TextBox
        {
            Location = new Point(12, 94), Width = 536,
            Text = kind == JsonValueKind.String ? field.Value!.GetValue<string>() : field.Value!.ToJsonString()
        };
        var ok = new Button { Text = T("OK"), Location = new Point(360, 143), Width = 90 };
        var cancel = new Button { Text = T("Cancel"), Location = new Point(458, 143), Width = 90,
            DialogResult = DialogResult.Cancel };
        dialog.Controls.AddRange([label, input, ok, cancel]);
        dialog.AcceptButton = ok;
        dialog.CancelButton = cancel;
        dialog.ActiveControl = input;
        ok.Click += (_, _) =>
        {
            try
            {
                JsonNode? replacement = ParseValue(input.Text, field.Value!, kind);
                if (!JsonNode.DeepEquals(replacement, field.Value))
                {
                    field.Value = replacement;
                    MarkDirty();
                }

                dialog.DialogResult = DialogResult.OK;
            }
            catch (JsonException)
            {
                MessageBox.Show(dialog, kind == JsonValueKind.Number
                    ? T("InvalidNumber")
                    : T("InvalidBoolean"), dialog.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
            RefreshFields(field);
    }

    private static JsonNode? ParseValue(string text, JsonNode original, JsonValueKind kind)
    {
        if (kind == JsonValueKind.String)
            return JsonValue.Create(text);

        if (kind is JsonValueKind.True or JsonValueKind.False)
            return bool.TryParse(text, out bool flag) ? JsonValue.Create(flag) : throw new JsonException();

        JsonNode? value = JsonNode.Parse(text);
        if (KindOf(value) != JsonValueKind.Number)
            throw new JsonException();

        // Preserve integer fields as integers and keep values in the Int32 range when applicable.
        string previous = original.ToJsonString();
        if (previous.IndexOfAny(['.', 'e', 'E']) < 0 &&
            (!value!.AsValue().TryGetValue<long>(out long number)
                || (original.AsValue().TryGetValue<int>(out _) && (number < int.MinValue || number > int.MaxValue))))
            throw new JsonException();

        return value;
    }

    private void SaveChanges()
    {
        try
        {
            document.VerifyUnchanged(path);
            if (!isBackup && SaveFiles.IsSlot(path))
                SaveFiles.Backup(path, SaveFiles.IsNested(path));
            else
            {
                // Keep an independent copy when editing a snapshot or a renamed file.
                SaveFiles.WriteAtomically(path + $".{Guid.NewGuid():N}.bak", File.ReadAllBytes(path), overwrite: false);
            }
            // Check again in case the game wrote to the slot while the backup was being made.
            document.VerifyUnchanged(path);
            document.Write(path);
            dirty = false;
            DialogResult = DialogResult.OK;
        }
        catch (Exception error) when (SaveFiles.IsFileError(error))
        {
            MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ConfirmClose(object? sender, FormClosingEventArgs e)
    {
        if (dirty)
            e.Cancel = MessageBox.Show(this, T("Discard"), Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2)
                != DialogResult.Yes;
    }
}
