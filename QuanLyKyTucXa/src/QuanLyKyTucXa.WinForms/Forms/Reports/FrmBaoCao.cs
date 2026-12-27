using System.Drawing.Printing;
using Serilog;
using QuanLyKyTucXa.WinForms.Helpers;
using QuanLyKyTucXa.Infrastructure.AdoNet;
using QuanLyKyTucXa.Infrastructure.Data.Context;
using QuanLyKyTucXa.Infrastructure.Security;
using QuanLyKyTucXa.Infrastructure.Services;

namespace QuanLyKyTucXa.WinForms.Forms.Reports;

/// <summary>
/// Màn hình Báo cáo tổng hợp, xuất Excel bất đồng bộ (ClosedXML + ProgressBar) và in ấn hóa đơn/báo cáo (PrintPreviewDialog).
/// </summary>
public sealed class FrmBaoCao : Form
{
    private const string ReportDebt = "Công nợ & Hóa đơn";
    private const string ReportOverdueAdo = "Hóa đơn quá hạn";
    private const string ReportRoomStatus = "Tình trạng phòng & Lấp đầy";
    private const string ReportIncidents = "Sự cố & Chi phí sửa chữa";
    private const string ReportUtilities = "Tiêu thụ điện nước";

    private readonly string _connectionString;
    private readonly AuthSession? _session;
    private bool _loading;
    private bool _exporting;

    private TableLayoutPanel _root = null!;
    private Label _lblTitle = null!;
    private GroupBox _grpFilters = null!;
    private FlowLayoutPanel _flpFilters = null!;
    private Panel _pnlBottom = null!;

    private readonly ComboBox _cboReportType = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _cboTower = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _cboMonth = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _cboYear = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtKeyword = new() { PlaceholderText = "Mã, tên, phòng..." };
    private readonly Button _btnXem = new() { Text = "Xem", Tag = "primary" };

