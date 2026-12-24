using System.Globalization;
using QuanLyKyTucXa.Infrastructure.Data.Context;
using QuanLyKyTucXa.Infrastructure.ExternalServices;
using QuanLyKyTucXa.Infrastructure.Security;
using QuanLyKyTucXa.Infrastructure.Services;
using QuanLyKyTucXa.WinForms.Helpers;

namespace QuanLyKyTucXa.WinForms.Forms.Invoices;

public sealed class FrmThanhToan : Form
{
    private readonly string _connectionString;
    private readonly AuthSession? _session;
    private readonly string _maHoaDon;
    private readonly VietQrService _vietQr = new();

    private readonly Label _lblInvoiceInfo = new() { AutoSize = true };
    private readonly Label _lblTotals = new() { AutoSize = true, Font = StandardPageStyle.CreateHeaderFont() };
    private readonly NumericUpDown _amount = new()
    {
        Minimum = 0,
        Maximum = 1_000_000_000m,
        DecimalPlaces = 0,
        ThousandsSeparator = true,
        Increment = 50_000
    };
    private readonly ComboBox _method = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txCode = new() { MaxLength = 100, PlaceholderText = "Mã tham chiếu ngân hàng (nếu có)" };
    private readonly TextBox _note = new() { MaxLength = 255, PlaceholderText = "Ghi chú thu tiền" };
    private readonly Button _confirm = new() { Text = "Xác nhận đã thu tiền", AutoSize = true };
    private readonly Button _close = new() { Text = "Đóng", AutoSize = true };

    private readonly ComboBox _bankId = new() { DropDownStyle = ComboBoxStyle.DropDown };
    private readonly TextBox _accountNo = new() { MaxLength = 40 };
    private readonly TextBox _accountName = new() { MaxLength = 100 };
    private readonly TextBox _transferContent = new() { ReadOnly = true };
    private readonly Label _qrAmount = new() { AutoSize = true, Font = StandardPageStyle.CreateHeaderFont() };
    private readonly Button _generateQr = new() { Text = "Tạo mã VietQR" };
    private readonly PictureBox _qrBox = new()
    {
        Dock = DockStyle.Fill,
        SizeMode = PictureBoxSizeMode.Zoom,
        BackColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle
    };
    private readonly Label _qrStatus = new()
    {
        Dock = DockStyle.Bottom,
        Height = 36,
        TextAlign = ContentAlignment.MiddleCenter,
        ForeColor = StandardPageStyle.MutedColor
    };

    private readonly DataGridView _historyGrid = new()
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

    private readonly ErrorProvider _errors = new();
    private InvoiceDetailData? _detail;
    private CancellationTokenSource? _qrCts;
    private bool _busy;

    public bool PaymentRecorded { get; private set; }

    private HoaDonService Service => new(() => AppDbContextFactory.Create(_connectionString), _session);

