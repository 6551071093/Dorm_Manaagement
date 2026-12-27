using Serilog;
using QuanLyKyTucXa.Infrastructure.Data.Context;
using QuanLyKyTucXa.Infrastructure.Security;
using QuanLyKyTucXa.Infrastructure.Services;
using QuanLyKyTucXa.WinForms.Helpers;

namespace QuanLyKyTucXa.WinForms.Forms.Utilities;

public sealed class FrmBangGia : Form
{
    private sealed record PriceGridRow(
        int MaBangGia,
        string TenDichVu,
        string DonViTinh,
        decimal DonGia,
        DateOnly NgayApDung,
        bool TrangThai,
        string TrangThaiText);

    private readonly string _connectionString;
    private readonly AuthSession? _session;
    private readonly TextBox _search = new() { Width = 240, PlaceholderText = "Tên dịch vụ hoặc đơn vị" };
    private readonly ComboBox _statusFilter = new() { Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Button _find = new() { Text = "Tìm", AutoSize = true };
    private readonly Button _add = new() { Text = "Thêm", AutoSize = true };
    private readonly Button _edit = new() { Text = "Sửa", AutoSize = true };
    private readonly Button _toggle = new() { Text = "Ngừng áp dụng", AutoSize = true };
    private readonly Button _refresh = new() { Text = "Làm mới", AutoSize = true };
    private readonly Button _close = new() { Text = "Đóng", AutoSize = true };
    private readonly Label _count = new() { AutoSize = true, Padding = new Padding(8, 7, 0, 0) };
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        RowHeadersVisible = false,
        AutoGenerateColumns = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false
    };

    private bool _busy;

    public event EventHandler? ReturnHomeRequested;

    private DienNuocService Service => new(() => AppDbContextFactory.Create(_connectionString), _session);

