using Serilog;
using QuanLyKyTucXa.Infrastructure;
using QuanLyKyTucXa.Infrastructure.Data.Context;
using QuanLyKyTucXa.Infrastructure.Security;
using QuanLyKyTucXa.Infrastructure.Services;
using QuanLyKyTucXa.WinForms.Helpers;

namespace QuanLyKyTucXa.WinForms.Forms.Rooms;

public sealed class FrmToaNha : Form
{
    private readonly string _connectionString;
    private readonly AuthSession? _session;
    private readonly TextBox _search = new() { Width = 260, PlaceholderText = "Mã tòa, tên tòa, loại tòa..." };
    private readonly Button _find = new() { Text = "Tìm kiếm" };
    private readonly Button _refresh = new() { Name = "btnLamMoi", Text = "Làm mới" };
    private readonly Button _add = new() { Text = "Thêm" };
    private readonly Button _edit = new() { Text = "Sửa" };
    private readonly Button _del = new() { Text = "Xóa" };
    private readonly Button _close = new() { Text = "Đóng" };
    private readonly Label _lblCount = new() { AutoSize = true, Text = "0 tòa nhà" };
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill,
        AutoGenerateColumns = true
    };
    private List<ToaNha> _allTowers = [];
    private bool _busy;

    public event EventHandler? ReturnHomeRequested;

    private RoomOperationsService Service => new(() => AppDbContextFactory.Create(_connectionString), _session);

    public FrmToaNha(string connectionString, AuthSession? session)
    {
        _connectionString = connectionString;
        _session = session;
        Text = "Quản lý tòa nhà";
        BuildUi();
        Load += async (_, _) => await ReloadAsync();
    }

    public Task RefreshViewAsync() => ReloadAsync();

    private void BuildUi()
    {
        Width = 1040;
        Height = 640;
        StartPosition = FormStartPosition.CenterParent;
        KeyPreview = true;

        StandardPageStyle.StyleGrid(_grid, DeviceDpi);
        _grid.DataBindingComplete += (_, _) => SetGridHeaders();
        _grid.CellFormatting += (_, e) => StandardPageStyle.ApplyStatusBadge(_grid, e, "TrangThai");

        var filterFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(0, StandardPageStyle.Px(4, DeviceDpi), 0, 0)
        };
        var lblKey = new Label
        {
            Text = "Từ khóa:",
            AutoSize = true,
            Margin = new Padding(0, StandardPageStyle.Px(8, DeviceDpi), StandardPageStyle.Px(6, DeviceDpi), 0)
        };
        _search.Margin = new Padding(0, StandardPageStyle.Px(4, DeviceDpi), StandardPageStyle.Px(12, DeviceDpi), 0);
        _search.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            ApplyFilter();
        };
        _search.TextChanged += (_, _) => ApplyFilter();

        StandardPageStyle.StylePrimaryButton(_find, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_refresh, DeviceDpi);
        _find.Margin = new Padding(0, StandardPageStyle.Px(2, DeviceDpi), StandardPageStyle.Px(8, DeviceDpi), 0);
        _refresh.Margin = new Padding(0, StandardPageStyle.Px(2, DeviceDpi), 0, 0);
        _find.Click += (_, _) => ApplyFilter();
        _refresh.Click += async (_, _) => await ReloadAsync();
        filterFlow.Controls.AddRange([lblKey, _search, _find, _refresh]);

        StandardPageStyle.StylePrimaryButton(_add, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_edit, DeviceDpi);
        StandardPageStyle.StyleDangerButton(_del, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_close, DeviceDpi);

        _add.Visible = _edit.Visible = AuthPolicy.Can(_session, AppPermission.ConfigureRooms);
        _del.Visible = AuthPolicy.Can(_session, AppPermission.DeleteRooms);

        _add.Click += async (_, _) => await EditAsync(null);
        _edit.Click += async (_, _) =>
        {
            var row = Selected();
            if (row is not null) await EditAsync(row);
        };
        _del.Click += async (_, _) => await DeleteSelectedAsync();
        _close.Click += (_, _) => ReturnHomeRequested?.Invoke(this, EventArgs.Empty);

        StandardPageStyle.CreateFourRowShell(
            this,
            "Quản lý tòa nhà",
            filterFlow,
            _grid,
            _lblCount,
            [_close, _del, _edit, _add]);

        KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.F5)
            {
                e.Handled = true;
                await ReloadAsync();
            }
        };
    }

    private void SetGridHeaders()
    {
        SetHeader("MaToa", "Mã tòa");
        SetHeader("TenToa", "Tên tòa");
        SetHeader("LoaiToa", "Loại tòa");
        SetHeader("SoTang", "Số tầng");
        SetHeader("SoPhong", "Số phòng");
        SetHeader("TrangThai", "Trạng thái");
        SetHeader("GhiChu", "Ghi chú");
        if (_grid.Columns["Phongs"] is { } rooms) rooms.Visible = false;
        SetColumnWeight("MaToa", 10);
        SetColumnWeight("TenToa", 23);
        SetColumnWeight("LoaiToa", 12);
        SetColumnWeight("SoTang", 8);
        SetColumnWeight("SoPhong", 9);
        SetColumnWeight("TrangThai", 14);
        SetColumnWeight("GhiChu", 24);
        if (_grid.Columns["GhiChu"] is { } note) note.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
    }

    private void SetHeader(string property, string title)
    {
        if (_grid.Columns[property] is { } column) column.HeaderText = title;
    }

    private void SetColumnWeight(string property, float weight)
    {
        if (_grid.Columns[property] is { } column) column.FillWeight = weight;
    }

    private ToaNha? Selected() => _grid.CurrentRow?.DataBoundItem as ToaNha;

    private async Task ReloadAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var towers = await Service.GetTowersAsync();
            if (IsDisposed || Disposing) return;
            _allTowers = towers;
            ApplyFilter();
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing) ShowError(ex, "Không tải được danh sách tòa nhà.");
        }
        finally
        {
            _busy = false;
        }
    }

    private void ApplyFilter()
    {
        var key = _search.Text.Trim();
        var filtered = key.Length == 0
            ? _allTowers
            : _allTowers.Where(t =>
                t.MaToa.Contains(key, StringComparison.OrdinalIgnoreCase)
                || t.TenToa.Contains(key, StringComparison.OrdinalIgnoreCase)
                || t.LoaiToa.Contains(key, StringComparison.OrdinalIgnoreCase)
                || t.TrangThai.Contains(key, StringComparison.OrdinalIgnoreCase)).ToList();
        _grid.DataSource = filtered;
        _lblCount.Text = $"{filtered.Count:N0} tòa nhà";
    }

    private async Task EditAsync(ToaNha? current)
    {
        if (_busy) return;
        using var dialog = new TowerEditDialog(current, async value =>
        {
            await Service.SaveTowerAsync(value, current is null);
        });
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        await ReloadAsync();
        if (!IsDisposed && !Disposing)
            MessageBox.Show(this,
                current is null ? $"Đã thêm tòa nhà {dialog.Value.MaToa}." : $"Đã cập nhật tòa nhà {dialog.Value.MaToa}.",
                "Tòa nhà", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task DeleteSelectedAsync()
    {
        if (_busy) return;
        var row = Selected();
        if (row is null) return;
        if (MessageBox.Show(this, $"Xóa tòa {row.MaToa}?", "Xác nhận xóa", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;
        _busy = true;
        var deleted = false;
        try
        {
            await Service.DeleteTowerAsync(row.MaToa);
            deleted = true;
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing) ShowError(ex, "Không thể xóa tòa nhà.");
        }
        finally
        {
            _busy = false;
        }
        if (deleted && !IsDisposed && !Disposing)
        {
            await ReloadAsync();
            if (!IsDisposed && !Disposing)
                MessageBox.Show(this, $"Đã xóa tòa nhà {row.MaToa}.", "Tòa nhà", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void ShowError(Exception ex, string fallback)
    {
        if (ex is not (InvalidOperationException or UnauthorizedAccessException))
            Log.Error(ex, "Lỗi thao tác tòa nhà");
        MessageBox.Show(this,
            ex is InvalidOperationException or UnauthorizedAccessException ? ex.Message : fallback,
            "Tòa nhà", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}

internal sealed class TowerEditDialog : Form
{
    private readonly TextBox _code = new(), _name = new(), _note = new();
    private readonly ComboBox _type = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _status = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown _floors = new() { Minimum = 1, Maximum = 100 };
    private readonly Func<ToaNha, Task> _onSave;
    private bool _saving;

    public ToaNha Value { get; }

    public TowerEditDialog(ToaNha? tower, Func<ToaNha, Task> onSave)
    {
        _onSave = onSave;
        Value = tower is null
            ? new ToaNha { TrangThai = "Hoạt động", LoaiToa = "Hỗn hợp", SoTang = 1 }
            : new ToaNha
            {
                MaToa = tower.MaToa,
                TenToa = tower.TenToa,
                LoaiToa = tower.LoaiToa,
                SoTang = tower.SoTang,
                TrangThai = tower.TrangThai,
                GhiChu = tower.GhiChu
            };
        Text = tower is null ? "Thêm tòa" : "Sửa tòa";
        StandardDialogStyle.ApplyDialogBase(this);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(490, 390);

        var dpi = DeviceDpi;
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(StandardPageStyle.Px(18, dpi)),
            BackColor = StandardPageStyle.PageBack,
            ColumnCount = 1,
            RowCount = 2
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = StandardPageStyle.PageBack, Margin = Padding.Empty };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = StandardPageStyle.PageBack,
            ColumnCount = 2,
            RowCount = 6
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, StandardPageStyle.Px(125, dpi)));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        for (var row = 0; row < 6; row++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _type.Items.AddRange(["Nam", "Nữ", "Hỗn hợp"]);
        _status.Items.AddRange(["Hoạt động", "Bảo trì", "Dừng hoạt động"]);
        Add(layout, "Mã tòa", _code, 0);
        Add(layout, "Tên tòa", _name, 1);
        Add(layout, "Loại tòa", _type, 2);
        Add(layout, "Số tầng", _floors, 3);
        Add(layout, "Trạng thái", _status, 4);
        Add(layout, "Ghi chú", _note, 5);

        _code.Text = Value.MaToa;
        _code.ReadOnly = tower is not null;
        _name.Text = Value.TenToa;
        _type.SelectedItem = Value.LoaiToa;
        _floors.Value = Math.Clamp(Value.SoTang, 1, 100);
        _status.SelectedItem = Value.TrangThai;
        _note.Text = Value.GhiChu;

        scroll.Controls.Add(layout);

        var save = new Button { Text = "Lưu" };
        var cancel = new Button { Text = "Hủy", DialogResult = DialogResult.Cancel };
        StandardDialogStyle.StylePrimaryButton(save, dpi);
        StandardDialogStyle.StyleSecondaryButton(cancel, dpi);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill };
        StandardDialogStyle.StyleActionBar(buttons, dpi);
        StandardDialogStyle.AddActionButtons(buttons, dpi, cancel, save);
        root.Controls.Add(scroll, 0, 0);
        root.Controls.Add(buttons, 0, 1);
        Controls.Add(root);
        AcceptButton = save;
        CancelButton = cancel;

        save.Click += async (_, _) =>
        {
            if (_saving) return;
            _saving = true;
            save.Enabled = cancel.Enabled = false;
            UseWaitCursor = true;
            var saved = false;
            try
            {
                Value.MaToa = _code.Text.Trim();
                Value.TenToa = _name.Text.Trim();
                Value.LoaiToa = _type.Text;
                Value.SoTang = (int)_floors.Value;
                Value.TrangThai = _status.Text;
                Value.GhiChu = _note.Text;
                await _onSave(Value);
                saved = true;
            }
            catch (Exception ex)
            {
                if (ex is not (InvalidOperationException or UnauthorizedAccessException))
                    Log.Error(ex, "Lỗi lưu tòa nhà {MaToa}", _code.Text.Trim());
                if (!IsDisposed && !Disposing)
                    MessageBox.Show(this,
                        ex is InvalidOperationException or UnauthorizedAccessException ? ex.Message : "Không lưu được thông tin tòa nhà. Vui lòng thử lại.",
                        "Tòa nhà", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _saving = false;
                if (!IsDisposed && !Disposing)
                {
                    save.Enabled = cancel.Enabled = true;
                    UseWaitCursor = false;
                }
            }
            if (saved && !IsDisposed && !Disposing)
            {
                DialogResult = DialogResult.OK;
                Close();
            }
        };

        FormClosing += (_, e) => { if (_saving) e.Cancel = true; };
    }

    private static void Add(TableLayoutPanel p, string label, Control c, int row)
    {
        p.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        c.Dock = DockStyle.Fill;
        p.Controls.Add(c, 1, row);
    }
}