    public FrmThanhToan(string connectionString, AuthSession? session, string maHoaDon)
    {
        _connectionString = connectionString;
        _session = session;
        _maHoaDon = maHoaDon;

        Text = $"Thu tiền hóa đơn {maHoaDon}";
        StandardDialogStyle.ApplyDialogBase(this);
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        ClientSize = new Size(1240, 740);
        MinimumSize = new Size(1060, 640);
        KeyPreview = true;
        _errors.BlinkStyle = ErrorBlinkStyle.NeverBlink;

        _method.Items.AddRange(["Chuyển khoản VietQR", "Tiền mặt", "Chuyển khoản ngân hàng"]);
        _method.SelectedIndex = 0;

        _bankId.Items.AddRange(["MB", "VCB", "TCB", "BIDV", "ICB", "ACB", "VPB", "TPB", "Agribank", "STB", "HDB", "VIB", "SHB", "MSB", "OCB"]);
        _bankId.Text = _vietQr.DefaultOptions.BankId;
        _accountNo.Text = _vietQr.DefaultOptions.AccountNo;
        _accountName.Text = _vietQr.DefaultOptions.AccountName;
        _transferContent.Text = $"KTX {_maHoaDon}";

        BuildUi();
        Load += async (_, _) => await LoadDetailAsync();
        FormClosed += (_, _) =>
        {
            _qrCts?.Cancel();
            _qrCts?.Dispose();
            _qrBox.Image?.Dispose();
            _qrBox.Image = null;
        };
        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.S)
            {
                e.SuppressKeyPress = true;
                if (_confirm.Enabled) _confirm.PerformClick();
            }
        };
    }

    private void BuildUi()
    {
        var dpi = DeviceDpi;
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(StandardPageStyle.Px(14, dpi)),
            BackColor = StandardPageStyle.PageBack,
            ColumnCount = 2,
            RowCount = 1
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62F));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var left = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = StandardPageStyle.PageBack,
            ColumnCount = 1,
            RowCount = 3,
            Margin = new Padding(0, 0, StandardPageStyle.Px(10, dpi), 0)
        };
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, StandardPageStyle.Px(140, dpi)));
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, StandardPageStyle.Px(250, dpi)));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var infoGroup = new GroupBox { Text = "Thông tin hóa đơn", Dock = DockStyle.Fill, BackColor = StandardPageStyle.PageBack, ForeColor = StandardPageStyle.TitleColor, Padding = new Padding(10, 6, 10, 6) };
        var infoLayout = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = StandardPageStyle.PageBack, ColumnCount = 1, RowCount = 2 };
        infoLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 66));
        infoLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 34));
        _lblInvoiceInfo.AutoSize = false;
        _lblInvoiceInfo.Dock = DockStyle.Fill;
        _lblTotals.AutoSize = false;
        _lblTotals.Dock = DockStyle.Fill;
        infoLayout.Controls.Add(_lblInvoiceInfo, 0, 0);
        infoLayout.Controls.Add(_lblTotals, 0, 1);
        infoGroup.Controls.Add(infoLayout);

        var payGroup = new GroupBox { Text = "Ghi nhận thanh toán", Dock = DockStyle.Fill, BackColor = StandardPageStyle.PageBack, ForeColor = StandardPageStyle.TitleColor, Padding = new Padding(10, 8, 10, 8) };
        var payLayout = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = StandardPageStyle.PageBack, ColumnCount = 2, RowCount = 5 };
        payLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, StandardPageStyle.Px(140, dpi)));
        payLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < 4; i++) payLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, StandardPageStyle.Px(38, dpi)));
        payLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        AddRow(payLayout, "Số tiền thu (đ)", _amount, 0);
        AddRow(payLayout, "Phương thức", _method, 1);
        AddRow(payLayout, "Mã giao dịch", _txCode, 2);
        AddRow(payLayout, "Ghi chú", _note, 3);

        var payButtons = new FlowLayoutPanel { Dock = DockStyle.Fill };
        StandardDialogStyle.StyleActionBar(payButtons, dpi);
        StandardDialogStyle.StylePrimaryButton(_confirm, dpi);
        StandardDialogStyle.StyleSecondaryButton(_close, dpi);
        StandardDialogStyle.AddActionButtons(payButtons, dpi, _close, _confirm);
        payLayout.Controls.Add(payButtons, 1, 4);
        payGroup.Controls.Add(payLayout);

        var historyGroup = new GroupBox { Text = "Lịch sử thanh toán", Dock = DockStyle.Fill, BackColor = StandardPageStyle.PageBack, ForeColor = StandardPageStyle.TitleColor, Padding = new Padding(8) };
        StandardDialogStyle.StyleDialogGrid(_historyGrid, dpi);
        historyGroup.Controls.Add(_historyGrid);

        left.Controls.Add(infoGroup, 0, 0);
        left.Controls.Add(payGroup, 0, 1);
        left.Controls.Add(historyGroup, 0, 2);

        var qrGroup = new GroupBox { Text = "Mã chuyển khoản VietQR", Dock = DockStyle.Fill, BackColor = StandardPageStyle.PageBack, ForeColor = StandardPageStyle.TitleColor, Padding = new Padding(10, 8, 10, 8) };
        var qrLayout = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = StandardPageStyle.PageBack, ColumnCount = 1, RowCount = 3 };
        qrLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, StandardPageStyle.Px(225, dpi)));
        qrLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        qrLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, StandardPageStyle.Px(38, dpi)));

        var qrForm = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = StandardPageStyle.PageBack, ColumnCount = 2, RowCount = 6 };
        qrForm.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, StandardPageStyle.Px(125, dpi)));
        qrForm.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < 5; i++) qrForm.RowStyles.Add(new RowStyle(SizeType.Absolute, StandardPageStyle.Px(34, dpi)));
        qrForm.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        AddRow(qrForm, "Ngân hàng", _bankId, 0);
        AddRow(qrForm, "Số tài khoản", _accountNo, 1);
        AddRow(qrForm, "Chủ tài khoản", _accountName, 2);
        AddRow(qrForm, "Nội dung CK", _transferContent, 3);
        AddRow(qrForm, "Số tiền QR", _qrAmount, 4);

        var qrActionRow = new FlowLayoutPanel { Dock = DockStyle.Fill };
        StandardDialogStyle.StyleActionBar(qrActionRow, dpi);
        StandardDialogStyle.StyleSecondaryButton(_generateQr, dpi);
        _generateQr.Margin = Padding.Empty;
        qrActionRow.Controls.Add(_generateQr);
        qrForm.Controls.Add(qrActionRow, 1, 5);

        qrLayout.Controls.Add(qrForm, 0, 0);
        qrLayout.Controls.Add(_qrBox, 0, 1);
        qrLayout.Controls.Add(_qrStatus, 0, 2);
        qrGroup.Controls.Add(qrLayout);

        root.Controls.Add(left, 0, 0);
        root.Controls.Add(qrGroup, 1, 0);
        Controls.Add(root);

        _historyGrid.DataBindingComplete += (_, _) => FormatHistoryGrid();
        _amount.ValueChanged += (_, _) => OnAmountInputChanged();
        _amount.TextChanged += (_, _) => OnAmountInputChanged();
        _method.SelectedIndexChanged += async (_, _) =>
        {
            if (_method.Text == "Chuyển khoản VietQR" && _detail is { Invoice.ConNo: > 0 })
                await LoadVietQrAsync();
        };
        _generateQr.Click += async (_, _) => await LoadVietQrAsync();
        _confirm.Click += async (_, _) => await RecordPaymentAsync();
        _close.Click += (_, _) =>
        {
            if (_busy) return;
            DialogResult = PaymentRecorded ? DialogResult.OK : DialogResult.Cancel;
            Close();
        };
    }

    private void FormatHistoryGrid()
    {
        if (_historyGrid.Columns["MaThanhToan"] is { } idCol) idCol.Visible = false;
        _historyGrid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
        SetHeader("NgayThanhToan", "Ngày thu");
        SetHeader("SoTien", "Số tiền (đ)");
        SetHeader("PhuongThuc", "Phương thức");
        SetHeader("MaGiaoDich", "Mã giao dịch");
        SetHeader("NguoiThu", "Người thu");
        SetHeader("GhiChu", "Ghi chú");

        SetColumn("NgayThanhToan", 125, 120, DataGridViewContentAlignment.MiddleCenter, "dd/MM/yyyy HH:mm");
        SetColumn("SoTien", 95, 95, DataGridViewContentAlignment.MiddleRight, "N0");
        SetColumn("PhuongThuc", 145, 140);
        SetColumn("MaGiaoDich", 120, 115);
        SetColumn("NguoiThu", 115, 110);
        SetColumn("GhiChu", 120, 100);
    }

    private void SetHeader(string name, string title)
    {
        if (_historyGrid.Columns[name] is { } col) col.HeaderText = title;
    }

    private void SetColumn(string name, float fillWeight, int minWidth,
        DataGridViewContentAlignment alignment = DataGridViewContentAlignment.MiddleLeft,
        string? format = null)
    {
        if (_historyGrid.Columns[name] is not { } col) return;
        col.FillWeight = fillWeight;
        col.MinimumWidth = minWidth;
        col.DefaultCellStyle.Alignment = alignment;
        if (format is not null) col.DefaultCellStyle.Format = format;
    }

    private async Task LoadDetailAsync()
    {
        var shouldLoadQr = false;
        SetBusy(true);
        try
        {
            _detail = await Service.GetDetailAsync(_maHoaDon);
            if (IsDisposed || Disposing) return;

            BindDetail(_detail);
            shouldLoadQr = _detail.Invoice.ConNo > 0 && _method.Text == "Chuyển khoản VietQR";
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing)
            {
                MessageBox.Show(this, ex is InvalidOperationException or UnauthorizedAccessException
                    ? ex.Message
                    : "Không tải được thông tin hóa đơn.", "Thu tiền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Close();
            }
        }
        finally
        {
            if (!IsDisposed && !Disposing) SetBusy(false);
        }

        if (shouldLoadQr && !IsDisposed && !Disposing)
            _ = LoadVietQrAsync();
    }

    private void BindDetail(InvoiceDetailData data)
    {
        var inv = data.Invoice;
        _lblInvoiceInfo.Text =
            $"Mã hóa đơn: {inv.MaHoaDon}   |   Sinh viên: {inv.TenSinhVien} ({inv.MaSv})\r\n" +
            $"Phòng: {inv.MaPhong}   |   Kỳ: {inv.Thang:D2}/{inv.Nam}   |   Hạn thanh toán: {inv.HanThanhToan:dd/MM/yyyy}\r\n" +
            $"Trạng thái: {inv.TrangThai}";
        _lblTotals.Text =
            $"Tổng tiền: {inv.TongTien:N0} đ   |   Đã thu: {inv.DaThanhToan:N0} đ   |   Còn nợ: {inv.ConNo:N0} đ";
        _lblTotals.ForeColor = inv.ConNo > 0 ? Color.FromArgb(170, 45, 45) : Color.FromArgb(40, 115, 65);

        _historyGrid.DataSource = data.Payments;
        _amount.Maximum = 1_000_000_000m;
        _amount.Value = inv.ConNo > 0 ? Math.Clamp(inv.ConNo, _amount.Minimum, _amount.Maximum) : 0m;
        _errors.Clear();
        UpdateQrAmountLabel();

        var canPay = inv.TrangThai != "Hủy" && inv.ConNo > 0;
        _amount.Enabled = _method.Enabled = _txCode.Enabled = _note.Enabled = _confirm.Enabled = canPay && !_busy;
        _generateQr.Enabled = canPay;
        if (!canPay)
            _qrStatus.Text = inv.TrangThai == "Hủy" ? "Hóa đơn đã hủy." : "Hóa đơn đã thanh toán đủ.";
    }

    private void OnAmountInputChanged()
    {
        UpdateQrAmountLabel();
        if (_detail is { Invoice: { TrangThai: not "Hủy", ConNo: > 0 } })
            ValidateAmountInput(showMessageBox: false, out _);
    }

    private bool TryReadCurrentAmount(out decimal amount)
    {
        var text = _amount.Text.Trim();
        if (text.Length > 0 && decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out var parsed))
        {
            amount = parsed;
            return true;
        }
        amount = _amount.Value;
        return text.Length > 0;
    }

    private bool ValidateAmountInput(bool showMessageBox, out decimal amount)
    {
        amount = 0m;
        if (_detail is null) return false;
        var inv = _detail.Invoice;
        var parsed = TryReadCurrentAmount(out amount);
        string? error = null;

        if (!parsed || amount <= 0m)
            error = "Số tiền thu phải lớn hơn 0.";
        else if (amount > inv.ConNo)
            error = $"Số tiền thu không được vượt quá số còn nợ ({inv.ConNo:N0} đ).";

        _errors.SetError(_amount, error ?? "");
        if (error is null) return true;

        if (showMessageBox)
        {
            MessageBox.Show(this, error, "Số tiền không hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _amount.Focus();
        }
        return false;
    }

    private void UpdateQrAmountLabel()
    {
        var display = TryReadCurrentAmount(out var amount) ? amount : _amount.Value;
        _qrAmount.Text = $"{display:N0} đ";
    }

    private async Task LoadVietQrAsync()
    {
        if (_detail is null || _detail.Invoice.TrangThai == "Hủy" || _detail.Invoice.ConNo <= 0)
            return;

        if (!ValidateAmountInput(showMessageBox: false, out var qrAmount))
        {
            _qrStatus.Text = _errors.GetError(_amount);
            return;
        }

        _qrCts?.Cancel();
        _qrCts?.Dispose();
        _qrCts = new CancellationTokenSource();
        var token = _qrCts.Token;

        _generateQr.Enabled = false;
        _qrStatus.Text = "Đang tải mã VietQR...";

        try
        {
            var result = await _vietQr.LoadQrImageAsync(
                _bankId.Text,
                _accountNo.Text,
                qrAmount,
                _transferContent.Text,
                _accountName.Text,
                token);

            if (IsDisposed || Disposing || token.IsCancellationRequested) return;

            if (!result.Success || result.ImageBytes is null)
            {
                _qrStatus.Text = result.ErrorMessage ?? "Không thể tải mã VietQR.";
                return;
            }

            try
            {
                using var ms = new MemoryStream(result.ImageBytes);
                using var temp = Image.FromStream(ms);
                var nextImage = new Bitmap(temp);
                var oldImage = _qrBox.Image;
                _qrBox.Image = nextImage;
                oldImage?.Dispose();
                _qrStatus.Text = $"Quét mã bằng ứng dụng ngân hàng • {qrAmount:N0} đ";
            }
            catch
            {
                _qrStatus.Text = "Dữ liệu ảnh VietQR không hợp lệ. Vẫn có thể thu tiền mặt bình thường.";
            }
        }
        finally
        {
            if (!IsDisposed && !Disposing && !token.IsCancellationRequested)
                _generateQr.Enabled = _detail is { Invoice.ConNo: > 0 } && _detail.Invoice.TrangThai != "Hủy";
        }
    }

    private async Task RecordPaymentAsync()
    {
        if (_busy || _detail is null) return;
        _errors.Clear();

        var inv = _detail.Invoice;
        var valid = ValidateAmountInput(showMessageBox: true, out var amount);
        if (!valid) return;

        if (string.IsNullOrWhiteSpace(_method.Text))
        {
            _errors.SetError(_method, "Vui lòng chọn phương thức thanh toán.");
            return;
        }

        if (MessageBox.Show(this,
                $"Xác nhận thu {amount:N0} đ cho hóa đơn {inv.MaHoaDon} bằng '{_method.Text}'?",
                "Xác nhận thanh toán", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        var shouldReloadQr = false;
        SetBusy(true);
        try
        {
            var updated = await Service.RecordPaymentAsync(
                inv.MaHoaDon,
                amount,
                _method.Text,
                _txCode.Text,
                _note.Text);

            if (IsDisposed || Disposing) return;

            PaymentRecorded = true;
            _detail = updated;
            _txCode.Clear();
            _note.Clear();
            BindDetail(updated);

            MessageBox.Show(this,
                updated.Invoice.ConNo <= 0
                    ? $"Đã thu đủ hóa đơn {updated.Invoice.MaHoaDon}. Trạng thái: {updated.Invoice.TrangThai}."
                    : $"Đã ghi nhận thu {amount:N0} đ. Còn nợ: {updated.Invoice.ConNo:N0} đ.",
                "Thanh toán thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);

            shouldReloadQr = updated.Invoice.ConNo > 0 && _method.Text == "Chuyển khoản VietQR";
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing)
            {
                MessageBox.Show(this, ex is InvalidOperationException or UnauthorizedAccessException
                    ? ex.Message
                    : "Không thể ghi nhận thanh toán. Kiểm tra kết nối rồi thử lại.",
                    "Thu tiền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        finally
        {
            if (!IsDisposed && !Disposing) SetBusy(false);
        }

        if (shouldReloadQr && !IsDisposed && !Disposing)
            _ = LoadVietQrAsync();
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        var canPay = _detail is not null && _detail.Invoice.TrangThai != "Hủy" && _detail.Invoice.ConNo > 0;
        _amount.Enabled = _method.Enabled = _txCode.Enabled = _note.Enabled = _confirm.Enabled = !busy && canPay;
        _close.Enabled = !busy;
        UseWaitCursor = busy;
    }

    private static void AddRow(TableLayoutPanel layout, string label, Control control, int row)
    {
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        control.Dock = DockStyle.Fill;
        layout.Controls.Add(control, 1, row);
    }
}
