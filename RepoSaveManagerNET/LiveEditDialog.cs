using System.Globalization;
using static RepoSaveManagerNET.UiLanguage;

namespace RepoSaveManagerNET;

internal sealed class LiveEditDialog : Form
{
    private readonly CancellationTokenSource lifetime = new();
    private readonly ListView values = new()
    {
        Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false,
        HideSelection = false, ShowItemToolTips = true
    };
    private readonly Label connection = new() { Dock = DockStyle.Fill, AutoSize = true };
    private readonly NumericUpDown input = new() { Width = 120, ThousandsSeparator = true };
    private readonly Button apply = new() { AutoSize = true, Text = T("LiveApply") };
    private readonly Button refresh = new() { AutoSize = true, Text = T("Refresh") };
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 1500 };
    private string context = "";
    private bool busy;
    private bool changingSelection;
    private int? pendingValue;

    public LiveEditDialog()
    {
        Text = T("LiveEdit");
        Icon = Program.WindowIcon;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(690, 420);
        MinimumSize = new Size(550, 320);
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.Font;

        values.Columns.Add(T("LiveField"), 240);
        values.Columns.Add(T("LiveTarget"), 255);
        values.Columns.Add(T("LiveValue"), 105);
        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        var close = new Button { Text = T("AboutClose"), DialogResult = DialogResult.Cancel, AutoSize = true };
        buttons.Controls.AddRange([input, apply, refresh, close]);
        CancelButton = close;
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(connection, 0, 0);
        layout.Controls.Add(values, 0, 1);
        layout.Controls.Add(buttons, 0, 2);
        Controls.Add(layout);

        connection.Text = T("LiveOffline");
        values.SelectedIndexChanged += (_, _) => SelectValue();
        input.TextChanged += (_, _) =>
        {
            if (changingSelection)
                return;

            // NumericUpDown commits its Value on validation. Check the text while the user is typing.
            pendingValue = Selected is { } row &&
                int.TryParse(input.Text, NumberStyles.Integer | NumberStyles.AllowThousands,
                    CultureInfo.CurrentCulture, out int value) &&
                value >= row.Minimum && value <= row.Maximum && value != row.Value
                ? value : null;
            UpdateActions();
        };
        apply.Click += async (_, _) =>
        {
            if (Selected is { } row && pendingValue is int value)
                await Send(new LiveEditRequest { Context = context, Kind = row.Kind, Id = row.Id, Value = value });
        };
        refresh.Click += async (_, _) =>
        {
            timer.Start();
            await Send(new LiveEditRequest());
        };
        timer.Tick += async (_, _) =>
        {
            if (!busy && pendingValue is null && !input.ContainsFocus)
                await Send(new LiveEditRequest());
        };
        Shown += async (_, _) =>
        {
            timer.Start();
            await Send(new LiveEditRequest());
        };
        UpdateActions();
    }

    private LiveEditValue? Selected => values.SelectedItems.Count == 1
        ? (LiveEditValue?)values.SelectedItems[0].Tag : null;

    private void SelectValue()
    {
        if (changingSelection)
            return;

        changingSelection = true;
        if (Selected is { } row)
        {
            input.Minimum = row.Minimum;
            input.Maximum = row.Maximum;
            input.Value = Math.Clamp(row.Value, row.Minimum, row.Maximum);
        }
        pendingValue = null;
        changingSelection = false;
        UpdateActions();
    }

    private void UpdateActions()
    {
        input.Enabled = !busy && Selected is not null;
        apply.Enabled = input.Enabled && pendingValue is not null;
        refresh.Enabled = !busy;
    }

    private async Task Send(LiveEditRequest request)
    {
        if (busy)
            return;

        busy = true;
        UpdateActions();
        try
        {
            var response = await LiveEditConnection.SendAsync(request, lifetime.Token);
            if (IsDisposed || lifetime.IsCancellationRequested)
                return;
            if (request.Kind.Length != 0 && response.Status != "Applied")
                timer.Stop();
            ShowResponse(response);
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
        }
        catch (Exception error) when (SaveFiles.IsFileError(error))
        {
            if (!IsDisposed && request.Kind.Length != 0)
                timer.Stop();
            ShowResponse(new LiveEditResponse { Status = "Error" });
        }
        finally
        {
            busy = false;
            if (!IsDisposed)
                UpdateActions();
        }
    }

    private void ShowResponse(LiveEditResponse response)
    {
        if (IsDisposed || lifetime.IsCancellationRequested)
            return;

        var previous = context == response.Context ? Selected : null;
        context = response.Context;
        changingSelection = true;
        values.BeginUpdate();
        try
        {
            values.Items.Clear();
            foreach (LiveEditValue value in response.Values
                .Where(value => (value.Kind is "Money" or "CurrentHealth" or "ItemBattery") && value.Minimum <= value.Maximum)
                .OrderBy(value => value.Kind == "Money" ? 0 : value.Kind == "CurrentHealth" ? 1 : 2)
                .ThenBy(value => value.Name))
            {
                string amount = value.Value.ToString("N0", Culture);
                string display = value.Kind == "ItemBattery" ? amount + "%"
                    : value.Kind == "CurrentHealth" ? $"{amount} / {value.Maximum}" : amount;
                string name = value.Kind == "ItemBattery" ? SaveFieldDisplay.ItemCopyName(value.Name) : value.Name;
                var item = new ListViewItem([T(value.Kind), name, display])
                {
                    Tag = value,
                    ToolTipText = value.Kind == "Money" ? T("MoneyDesc") : name
                };
                values.Items.Add(item);
                if (previous is not null && previous.Kind == value.Kind && previous.Id == value.Id)
                    item.Selected = true;
            }
        }
        finally
        {
            values.EndUpdate();
            changingSelection = false;
        }
        SelectValue();

        connection.Text = response.Status switch
        {
            "Ready" or "Applied" => Format(response.Status == "Ready" ? "LiveConnected" : "LiveApplied", SlotName(response.Slot)),
            "Offline" => T("LiveOffline"),
            "HostOnly" => T("LiveHostOnly"),
            "NoRun" => T("LiveNoRun"),
            "Multiple" => T("LiveMultiple"),
            "Stale" or "Invalid" => T("LiveStale"),
            "UnknownResult" => T("LiveUnknownResult"),
            _ => T("LiveError")
        };
    }

    private static string SlotName(string slot)
    {
        string name = Path.GetFileNameWithoutExtension(slot);
        if (name.Length == 0)
            return T("LiveActiveRun");

        return SaveFiles.IsSlot(name + ".es3") ? SaveAliases.Get(name) ?? name : name;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        lifetime.Cancel();
        timer.Stop();
        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            lifetime.Cancel();
            lifetime.Dispose();
            timer.Dispose();
        }
        base.Dispose(disposing);
    }
}
