using Serilog;
using QuanLyKyTucXa.Infrastructure.Data.Context;
using QuanLyKyTucXa.Infrastructure.Security;
using QuanLyKyTucXa.Infrastructure.Services;
using QuanLyKyTucXa.WinForms.Helpers;

namespace QuanLyKyTucXa.WinForms.Forms.Invoices;

public sealed class FrmHoaDon : Form
{
    private sealed record InvoiceGridRow(
        string MaHoaDon,
        string MaSv,
        string TenSinhVien,
        string MaPhong,
        string Ky,
        decimal TongTien,
        decimal DaThanhToan,
        decimal ConNo,
        DateOnly HanThanhToan,
        string TrangThai,
        DateTime NgayLap,
        string? GhiChu);

    private readonly string _connectionString;
    private readonly AuthSession? _session;

    private readonly ComboBox _monthFilter = new() { Width = 135, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _yearFilter = new() { Width = 125, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _roomFilter = new() { Width = 155, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _statusFilter = new() { Width = 175, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _search = new() { Width = 200, PlaceholderText = "Mã HĐ, Mã SV, Họ tên" };
    private readonly Button _find = new() { Text = "Tìm", AutoSize = true };
    private readonly Button _refresh = new() { Text = "Làm mới", AutoSize = true };
    private readonly Button _close = new() { Text = "Đóng", AutoSize = true };

    private readonly Button _generateRoom = new() { Text = "Lập 1 phòng", AutoSize = true };
    private readonly Button _generateBulk = new() { Text = "Lập hàng loạt", AutoSize = true };
    private readonly Button _addExtra = new() { Text = "Thêm phụ phí", AutoSize = true };
    private readonly Button _cancelInvoice = new() { Text = "Hủy hóa đơn", AutoSize = true };
    private readonly Button _pay = new() { Text = "Thu tiền / VietQR", AutoSize = true };
    private readonly ProgressBar _progress = new() { Width = 180, Height = 20, Visible = false, Style = ProgressBarStyle.Continuous };
    private readonly Label _statusLabel = new() { AutoSize = true, Padding = new Padding(8, 6, 0, 0) };

    private readonly DataGridView _gridInvoices = new()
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

    private readonly Label _detailSummary = new()
    {
        Dock = DockStyle.Top,
        Height = 30,
        Padding = new Padding(8, 6, 8, 0),
        Font = new Font("Segoe UI", 9F, FontStyle.Bold),
        ForeColor = Color.FromArgb(24, 48, 84)
    };

    private readonly DataGridView _gridDetails = new()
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

    private List<RoomOption> _rooms = [];
    private List<InvoiceRow> _loadedInvoices = [];
    private int _detailVersion;
    private bool _updatingFilters;
    private bool _busy;

    public event EventHandler? ReturnHomeRequested;

    private HoaDonService InvoiceService => new(() => AppDbContextFactory.Create(_connectionString), _session);
    private DienNuocService UtilityService => new(() => AppDbContextFactory.Create(_connectionString), _session);

    public FrmHoaDon(string connectionString, AuthSession? session = null)
    {
        _connectionString = connectionString;
        _session = session;

        Text = "Quản lý hóa đơn và thu tiền";
        Width = 1280;
        Height = 740;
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

    public Task RefreshViewAsync() => LoadInitialAndInvoicesAsync();

    private void BuildUi()
    {
        StandardPageStyle.StyleGrid(_gridInvoices, DeviceDpi);
        StandardPageStyle.StyleGrid(_gridDetails, DeviceDpi);
        _gridDetails.ColumnHeadersHeight = StandardPageStyle.Px(36, DeviceDpi);
        _gridDetails.RowTemplate.Height = StandardPageStyle.Px(34, DeviceDpi);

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

        _roomFilter.Items.Add("Tất cả phòng");
        _roomFilter.SelectedIndex = 0;

        _statusFilter.Items.AddRange(["Tất cả", "Chưa thanh toán", "Đã thanh toán", "Quá hạn", "Hủy"]);
        _statusFilter.SelectedIndex = 0;

        _monthFilter.SelectedIndexChanged += async (_, _) => { if (!_updatingFilters) await LoadInvoicesAsync(); };
        _yearFilter.SelectedIndexChanged += async (_, _) => { if (!_updatingFilters) await LoadInvoicesAsync(); };
        _roomFilter.SelectedIndexChanged += async (_, _) => { if (!_updatingFilters) await LoadInvoicesAsync(); };
        _statusFilter.SelectedIndexChanged += async (_, _) => { if (!_updatingFilters) await LoadInvoicesAsync(); };

        _search.TextChanged += (_, _) => ApplyKeywordFilter();
        _search.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await LoadInvoicesAsync();
        };
        _find.Click += async (_, _) => await LoadInvoicesAsync();
        _refresh.Click += async (_, _) => await RefreshViewAsync();
        _close.Click += (_, _) =>
        {
            if (_busy) return;
            if (ReturnHomeRequested is null) Close();
            else ReturnHomeRequested.Invoke(this, EventArgs.Empty);
        };

        _monthFilter.Margin = _yearFilter.Margin = _roomFilter.Margin = _statusFilter.Margin = _search.Margin =
            new Padding(0, StandardPageStyle.Px(4, DeviceDpi), StandardPageStyle.Px(8, DeviceDpi), 0);
        StandardPageStyle.StylePrimaryButton(_find, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_refresh, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_close, DeviceDpi);
        _find.Margin = new Padding(0, StandardPageStyle.Px(2, DeviceDpi), StandardPageStyle.Px(8, DeviceDpi), 0);
        _refresh.Margin = new Padding(0, StandardPageStyle.Px(2, DeviceDpi), 0, 0);

        filterFlow.Controls.AddRange([
            _monthFilter, _yearFilter, _roomFilter, _statusFilter,
            _search, _find, _refresh
        ]);

        var isStaff = AuthPolicy.Can(_session, AppPermission.Staff);
        _generateRoom.Visible = _generateBulk.Visible = _addExtra.Visible = _cancelInvoice.Visible = _pay.Visible = isStaff;

        StandardPageStyle.StylePrimaryButton(_pay, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_generateRoom, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_generateBulk, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_addExtra, DeviceDpi);
        StandardPageStyle.StyleDangerButton(_cancelInvoice, DeviceDpi);

        _generateRoom.Click += async (_, _) => await GenerateSingleRoomAsync();
        _generateBulk.Click += async (_, _) => await GenerateBulkAsync();
        _addExtra.Click += async (_, _) => await AddExtraChargeAsync();
        _cancelInvoice.Click += async (_, _) => await CancelInvoiceAsync();
        _pay.Click += async (_, _) => await OpenPaymentDialogAsync();

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterWidth = 6,
            BackColor = StandardPageStyle.GridColor
        };
        split.Panel1.BackColor = StandardPageStyle.PageBack;
        split.Panel2.BackColor = StandardPageStyle.PageBack;

        var splitInitialized = false;
        split.SizeChanged += (_, _) =>
        {
            if (splitInitialized) return;
            var minTop = StandardPageStyle.Px(160, DeviceDpi);
            var minBottom = StandardPageStyle.Px(180, DeviceDpi);
            if (split.Height < minTop + minBottom + split.SplitterWidth) return;

            split.Panel1MinSize = minTop;
            split.Panel2MinSize = minBottom;
            var desiredTop = (int)Math.Round(split.Height * 0.55);
            var maxTop = split.Height - minBottom - split.SplitterWidth;
            split.SplitterDistance = Math.Clamp(desiredTop, minTop, maxTop);
            splitInitialized = true;
        };
        split.Panel1.Controls.Add(_gridInvoices);

        var detailGroup = new GroupBox
        {
            Text = "Chi tiết khoản thu của hóa đơn đang chọn",
            Dock = DockStyle.Fill,
            Font = StandardPageStyle.CreateBodyFont(),
            ForeColor = StandardPageStyle.TitleColor,
            BackColor = StandardPageStyle.PageBack,
            Padding = new Padding(8)
        };
        _detailSummary.Font = StandardPageStyle.CreateHeaderFont();
        _detailSummary.ForeColor = StandardPageStyle.TitleColor;
        detailGroup.Controls.Add(_gridDetails);
        detailGroup.Controls.Add(_detailSummary);
        split.Panel2.Controls.Add(detailGroup);

        _gridInvoices.DataBindingComplete += (_, _) => FormatInvoiceGrid();
        _gridInvoices.CellFormatting += FormatInvoiceCells;
        _gridInvoices.SelectionChanged += async (_, _) =>
        {
            UpdateActionButtons();
            await LoadSelectedDetailAsync();
        };
        _gridDetails.DataBindingComplete += (_, _) => FormatDetailGrid();

        StandardPageStyle.CreateFourRowShell(
            this,
            "Quản lý hóa đơn và thu tiền",
            filterFlow,
            split,
            _statusLabel,
            [_close, _cancelInvoice, _addExtra, _generateBulk, _generateRoom, _pay],
            _progress);
    }

    private void FormatInvoiceGrid()
    {
        SetHeader(_gridInvoices, "MaHoaDon", "Mã hóa đơn");
        SetHeader(_gridInvoices, "MaSv", "Mã SV");
        SetHeader(_gridInvoices, "TenSinhVien", "Sinh viên");
        SetHeader(_gridInvoices, "MaPhong", "Phòng");
        SetHeader(_gridInvoices, "Ky", "Kỳ");
        SetHeader(_gridInvoices, "TongTien", "Tổng tiền (đ)");
        SetHeader(_gridInvoices, "DaThanhToan", "Đã thu (đ)");
        SetHeader(_gridInvoices, "ConNo", "Còn nợ (đ)");
        SetHeader(_gridInvoices, "HanThanhToan", "Hạn TT");
        SetHeader(_gridInvoices, "TrangThai", "Trạng thái");
        SetHeader(_gridInvoices, "NgayLap", "Ngày lập");
        if (_gridInvoices.Columns["GhiChu"] is { } note) note.Visible = false;

        SetWeight(_gridInvoices, "MaHoaDon", 130);
        SetWeight(_gridInvoices, "MaSv", 90);
        SetWeight(_gridInvoices, "TenSinhVien", 145);
        SetWeight(_gridInvoices, "MaPhong", 75);
        SetWeight(_gridInvoices, "Ky", 68);
        SetWeight(_gridInvoices, "TongTien", 98);
        SetWeight(_gridInvoices, "DaThanhToan", 95);
        SetWeight(_gridInvoices, "ConNo", 95);
        SetWeight(_gridInvoices, "HanThanhToan", 85);
        SetWeight(_gridInvoices, "TrangThai", 110);
        SetWeight(_gridInvoices, "NgayLap", 85);

        foreach (var colName in new[] { "TongTien", "DaThanhToan", "ConNo" })
        {
            if (_gridInvoices.Columns[colName] is { } col)
            {
                col.DefaultCellStyle.Format = "N0";
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
        }
        foreach (var colName in new[] { "HanThanhToan", "NgayLap" })
        {
            if (_gridInvoices.Columns[colName] is { } col)
            {
                col.DefaultCellStyle.Format = "dd/MM/yyyy";
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
        }
        if (_gridInvoices.Columns["Ky"] is { } kyCol)
            kyCol.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
    }

    private void FormatInvoiceCells(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        if (_gridInvoices.Rows[e.RowIndex].DataBoundItem is not InvoiceGridRow row) return;

        var today = DateOnly.FromDateTime(DateTime.Today);
        var isOverdue = row.TrangThai == "Quá hạn" ||
                        (row.TrangThai == "Chưa thanh toán" && row.ConNo > 0 && row.HanThanhToan < today);

        if (_gridInvoices.Columns[e.ColumnIndex].DataPropertyName == "TrangThai")
        {
            var (back, fore) = row.TrangThai switch
            {
                "Đã thanh toán" => (Color.FromArgb(232, 246, 234), Color.FromArgb(45, 110, 60)),
                "Hủy" => (Color.FromArgb(237, 240, 245), Color.FromArgb(100, 112, 128)),
                _ when isOverdue => (Color.FromArgb(254, 236, 238), Color.FromArgb(169, 61, 65)),
                _ => (Color.FromArgb(255, 244, 224), Color.FromArgb(170, 104, 25))
            };
            e.CellStyle.BackColor = back;
            e.CellStyle.ForeColor = fore;
            e.CellStyle.SelectionBackColor = back;
            e.CellStyle.SelectionForeColor = fore;
            e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            return;
        }

        if (row.TrangThai == "Đã thanh toán")
        {
            e.CellStyle.BackColor = Color.FromArgb(245, 251, 246);
        }
        else if (isOverdue)
        {
            e.CellStyle.BackColor = Color.FromArgb(255, 245, 246);
        }
    }

    private void FormatDetailGrid()
    {
        if (_gridDetails.Columns["MaChiTiet"] is { } idCol) idCol.Visible = false;
        SetHeader(_gridDetails, "LoaiTien", "Khoản thu");
        SetHeader(_gridDetails, "SoLuong", "Số lượng");
        SetHeader(_gridDetails, "DonGia", "Đơn giá (đ)");
        SetHeader(_gridDetails, "ThanhTien", "Thành tiền (đ)");
        SetHeader(_gridDetails, "GhiChu", "Ghi chú");

        SetWeight(_gridDetails, "LoaiTien", 160);
        SetWeight(_gridDetails, "SoLuong", 75);
        SetWeight(_gridDetails, "DonGia", 105);
        SetWeight(_gridDetails, "ThanhTien", 110);
        SetWeight(_gridDetails, "GhiChu", 240);

        if (_gridDetails.Columns["SoLuong"] is { } qtyCol)
        {
            qtyCol.DefaultCellStyle.Format = "N2";
            qtyCol.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        }
        foreach (var colName in new[] { "DonGia", "ThanhTien" })
        {
            if (_gridDetails.Columns[colName] is { } col)
            {
                col.DefaultCellStyle.Format = "N0";
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
        }
    }

    private static void SetHeader(DataGridView grid, string name, string title)
    {
        if (grid.Columns[name] is { } col) col.HeaderText = title;
    }

    private static void SetWeight(DataGridView grid, string name, float weight)
    {
        if (grid.Columns[name] is { } col) col.FillWeight = weight;
    }

    private InvoiceGridRow? SelectedInvoice() => _gridInvoices.CurrentRow?.DataBoundItem as InvoiceGridRow;

    private void UpdateActionButtons()
    {
        var row = SelectedInvoice();
        var canModify = !_busy && row is not null && row.TrangThai != "Hủy";
        _addExtra.Enabled = canModify && row!.TrangThai != "Đã thanh toán" && row.ConNo > 0;
        _cancelInvoice.Enabled = canModify && row!.DaThanhToan <= 0m;
        _pay.Enabled = canModify && row!.ConNo > 0;
    }

    private async Task LoadInitialAndInvoicesAsync()
    {
        if (_busy) return;
        SetBusy(true);
        try
        {
            _rooms = await UtilityService.GetRoomsAsync();
            if (IsDisposed || Disposing) return;

            var prevRoom = SelectedRoomCode();
            _updatingFilters = true;
            try
            {
                _roomFilter.Items.Clear();
                _roomFilter.Items.Add("Tất cả phòng");
                foreach (var r in _rooms) _roomFilter.Items.Add(r.MaPhong);
                _roomFilter.SelectedIndex = prevRoom is not null && _roomFilter.Items.Contains(prevRoom)
                    ? _roomFilter.Items.IndexOf(prevRoom)
                    : 0;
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
                ShowError(ex, "Không tải được danh sách phòng.");
                SetBusy(false);
                return;
            }
        }

        await LoadInvoicesCoreAsync();
        if (!IsDisposed && !Disposing) SetBusy(false);
    }

    private async Task LoadInvoicesAsync()
    {
        if (_busy) return;
        SetBusy(true);
        try
        {
            await LoadInvoicesCoreAsync();
        }
        finally
        {
            if (!IsDisposed && !Disposing) SetBusy(false);
        }
    }

    private async Task LoadInvoicesCoreAsync()
    {
        try
        {
            var prevSelectedId = SelectedInvoice()?.MaHoaDon;
            _loadedInvoices = await InvoiceService.ListAsync(
                SelectedMonth(),
                SelectedYear(),
                SelectedRoomCode(),
                SelectedStatus(),
                null);

            if (IsDisposed || Disposing) return;

            ApplyKeywordFilter(prevSelectedId);
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing)
                ShowError(ex, "Không tải được danh sách hóa đơn.");
        }
    }

    private void ApplyKeywordFilter(string? preserveInvoiceId = null)
    {
        var key = _search.Text.Trim();
        var filtered = key.Length == 0
            ? _loadedInvoices
            : _loadedInvoices.Where(x =>
                x.MaHoaDon.Contains(key, StringComparison.OrdinalIgnoreCase) ||
                x.MaSv.Contains(key, StringComparison.OrdinalIgnoreCase) ||
                x.TenSinhVien.Contains(key, StringComparison.OrdinalIgnoreCase) ||
                x.MaPhong.Contains(key, StringComparison.OrdinalIgnoreCase)).ToList();

        var gridRows = filtered.Select(x => new InvoiceGridRow(
            x.MaHoaDon,
            x.MaSv,
            x.TenSinhVien,
            x.MaPhong,
            $"{x.Thang:D2}/{x.Nam}",
            x.TongTien,
            x.DaThanhToan,
            x.ConNo,
            x.HanThanhToan,
            x.TrangThai,
            x.NgayLap,
            x.GhiChu)).ToList();

        _gridInvoices.DataSource = gridRows;
        _statusLabel.Text = $"{gridRows.Count:N0} hóa đơn";

        if (!string.IsNullOrEmpty(preserveInvoiceId))
        {
            foreach (DataGridViewRow row in _gridInvoices.Rows)
            {
                if (row.DataBoundItem is InvoiceGridRow item && item.MaHoaDon == preserveInvoiceId)
                {
                    row.Selected = true;
                    _gridInvoices.CurrentCell = row.Cells[0];
                    break;
                }
            }
        }

        if (_gridInvoices.Rows.Count == 0)
        {
            _gridDetails.DataSource = null;
            _detailSummary.Text = "Chưa có hóa đơn được chọn.";
        }
        UpdateActionButtons();
    }

    private async Task LoadSelectedDetailAsync()
    {
        var row = SelectedInvoice();
        if (row is null)
        {
            _gridDetails.DataSource = null;
            _detailSummary.Text = "Chưa có hóa đơn được chọn.";
            return;
        }

        var version = ++_detailVersion;
        try
        {
            var detail = await InvoiceService.GetDetailAsync(row.MaHoaDon);
            if (IsDisposed || Disposing || version != _detailVersion) return;

            var inv = detail.Invoice;
            _detailSummary.Text =
                $"Mã HĐ: {inv.MaHoaDon}  |  Tổng tiền: {inv.TongTien:N0} đ  |  Đã thu: {inv.DaThanhToan:N0} đ  |  Còn nợ: {inv.ConNo:N0} đ  |  Trạng thái: {inv.TrangThai}";
            _gridDetails.DataSource = detail.Items;
        }
        catch
        {
            if (!IsDisposed && !Disposing && version == _detailVersion)
            {
                _gridDetails.DataSource = null;
                _detailSummary.Text = "Không tải được chi tiết hóa đơn.";
            }
        }
    }

    private async Task GenerateSingleRoomAsync()
    {
        if (_busy) return;
        if (_rooms.Count == 0)
        {
            MessageBox.Show(this, "Chưa có phòng nào trong hệ thống.", "Lập hóa đơn", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new GenerateInvoiceDialog(
            _rooms,
            SelectedRoomCode(),
            SelectedMonth() ?? DateTime.Today.Month,
            SelectedYear() ?? DateTime.Today.Year,
            bulkMode: false);

        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        SetBusy(true);
        try
        {
            var result = await InvoiceService.GenerateForRoomAsync(
                dialog.SelectedRoomId!,
                dialog.Month,
                dialog.Year,
                dialog.DueDate,
                dialog.RecalculateUnpaid);

            if (IsDisposed || Disposing) return;
            await LoadInvoicesCoreAsync();
            ShowGenerationSummary("Lập hóa đơn theo phòng", result);
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing) ShowError(ex, "Không lập được hóa đơn cho phòng.");
        }
        finally
        {
            if (!IsDisposed && !Disposing) SetBusy(false);
        }
    }

    private async Task GenerateBulkAsync()
    {
        if (_busy) return;
        using var dialog = new GenerateInvoiceDialog(
            _rooms,
            null,
            SelectedMonth() ?? DateTime.Today.Month,
            SelectedYear() ?? DateTime.Today.Year,
            bulkMode: true);

        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        SetBusy(true);
        _progress.Visible = true;
        _progress.Value = 0;

        var progress = new Progress<InvoiceGenerationProgress>(p =>
        {
            if (IsDisposed || Disposing) return;
            _progress.Maximum = Math.Max(1, p.TotalRooms);
            _progress.Value = Math.Clamp(p.CurrentRoom, 0, _progress.Maximum);
            _statusLabel.Text = $"Đang lập phòng {p.RoomId} ({p.CurrentRoom}/{p.TotalRooms})...";
        });

        try
        {
            var result = await InvoiceService.GenerateBulkAsync(
                dialog.Month,
                dialog.Year,
                dialog.DueDate,
                dialog.RecalculateUnpaid,
                progress);

            if (IsDisposed || Disposing) return;
            await LoadInvoicesCoreAsync();
            ShowGenerationSummary($"Lập hóa đơn hàng loạt {dialog.Month:D2}/{dialog.Year}", result);
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing) ShowError(ex, "Không hoàn tất lập hóa đơn hàng loạt.");
        }
        finally
        {
            if (!IsDisposed && !Disposing)
            {
                _progress.Visible = false;
                SetBusy(false);
            }
        }
    }

    private void ShowGenerationSummary(string title, InvoiceGenerationSummary result)
    {
        var lines = new List<string>
        {
            $"Số phòng đã xử lý: {result.RoomsProcessed}",
            $"Hóa đơn tạo mới: {result.InvoicesCreated}",
            $"Hóa đơn cập nhật lại: {result.InvoicesUpdated}",
            $"Bỏ qua (đã có thanh toán): {result.InvoicesSkippedPaid}",
            $"Bỏ qua (đã lập trước đó): {result.InvoicesSkippedExisting}"
        };

        if (result.Messages.Count > 0)
        {
            lines.Add("");
            lines.Add("Ghi chú:");
            lines.AddRange(result.Messages.Take(10));
            if (result.Messages.Count > 10)
                lines.Add($"... và {result.Messages.Count - 10} thông báo khác.");
        }

        MessageBox.Show(this, string.Join(Environment.NewLine, lines), title, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task AddExtraChargeAsync()
    {
        var row = SelectedInvoice();
        if (_busy || row is null) return;

        List<PriceRow> options;
        SetBusy(true);
        try
        {
            options = await InvoiceService.GetExtraChargeOptionsAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing) ShowError(ex, "Không tải được danh sách dịch vụ phụ phí.");
            SetBusy(false);
            return;
        }
        SetBusy(false);

        if (options.Count == 0)
        {
            MessageBox.Show(this, "Chưa có dịch vụ nào đang áp dụng trong Bảng giá.", "Thêm phụ phí", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new ExtraChargeDialog(row.MaHoaDon, options);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.SelectedPrice is null) return;

        SetBusy(true);
        try
        {
            await InvoiceService.AddExtraChargeAsync(
                row.MaHoaDon,
                dialog.SelectedPrice.MaBangGia,
                dialog.Quantity,
                dialog.Note);

            if (IsDisposed || Disposing) return;
            await LoadInvoicesCoreAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing) ShowError(ex, "Không thêm được khoản phụ phí.");
        }
        finally
        {
            if (!IsDisposed && !Disposing) SetBusy(false);
        }
    }

    private async Task CancelInvoiceAsync()
    {
        var row = SelectedInvoice();
        if (_busy || row is null) return;

        using var dialog = new CancelInvoiceDialog(row.MaHoaDon);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        SetBusy(true);
        try
        {
            await InvoiceService.CancelInvoiceAsync(row.MaHoaDon, dialog.Reason);
            if (IsDisposed || Disposing) return;
            await LoadInvoicesCoreAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing) ShowError(ex, "Không hủy được hóa đơn.");
        }
        finally
        {
            if (!IsDisposed && !Disposing) SetBusy(false);
        }
    }

    private async Task OpenPaymentDialogAsync()
    {
        var row = SelectedInvoice();
        if (_busy || row is null) return;

        using var dialog = new FrmThanhToan(_connectionString, _session, row.MaHoaDon);
        dialog.ShowDialog(this);
        if (dialog.PaymentRecorded && !IsDisposed && !Disposing)
            await LoadInvoicesAsync();
    }

    private int? SelectedMonth() => _monthFilter.SelectedIndex > 0 ? _monthFilter.SelectedIndex : null;
    private int? SelectedYear() => _yearFilter.SelectedIndex > 0 && int.TryParse(_yearFilter.SelectedItem?.ToString(), out var y) ? y : null;
    private string? SelectedRoomCode() => _roomFilter.SelectedIndex > 0 ? _roomFilter.SelectedItem?.ToString() : null;
    private string? SelectedStatus() => _statusFilter.SelectedIndex > 0 ? _statusFilter.SelectedItem?.ToString() : null;

    private void SetBusy(bool busy)
    {
        _busy = busy;
        _monthFilter.Enabled = _yearFilter.Enabled = _roomFilter.Enabled = _statusFilter.Enabled = !busy;
        _search.Enabled = _find.Enabled = _refresh.Enabled = _close.Enabled = !busy;
        _generateRoom.Enabled = _generateBulk.Enabled = !busy;
        UpdateActionButtons();
        UseWaitCursor = busy;
    }

    private void ShowError(Exception ex, string fallback)
    {
        var message = ex is InvalidOperationException or UnauthorizedAccessException ? ex.Message : fallback;
        MessageBox.Show(this, message, "Hóa đơn", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}

internal sealed class GenerateInvoiceDialog : Form
{
    private readonly ComboBox _room = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown _month = new() { Minimum = 1, Maximum = 12 };
    private readonly NumericUpDown _year = new() { Minimum = 2020, Maximum = 2100 };
    private readonly DateTimePicker _dueDate = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy" };
    private readonly CheckBox _recalculate = new() { Text = "Tính lại hóa đơn chưa có giao dịch thanh toán", AutoSize = true };

    public string? SelectedRoomId => _room.Enabled ? _room.SelectedItem?.ToString() : null;
    public int Month => (int)_month.Value;
    public int Year => (int)_year.Value;
    public DateOnly DueDate => DateOnly.FromDateTime(_dueDate.Value);
    public bool RecalculateUnpaid => _recalculate.Checked;

    public GenerateInvoiceDialog(
        IReadOnlyList<RoomOption> rooms,
        string? defaultRoom,
        int defaultMonth,
        int defaultYear,
        bool bulkMode)
    {
        Text = bulkMode ? "Lập hóa đơn hàng loạt toàn KTX" : "Lập hóa đơn cho phòng";
        StandardDialogStyle.ApplyDialogBase(this);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(500, bulkMode ? 290 : 340);

        foreach (var r in rooms) _room.Items.Add(r.MaPhong);
        if (!string.IsNullOrEmpty(defaultRoom) && _room.Items.Contains(defaultRoom))
            _room.SelectedItem = defaultRoom;
        else if (_room.Items.Count > 0)
            _room.SelectedIndex = 0;

        _month.Value = Math.Clamp(defaultMonth, 1, 12);
        _year.Value = Math.Clamp(defaultYear, 2020, 2100);
        _dueDate.Value = DateTime.Today.AddDays(10);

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
            RowCount = bulkMode ? 4 : 5
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, StandardPageStyle.Px(140, dpi)));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var rowIndex = 0;
        if (!bulkMode)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            AddRow(layout, "Phòng", _room, rowIndex++);
        }
        else
        {
            _room.Enabled = false;
        }

        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        AddRow(layout, "Tháng", _month, rowIndex++);
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        AddRow(layout, "Năm", _year, rowIndex++);
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        AddRow(layout, "Hạn thanh toán", _dueDate, rowIndex++);
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _recalculate.Margin = new Padding(0, 6, 0, 4);
        layout.Controls.Add(_recalculate, 0, rowIndex);
        layout.SetColumnSpan(_recalculate, 2);

        var ok = new Button { Text = bulkMode ? "Bắt đầu lập" : "Lập hóa đơn", DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Hủy", DialogResult = DialogResult.Cancel };
        StandardDialogStyle.StylePrimaryButton(ok, dpi);
        StandardDialogStyle.StyleSecondaryButton(cancel, dpi);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill };
        StandardDialogStyle.StyleActionBar(buttons, dpi);
        StandardDialogStyle.AddActionButtons(buttons, dpi, cancel, ok);
        root.Controls.Add(layout, 0, 0);
        root.Controls.Add(buttons, 0, 1);

        Controls.Add(root);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    private static void AddRow(TableLayoutPanel layout, string label, Control control, int row)
    {
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        control.Dock = DockStyle.Fill;
        layout.Controls.Add(control, 1, row);
    }
}

internal sealed class ExtraChargeDialog : Form
{
    private readonly ComboBox _service = new() { DropDownStyle = ComboBoxStyle.DropDownList, FormattingEnabled = true };
    private readonly NumericUpDown _quantity = new() { Minimum = 1, Maximum = 10000, DecimalPlaces = 2, Value = 1 };
    private readonly TextBox _note = new() { MaxLength = 200 };
    private readonly Label _preview = new() { AutoSize = true, Font = StandardPageStyle.CreateHeaderFont() };
    private readonly ErrorProvider _errors = new();

    public PriceRow? SelectedPrice => _service.SelectedItem as PriceRow;
    public decimal Quantity => _quantity.Value;
    public string? Note => string.IsNullOrWhiteSpace(_note.Text) ? null : _note.Text.Trim();

    public ExtraChargeDialog(string invoiceId, List<PriceRow> options)
    {
        Text = $"Thêm phụ phí - {invoiceId}";
        StandardDialogStyle.ApplyDialogBase(this);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(520, 320);
        _errors.BlinkStyle = ErrorBlinkStyle.NeverBlink;

        _service.Format += (_, e) =>
        {
            if (e.ListItem is PriceRow p)
                e.Value = $"{p.TenDichVu} ({p.DonGia:N0} đ / {p.DonViTinh})";
        };
        foreach (var item in options) _service.Items.Add(item);
        if (_service.Items.Count > 0) _service.SelectedIndex = 0;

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
            RowCount = 4
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, StandardPageStyle.Px(125, dpi)));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        for (var i = 0; i < 4; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        AddRow(layout, "Dịch vụ", _service, 0);
        AddRow(layout, "Số lượng", _quantity, 1);
        AddRow(layout, "Thành tiền", _preview, 2);
        AddRow(layout, "Ghi chú", _note, 3);

        var ok = new Button { Text = "Thêm vào hóa đơn" };
        var cancel = new Button { Text = "Hủy", DialogResult = DialogResult.Cancel };
        StandardDialogStyle.StylePrimaryButton(ok, dpi);
        StandardDialogStyle.StyleSecondaryButton(cancel, dpi);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill };
        StandardDialogStyle.StyleActionBar(buttons, dpi);
        StandardDialogStyle.AddActionButtons(buttons, dpi, cancel, ok);
        root.Controls.Add(layout, 0, 0);
        root.Controls.Add(buttons, 0, 1);
        Controls.Add(root);

        _service.SelectedIndexChanged += (_, _) => UpdatePreview();
        _quantity.ValueChanged += (_, _) => UpdatePreview();
        ok.Click += (_, _) =>
        {
            _errors.Clear();
            if (SelectedPrice is null)
            {
                _errors.SetError(_service, "Vui lòng chọn dịch vụ.");
                return;
            }
            if (_quantity.Value <= 0)
            {
                _errors.SetError(_quantity, "Số lượng phải lớn hơn 0.");
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        };

        AcceptButton = ok;
        CancelButton = cancel;
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        if (SelectedPrice is null) return;
        var total = Math.Round(_quantity.Value * SelectedPrice.DonGia, 0, MidpointRounding.AwayFromZero);
        _preview.Text = $"{total:N0} đ";
    }

    private static void AddRow(TableLayoutPanel layout, string label, Control control, int row)
    {
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        control.Dock = DockStyle.Fill;
        layout.Controls.Add(control, 1, row);
    }
}

internal sealed class CancelInvoiceDialog : Form
{
    private readonly TextBox _reason = new() { Multiline = true, MaxLength = 200, Dock = DockStyle.Fill };
    private readonly ErrorProvider _errors = new();

    public string Reason => _reason.Text.Trim();

    public CancelInvoiceDialog(string invoiceId)
    {
        Text = $"Hủy hóa đơn {invoiceId}";
        StandardDialogStyle.ApplyDialogBase(this);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(480, 260);
        _errors.BlinkStyle = ErrorBlinkStyle.NeverBlink;

        var dpi = DeviceDpi;
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = StandardPageStyle.PageBack,
            Padding = new Padding(StandardPageStyle.Px(18, dpi)),
            ColumnCount = 1,
            RowCount = 3
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        layout.Controls.Add(new Label
        {
            Text = "Nhập lý do hủy hóa đơn (bắt buộc):",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, StandardPageStyle.Px(6, dpi))
        }, 0, 0);
        layout.Controls.Add(_reason, 0, 1);

        var ok = new Button { Text = "Xác nhận hủy" };
        var cancel = new Button { Text = "Quay lại", DialogResult = DialogResult.Cancel };
        StandardDialogStyle.StyleDangerButton(ok, dpi);
        StandardDialogStyle.StyleSecondaryButton(cancel, dpi);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill };
        StandardDialogStyle.StyleActionBar(buttons, dpi);
        StandardDialogStyle.AddActionButtons(buttons, dpi, cancel, ok);
        layout.Controls.Add(buttons, 0, 2);

        Controls.Add(layout);
        ok.Click += (_, _) =>
        {
            _errors.Clear();
            if (string.IsNullOrWhiteSpace(_reason.Text))
            {
                _errors.SetError(_reason, "Vui lòng nhập lý do hủy.");
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        };

        AcceptButton = ok;
        CancelButton = cancel;
    }
}
