using AutoHelper.Models;
using AutoHelper.Services;
using System.Diagnostics;

namespace AutoHelper;

public partial class MainForm : Form
{
    private List<StartupEntry> _all = [];

    private TextBox _searchBox = null!;
    private DataGridView _grid = null!;
    private Label _statusLabel = null!;
    private Label _countLabel = null!;
    private TabControl _tabs = null!;

    public MainForm()
    {
        BuildUi();
        LoadEntries();
    }

    private void BuildUi()
    {
        Text = "AutoHelper";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(980, 600);
        Size = new Size(1180, 700);
        Font = new Font("Segoe UI", 9F, FontStyle.Regular);
        Icon = LoadAppIcon();

        _tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Padding = new Point(12, 6)
        };

        var tabStartup = new TabPage("Автозагрузка") { Padding = new Padding(10) };
        var tabAbout = new TabPage("Автор") { Padding = new Padding(20) };

        tabStartup.Controls.Add(BuildStartupPage());
        tabAbout.Controls.Add(BuildAboutPage());

        _tabs.TabPages.Add(tabStartup);
        _tabs.TabPages.Add(tabAbout);

        Controls.Add(_tabs);
    }

    private Control BuildStartupPage()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var top = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 6)
        };

        var titleRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0, 0, 0, 4)
        };

        var title = new Label
        {
            Text = "Автозагрузка",
            Font = new Font("Segoe UI", 15F, FontStyle.Bold),
            AutoSize = true,
            Margin = new Padding(0, 0, 16, 0)
        };

        _countLabel = new Label
        {
            AutoSize = true,
            Margin = new Padding(0, 10, 0, 0),
            ForeColor = Color.FromArgb(70, 70, 70),
            Text = ""
        };

        titleRow.Controls.Add(title);
        titleRow.Controls.Add(_countLabel);

        var actionsRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0)
        };

        var searchLabel = new Label
        {
            Text = "Поиск:",
            AutoSize = true,
            Margin = new Padding(0, 8, 6, 0)
        };

        _searchBox = new TextBox
        {
            Width = 260,
            Margin = new Padding(0, 4, 10, 0)
        };
        _searchBox.TextChanged += (_, _) => ApplyFilter();

        actionsRow.Controls.Add(searchLabel);
        actionsRow.Controls.Add(_searchBox);
        actionsRow.Controls.Add(MakeButton("Обновить", (_, _) => LoadEntries()));
        actionsRow.Controls.Add(MakeButton("Включить", (_, _) => RunOnSelected(EnableSelected)));
        actionsRow.Controls.Add(MakeButton("Отключить", (_, _) => RunOnSelected(DisableSelected)));
        actionsRow.Controls.Add(MakeButton("Удалить", (_, _) => RunOnSelected(DeleteSelected)));
        actionsRow.Controls.Add(MakeButton("Открыть папку", (_, _) => OpenSelectedLocation()));
        actionsRow.Controls.Add(MakeButton("Копировать путь", (_, _) => CopySelectedPath()));

        top.Controls.Add(titleRow, 0, 0);
        top.Controls.Add(actionsRow, 0, 1);

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AutoGenerateColumns = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowHeadersVisible = false,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };

        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(StartupEntryRow.Name), HeaderText = "Имя", FillWeight = 18 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(StartupEntryRow.Status), HeaderText = "Статус", FillWeight = 9 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(StartupEntryRow.Source), HeaderText = "Источник", FillWeight = 18 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(StartupEntryRow.Command), HeaderText = "Команда / путь", FillWeight = 39 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(StartupEntryRow.FileExists), HeaderText = "Файл", FillWeight = 6 });

        _grid.CellMouseDown += Grid_CellMouseDown;
        _grid.CellDoubleClick += (_, _) => OpenSelectedLocation();
        _grid.KeyDown += Grid_KeyDown;
        _grid.ContextMenuStrip = BuildContextMenu();

        _statusLabel = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            Text = "Готово",
            Padding = new Padding(2, 8, 0, 0)
        };

        root.Controls.Add(top, 0, 0);
        root.Controls.Add(_grid, 0, 1);
        root.Controls.Add(_statusLabel, 0, 2);

        return root;
    }

    private ContextMenuStrip BuildContextMenu()
    {
        var menu = new ContextMenuStrip();

        var enable = new ToolStripMenuItem("Включить", null, (_, _) => RunOnSelected(EnableSelected));
        var disable = new ToolStripMenuItem("Отключить", null, (_, _) => RunOnSelected(DisableSelected));
        var delete = new ToolStripMenuItem("Удалить", null, (_, _) => RunOnSelected(DeleteSelected));
        var open = new ToolStripMenuItem("Открыть расположение файла", null, (_, _) => OpenSelectedLocation());
        var copyPath = new ToolStripMenuItem("Копировать путь", null, (_, _) => CopySelectedPath());
        var copyName = new ToolStripMenuItem("Копировать имя", null, (_, _) => CopySelectedName());
        var refresh = new ToolStripMenuItem("Обновить список", null, (_, _) => LoadEntries());

        menu.Items.Add(enable);
        menu.Items.Add(disable);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(delete);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(open);
        menu.Items.Add(copyPath);
        menu.Items.Add(copyName);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(refresh);

        menu.Opening += (_, _) =>
        {
            var entry = SelectedEntry();
            var has = entry is not null;
            enable.Enabled = has && !entry!.Enabled;
            disable.Enabled = has && entry!.Enabled;
            delete.Enabled = has;
            open.Enabled = has;
            copyPath.Enabled = has;
            copyName.Enabled = has;
        };

        return menu;
    }

    private Control BuildAboutPage()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 6,
            Padding = new Padding(10)
        };

        var title = new Label
        {
            Text = "AutoHelper",
            Font = new Font("Segoe UI", 22F, FontStyle.Bold),
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 10)
        };

        var subtitle = new Label
        {
            Text = "Утилита для управления автозагрузкой Windows",
            Font = new Font("Segoe UI", 11F, FontStyle.Regular),
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 24)
        };

        var author = new Label
        {
            Text = "Автор: Ai-CCode",
            Font = new Font("Segoe UI", 10F, FontStyle.Regular),
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 8)
        };

        var githubLabel = new Label
        {
            Text = "GitHub:",
            Font = new Font("Segoe UI", 10F, FontStyle.Regular),
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 4)
        };

        var githubLink = new LinkLabel
        {
            Text = "https://github.com/Ai-CCode",
            Font = new Font("Segoe UI", 10F, FontStyle.Regular),
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 20)
        };
        githubLink.LinkClicked += (_, _) => OpenUrl(githubLink.Text);

        var hint = new Label
        {
            Text = "Совет: нажми ПКМ по записи для быстрых действий.",
            Font = new Font("Segoe UI", 9F, FontStyle.Regular),
            AutoSize = true,
            ForeColor = Color.FromArgb(90, 90, 90),
            Margin = new Padding(0, 10, 0, 0)
        };

        panel.Controls.Add(title);
        panel.Controls.Add(subtitle);
        panel.Controls.Add(author);
        panel.Controls.Add(githubLabel);
        panel.Controls.Add(githubLink);
        panel.Controls.Add(hint);

        return panel;
    }

    private static Button MakeButton(string text, EventHandler onClick)
    {
        var btn = new Button
        {
            Text = text,
            AutoSize = true,
            Margin = new Padding(0, 3, 8, 3),
            Padding = new Padding(8, 3, 8, 3)
        };
        btn.Click += onClick;
        return btn;
    }

    private void Grid_CellMouseDown(object? sender, DataGridViewCellMouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
        {
            _grid.ClearSelection();
            _grid.Rows[e.RowIndex].Selected = true;
            var col = e.ColumnIndex >= 0 ? e.ColumnIndex : 0;
            _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells[col];
        }
    }

    private void Grid_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Delete)
        {
            RunOnSelected(DeleteSelected);
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.F5)
        {
            LoadEntries();
            e.Handled = true;
        }
    }

    private void LoadEntries()
    {
        try
        {
            _all = StartupManager.GetAll().ToList();
            ApplyFilter();
            var enabled = _all.Count(x => x.Enabled);
            var disabled = _all.Count - enabled;
            _countLabel.Text = $"Всего: {_all.Count}   Включено: {enabled}   Отключено: {disabled}";
            _statusLabel.Text = "Список обновлён.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Ошибка при загрузке", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ApplyFilter()
    {
        var q = _searchBox.Text.Trim();
        IEnumerable<StartupEntry> filtered = _all;
        if (!string.IsNullOrWhiteSpace(q))
        {
            filtered = filtered.Where(x =>
                Contains(x.Name, q) ||
                Contains(x.Command, q) ||
                Contains(x.Source, q) ||
                Contains(x.ResolvedPath ?? string.Empty, q));
        }

        var selectedName = SelectedEntry()?.Name;
        var list = filtered.Select(x => new StartupEntryRow(x)).ToList();
        _grid.DataSource = new BindingSource { DataSource = list };

        if (selectedName is not null)
        {
            foreach (DataGridViewRow row in _grid.Rows)
            {
                if (row.DataBoundItem is StartupEntryRow r && r.Name == selectedName)
                {
                    row.Selected = true;
                    _grid.CurrentCell = row.Cells[0];
                    break;
                }
            }
        }
    }

    private static bool Contains(string text, string q) =>
        text.Contains(q, StringComparison.OrdinalIgnoreCase);

    private StartupEntry? SelectedEntry()
    {
        if (_grid.CurrentRow?.DataBoundItem is StartupEntryRow row)
            return row.Entry;
        return null;
    }

    private void RunOnSelected(Action<StartupEntry> action)
    {
        var entry = SelectedEntry();
        if (entry is null)
        {
            MessageBox.Show(this, "Выберите запись в списке.", "AutoHelper", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            action(entry);
            LoadEntries();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void EnableSelected(StartupEntry entry)
    {
        if (entry.Enabled)
        {
            _statusLabel.Text = "Запись уже включена.";
            return;
        }
        StartupManager.Enable(entry);
        _statusLabel.Text = $"Включено: {entry.Name}";
    }

    private void DisableSelected(StartupEntry entry)
    {
        if (!entry.Enabled)
        {
            _statusLabel.Text = "Запись уже отключена.";
            return;
        }
        StartupManager.Disable(entry);
        _statusLabel.Text = $"Отключено: {entry.Name}";
    }

    private void DeleteSelected(StartupEntry entry)
    {
        var confirm = MessageBox.Show(this,
            $"Удалить запись \"{entry.Name}\"?\n\n{entry.Command}",
            "Подтверждение удаления",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);

        if (confirm != DialogResult.Yes) return;
        StartupManager.Delete(entry);
        _statusLabel.Text = $"Удалено: {entry.Name}";
    }

    private void OpenSelectedLocation()
    {
        var entry = SelectedEntry();
        if (entry is null) return;
        try
        {
            StartupManager.OpenFileLocation(entry);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void CopySelectedPath()
    {
        var entry = SelectedEntry();
        if (entry is null) return;
        var text = entry.ResolvedPath ?? entry.Command;
        if (string.IsNullOrWhiteSpace(text)) return;
        Clipboard.SetText(text);
        _statusLabel.Text = "Путь скопирован в буфер обмена.";
    }

    private void CopySelectedName()
    {
        var entry = SelectedEntry();
        if (entry is null) return;
        Clipboard.SetText(entry.Name);
        _statusLabel.Text = "Имя скопировано в буфер обмена.";
    }

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch
        {
        }
    }

    private static Icon? LoadAppIcon()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
            if (File.Exists(path))
                return new Icon(path);
        }
        catch
        {
        }

        try
        {
            return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }
        catch
        {
            return null;
        }
    }

    private sealed class StartupEntryRow
    {
        public StartupEntryRow(StartupEntry entry)
        {
            Entry = entry;
            Name = entry.Name;
            Status = entry.Status;
            Source = entry.Source;
            Command = entry.Command;
            FileExists = entry.FileExistsText;
        }

        public StartupEntry Entry { get; }
        public string Name { get; }
        public string Status { get; }
        public string Source { get; }
        public string Command { get; }
        public string FileExists { get; }
    }
}
