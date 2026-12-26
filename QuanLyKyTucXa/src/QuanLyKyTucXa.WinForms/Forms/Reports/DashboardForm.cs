using System.Drawing.Drawing2D;
using System.Globalization;
using Serilog;
using QuanLyKyTucXa.WinForms.Helpers;
using QuanLyKyTucXa.Infrastructure.AdoNet;
using QuanLyKyTucXa.Infrastructure.Data.Context;
using QuanLyKyTucXa.Infrastructure.Security;
using QuanLyKyTucXa.Infrastructure.Services;

namespace QuanLyKyTucXa.WinForms.Forms.Reports;

/// <summary>
/// Màn hình Thống kê tổng quan vẽ biểu đồ GDI+ thuần từ dữ liệu thật SQL Server.
/// </summary>
public sealed class DashboardForm : Form
{
    private readonly string _connectionString;
    private readonly AuthSession? _session;
    private bool _loading;

    private TableLayoutPanel _root = null!;
    private TableLayoutPanel _kpiRow = null!;
    private Label _lblTitle = null!;
    private Label _lblYear = null!;

    private readonly ComboBox _cboYear = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Button _btnLamMoi = new() { Name = "btnLamMoi", Text = "Làm mới" };
    private readonly Button _btnMoBaoCao = new() { Text = "Mở Báo cáo && In ấn", Tag = "primary" };
    private readonly Button _btnDong = new() { Text = "Đóng" };
    private readonly ToolTip _kpiToolTip = new();

    private readonly Label _lblKpiStudents = new();
    private readonly Label _lblKpiOccupancy = new();
    private readonly Label _lblKpiRevenue = new();
    private readonly Label _lblKpiIncidents = new();

    private readonly DoubleBufferedPanel _pnlRevenueChart = new() { Dock = DockStyle.Fill, BackColor = Color.White };
    private readonly DoubleBufferedPanel _pnlOccupancyChart = new() { Dock = DockStyle.Fill, BackColor = Color.White };
    private readonly Label _lblRevenueFooter = new() { Dock = DockStyle.Bottom, Height = 26, TextAlign = ContentAlignment.MiddleLeft, Tag = "muted" };
    private readonly Label _lblOccupancyFooter = new() { Dock = DockStyle.Bottom, Height = 26, TextAlign = ContentAlignment.MiddleLeft, Tag = "muted" };

    private DashboardAnalyticsData? _data;

    public event EventHandler? ReturnHomeRequested;
    public event EventHandler? OpenReportsRequested;

    private ThongKeService Service => new(() => AppDbContextFactory.Create(_connectionString), _connectionString, _session);

    public DashboardForm(string connectionString, AuthSession? session = null)
    {
        _connectionString = connectionString;
        _session = session;
        Text = "Thống kê tổng quan";
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        BuildUi();
        StandardPageStyle.StylePageForm(this);
        _lblTitle.Font = StandardPageStyle.CreateTitleFont();
        _lblTitle.ForeColor = StandardPageStyle.TitleColor;
        _lblYear.Font = StandardPageStyle.CreateBodyFont();
        _lblRevenueFooter.Font = StandardPageStyle.CreateBodyFont();
        _lblRevenueFooter.ForeColor = StandardPageStyle.MutedColor;
        _lblOccupancyFooter.Font = StandardPageStyle.CreateBodyFont();
        _lblOccupancyFooter.ForeColor = StandardPageStyle.MutedColor;
        StandardPageStyle.StyleSecondaryButton(_btnLamMoi, DeviceDpi);
        StandardPageStyle.StylePrimaryButton(_btnMoBaoCao, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_btnDong, DeviceDpi);
        Load += async (_, _) => await InitializeAndLoadAsync();
    }

    public Task RefreshViewAsync() => LoadAnalyticsAsync();