    private readonly DataGridView _dgvBaoCao = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        MultiSelect = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
    };

    private readonly ProgressBar _progressExport = new()
    {
        Height = 20,
        Minimum = 0,
        Maximum = 100,
        Visible = false,
        Style = ProgressBarStyle.Continuous
    };
    private readonly Label _lblSummary = new() { AutoSize = true, Tag = "muted" };
    private readonly Button _btnMoDashboard = new() { Text = "Xem Dashboard" };
    private readonly Button _btnInHoaDon = new() { Text = "In hóa đơn", Tag = "primary" };
    private readonly Button _btnInBaoCao = new() { Text = "In báo cáo" };
    private readonly Button _btnXuatExcel = new() { Text = "Xuất Excel" };
    private readonly Button _btnDong = new() { Text = "Đóng" };

    public event EventHandler? ReturnHomeRequested;
    public event EventHandler? OpenDashboardRequested;

    private ThongKeService Service => new(() => AppDbContextFactory.Create(_connectionString), _connectionString, _session);

    public FrmBaoCao(string connectionString, AuthSession? session = null)
    {
        _connectionString = connectionString;
        _session = session;
        Text = "Báo cáo & In ấn";
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        BuildUi();
        StandardPageStyle.StylePageForm(this);
        StandardPageStyle.StyleGrid(_dgvBaoCao, DeviceDpi);
        _lblTitle.Font = StandardPageStyle.CreateTitleFont();
        _lblTitle.ForeColor = StandardPageStyle.TitleColor;
        _lblSummary.Font = StandardPageStyle.CreateBodyFont();
        _lblSummary.ForeColor = StandardPageStyle.MutedColor;
        StandardPageStyle.StylePrimaryButton(_btnXem, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_btnMoDashboard, DeviceDpi);
        StandardPageStyle.StylePrimaryButton(_btnInHoaDon, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_btnInBaoCao, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_btnXuatExcel, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_btnDong, DeviceDpi);
        Load += async (_, _) => await InitializeAndLoadAsync();
    }

    public Task RefreshViewAsync() => LoadReportAsync();

    protected override void OnLoad(EventArgs e)
    {
        ApplyLayoutScale();
        base.OnLoad(e);
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        if (_root is not null) ApplyLayoutScale();
    }

    private void BuildUi()
    {
        _root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4
        };
        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88F));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _lblTitle = new Label
        {
            Text = "Báo cáo & In ấn",
            UseMnemonic = false,
            Dock = DockStyle.Fill,
            Tag = "title",
            TextAlign = ContentAlignment.MiddleLeft
        };
        _btnMoDashboard.Click += (_, _) => OpenDashboardRequested?.Invoke(this, EventArgs.Empty);

        header.Controls.Add(_lblTitle, 0, 0);
        header.Controls.Add(_btnMoDashboard, 1, 0);
        _root.Controls.Add(header, 0, 0);

        _grpFilters = new GroupBox { Text = "Bộ lọc báo cáo", Dock = DockStyle.Fill };
        _flpFilters = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };

        _cboReportType.Items.AddRange([
            ReportDebt,
            ReportOverdueAdo,
            ReportRoomStatus,
            ReportIncidents,
            ReportUtilities
        ]);
        _cboReportType.SelectedIndex = 0;

        _cboMonth.Items.Add("Tất cả");
        for (var m = 1; m <= 12; m++)
            _cboMonth.Items.Add(m);
        _cboMonth.SelectedIndex = 0;

        _cboReportType.SelectedIndexChanged += async (_, _) =>
        {
            UpdateFilterAndButtonStates();
            if (!_loading) await LoadReportAsync();
        };
        _cboTower.SelectedIndexChanged += async (_, _) =>
        {
            if (!_loading) await LoadReportAsync();
        };
        _cboMonth.SelectedIndexChanged += async (_, _) =>
        {
            if (!_loading) await LoadReportAsync();
        };
        _cboYear.SelectedIndexChanged += async (_, _) =>
        {
            if (!_loading) await LoadReportAsync();
        };
        _txtKeyword.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await LoadReportAsync();
        };

        _btnXem.Click += async (_, _) => await LoadReportAsync();

        _flpFilters.Controls.AddRange([
            MakeFilterLabel("Loại:"), _cboReportType,
            MakeFilterLabel("Tòa:"), _cboTower,
            MakeFilterLabel("Tháng:"), _cboMonth,
            MakeFilterLabel("Năm:"), _cboYear,
            MakeFilterLabel("Từ khóa:"), _txtKeyword,
            _btnXem
        ]);
        _grpFilters.Controls.Add(_flpFilters);
        _root.Controls.Add(_grpFilters, 0, 1);

        _dgvBaoCao.SelectionChanged += (_, _) => UpdatePrintInvoiceButtonState();
        _dgvBaoCao.CellFormatting += FormatReportCells;
        _root.Controls.Add(_dgvBaoCao, 0, 2);

        _pnlBottom = new Panel { Dock = DockStyle.Fill };
        var leftStatus = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            WrapContents = false
        };
        leftStatus.Controls.Add(_lblSummary);
        leftStatus.Controls.Add(_progressExport);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };

        _btnInHoaDon.Click += async (_, _) => await PrintSelectedInvoiceAsync();
        _btnInBaoCao.Click += PrintCurrentReport_Click;
        _btnXuatExcel.Click += async (_, _) => await ExportExcelAsync();
        _btnDong.Click += (_, _) => ReturnHomeRequested?.Invoke(this, EventArgs.Empty);

        actions.Controls.AddRange([_btnInHoaDon, _btnInBaoCao, _btnXuatExcel, _btnDong]);
        _pnlBottom.Controls.Add(leftStatus);
        _pnlBottom.Controls.Add(actions);
        _root.Controls.Add(_pnlBottom, 0, 3);

        Controls.Add(_root);
        UpdateFilterAndButtonStates();
    }

    private void ApplyLayoutScale()
    {
        int Px(int value) => (int)Math.Round(value * DeviceDpi / 96.0);
        Padding Space(int l, int t, int r, int b) => new(Px(l), Px(t), Px(r), Px(b));

        _root.SuspendLayout();
        try
        {
            _root.Padding = Space(20, 12, 20, 12);
            _root.RowStyles[0].Height = Px(52);
            _root.RowStyles[1].Height = Px(88);
            _root.RowStyles[3].Height = Px(54);

            _btnMoDashboard.Size = new Size(Px(132), Px(32));
            _btnMoDashboard.Margin = Space(0, 6, 0, 0);

            _grpFilters.Margin = Space(0, 0, 0, 12);
            _grpFilters.Padding = Space(12, 6, 12, 8);
            _flpFilters.Padding = Space(0, 4, 0, 0);

            _cboReportType.Width = Px(185);
            _cboTower.Width = Px(140);
            _cboMonth.Width = Px(74);
            _cboYear.Width = Px(76);
            _txtKeyword.Width = Px(150);
            _cboReportType.Margin = _cboTower.Margin = _cboMonth.Margin = _cboYear.Margin = _txtKeyword.Margin = Space(0, 3, 10, 0);

            _btnXem.Size = new Size(Px(76), Px(32));
            _btnXem.Margin = Padding.Empty;

            _pnlBottom.Padding = Space(0, 10, 0, 0);
            _lblSummary.Margin = Space(0, 8, 12, 0);
            _progressExport.Size = new Size(Px(140), Px(18));
            _progressExport.Margin = Space(0, 8, 0, 0);

            _btnInHoaDon.Size = new Size(Px(112), Px(34));
            _btnInBaoCao.Size = new Size(Px(106), Px(34));
            _btnXuatExcel.Size = new Size(Px(98), Px(34));
            _btnDong.Size = new Size(Px(82), Px(34));
            _btnInHoaDon.Margin = _btnInBaoCao.Margin = _btnXuatExcel.Margin = Space(0, 0, 8, 0);
            _btnDong.Margin = Padding.Empty;
        }
        finally
        {
            _root.ResumeLayout(true);
        }
    }

    private static Label MakeFilterLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Margin = new Padding(0, 7, 5, 0)
    };

    private async Task InitializeAndLoadAsync()
    {
        _loading = true;
        try
        {
            var towers = await Service.GetTowersAsync();
            _cboTower.DisplayMember = nameof(ReportTowerOption.Display);
            _cboTower.ValueMember = nameof(ReportTowerOption.MaToa);
            _cboTower.DataSource = towers;

            var years = await Service.GetAvailableYearsAsync();
            _cboYear.Items.Clear();
            _cboYear.Items.Add("Tất cả");
            foreach (var y in years)
                _cboYear.Items.Add(y);
            _cboYear.SelectedIndex = 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, ex.Message, "Báo cáo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _loading = false;
        }

        await LoadReportAsync();
    }

    private void UpdateFilterAndButtonStates()
    {
        var isRoomReport = _cboReportType.Text == ReportRoomStatus;
        _cboMonth.Enabled = !isRoomReport;
        _cboYear.Enabled = !isRoomReport;
        UpdatePrintInvoiceButtonState();
    }

    private void UpdatePrintInvoiceButtonState()
    {
        var isInvoiceReport = _cboReportType.Text is ReportDebt or ReportOverdueAdo;
        _btnInHoaDon.Visible = isInvoiceReport;
        _btnInHoaDon.Enabled = isInvoiceReport && SelectedInvoiceId() is not null;
    }

    private string? SelectedInvoiceId()
    {
        return _dgvBaoCao.CurrentRow?.DataBoundItem switch
        {
            InvoiceDebtReportRow debt => debt.MaHoaDon,
            OverdueInvoiceRow overdue => overdue.MaHoaDon,
            _ => null
        };
    }

    private async Task LoadReportAsync()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            int? month = _cboMonth.SelectedItem is int m ? m : null;
            int? year = _cboYear.SelectedItem is int y ? y : null;
            var maToa = Convert.ToString(_cboTower.SelectedValue);
            var keyword = _txtKeyword.Text;

            switch (_cboReportType.Text)
            {
                case ReportDebt:
                {
                    var rows = await Service.GetInvoiceDebtReportAsync(month, year, maToa, keyword);
                    _dgvBaoCao.DataSource = rows;
                    ConfigureDebtColumns();
                    _lblSummary.Text = $"{rows.Count:N0} hóa đơn  •  Tổng tiền: {rows.Sum(x => x.TongTien):N0} đ  •  Còn nợ: {rows.Sum(x => x.ConNo):N0} đ";
                    break;
                }
                case ReportOverdueAdo:
                {
                    var rows = await Service.GetOverdueInvoicesAdoAsync(month, year, maToa, keyword);
                    _dgvBaoCao.DataSource = rows;
                    ConfigureOverdueColumns();
                    _lblSummary.Text = $"{rows.Count:N0} hóa đơn quá hạn  •  Tổng còn nợ: {rows.Sum(x => x.ConNo):N0} đ";
                    break;
                }
                case ReportRoomStatus:
                {
                    var rows = await Service.GetRoomStatusReportAsync(maToa, keyword);
                    _dgvBaoCao.DataSource = rows;
                    ConfigureRoomColumns();
                    var totalCap = rows.Sum(x => x.SoChoToiDa);
                    var occupied = rows.Sum(x => x.SoNguoiHienTai);
                    var rate = totalCap > 0 ? Math.Round(occupied * 100m / totalCap, 2) : 0m;
                    _lblSummary.Text = $"{rows.Count:N0} phòng  •  Đang ở: {occupied}/{totalCap} chỗ ({rate:0.##}%)";
                    break;
                }
                case ReportIncidents:
                {
                    var rows = await Service.GetIncidentCostReportAsync(month, year, maToa, keyword);
                    _dgvBaoCao.DataSource = rows;
                    ConfigureIncidentColumns();
                    _lblSummary.Text = $"{rows.Count:N0} sự cố  •  Tổng chi phí sửa: {rows.Where(x => x.TrangThai != "Hủy").Sum(x => x.ChiPhiSuaChua):N0} đ";
                    break;
                }
                case ReportUtilities:
                {
                    var rows = await Service.GetUtilityReportAsync(month, year, maToa, keyword);
                    _dgvBaoCao.DataSource = rows;
                    ConfigureUtilityColumns();
                    _lblSummary.Text = $"{rows.Count:N0} kỳ chốt  •  Tổng điện: {rows.Sum(x => x.SoDienTieuThu):N0} kWh  •  Tổng nước: {rows.Sum(x => x.SoNuocTieuThu):N0} m³";
                    break;
                }
            }

            UpdatePrintInvoiceButtonState();
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, ex.Message, "Báo cáo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Không tải được báo cáo: " + ex.Message, "Báo cáo", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _loading = false;
        }
    }

    private void ConfigureDebtColumns()
    {
        SetCol("MaHoaDon", "Mã hóa đơn", 120);
        SetCol("MaSv", "Mã SV", 85);
        SetCol("TenSinhVien", "Sinh viên", 140);
        HideCol("SoDienThoai");
        SetCol("MaPhong", "Phòng", 75);
        HideCol("MaToa");
        SetCol("Thang", "Tháng", 55, alignment: DataGridViewContentAlignment.MiddleCenter);
        SetCol("Nam", "Năm", 60, alignment: DataGridViewContentAlignment.MiddleCenter);
        SetCol("TongTien", "Tổng tiền", 100, "N0", DataGridViewContentAlignment.MiddleRight);
        SetCol("DaThanhToan", "Đã trả", 100, "N0", DataGridViewContentAlignment.MiddleRight);
        SetCol("ConNo", "Còn nợ", 100, "N0", DataGridViewContentAlignment.MiddleRight);
        SetCol("HanThanhToan", "Hạn TT", 95, "dd/MM/yyyy");
        SetCol("TrangThai", "Trạng thái", 115);
    }

    private void ConfigureOverdueColumns()
    {
        SetCol("MaHoaDon", "Mã hóa đơn", 125);
        HideCol("MaHopDong");
        SetCol("MaSv", "Mã SV", 85);
        SetCol("TenSinhVien", "Sinh viên", 140);
        SetCol("SoDienThoai", "SĐT", 95);
        SetCol("MaPhong", "Phòng", 75);
        HideCol("TenPhong");
        HideCol("TenToa");
        SetCol("Thang", "Tháng", 55, alignment: DataGridViewContentAlignment.MiddleCenter);
        SetCol("Nam", "Năm", 55, alignment: DataGridViewContentAlignment.MiddleCenter);
        SetCol("TongTien", "Tổng tiền", 95, "N0", DataGridViewContentAlignment.MiddleRight);
        SetCol("DaThanhToan", "Đã trả", 90, "N0", DataGridViewContentAlignment.MiddleRight);
        SetCol("ConNo", "Còn nợ", 95, "N0", DataGridViewContentAlignment.MiddleRight);
        SetCol("HanThanhToan", "Hạn TT", 95, "dd/MM/yyyy");
        SetCol("TrangThai", "Trạng thái", 105);
    }

    private void ConfigureRoomColumns()
    {
        HideCol("MaToa");
        SetCol("TenToa", "Tòa nhà", 110);
        SetCol("MaPhong", "Mã phòng", 85);
        SetCol("TenPhong", "Tên phòng", 105);
        SetCol("Tang", "Tầng", 55, alignment: DataGridViewContentAlignment.MiddleCenter);
        SetCol("LoaiPhong", "Loại", 80);
        SetCol("SoChoToiDa", "Sức chứa", 75, alignment: DataGridViewContentAlignment.MiddleRight);
        SetCol("SoNguoiHienTai", "Đang ở", 75, alignment: DataGridViewContentAlignment.MiddleRight);
        SetCol("SoChoTrong", "Còn trống", 75, alignment: DataGridViewContentAlignment.MiddleRight);
        SetCol("GiaPhong", "Giá phòng", 100, "N0", DataGridViewContentAlignment.MiddleRight);
        SetCol("TyLeLapDay", "Lấp đầy (%)", 85, "0.##", DataGridViewContentAlignment.MiddleRight);
        SetCol("TrangThai", "Trạng thái", 105);
    }

    private void ConfigureIncidentColumns()
    {
        SetCol("MaSuCo", "Mã", 50);
        SetCol("MaPhong", "Phòng", 75);
        HideCol("TenToa");
        HideCol("MaSv");
        SetCol("TenSinhVien", "Sinh viên báo", 130);
        SetCol("TieuDe", "Tiêu đề", 200);
        SetCol("MucDoUuTien", "Ưu tiên", 85);
        SetCol("NgayBao", "Ngày báo", 115, "dd/MM/yyyy HH:mm");
        HideCol("NgayXuLy");
        SetCol("TrangThai", "Trạng thái", 105);
        SetCol("NguoiXuLy", "Người xử lý", 115);
        SetCol("ChiPhiSuaChua", "Chi phí sửa", 105, "N0", DataGridViewContentAlignment.MiddleRight);
    }

    private void ConfigureUtilityColumns()
    {
        SetCol("MaPhong", "Phòng", 80);
        HideCol("TenPhong");
        SetCol("MaToa", "Tòa", 60);
        SetCol("Thang", "Tháng", 55, alignment: DataGridViewContentAlignment.MiddleCenter);
        SetCol("Nam", "Năm", 60, alignment: DataGridViewContentAlignment.MiddleCenter);
        SetCol("ChiSoDienDau", "Điện đầu", 80, "N0", DataGridViewContentAlignment.MiddleRight);
        SetCol("ChiSoDienCuoi", "Điện cuối", 80, "N0", DataGridViewContentAlignment.MiddleRight);
        SetCol("SoDienTieuThu", "Điện dùng", 85, "N0", DataGridViewContentAlignment.MiddleRight);
        SetCol("ChiSoNuocDau", "Nước đầu", 80, "N0", DataGridViewContentAlignment.MiddleRight);
        SetCol("ChiSoNuocCuoi", "Nước cuối", 80, "N0", DataGridViewContentAlignment.MiddleRight);
        SetCol("SoNuocTieuThu", "Nước dùng", 85, "N0", DataGridViewContentAlignment.MiddleRight);
        SetCol("NgayGhi", "Ngày ghi", 95, "dd/MM/yyyy");
        SetCol("NguoiGhi", "Người ghi", 120);
    }

    private void HideCol(string name)
    {
        if (_dgvBaoCao.Columns[name] is { } col) col.Visible = false;
    }

    private void SetCol(
        string name,
        string header,
        float fillWeight,
        string? format = null,
        DataGridViewContentAlignment alignment = DataGridViewContentAlignment.MiddleLeft)
    {
        if (_dgvBaoCao.Columns[name] is not { } col) return;
        col.Visible = true;
        col.HeaderText = header;
        col.FillWeight = fillWeight;
        col.DefaultCellStyle.Alignment = alignment;
        if (!string.IsNullOrEmpty(format))
            col.DefaultCellStyle.Format = format;
    }

    private void FormatReportCells(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || _dgvBaoCao.Columns[e.ColumnIndex].DataPropertyName != "TrangThai") return;
        var text = Convert.ToString(e.Value);
        (e.CellStyle.BackColor, e.CellStyle.ForeColor) = text switch
        {
            "Đã thanh toán" or "Đã giải quyết" or "Còn chỗ" => (Color.FromArgb(232, 246, 234), Color.FromArgb(21, 128, 61)),
            "Quá hạn" or "Đã đầy" => (Color.FromArgb(255, 228, 234), Color.FromArgb(190, 18, 60)),
            "Chưa thanh toán" or "Mới tiếp nhận" or "Đang xử lý" or "Đang sửa chữa" => (Color.FromArgb(255, 244, 224), Color.FromArgb(180, 83, 9)),
            _ => (Color.FromArgb(237, 240, 245), Color.FromArgb(100, 112, 128))
        };
        e.CellStyle.SelectionBackColor = e.CellStyle.BackColor;
        e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
    }

    private async Task PrintSelectedInvoiceAsync()
    {
        var invoiceId = SelectedInvoiceId();
        if (invoiceId is null)
        {
            MessageBox.Show(this, "Vui lòng chọn một hóa đơn trong bảng để xem trước và in.", "In hóa đơn", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            var data = await Service.GetInvoicePrintDataAsync(invoiceId);
            using var doc = new InvoicePrintDocument(data);
            using var preview = new PrintPreviewDialog
            {
                Document = doc,
                Width = 980,
                Height = 760,
                StartPosition = FormStartPosition.CenterParent
            };
            preview.ShowDialog(this);
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, ex.Message, "In hóa đơn", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (InvalidPrinterException ex)
        {
            Log.Warning(ex, "Không tìm thấy máy in khi xem trước hóa đơn");
            MessageBox.Show(this, "Máy tính chưa cài đặt máy in mặc định. Vui lòng cài máy in hoặc Microsoft Print to PDF rồi thử lại.", "In hóa đơn", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Không thể mở xem trước hóa đơn");
            MessageBox.Show(this, "Không thể mở xem trước hóa đơn. Vui lòng thử lại.", "In hóa đơn", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void PrintCurrentReport_Click(object? sender, EventArgs e)
    {
        if (_dgvBaoCao.Rows.Count == 0)
        {
            MessageBox.Show(this, "Chưa có dữ liệu báo cáo để in.", "In báo cáo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            var (headers, rows, columnWeights) = ExtractGridData();
            using var doc = new GridReportPrintDocument(
                $"BÁO CÁO: {_cboReportType.Text.ToUpperInvariant()}",
                $"Ngày in: {DateTime.Now:dd/MM/yyyy HH:mm}   •   {_lblSummary.Text}",
                headers,
                rows,
                columnWeights);

            using var preview = new PrintPreviewDialog
            {
                Document = doc,
                Width = 1040,
                Height = 780,
                StartPosition = FormStartPosition.CenterParent
            };
            preview.ShowDialog(this);
        }
        catch (InvalidPrinterException ex)
        {
            Log.Warning(ex, "Không tìm thấy máy in khi xem trước báo cáo");
            MessageBox.Show(this, "Máy tính chưa cài đặt máy in mặc định. Vui lòng cài máy in hoặc Microsoft Print to PDF rồi thử lại.", "In báo cáo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Không thể mở xem trước báo cáo");
            MessageBox.Show(this, "Không thể mở xem trước báo cáo. Vui lòng thử lại.", "In báo cáo", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task ExportExcelAsync()
    {
        if (_exporting) return;
        if (_dgvBaoCao.Rows.Count == 0)
        {
            MessageBox.Show(this, "Chưa có dữ liệu báo cáo để xuất Excel.", "Xuất Excel", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Title = "Xuất báo cáo ra Excel",
            Filter = "Excel Workbook (*.xlsx)|*.xlsx",
            FileName = $"BaoCaoKTX_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx",
            AddExtension = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        var (headers, rows, _) = ExtractGridData();
        _exporting = true;
        _btnXuatExcel.Enabled = false;
        _progressExport.Value = 0;
        _progressExport.Visible = true;

        try
        {
            var progress = new Progress<int>(percent =>
            {
                if (!IsDisposed) _progressExport.Value = Math.Clamp(percent, 0, 100);
            });
            await ThongKeService.ExportTableToExcelAsync(dialog.FileName, _cboReportType.Text, headers, rows, progress);
            MessageBox.Show(this, "Xuất báo cáo Excel thành công.", "Xuất Excel", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(this, ex.Message, "Xuất Excel", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Không thể xuất báo cáo Excel");
            MessageBox.Show(this, "Không thể xuất Excel: " + ex.Message, "Xuất Excel", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _exporting = false;
            if (!IsDisposed)
            {
                _btnXuatExcel.Enabled = true;
                _progressExport.Visible = false;
            }
        }
    }

    private (string[] Headers, List<string[]> Rows, float[] ColumnWeights) ExtractGridData()
    {
        var columns = _dgvBaoCao.Columns.Cast<DataGridViewColumn>()
            .Where(c => c.Visible)
            .OrderBy(c => c.DisplayIndex)
            .ToArray();

        var headers = columns.Select(c => c.HeaderText).ToArray();
        var columnWeights = columns.Select(c => Math.Max(20f, c.FillWeight)).ToArray();
        var rows = new List<string[]>(_dgvBaoCao.Rows.Count);
        foreach (DataGridViewRow row in _dgvBaoCao.Rows)
        {
            if (row.IsNewRow) continue;
            rows.Add(columns.Select(c => Convert.ToString(row.Cells[c.Index].FormattedValue) ?? "").ToArray());
        }
        return (headers, rows, columnWeights);
    }
}