    public FrmBangGia(string connectionString, AuthSession? session = null)
    {
        _connectionString = connectionString;
        _session = session;
        Text = "Bảng giá và dịch vụ";
        Width = 980;
        Height = 620;
        StartPosition = FormStartPosition.CenterParent;
        KeyPreview = true;

        _statusFilter.Items.AddRange(["Đang áp dụng", "Tất cả", "Ngừng áp dụng"]);
        _statusFilter.SelectedIndex = 0;

        BuildUi();
        Load += async (_, _) => await RefreshViewAsync();
        KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.F5)
            {
                e.Handled = true;
                await RefreshViewAsync();
            }
        };
    }

    public Task RefreshViewAsync() => ReloadAsync();

    private void BuildUi()
    {
        StandardPageStyle.StyleGrid(_grid, DeviceDpi);
        var filterFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(0, StandardPageStyle.Px(4, DeviceDpi), 0, 0)
        };

        var canConfigure = AuthPolicy.Can(_session, AppPermission.ConfigureRooms);
        _add.Visible = _edit.Visible = _toggle.Visible = canConfigure;

        _find.Click += async (_, _) => await ReloadAsync();
        _statusFilter.SelectedIndexChanged += async (_, _) => await ReloadAsync();
        _search.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await ReloadAsync();
        };
        _add.Click += async (_, _) => await EditAsync(null);
        _edit.Click += async (_, _) =>
        {
            var row = Selected();
            if (row is not null) await EditAsync(row.MaBangGia);
        };
        _toggle.Click += async (_, _) => await ToggleAsync();
        _refresh.Click += async (_, _) => await ReloadAsync();
        _close.Click += (_, _) =>
        {
            if (_busy) return;
            if (ReturnHomeRequested is null) Close();
            else ReturnHomeRequested.Invoke(this, EventArgs.Empty);
        };

        _grid.Columns.AddRange(
            new DataGridViewTextBoxColumn { Name = "MaBangGia", DataPropertyName = "MaBangGia", HeaderText = "Mã", FillWeight = 55, MinimumWidth = 50 },
            new DataGridViewTextBoxColumn { Name = "TenDichVu", DataPropertyName = "TenDichVu", HeaderText = "Tên dịch vụ", FillWeight = 220, MinimumWidth = 140 },
            new DataGridViewTextBoxColumn { Name = "DonViTinh", DataPropertyName = "DonViTinh", HeaderText = "Đơn vị tính", FillWeight = 95, MinimumWidth = 85 },
            new DataGridViewTextBoxColumn
            {
                Name = "DonGia",
                DataPropertyName = "DonGia",
                HeaderText = "Đơn giá (đ)",
                FillWeight = 120,
                MinimumWidth = 100,
                DefaultCellStyle = { Format = "N0", Alignment = DataGridViewContentAlignment.MiddleRight }
            },
            new DataGridViewTextBoxColumn
            {
                Name = "NgayApDung",
                DataPropertyName = "NgayApDung",
                HeaderText = "Ngày áp dụng",
                FillWeight = 110,
                MinimumWidth = 100,
                DefaultCellStyle = { Format = "dd/MM/yyyy", Alignment = DataGridViewContentAlignment.MiddleCenter }
            },
            new DataGridViewTextBoxColumn
            {
                Name = "TrangThaiText",
                DataPropertyName = "TrangThaiText",
                HeaderText = "Trạng thái",
                FillWeight = 125,
                MinimumWidth = 115,
                DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter }
            });
        _grid.DataError += (_, e) => e.ThrowException = false;
        _grid.CellFormatting += FormatGridCell;
        _grid.SelectionChanged += (_, _) => UpdateToggleText();

        _search.Margin = new Padding(0, StandardPageStyle.Px(4, DeviceDpi), StandardPageStyle.Px(10, DeviceDpi), 0);
        _statusFilter.Margin = new Padding(0, StandardPageStyle.Px(4, DeviceDpi), StandardPageStyle.Px(10, DeviceDpi), 0);
        StandardPageStyle.StylePrimaryButton(_find, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_refresh, DeviceDpi);
        StandardPageStyle.StylePrimaryButton(_add, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_edit, DeviceDpi);
        StandardPageStyle.StyleDangerButton(_toggle, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_close, DeviceDpi);
        _find.Margin = new Padding(0, StandardPageStyle.Px(2, DeviceDpi), StandardPageStyle.Px(8, DeviceDpi), 0);
        _refresh.Margin = new Padding(0, StandardPageStyle.Px(2, DeviceDpi), 0, 0);

        filterFlow.Controls.AddRange([_search, _statusFilter, _find, _refresh]);
        StandardPageStyle.CreateFourRowShell(
            this,
            "Bảng giá và dịch vụ",
            filterFlow,
            _grid,
            _count,
            [_close, _toggle, _edit, _add]);
    }

    private void FormatGridCell(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        if (_grid.Columns[e.ColumnIndex].DataPropertyName != "TrangThaiText") return;
        if (_grid.Rows[e.RowIndex].DataBoundItem is not PriceGridRow row) return;

        e.CellStyle.BackColor = row.TrangThai ? Color.FromArgb(232, 246, 234) : Color.FromArgb(237, 240, 245);
        e.CellStyle.ForeColor = row.TrangThai ? Color.FromArgb(53, 104, 63) : Color.FromArgb(100, 112, 128);
        e.CellStyle.SelectionBackColor = e.CellStyle.BackColor;
        e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
        e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
    }

    private PriceGridRow? Selected() => _grid.CurrentRow?.DataBoundItem as PriceGridRow;

    private void UpdateToggleText()
    {
        var row = Selected();
        _toggle.Text = row is { TrangThai: false } ? "Áp dụng lại" : "Ngừng áp dụng";
        _edit.Enabled = !_busy && row is not null;
        _toggle.Enabled = !_busy && row is not null;
    }

    private async Task ReloadAsync()
    {
        if (_busy) return;
        SetBusy(true);
        try
        {
            var rows = await Service.ListPricesAsync(activeOnly: false, keyword: _search.Text);
            if (IsDisposed || Disposing) return;

            var filter = _statusFilter.SelectedItem?.ToString();
            var visible = (filter switch
            {
                "Đang áp dụng" => rows.Where(x => x.TrangThai),
                "Ngừng áp dụng" => rows.Where(x => !x.TrangThai),
                _ => rows
            }).Select(x => new PriceGridRow(
                x.MaBangGia,
                x.TenDichVu,
                x.DonViTinh,
                x.DonGia,
                x.NgayApDung,
                x.TrangThai,
                x.TrangThai ? "Đang áp dụng" : "Ngừng áp dụng")).ToList();

            _grid.DataSource = visible;
            _count.Text = $"{visible.Count:N0} dịch vụ";
            UpdateToggleText();
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing)
                ShowError(ex, "Không tải được danh sách bảng giá.");
        }
        finally
        {
            if (!IsDisposed && !Disposing) SetBusy(false);
        }
    }

    private async Task EditAsync(int? id)
    {
        if (_busy) return;
        PriceEdit model;
        if (id is int priceId)
        {
            SetBusy(true);
            try
            {
                model = await Service.GetPriceAsync(priceId);
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing) ShowError(ex, "Không tải được thông tin biểu phí.");
                return;
            }
            finally
            {
                if (!IsDisposed && !Disposing) SetBusy(false);
            }
        }
        else
        {
            model = new PriceEdit { NgayApDung = DateOnly.FromDateTime(DateTime.Today), TrangThai = true };
        }

        using var dialog = new PriceEditDialog(model);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        SetBusy(true);
        var saved = false;
        try
        {
            await Service.SavePriceAsync(dialog.Value);
            saved = true;
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing) ShowError(ex, "Không lưu được biểu phí.");
        }
        finally
        {
            if (!IsDisposed && !Disposing) SetBusy(false);
        }

        if (saved && !IsDisposed && !Disposing)
        {
            await ReloadAsync();
            if (!IsDisposed && !Disposing)
                MessageBox.Show(this, model.MaBangGia is null ? $"Đã thêm biểu phí '{dialog.Value.TenDichVu}'." : $"Đã cập nhật biểu phí '{dialog.Value.TenDichVu}'.", "Bảng giá và dịch vụ", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private async Task ToggleAsync()
    {
        var row = Selected();
        if (_busy || row is null) return;

        var actionText = row.TrangThai ? "ngừng áp dụng" : "áp dụng lại";
        if (MessageBox.Show(this, $"Xác nhận {actionText} dịch vụ '{row.TenDichVu}'?",
                "Bảng giá và dịch vụ", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        SetBusy(true);
        var updated = false;
        try
        {
            await Service.TogglePriceStatusAsync(row.MaBangGia);
            updated = true;
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing) ShowError(ex, "Không cập nhật được trạng thái biểu phí.");
        }
        finally
        {
            if (!IsDisposed && !Disposing) SetBusy(false);
        }

        if (updated && !IsDisposed && !Disposing)
        {
            await ReloadAsync();
            if (!IsDisposed && !Disposing)
                MessageBox.Show(this, $"Đã {actionText} dịch vụ '{row.TenDichVu}'.", "Bảng giá và dịch vụ", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        _search.Enabled = _statusFilter.Enabled = _find.Enabled = _refresh.Enabled = _close.Enabled = !busy;
        _add.Enabled = !busy;
        UpdateToggleText();
        UseWaitCursor = busy;
    }

    private void ShowError(Exception ex, string fallback)
    {
        var message = ex is InvalidOperationException or UnauthorizedAccessException ? ex.Message : fallback;
        MessageBox.Show(this, message, "Bảng giá và dịch vụ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}

internal sealed class PriceEditDialog : Form
{
    private readonly TextBox _name = new() { MaxLength = 100 };
    private readonly TextBox _unit = new() { MaxLength = 30 };
    private readonly NumericUpDown _price = new()
    {
        Minimum = 0,
        Maximum = 1_000_000_000m,
        DecimalPlaces = 0,
        ThousandsSeparator = true,
        Increment = 500
    };
    private readonly DateTimePicker _effectiveDate = new()
    {
        Format = DateTimePickerFormat.Custom,
        CustomFormat = "dd/MM/yyyy"
    };
    private readonly CheckBox _active = new() { Text = "Đang áp dụng", AutoSize = true };
    private readonly Button _save = new() { Text = "Lưu", AutoSize = true };
    private readonly Button _cancel = new() { Text = "Hủy", DialogResult = DialogResult.Cancel, AutoSize = true };
    private readonly ErrorProvider _errors = new();

    public PriceEdit Value { get; }

    public PriceEditDialog(PriceEdit model)
    {
        Value = model;
        Text = model.MaBangGia is null ? "Thêm biểu phí dịch vụ" : "Sửa biểu phí dịch vụ";
        StandardDialogStyle.ApplyDialogBase(this);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(490, 350);
        KeyPreview = true;
        _errors.BlinkStyle = ErrorBlinkStyle.NeverBlink;

        var dpi = DeviceDpi;
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = StandardPageStyle.PageBack,
            Padding = new Padding(StandardPageStyle.Px(18, dpi)),
            ColumnCount = 1,
            RowCount = 2
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = StandardPageStyle.PageBack,
            ColumnCount = 2,
            RowCount = 5
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, StandardPageStyle.Px(130, dpi)));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        for (var i = 0; i < 5; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        AddRow(layout, "Tên dịch vụ", _name, 0);
        AddRow(layout, "Đơn vị tính", _unit, 1);
        AddRow(layout, "Đơn giá (đ)", _price, 2);
        AddRow(layout, "Ngày áp dụng", _effectiveDate, 3);
        AddRow(layout, "Trạng thái", _active, 4);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill };
        StandardDialogStyle.StyleActionBar(buttons, dpi);
        StandardDialogStyle.StylePrimaryButton(_save, dpi);
        StandardDialogStyle.StyleSecondaryButton(_cancel, dpi);
        StandardDialogStyle.AddActionButtons(buttons, dpi, _cancel, _save);
        root.Controls.Add(layout, 0, 0);
        root.Controls.Add(buttons, 0, 1);
        Controls.Add(root);

        _name.Text = model.TenDichVu;
        _unit.Text = model.DonViTinh;
        _price.Value = Math.Clamp(model.DonGia, _price.Minimum, _price.Maximum);
        _effectiveDate.Value = model.NgayApDung.ToDateTime(TimeOnly.MinValue);
        _active.Checked = model.TrangThai;

        _save.Click += (_, _) => TrySave();
        AcceptButton = _save;
        CancelButton = _cancel;
        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.S)
            {
                e.SuppressKeyPress = true;
                TrySave();
            }
        };
    }

    private void TrySave()
    {
        _errors.Clear();
        var valid = true;

        if (string.IsNullOrWhiteSpace(_name.Text))
        {
            _errors.SetError(_name, "Vui lòng nhập tên dịch vụ.");
            valid = false;
        }
        if (string.IsNullOrWhiteSpace(_unit.Text))
        {
            _errors.SetError(_unit, "Vui lòng nhập đơn vị tính.");
            valid = false;
        }
        if (_price.Value <= 0)
        {
            _errors.SetError(_price, "Đơn giá phải lớn hơn 0.");
            valid = false;
        }

        if (!valid) return;

        Value.TenDichVu = _name.Text.Trim();
        Value.DonViTinh = _unit.Text.Trim();
        Value.DonGia = _price.Value;
        Value.NgayApDung = DateOnly.FromDateTime(_effectiveDate.Value);
        Value.TrangThai = _active.Checked;
        DialogResult = DialogResult.OK;
        Close();
    }

    private static void AddRow(TableLayoutPanel layout, string label, Control control, int row)
    {
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        if (control is CheckBox) control.Anchor = AnchorStyles.Left;
        else control.Dock = DockStyle.Fill;
        layout.Controls.Add(control, 1, row);
    }
}
