using Serilog;
using QuanLyKyTucXa.Infrastructure.Data.Context;
using QuanLyKyTucXa.Infrastructure.Security;
using QuanLyKyTucXa.Infrastructure.Services;
using QuanLyKyTucXa.WinForms.Helpers;

namespace QuanLyKyTucXa.WinForms.Forms.Utilities;

public sealed class FrmChiSoDienNuoc : Form
{
    private sealed record UtilityGridRow(
        int MaChiSo,
        string MaPhong,
        string TenToa,
        string Ky,
        int ChiSoDienDau,
        int ChiSoDienCuoi,
        int DienTieuThu,
        int ChiSoNuocDau,
        int ChiSoNuocCuoi,
        int NuocTieuThu,
        decimal TienDienTamTinh,
        decimal TienNuocTamTinh,
        DateOnly NgayGhi,
        string? NguoiGhi);

    private readonly string _connectionString;
    private readonly AuthSession? _session;
    private readonly ComboBox _towerFilter = new() { Width = 175, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _roomFilter = new() { Width = 165, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _monthFilter = new() { Width = 135, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _yearFilter = new() { Width = 125, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Button _find = new() { Text = "Tìm", AutoSize = true };
    private readonly Button _add = new() { Text = "Ghi chỉ số", AutoSize = true };
    private readonly Button _edit = new() { Text = "Sửa", AutoSize = true };
    private readonly Button _delete = new() { Text = "Xóa", AutoSize = true };
    private readonly Button _prices = new() { Text = "Bảng giá", AutoSize = true };
    private readonly Button _refresh = new() { Text = "Làm mới", AutoSize = true };
    private readonly Button _close = new() { Text = "Đóng", AutoSize = true };
    private readonly Label _rateBanner = new()
    {
        Dock = DockStyle.Top,
        Height = 28,
        Padding = new Padding(10, 5, 10, 0),
        ForeColor = Color.FromArgb(65, 80, 100)
    };
    private readonly Label _lblCount = new() { AutoSize = true, Text = "0 bản ghi" };
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        RowHeadersVisible = false,
        AutoGenerateColumns = true,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false
    };

    private List<TowerOption> _towers = [];
    private List<RoomOption> _rooms = [];
    private UtilityRates _rates = new(0m, 0m);
    private bool _updatingFilters;
    private bool _busy;

    public event EventHandler? ReturnHomeRequested;

    private DienNuocService Service => new(() => AppDbContextFactory.Create(_connectionString), _session);

    public FrmChiSoDienNuoc(string connectionString, AuthSession? session = null)
    {
        _connectionString = connectionString;
        _session = session;
        Text = "Quản lý chỉ số điện nước";
        Width = 1220;
        Height = 680;
        StartPosition = FormStartPosition.CenterParent;
        KeyPreview = true;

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

    public Task RefreshViewAsync() => LoadInitialAndReadingsAsync();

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

        _monthFilter.Items.Add("Tất cả tháng");
        for (var m = 1; m <= 12; m++) _monthFilter.Items.Add($"Tháng {m:D2}");
        _monthFilter.SelectedIndex = 0;

        _yearFilter.Items.Add("Tất cả năm");
        var currentYear = DateTime.Today.Year;
        for (var y = currentYear + 1; y >= 2020; y--) _yearFilter.Items.Add(y.ToString());
        _yearFilter.SelectedIndex = 0;

        _towerFilter.SelectedIndexChanged += async (_, _) =>
        {
            if (_updatingFilters) return;
            PopulateRoomFilter();
            await LoadReadingsAsync();
        };
        _roomFilter.SelectedIndexChanged += async (_, _) => { if (!_updatingFilters) await LoadReadingsAsync(); };
        _monthFilter.SelectedIndexChanged += async (_, _) => { if (!_updatingFilters) await LoadReadingsAsync(); };
        _yearFilter.SelectedIndexChanged += async (_, _) => { if (!_updatingFilters) await LoadReadingsAsync(); };

        _find.Click += async (_, _) => await LoadReadingsAsync();
        _add.Click += async (_, _) => await EditAsync(null);
        _edit.Click += async (_, _) =>
        {
            if (Selected() is { } row) await EditAsync(row.MaChiSo);
        };
        _delete.Click += async (_, _) => await DeleteAsync();
        _prices.Click += async (_, _) => await OpenPriceCatalogAsync();
        _refresh.Click += async (_, _) => await RefreshViewAsync();
        _close.Click += (_, _) =>
        {
            if (_busy) return;
            if (ReturnHomeRequested is null) Close();
            else ReturnHomeRequested.Invoke(this, EventArgs.Empty);
        };

        _grid.DataBindingComplete += (_, _) => FormatGridColumns();
        _grid.SelectionChanged += (_, _) => UpdateActionButtons();

        _towerFilter.Margin = _roomFilter.Margin = _monthFilter.Margin = _yearFilter.Margin =
            new Padding(0, StandardPageStyle.Px(4, DeviceDpi), StandardPageStyle.Px(8, DeviceDpi), 0);
        StandardPageStyle.StylePrimaryButton(_find, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_refresh, DeviceDpi);
        StandardPageStyle.StylePrimaryButton(_add, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_edit, DeviceDpi);
        StandardPageStyle.StyleDangerButton(_delete, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_prices, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_close, DeviceDpi);
        _find.Margin = new Padding(0, StandardPageStyle.Px(2, DeviceDpi), StandardPageStyle.Px(8, DeviceDpi), 0);
        _refresh.Margin = new Padding(0, StandardPageStyle.Px(2, DeviceDpi), 0, 0);

        filterFlow.Controls.AddRange([_towerFilter, _roomFilter, _monthFilter, _yearFilter, _find, _refresh]);

        var body = new Panel { Dock = DockStyle.Fill, BackColor = StandardPageStyle.PageBack };
        _rateBanner.Font = StandardPageStyle.CreateBodyFont();
        _rateBanner.Height = StandardPageStyle.Px(32, DeviceDpi);
        _rateBanner.ForeColor = StandardPageStyle.MutedColor;
        body.Controls.Add(_grid);
        body.Controls.Add(_rateBanner);

        StandardPageStyle.CreateFourRowShell(
            this,
            "Quản lý chỉ số điện nước",
            filterFlow,
            body,
            _lblCount,
            [_close, _prices, _delete, _edit, _add]);
    }

    private void FormatGridColumns()
    {
        if (_grid.Columns["MaChiSo"] is { } idCol) idCol.Visible = false;

        SetHeader("MaPhong", "Phòng");
        SetHeader("TenToa", "Tòa");
        SetHeader("Ky", "Kỳ");
        SetHeader("ChiSoDienDau", "Điện đầu");
        SetHeader("ChiSoDienCuoi", "Điện cuối");
        SetHeader("DienTieuThu", "Điện TT");
        SetHeader("ChiSoNuocDau", "Nước đầu");
        SetHeader("ChiSoNuocCuoi", "Nước cuối");
        SetHeader("NuocTieuThu", "Nước TT");
        SetHeader("TienDienTamTinh", "Tiền điện tạm tính");
        SetHeader("TienNuocTamTinh", "Tiền nước tạm tính");
        SetHeader("NgayGhi", "Ngày ghi");
        SetHeader("NguoiGhi", "Người ghi");

        SetWeight("MaPhong", 80);
        SetWeight("TenToa", 95);
        SetWeight("Ky", 75);
        SetWeight("ChiSoDienDau", 72);
        SetWeight("ChiSoDienCuoi", 72);
        SetWeight("DienTieuThu", 68);
        SetWeight("ChiSoNuocDau", 72);
        SetWeight("ChiSoNuocCuoi", 72);
        SetWeight("NuocTieuThu", 68);
        SetWeight("TienDienTamTinh", 115);
        SetWeight("TienNuocTamTinh", 115);
        SetWeight("NgayGhi", 88);
        SetWeight("NguoiGhi", 115);

        foreach (var colName in new[] { "TienDienTamTinh", "TienNuocTamTinh" })
        {
            if (_grid.Columns[colName] is { } col)
            {
                col.DefaultCellStyle.Format = "N0";
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
        }
        foreach (var colName in new[] { "ChiSoDienDau", "ChiSoDienCuoi", "DienTieuThu", "ChiSoNuocDau", "ChiSoNuocCuoi", "NuocTieuThu" })
        {
            if (_grid.Columns[colName] is { } col)
            {
                col.DefaultCellStyle.Format = "N0";
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
        }
        if (_grid.Columns["NgayGhi"] is { } dateCol)
        {
            dateCol.DefaultCellStyle.Format = "dd/MM/yyyy";
            dateCol.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }
        if (_grid.Columns["Ky"] is { } periodCol)
            periodCol.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
    }

    private void SetHeader(string name, string title)
    {
        if (_grid.Columns[name] is { } col) col.HeaderText = title;
    }

    private void SetWeight(string name, float weight)
    {
        if (_grid.Columns[name] is { } col) col.FillWeight = weight;
    }

    private UtilityGridRow? Selected() => _grid.CurrentRow?.DataBoundItem as UtilityGridRow;

    private void UpdateActionButtons()
    {
        var hasSelection = Selected() is not null;
        _edit.Enabled = !_busy && hasSelection;
        _delete.Enabled = !_busy && hasSelection;
    }

    private async Task LoadInitialAndReadingsAsync()
    {
        if (_busy) return;
        SetBusy(true);
        try
        {
            _towers = await Service.GetTowersAsync();
            _rooms = await Service.GetRoomsAsync();
            _rates = await Service.GetActiveUtilityRatesAsync();
            if (IsDisposed || Disposing) return;

            UpdateRateBanner();

            _updatingFilters = true;
            try
            {
                var prevTower = SelectedTowerCode();
                _towerFilter.Items.Clear();
                _towerFilter.Items.Add("Tất cả tòa");
                foreach (var t in _towers) _towerFilter.Items.Add($"{t.MaToa} - {t.TenToa}");
                _towerFilter.SelectedIndex = prevTower is not null
                    ? Math.Max(0, _towers.FindIndex(x => x.MaToa == prevTower) + 1)
                    : 0;

                PopulateRoomFilter();
            }
            finally
            {
                _updatingFilters = false;
            }
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing)
            {
                ShowError(ex, "Không tải được danh mục phòng và biểu phí.");
                SetBusy(false);
                return;
            }
        }

        await LoadReadingsCoreAsync();
        if (!IsDisposed && !Disposing) SetBusy(false);
    }

    private async Task LoadReadingsAsync()
    {
        if (_busy) return;
        SetBusy(true);
        try
        {
            await LoadReadingsCoreAsync();
        }
        finally
        {
            if (!IsDisposed && !Disposing) SetBusy(false);
        }
    }

    private async Task LoadReadingsCoreAsync()
    {
        try
        {
            var rows = await Service.ListReadingsAsync(
                SelectedTowerCode(),
                SelectedRoomCode(),
                SelectedMonth(),
                SelectedYear());
            if (IsDisposed || Disposing) return;

            var gridRows = rows.Select(x => new UtilityGridRow(
                x.MaChiSo,
                x.MaPhong,
                x.TenToa,
                $"{x.Thang:D2}/{x.Nam}",
                x.ChiSoDienDau,
                x.ChiSoDienCuoi,
                x.DienTieuThu,
                x.ChiSoNuocDau,
                x.ChiSoNuocCuoi,
                x.NuocTieuThu,
                Math.Round(x.DienTieuThu * _rates.ElectricityPrice, 0, MidpointRounding.AwayFromZero),
                Math.Round(x.NuocTieuThu * _rates.WaterPrice, 0, MidpointRounding.AwayFromZero),
                x.NgayGhi,
                x.NguoiGhi)).ToList();

            _grid.DataSource = gridRows;
            UpdateRateBanner(gridRows.Count);
            UpdateActionButtons();
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing)
                ShowError(ex, "Không tải được danh sách chỉ số điện nước.");
        }
    }

    private void PopulateRoomFilter()
    {
        var previousRoom = SelectedRoomCode();
        var tower = SelectedTowerCode();
        var filtered = _rooms.Where(r => tower is null || r.MaToa == tower).ToList();

        var wasUpdating = _updatingFilters;
        _updatingFilters = true;
        try
        {
            _roomFilter.Items.Clear();
            _roomFilter.Items.Add("Tất cả phòng");
            foreach (var r in filtered) _roomFilter.Items.Add(r.MaPhong);
            _roomFilter.SelectedIndex = previousRoom is not null && _roomFilter.Items.Contains(previousRoom)
                ? _roomFilter.Items.IndexOf(previousRoom)
                : 0;
        }
        finally
        {
            _updatingFilters = wasUpdating;
        }
    }

    private string? SelectedTowerCode()
    {
        if (_towerFilter.SelectedIndex <= 0) return null;
        var index = _towerFilter.SelectedIndex - 1;
        return index >= 0 && index < _towers.Count ? _towers[index].MaToa : null;
    }

    private string? SelectedRoomCode() => _roomFilter.SelectedIndex > 0 ? _roomFilter.SelectedItem?.ToString() : null;

    private int? SelectedMonth() => _monthFilter.SelectedIndex > 0 ? _monthFilter.SelectedIndex : null;

    private int? SelectedYear() => _yearFilter.SelectedIndex > 0 && int.TryParse(_yearFilter.SelectedItem?.ToString(), out var y) ? y : null;

    private void UpdateRateBanner(int? rowCount = null)
    {
        var countText = rowCount is int c ? $"  |  Đang hiển thị {c:N0} bản ghi" : "";
        _rateBanner.Text = $"Đơn giá áp dụng: Điện {_rates.ElectricityPrice:N0} đ/kWh  |  Nước {_rates.WaterPrice:N0} đ/m3{countText}";
    }

    private async Task EditAsync(int? id)
    {
        if (_busy) return;
        if (_rooms.Count == 0)
        {
            MessageBox.Show(this, "Chưa có phòng nào trong hệ thống.", "Chỉ số điện nước", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        UtilityReadingEdit model;
        if (id is int readingId)
        {
            SetBusy(true);
            try
            {
                model = await Service.GetReadingAsync(readingId);
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing) ShowError(ex, "Không tải được bản ghi chỉ số.");
                return;
            }
            finally
            {
                if (!IsDisposed && !Disposing) SetBusy(false);
            }
        }
        else
        {
            model = new UtilityReadingEdit
            {
                MaPhong = SelectedRoomCode() ?? _rooms[0].MaPhong,
                Thang = SelectedMonth() ?? DateTime.Today.Month,
                Nam = SelectedYear() ?? DateTime.Today.Year,
                NgayGhi = DateOnly.FromDateTime(DateTime.Today)
            };
        }

        using var dialog = new UtilityReadingDialog(Service, _rooms, _rates, model);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        SetBusy(true);
        var saved = false;
        try
        {
            await Service.SaveReadingAsync(dialog.Value);
            saved = true;
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing) ShowError(ex, "Không lưu được chỉ số điện nước.");
        }
        finally
        {
            if (!IsDisposed && !Disposing) SetBusy(false);
        }

        if (saved && !IsDisposed && !Disposing)
        {
            await LoadReadingsAsync();
            if (!IsDisposed && !Disposing)
                MessageBox.Show(this, model.MaChiSo is null ? $"Đã ghi chỉ số điện nước phòng {dialog.Value.MaPhong} kỳ {dialog.Value.Thang:00}/{dialog.Value.Nam}." : $"Đã cập nhật chỉ số điện nước phòng {dialog.Value.MaPhong} kỳ {dialog.Value.Thang:00}/{dialog.Value.Nam}.", "Chỉ số điện nước", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private async Task DeleteAsync()
    {
        var row = Selected();
        if (_busy || row is null) return;

        if (MessageBox.Show(this, $"Xóa chỉ số điện nước phòng {row.MaPhong} kỳ {row.Ky}? Chỉ xóa được khi chưa lập hóa đơn.",
                "Xác nhận xóa", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        SetBusy(true);
        var deleted = false;
        try
        {
            await Service.DeleteReadingAsync(row.MaChiSo);
            deleted = true;
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing) ShowError(ex, "Không xóa được chỉ số.");
        }
        finally
        {
            if (!IsDisposed && !Disposing) SetBusy(false);
        }

        if (deleted && !IsDisposed && !Disposing)
        {
            await LoadReadingsAsync();
            if (!IsDisposed && !Disposing)
                MessageBox.Show(this, $"Đã xóa chỉ số điện nước phòng {row.MaPhong} kỳ {row.Ky}.", "Chỉ số điện nước", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private async Task OpenPriceCatalogAsync()
    {
        if (_busy) return;
        using var dialog = new FrmBangGia(_connectionString, _session);
        dialog.ShowDialog(this);
        await RefreshViewAsync();
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        _towerFilter.Enabled = _roomFilter.Enabled = _monthFilter.Enabled = _yearFilter.Enabled = !busy;
        _find.Enabled = _add.Enabled = _prices.Enabled = _refresh.Enabled = _close.Enabled = !busy;
        UpdateActionButtons();
        UseWaitCursor = busy;
    }

    private void ShowError(Exception ex, string fallback)
    {
        var message = ex is InvalidOperationException or UnauthorizedAccessException ? ex.Message : fallback;
        MessageBox.Show(this, message, "Chỉ số điện nước", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}

internal sealed class UtilityReadingDialog : Form
{
    private readonly DienNuocService _service;
    private readonly UtilityRates _rates;
    private readonly bool _isNew;
    private readonly ComboBox _room = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown _month = new() { Minimum = 1, Maximum = 12 };
    private readonly NumericUpDown _year = new() { Minimum = 2020, Maximum = 2100 };
    private readonly DateTimePicker _recordedDate = new()
    {
        Format = DateTimePickerFormat.Custom,
        CustomFormat = "dd/MM/yyyy"
    };
    private readonly NumericUpDown _electricStart = CreateMeterInput();
    private readonly NumericUpDown _electricEnd = CreateMeterInput();
    private readonly NumericUpDown _waterStart = CreateMeterInput();
    private readonly NumericUpDown _waterEnd = CreateMeterInput();
    private readonly Label _hint = new() { AutoSize = true, ForeColor = StandardPageStyle.MutedColor };
    private readonly Label _electricPreview = new() { AutoSize = true, Font = StandardPageStyle.CreateHeaderFont() };
    private readonly Label _waterPreview = new() { AutoSize = true, Font = StandardPageStyle.CreateHeaderFont() };
    private readonly Button _save = new() { Text = "Lưu" };
    private readonly Button _cancel = new() { Text = "Hủy", DialogResult = DialogResult.Cancel };
    private readonly ErrorProvider _errors = new();

    private int _lookupVersion;
    private bool _initializing = true;

    public UtilityReadingEdit Value { get; }

    public UtilityReadingDialog(
        DienNuocService service,
        IReadOnlyList<RoomOption> rooms,
        UtilityRates rates,
        UtilityReadingEdit model)
    {
        _service = service;
        _rates = rates;
        Value = model;
        _isNew = model.MaChiSo is null;

        Text = _isNew ? "Ghi chỉ số điện nước" : $"Sửa chỉ số phòng {model.MaPhong}";
        StandardDialogStyle.ApplyDialogBase(this);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(560, 560);
        KeyPreview = true;
        _errors.BlinkStyle = ErrorBlinkStyle.NeverBlink;

        foreach (var r in rooms) _room.Items.Add(r.MaPhong);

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

        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = StandardPageStyle.PageBack, Margin = Padding.Empty };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = StandardPageStyle.PageBack,
            ColumnCount = 2,
            RowCount = 11
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, StandardPageStyle.Px(155, dpi)));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        for (var i = 0; i < 11; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        AddRow(layout, "Phòng", _room, 0);
        AddRow(layout, "Tháng", _month, 1);
        AddRow(layout, "Năm", _year, 2);
        AddRow(layout, "Ngày ghi", _recordedDate, 3);
        AddRow(layout, "Gợi ý kỳ trước", _hint, 4);
        AddRow(layout, "Chỉ số điện đầu", _electricStart, 5);
        AddRow(layout, "Chỉ số điện cuối", _electricEnd, 6);
        AddRow(layout, "Tạm tính điện", _electricPreview, 7);
        AddRow(layout, "Chỉ số nước đầu", _waterStart, 8);
        AddRow(layout, "Chỉ số nước cuối", _waterEnd, 9);
        AddRow(layout, "Tạm tính nước", _waterPreview, 10);

        scroll.Controls.Add(layout);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill };
        StandardDialogStyle.StyleActionBar(buttons, dpi);
        StandardDialogStyle.StylePrimaryButton(_save, dpi);
        StandardDialogStyle.StyleSecondaryButton(_cancel, dpi);
        StandardDialogStyle.AddActionButtons(buttons, dpi, _cancel, _save);
        root.Controls.Add(scroll, 0, 0);
        root.Controls.Add(buttons, 0, 1);
        Controls.Add(root);

        if (_room.Items.Contains(model.MaPhong)) _room.SelectedItem = model.MaPhong;
        else if (_room.Items.Count > 0) _room.SelectedIndex = 0;
        _room.Enabled = _isNew;

        _month.Value = Math.Clamp(model.Thang, 1, 12);
        _year.Value = Math.Clamp(model.Nam, 2020, 2100);
        _recordedDate.Value = model.NgayGhi.ToDateTime(TimeOnly.MinValue);
        _electricStart.Value = Math.Max(0, model.ChiSoDienDau);
        _electricEnd.Value = Math.Max(0, model.ChiSoDienCuoi);
        _waterStart.Value = Math.Max(0, model.ChiSoNuocDau);
        _waterEnd.Value = Math.Max(0, model.ChiSoNuocCuoi);

        foreach (var num in new[] { _electricStart, _electricEnd, _waterStart, _waterEnd })
        {
            num.ValueChanged += (_, _) => UpdateCalculationPreview();
            num.TextChanged += (_, _) => UpdateCalculationPreview();
        }

        _room.SelectedIndexChanged += async (_, _) => await TryPrefillPreviousAsync();
        _month.ValueChanged += async (_, _) => await TryPrefillPreviousAsync();
        _year.ValueChanged += async (_, _) => await TryPrefillPreviousAsync();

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

        _initializing = false;
        UpdateCalculationPreview();
        Shown += async (_, _) =>
        {
            if (_isNew) await TryPrefillPreviousAsync();
            else _hint.Text = "Đang sửa chỉ số đã ghi.";
        };
    }

    private static NumericUpDown CreateMeterInput() => new()
    {
        Minimum = 0,
        Maximum = 999_999_999,
        DecimalPlaces = 0,
        ThousandsSeparator = true
    };

    private async Task TryPrefillPreviousAsync()
    {
        if (!_isNew || _initializing || _room.SelectedItem is not string roomId) return;
        var version = ++_lookupVersion;
        var month = (int)_month.Value;
        var year = (int)_year.Value;

        try
        {
            var previous = await _service.GetPreviousClosingAsync(roomId, month, year);
            if (IsDisposed || Disposing || version != _lookupVersion) return;

            if (previous is not null)
            {
                _electricStart.Value = previous.ChiSoDienCuoi;
                _waterStart.Value = previous.ChiSoNuocCuoi;
                if (_electricEnd.Value < _electricStart.Value) _electricEnd.Value = _electricStart.Value;
                if (_waterEnd.Value < _waterStart.Value) _waterEnd.Value = _waterStart.Value;
                _hint.Text = $"Gợi ý từ kỳ {previous.Thang:D2}/{previous.Nam} (có thể sửa)";
            }
            else
            {
                _hint.Text = "Chưa có chỉ số kỳ trước cho phòng này.";
            }

            UpdateCalculationPreview();
        }
        catch
        {
            if (!IsDisposed && !Disposing && version == _lookupVersion)
                _hint.Text = "Không tra được chỉ số kỳ trước.";
        }
    }

    private void UpdateCalculationPreview()
    {
        _errors.Clear();

        var eStart = (int)_electricStart.Value;
        var eEnd = (int)_electricEnd.Value;
        var wStart = (int)_waterStart.Value;
        var wEnd = (int)_waterEnd.Value;

        if (eEnd < eStart)
        {
            _errors.SetError(_electricEnd, "Chỉ số điện cuối phải lớn hơn hoặc bằng chỉ số đầu.");
            _electricPreview.Text = "Chỉ số điện cuối nhỏ hơn chỉ số đầu";
            _electricPreview.ForeColor = Color.FromArgb(180, 40, 40);
        }
        else
        {
            var eUsed = eEnd - eStart;
            var eCost = Math.Round(eUsed * _rates.ElectricityPrice, 0, MidpointRounding.AwayFromZero);
            _electricPreview.Text = $"{eUsed:N0} kWh  |  {eCost:N0} đ";
            _electricPreview.ForeColor = Color.FromArgb(30, 60, 100);
        }

        if (wEnd < wStart)
        {
            _errors.SetError(_waterEnd, "Chỉ số nước cuối phải lớn hơn hoặc bằng chỉ số đầu.");
            _waterPreview.Text = "Chỉ số nước cuối nhỏ hơn chỉ số đầu";
            _waterPreview.ForeColor = Color.FromArgb(180, 40, 40);
        }
        else
        {
            var wUsed = wEnd - wStart;
            var wCost = Math.Round(wUsed * _rates.WaterPrice, 0, MidpointRounding.AwayFromZero);
            _waterPreview.Text = $"{wUsed:N0} m3  |  {wCost:N0} đ";
            _waterPreview.ForeColor = Color.FromArgb(30, 60, 100);
        }
    }

    private void TrySave()
    {
        UpdateCalculationPreview();
        var valid = true;

        if (_room.SelectedItem is not string roomId || string.IsNullOrWhiteSpace(roomId))
        {
            _errors.SetError(_room, "Vui lòng chọn phòng.");
            valid = false;
        }
        if (_electricEnd.Value < _electricStart.Value)
        {
            _errors.SetError(_electricEnd, "Chỉ số điện cuối phải lớn hơn hoặc bằng chỉ số đầu.");
            valid = false;
        }
        if (_waterEnd.Value < _waterStart.Value)
        {
            _errors.SetError(_waterEnd, "Chỉ số nước cuối phải lớn hơn hoặc bằng chỉ số đầu.");
            valid = false;
        }

        if (!valid) return;

        Value.MaPhong = _room.Text;
        Value.Thang = (int)_month.Value;
        Value.Nam = (int)_year.Value;
        Value.NgayGhi = DateOnly.FromDateTime(_recordedDate.Value);
        Value.ChiSoDienDau = (int)_electricStart.Value;
        Value.ChiSoDienCuoi = (int)_electricEnd.Value;
        Value.ChiSoNuocDau = (int)_waterStart.Value;
        Value.ChiSoNuocCuoi = (int)_waterEnd.Value;
        DialogResult = DialogResult.OK;
        Close();
    }

    private static void AddRow(TableLayoutPanel layout, string label, Control control, int row)
    {
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        control.Dock = DockStyle.Fill;
        layout.Controls.Add(control, 1, row);
    }
}