    protected override void Dispose(bool disposing)
    {
        if (disposing) _kpiToolTip.Dispose();
        base.Dispose(disposing);
    }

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
            RowCount = 3
        };
        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 104F));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // 1. Header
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
            Text = "Thống kê tổng quan",
            Dock = DockStyle.Fill,
            Tag = "title",
            TextAlign = ContentAlignment.MiddleLeft
        };

        var controlsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };

        _lblYear = new Label { Text = "Năm:", AutoSize = true };
        _cboYear.SelectedIndexChanged += async (_, _) =>
        {
            if (!_loading) await LoadAnalyticsAsync();
        };
        _btnLamMoi.Click += async (_, _) => await LoadAnalyticsAsync();
        _btnMoBaoCao.Click += (_, _) => OpenReportsRequested?.Invoke(this, EventArgs.Empty);
        _btnDong.Click += (_, _) => ReturnHomeRequested?.Invoke(this, EventArgs.Empty);

        controlsFlow.Controls.AddRange([_lblYear, _cboYear, _btnLamMoi, _btnMoBaoCao, _btnDong]);
        header.Controls.Add(_lblTitle, 0, 0);
        header.Controls.Add(controlsFlow, 1, 0);
        _root.Controls.Add(header, 0, 0);

        // 2. KPI Cards
        _kpiRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1
        };
        for (var i = 0; i < 4; i++)
            _kpiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));

        _kpiRow.Controls.Add(CreateKpiCard("Sinh viên đang ở", _lblKpiStudents, Color.FromArgb(31, 111, 235), false), 0, 0);
        _kpiRow.Controls.Add(CreateKpiCard("Tỷ lệ lấp đầy giường", _lblKpiOccupancy, Color.FromArgb(15, 167, 122), false), 1, 0);
        _kpiRow.Controls.Add(CreateKpiCard("Doanh thu tháng hiện tại", _lblKpiRevenue, Color.FromArgb(14, 116, 144), false), 2, 0);
        _kpiRow.Controls.Add(CreateKpiCard("Sự cố chưa xử lý", _lblKpiIncidents, Color.FromArgb(217, 138, 11), true), 3, 0);
        _root.Controls.Add(_kpiRow, 0, 1);

        // 3. Charts row
        var chartsRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        chartsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
        chartsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));

        _pnlRevenueChart.Paint += PaintRevenueChart;
        _pnlOccupancyChart.Paint += PaintOccupancyChart;

        var leftCard = WrapChartCard("Doanh thu 12 tháng", _pnlRevenueChart, _lblRevenueFooter, false);
        var rightCard = WrapChartCard("Tỷ lệ lấp đầy phòng theo tòa", _pnlOccupancyChart, _lblOccupancyFooter, true);

        chartsRow.Controls.Add(leftCard, 0, 0);
        chartsRow.Controls.Add(rightCard, 1, 0);
        _root.Controls.Add(chartsRow, 0, 2);

        Controls.Add(_root);
    }

    private void ApplyLayoutScale()
    {
        int Px(int value) => (int)Math.Round(value * DeviceDpi / 96.0);
        Padding Space(int l, int t, int r, int b) => new(Px(l), Px(t), Px(r), Px(b));

        _root.SuspendLayout();
        try
        {
            _root.Padding = Space(20, 12, 20, 14);
            _root.RowStyles[0].Height = Px(52);
            _root.RowStyles[1].Height = Px(104);

            _lblYear.Margin = Space(0, 12, 6, 0);
            _cboYear.Width = Px(90);
            _cboYear.Margin = Space(0, 8, 10, 0);

            StandardPageStyle.StyleSecondaryButton(_btnLamMoi, DeviceDpi);
            StandardPageStyle.StylePrimaryButton(_btnMoBaoCao, DeviceDpi);
            StandardPageStyle.StyleSecondaryButton(_btnDong, DeviceDpi);
            _btnLamMoi.Margin = _btnMoBaoCao.Margin = Space(0, 6, 8, 0);
            _btnDong.Margin = Space(0, 6, 0, 0);

            _kpiRow.Margin = Space(0, 6, 0, 10);
        }
        finally
        {
            _root.ResumeLayout(true);
        }
    }

    private static Panel CreateKpiCard(string title, Label valueLabel, Color accent, bool isLast)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Margin = isLast ? Padding.Empty : new Padding(0, 0, 12, 0),
            Padding = new Padding(12, 10, 12, 8)
        };
        card.Paint += (_, e) => DrawSoftBorder(e.Graphics, card.ClientRectangle);

        var bar = new Panel { Dock = DockStyle.Left, Width = 4, BackColor = accent };
        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.White,
            Padding = new Padding(10, 0, 0, 0),
            Margin = Padding.Empty
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var lblTitle = new Label
        {
            Text = title,
            AutoSize = true,
            ForeColor = Color.FromArgb(91, 107, 133),
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
            Margin = Padding.Empty,
            Padding = new Padding(0, 0, 0, 4)
        };
        valueLabel.Text = "—";
        valueLabel.Dock = DockStyle.Fill;
        valueLabel.ForeColor = accent;
        valueLabel.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
        valueLabel.TextAlign = ContentAlignment.MiddleLeft;
        valueLabel.AutoEllipsis = true;
        valueLabel.Margin = Padding.Empty;

        content.Controls.Add(lblTitle, 0, 0);
        content.Controls.Add(valueLabel, 0, 1);
        card.Controls.Add(content);
        card.Controls.Add(bar);
        return card;
    }

    private static Panel WrapChartCard(string title, Control chartSurface, Label footerLabel, bool isLast)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Margin = isLast ? Padding.Empty : new Padding(0, 0, 12, 0),
            Padding = new Padding(16, 12, 16, 10)
        };
        card.Paint += (_, e) => DrawSoftBorder(e.Graphics, card.ClientRectangle);

        var lblTitle = new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = 28,
            Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
            ForeColor = Color.FromArgb(14, 34, 64)
        };
        footerLabel.Font = new Font("Segoe UI", 8.5F);

        card.Controls.Add(chartSurface);
        card.Controls.Add(footerLabel);
        card.Controls.Add(lblTitle);
        return card;
    }

    private static void DrawSoftBorder(Graphics g, Rectangle bounds)
    {
        using var pen = new Pen(Color.FromArgb(227, 234, 245));
        g.DrawRectangle(pen, 0, 0, Math.Max(0, bounds.Width - 1), Math.Max(0, bounds.Height - 1));
    }

    private async Task InitializeAndLoadAsync()
    {
        _loading = true;
        try
        {
            var years = await Service.GetAvailableYearsAsync();
            _cboYear.Items.Clear();
            foreach (var year in years)
                _cboYear.Items.Add(year);
            if (_cboYear.Items.Count > 0)
                _cboYear.SelectedIndex = 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, ex.Message, "Thống kê", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _loading = false;
        }

        await LoadAnalyticsAsync();
    }

    private async Task LoadAnalyticsAsync()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            var selectedYear = _cboYear.SelectedItem is int y ? y : DateTime.Now.Year;
            _data = await Service.GetDashboardAnalyticsAsync(selectedYear);

            var s = _data.Summary;
            _lblKpiStudents.Text = s.TongSinhVien.ToString("N0");
            _lblKpiOccupancy.Text = $"{s.TyLeLapDay:0.##}% ({s.GiuongDangO}/{s.TongGiuong})";
            _lblKpiRevenue.Text = s.DoanhThuThangHienTai.ToString("N0") + " đ";

            var incidentCost = _data.IncidentCosts.Sum(x => x.TongChiPhi);
            _lblKpiIncidents.Text = $"{s.SuCoChuaXuLy:N0} (chi phí năm: {incidentCost:N0} đ)";

            _kpiToolTip.SetToolTip(_lblKpiStudents, _lblKpiStudents.Text);
            _kpiToolTip.SetToolTip(_lblKpiOccupancy, _lblKpiOccupancy.Text);
            _kpiToolTip.SetToolTip(_lblKpiRevenue, _lblKpiRevenue.Text);
            _kpiToolTip.SetToolTip(_lblKpiIncidents, _lblKpiIncidents.Text);

            var annualRevenue = _data.MonthlyRevenue.Sum(x => x.TongDoanhThu);
            var totalTransactions = _data.MonthlyRevenue.Sum(x => x.SoGiaoDich);
            _lblRevenueFooter.Text = $"Tổng doanh thu năm {selectedYear}: {annualRevenue:N0} đ ({totalTransactions:N0} giao dịch)";

            var totalOccupied = _data.TowerOccupancy.Sum(x => x.DaO);
            var totalBeds = _data.TowerOccupancy.Sum(x => x.TongCho);
            var overallRate = totalBeds > 0 ? Math.Round(totalOccupied * 100m / totalBeds, 2) : 0m;
            _lblOccupancyFooter.Text = $"Toàn khu: {totalOccupied}/{totalBeds} chỗ đang ở ({overallRate:0.##}%)";

            _pnlRevenueChart.Invalidate();
            _pnlOccupancyChart.Invalidate();
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, ex.Message, "Thống kê", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Không tải được số liệu thống kê Dashboard");
            MessageBox.Show(this, "Không tải được số liệu thống kê từ cơ sở dữ liệu.", "Thống kê", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _loading = false;
        }
    }

    private void PaintRevenueChart(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.White);

        var rect = _pnlRevenueChart.ClientRectangle;
        if (rect.Width < 200 || rect.Height < 140) return;

        var rows = _data?.MonthlyRevenue ?? Enumerable.Range(1, 12).Select(m => new MonthlyRevenueRow(m, 0m, 0)).ToList();
        if (rows.Count == 0)
        {
            using var emptyFont = StandardPageStyle.CreateBodyFont();
            using var emptyBrush = new SolidBrush(StandardPageStyle.MutedColor);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Chưa có dữ liệu doanh thu", emptyFont, emptyBrush, rect, sf);
            return;
        }
        var maxVal = rows.Max(x => x.TongDoanhThu);
        var yMax = maxVal <= 0m ? 1_000_000m : CeilingNiceScale(maxVal);

        const int padLeft = 72;
        const int padRight = 18;
        const int padTop = 28;
        const int padBottom = 38;
        var plot = new Rectangle(padLeft, padTop, rect.Width - padLeft - padRight, rect.Height - padTop - padBottom);
        if (plot.Width <= 40 || plot.Height <= 40) return;

        using var gridPen = new Pen(Color.FromArgb(232, 238, 247), 1f);
        using var axisPen = new Pen(Color.FromArgb(148, 163, 184), 1.2f);
        using var axisFont = new Font("Segoe UI", 8F);
        using var valueFont = new Font("Segoe UI", 7.5F, FontStyle.Bold);
        using var textBrush = new SolidBrush(Color.FromArgb(71, 85, 105));
        using var valueBrush = new SolidBrush(Color.FromArgb(14, 34, 64));

        const int gridSteps = 5;
        for (var i = 0; i <= gridSteps; i++)
        {
            var ratio = i / (float)gridSteps;
            var y = plot.Bottom - ratio * plot.Height;
            g.DrawLine(gridPen, plot.Left, y, plot.Right, y);

            var tickVal = yMax * (decimal)ratio;
            var label = FormatShortMoney(tickVal);
            var size = g.MeasureString(label, axisFont);
            g.DrawString(label, axisFont, textBrush, plot.Left - size.Width - 6, y - size.Height / 2f);
        }

        g.DrawLine(axisPen, plot.Left, plot.Top, plot.Left, plot.Bottom);
        g.DrawLine(axisPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);

        var slotWidth = plot.Width / 12f;
        var barWidth = Math.Max(12f, Math.Min(34f, slotWidth * 0.56f));

        for (var i = 0; i < rows.Count; i++)
        {
            var item = rows[i];
            var centerX = plot.Left + slotWidth * (i + 0.5f);
            var barLeft = centerX - barWidth / 2f;
            var heightRatio = yMax > 0m ? (float)(item.TongDoanhThu / yMax) : 0f;
            var barHeight = Math.Max(item.TongDoanhThu > 0 ? 4f : 0f, heightRatio * plot.Height);

            if (barHeight > 0f)
            {
                var barRect = new RectangleF(barLeft, plot.Bottom - barHeight, barWidth, barHeight);
                using var brush = new LinearGradientBrush(
                    barRect,
                    Color.FromArgb(37, 99, 235),
                    Color.FromArgb(96, 165, 250),
                    LinearGradientMode.Vertical);
                g.FillRectangle(brush, barRect);

                var label = FormatShortMoney(item.TongDoanhThu);
                var size = g.MeasureString(label, valueFont);
                g.DrawString(label, valueFont, valueBrush, centerX - size.Width / 2f, Math.Max(2f, barRect.Top - size.Height - 2f));
            }

            var monthText = $"T{item.Thang}";
            var monthSize = g.MeasureString(monthText, axisFont);
            g.DrawString(monthText, axisFont, textBrush, centerX - monthSize.Width / 2f, plot.Bottom + 6f);
        }
    }

    private void PaintOccupancyChart(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.White);

        var rect = _pnlOccupancyChart.ClientRectangle;
        if (rect.Width < 180 || rect.Height < 140) return;

        var towers = _data?.TowerOccupancy ?? [];
        using var titleFont = new Font("Segoe UI", 9F, FontStyle.Bold);
        using var subFont = new Font("Segoe UI", 8F);
        using var titleBrush = new SolidBrush(Color.FromArgb(14, 34, 64));
        using var mutedBrush = new SolidBrush(Color.FromArgb(91, 107, 133));

        if (towers.Count == 0)
        {
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Chưa có dữ liệu phòng theo tòa", titleFont, mutedBrush, rect, sf);
            return;
        }

        var totalBeds = _data?.Summary.TongGiuong ?? 0;
        var occupiedBeds = _data?.Summary.GiuongDangO ?? 0;
        var overallPct = totalBeds > 0 ? (float)(occupiedBeds * 100.0 / totalBeds) : 0f;

        var donutSize = Math.Min(108, Math.Max(76, rect.Height / 3));
        var donutRect = new Rectangle(12, 14, donutSize, donutSize);

        using (var bgPen = new Pen(Color.FromArgb(226, 232, 240), 13f))
            g.DrawArc(bgPen, donutRect, 0, 360);

        if (overallPct > 0f)
        {
            using var fgPen = new Pen(Color.FromArgb(15, 167, 122), 13f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(fgPen, donutRect, -90f, Math.Min(360f, overallPct * 3.6f));
        }

        using (var centerFont = new Font("Segoe UI", 10.5F, FontStyle.Bold))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            g.DrawString($"{overallPct:0.#}%", centerFont, titleBrush, donutRect, sf);

        var infoLeft = donutRect.Right + 16;
        g.DrawString("Tổng quan giường toàn khu", titleFont, titleBrush, infoLeft, 22);
        g.DrawString($"Đang sử dụng: {occupiedBeds:N0} / {totalBeds:N0} giường", subFont, mutedBrush, infoLeft, 44);
        g.DrawString($"Còn trống: {Math.Max(0, totalBeds - occupiedBeds):N0} giường", subFont, mutedBrush, infoLeft, 64);

        var listTop = donutRect.Bottom + 24;
        var rowHeight = Math.Min(48, Math.Max(34, (rect.Height - listTop - 10) / Math.Max(1, towers.Count)));
        var barLeft = 12;
        var barWidth = Math.Max(100, rect.Width - 24);

        Color[] palette =
        [
            Color.FromArgb(31, 111, 235),
            Color.FromArgb(15, 167, 122),
            Color.FromArgb(217, 138, 11),
            Color.FromArgb(124, 58, 237)
        ];

        for (var i = 0; i < towers.Count; i++)
        {
            var tower = towers[i];
            var y = listTop + i * rowHeight;
            if (y + 30 > rect.Height) break;

            var label = $"{tower.TenToa} ({tower.MaToa})";
            var stat = $"{tower.DaO}/{tower.TongCho} chỗ • {tower.TyLeLapDay:0.#}%";
            g.DrawString(label, titleFont, titleBrush, barLeft, y);

            var statSize = g.MeasureString(stat, subFont);
            g.DrawString(stat, subFont, mutedBrush, rect.Width - 12 - statSize.Width, y + 1);

            var trackRect = new RectangleF(barLeft, y + 20, barWidth, 12);
            using var trackBrush = new SolidBrush(Color.FromArgb(232, 238, 247));
            g.FillRectangle(trackBrush, trackRect);

            var fillRatio = Math.Clamp((float)(tower.TyLeLapDay / 100m), 0f, 1f);
            if (fillRatio > 0f)
            {
                var fillRect = new RectangleF(trackRect.X, trackRect.Y, Math.Max(6f, trackRect.Width * fillRatio), trackRect.Height);
                using var fillBrush = new SolidBrush(palette[i % palette.Length]);
                g.FillRectangle(fillBrush, fillRect);
            }
        }
    }

    private static decimal CeilingNiceScale(decimal value)
    {
        if (value <= 0m) return 1_000_000m;
        var magnitude = (decimal)Math.Pow(10, Math.Floor(Math.Log10((double)value)));
        var normalized = value / magnitude;
        var nice = normalized switch
        {
            <= 1.2m => 1.2m,
            <= 2m => 2m,
            <= 5m => 5m,
            _ => 10m
        };
        return nice * magnitude;
    }

    private static string FormatShortMoney(decimal value)
    {
        if (value >= 1_000_000m)
            return (value / 1_000_000m).ToString("0.##", CultureInfo.GetCultureInfo("vi-VN")) + "tr";
        if (value >= 1_000m)
            return (value / 1_000m).ToString("0.#", CultureInfo.GetCultureInfo("vi-VN")) + "k";
        return value.ToString("N0");
    }

    private sealed class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
    }
}
