using System.Globalization;
using System.Text.Json.Nodes;
using static RepoSaveManagerNET.UiLanguage;

namespace RepoSaveManagerNET;

/// <summary>
/// Browses shop items independently of the entries already present in the save.
/// </summary>
internal sealed class ShopCatalogPage : TabPage
{
    private readonly ShopInventory inventory;
    private readonly bool installedBuildMatches;
    private readonly ListView items = new()
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        HideSelection = false,
        MultiSelect = false,
        ShowItemToolTips = true
    };
    private readonly ToolStripTextBox search = new() { AutoSize = false, Width = 220 };
    private readonly NumericUpDown quantity = new() { Width = 60, Minimum = 1, Maximum = 1 };
    private readonly ToolStripButton add = new(T("ShopAdd")) { Image = FugueIcons.Get("database--plus") };
    private readonly Label status = new() { AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(5) };

    public event EventHandler? Changed;

    public ShopCatalogPage(JsonObject stats) : base(T("ShopTab"))
    {
        inventory = new ShopInventory(stats);
        installedBuildMatches = ShopCatalog.InstalledBuildMatches();

        var groups = Enum.GetValues<ShopCategory>().Select(category =>
            new ListViewGroup(category.ToString(), T("Shop" + category))).ToArray();
        items.Groups.AddRange(groups);
        items.Columns.Add(T("ShopItem"), 305);
        items.Columns.Add(T("ShopQuantity"), 125, HorizontalAlignment.Right);
        items.Columns.Add(T("Description"), 570);

        var toolbar = new ToolStrip { Dock = DockStyle.Fill, GripStyle = ToolStripGripStyle.Hidden };
        quantity.AccessibleName = T("ShopUnits");
        search.AccessibleName = T("ShopSearch");
        var quantityHost = new ToolStripControlHost(quantity) { AutoSize = false, Width = quantity.Width };
        toolbar.Items.AddRange([new ToolStripLabel(T("ShopSearch")), search, new ToolStripSeparator(),
            new ToolStripLabel(T("ShopUnits")), quantityHost, add]);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(toolbar, 0, 0);
        layout.Controls.Add(items, 0, 1);
        layout.Controls.Add(status, 0, 2);
        Controls.Add(layout);

        search.TextChanged += (_, _) => RefreshItems();
        items.SelectedIndexChanged += (_, _) => UpdateActions();
        add.Click += (_, _) => AddSelected();
        RefreshItems();
    }

    private ShopItem? SelectedItem => items.SelectedItems.Count == 1 ? items.SelectedItems[0].Tag as ShopItem : null;

    public void RefreshItems()
    {
        ShopItem? selection = SelectedItem;
        string query = search.Text.Trim();
        CompareInfo compare = Culture.CompareInfo;
        items.BeginUpdate();
        try
        {
            items.Items.Clear();
            foreach (ShopItem item in ShopCatalog.Items.OrderBy(item => item.Name, StringComparer.Create(Culture, true)))
            {
                if (compare.IndexOf(item.Name, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) < 0 &&
                    !item.Key.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                    compare.IndexOf(item.Description, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) < 0)
                    continue;

                var row = new ListViewItem([item.Name, inventory.Quantity(item)?.ToString(Culture) ?? "—", item.Description])
                {
                    Group = items.Groups[item.Category.ToString()],
                    Tag = item,
                    ToolTipText = item.Description + Environment.NewLine + item.Key
                };
                items.Items.Add(row);
                if (item == selection)
                    row.Selected = true;
            }
        }
        finally
        {
            items.EndUpdate();
            UpdateActions();
        }
    }

    private void UpdateActions()
    {
        int? available = SelectedItem is ShopItem item ? inventory.Available(item) : null;
        bool compatible = inventory.MatchesCatalog();
        add.Enabled = quantity.Enabled = installedBuildMatches && compatible && available is > 0;
        quantity.Maximum = Math.Max(1, available ?? 1);
        status.Text = !installedBuildMatches ? Format("ShopUnsupported", ShopCatalog.Version)
            : !compatible ? T("ShopIncompatible")
            : items.Items.Count == 0 ? T("ShopNoResults")
            : SelectedItem is null ? T("ShopPending")
            : available is null ? T("ShopBadData")
            : available == 0 ? T("ShopAtLimit")
            : T("ShopPending");
    }

    private void AddSelected()
    {
        if (!installedBuildMatches || SelectedItem is not ShopItem item ||
            !inventory.TryAdd(item, (int)quantity.Value))
        {
            UpdateActions();
            return;
        }

        items.SelectedItems[0].SubItems[1].Text = inventory.Quantity(item)?.ToString(Culture);
        quantity.Value = 1;
        UpdateActions();
        status.Text = T("ShopAdded");
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
