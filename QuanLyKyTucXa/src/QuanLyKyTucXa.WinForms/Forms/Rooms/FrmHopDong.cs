using System.Globalization;
using QuanLyKyTucXa.Helpers;
using QuanLyKyTucXa.Infrastructure.Data.Context;
using QuanLyKyTucXa.Infrastructure.Security;
using QuanLyKyTucXa.Infrastructure.Services;
using QuanLyKyTucXa.WinForms.Helpers;
using Serilog;

namespace QuanLyKyTucXa.WinForms.Forms.Rooms;

public sealed partial class FrmHopDong : Form
{
    // Các giá trị của CK_HopDong_TrangThai, kể cả khi chưa có hợp đồng ở trạng thái đó.
    private static readonly Dictionary<string, StatusKind> ContractStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Hiệu lực"] = StatusKind.Success,
        ["Đã thanh lý"] = StatusKind.Neutral,
        ["Hết hạn"] = StatusKind.Warning,
        ["Đã hủy"] = StatusKind.Danger
    };

    private readonly string _connectionString = string.Empty;
    private readonly AuthSession? _session;
    private int _loadVersion;
    private bool _busy;

    public event EventHandler? ReturnHomeRequested;

    private RoomOperationsService Service => new(() => AppDbContextFactory.Create(_connectionString), _session);

    public FrmHopDong()
    {
        InitializeComponent();
        ConfigureGrid();
        StyleButtons();
        cboToa.Items.Add("Tất cả");
        cboTrangThai.Items.Add("Tất cả");
        cboTrangThai.Items.AddRange(ContractStatuses.Keys.ToArray());
        cboToa.SelectedIndex = cboTrangThai.SelectedIndex = 0;
        VisibleChanged += (_, _) => AdjustLayout();
        SizeChanged += (_, _) => AdjustLayout();
        lblRecordCount.TextChanged += (_, _) => AdjustLayout();
    }

    public FrmHopDong(string connectionString, AuthSession? session) : this()
    {
        _connectionString = connectionString;
        _session = session;
        btnChuyenPhong.Visible = btnGiaHan.Visible = btnTraPhong.Visible =
            AuthPolicy.Can(_session, AppPermission.Staff);

        Load += async (_, _) => await RefreshViewAsync();
        cboToa.SelectionChangeCommitted += async (_, _) => await ReloadAsync();
        cboTrangThai.SelectionChangeCommitted += async (_, _) => await ReloadAsync();
        txtTimKiem.KeyDown += Search_KeyDown;
        btnTim.Click += async (_, _) => await ReloadAsync();
        btnChuyenPhong.Click += async (_, _) => await TransferAsync();
        btnGiaHan.Click += async (_, _) => await RenewAsync();
        btnTraPhong.Click += async (_, _) => await CheckoutAsync();
        btnLichSu.Click += async (_, _) => await ShowHistoryAsync();
        btnLamMoi.Click += async (_, _) => await RefreshViewAsync();
        btnDong.Click += (_, _) => ReturnHomeRequested?.Invoke(this, EventArgs.Empty);
    }

    private void AdjustLayout()
    {
        if (!IsHandleCreated || !Visible || Disposing) return;
        int Px(int value) => LogicalToDeviceUnits(value);
        var minWidth = Px(560);
        // Dự phòng thanh cuộn dọc để việc hiện/ẩn thanh cuộn không làm đổi số dòng.
        var contentWidth = Math.Max(minWidth, Width - SystemInformation.VerticalScrollBarWidth)
            - tlpRoot.Padding.Horizontal;
        var filterWidth = contentWidth - grpFilters.Padding.Horizontal;
        // Giữ nhãn và bộ lọc đi cùng nhau khi khung làm việc bị thu hẹp.
        var compact = filterWidth < Px(880);
        cboToa.Width = Px(compact ? 88 : 160);
        cboTrangThai.Width = Px(compact ? 120 : 160);
        txtTimKiem.Width = Px(compact ? 184 : 292);
        txtTimKiem.PlaceholderText = compact
            ? "Mã HĐ, sinh viên, phòng"
            : "Mã HĐ, mã SV, tên sinh viên, mã phòng";
        var filterHeight = flpFilters.GetPreferredSize(new Size(filterWidth, 0)).Height;
        var filterRow = tlpRoot.RowStyles[1];
        filterRow.Height = Math.Max(Px(80), flpFilters.Top + filterHeight + grpFilters.Padding.Bottom)
            + grpFilters.Margin.Vertical;

        var actionsWidth = contentWidth - lblRecordCount.PreferredWidth;
        var buttonsWidth = flpActions.Controls.OfType<Button>().Where(b => b.Visible)
            .Sum(b => b.Width + b.Margin.Horizontal);
        flpActions.SetFlowBreak(btnLichSu, buttonsWidth > actionsWidth);
        var actionsHeight = flpActions.GetPreferredSize(new Size(actionsWidth, 0)).Height;

        // Chừa chỗ cho tiêu đề cột, ít nhất một dòng dữ liệu và thanh cuộn ngang.
        var minGridHeight = dgvHopDong.ColumnHeadersHeight + dgvHopDong.RowTemplate.Height
            + SystemInformation.HorizontalScrollBarHeight + 2;
        AutoScrollMinSize = new Size(minWidth, tlpRoot.Padding.Vertical + (int)tlpRoot.RowStyles[0].Height
            + (int)filterRow.Height + minGridHeight + actionsHeight);
        // Cập nhật vùng cuộn ngay khi số hàng bộ lọc hoặc nút thay đổi.
        PerformLayout();
    }

    private void StyleButtons()
    {
        foreach (var button in flpActions.Controls.OfType<Button>().Append(btnTim))
        {
            UITheme.StyleButton(button);
            // Giữ hiệu ứng của theme và màu nút của FrmPhong.
            if (button.Tag as string == "primary")
            {
                button.BackColor = Color.FromArgb(23, 101, 183);
                button.FlatAppearance.BorderColor = Color.FromArgb(17, 82, 151);
            }
            else if (button.Tag as string == "danger")
            {
                button.BackColor = BackColor;
                button.FlatAppearance.BorderColor = button.ForeColor = Color.FromArgb(163, 51, 60);
            }
            else
            {
                button.BackColor = BackColor;
                button.FlatAppearance.BorderColor = Color.FromArgb(169, 175, 184);
            }
        }
    }

    private void ConfigureGrid()
    {
        UITheme.StyleGrid(dgvHopDong);
        StandardPageStyle.EnableDoubleBuffering(dgvHopDong);
        dgvHopDong.AutoGenerateColumns = false;
        dgvHopDong.BackgroundColor = BackColor;
        dgvHopDong.GridColor = Color.FromArgb(216, 221, 230);
        dgvHopDong.ColumnHeadersHeight = 42;
        dgvHopDong.RowTemplate.Height = 44;
        dgvHopDong.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(249, 249, 253);

        var header = dgvHopDong.ColumnHeadersDefaultCellStyle;
        header.Font = new Font(Font, FontStyle.Bold);
        header.BackColor = header.SelectionBackColor = Color.FromArgb(231, 237, 248);
        header.ForeColor = header.SelectionForeColor = lblTitle.ForeColor;
        header.Padding = new Padding(10, 0, 0, 0);
        header.WrapMode = DataGridViewTriState.False;

        var cell = dgvHopDong.DefaultCellStyle;
        cell.Font = Font;
        cell.ForeColor = Color.FromArgb(45, 51, 59);
        cell.SelectionBackColor = Color.FromArgb(189, 221, 248);
        cell.SelectionForeColor = Color.FromArgb(35, 60, 80);
        cell.Padding = header.Padding;

        DataGridViewTextBoxColumn AddColumn(string property, string title, int weight, int minWidth)
        {
            var column = new DataGridViewTextBoxColumn
            {
                Name = property,
                DataPropertyName = property,
                HeaderText = title,
                FillWeight = weight,
                MinimumWidth = LogicalToDeviceUnits(minWidth),
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            dgvHopDong.Columns.Add(column);
            return column;
        }

        void AddMoneyColumn(string property, string title, int minWidth)
        {
            var column = AddColumn(property, title, 110, minWidth);
            column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            column.HeaderCell.Style.Padding = column.DefaultCellStyle.Padding = new Padding(0, 0, 10, 0);
            column.DefaultCellStyle.Format = "C0";
            column.DefaultCellStyle.FormatProvider = CultureInfo.GetCultureInfo("vi-VN");
        }

        AddColumn(nameof(ContractRoomRow.ContractId), "Mã hợp đồng", 115, 119);
        AddColumn(nameof(ContractRoomRow.StudentId), "Mã sinh viên", 100, 112);
        AddColumn(nameof(ContractRoomRow.StudentName), "Sinh viên", 155, 126);
        AddColumn(nameof(ContractRoomRow.RoomId), "Mã phòng", 80, 96);
        AddColumn(nameof(ContractRoomRow.BedId), "Mã giường", 95, 102);
        AddColumn(nameof(ContractRoomRow.Start), "Bắt đầu", 90, 95).DefaultCellStyle.Format = "dd/MM/yyyy";
        AddColumn(nameof(ContractRoomRow.End), "Kết thúc", 90, 95).DefaultCellStyle.Format = "dd/MM/yyyy";
        AddMoneyColumn(nameof(ContractRoomRow.RoomPrice), "Tiền/tháng", 103);
        AddColumn(nameof(ContractRoomRow.Status), "Trạng thái", 100, 97);
        AddMoneyColumn(nameof(ContractRoomRow.Outstanding), "Công nợ", 88);
        dgvHopDong.CellFormatting += FormatContractCell;
    }

    private void FormatContractCell(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.CellStyle is null) return;
        StatusKind kind;
        switch (dgvHopDong.Columns[e.ColumnIndex].Name)
        {
            case nameof(ContractRoomRow.Status) when e.Value is string status:
                kind = ContractStatuses.GetValueOrDefault(status.Trim(), StatusKind.Neutral);
                break;
            case nameof(ContractRoomRow.Outstanding) when e.Value is decimal amount && amount > 0:
                kind = StatusKind.Danger;
                break;
            default:
                return;
        }

        var (back, fore) = UITheme.StatusColors(kind);
        e.CellStyle.BackColor = e.CellStyle.SelectionBackColor = back;
        e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = fore;
    }

    private async void Search_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        e.SuppressKeyPress = true;
        await ReloadAsync();
    }

    public Task RefreshViewAsync() => ReloadAsync(reloadTowers: true);

    private async Task ReloadAsync(bool reloadTowers = false)
    {
        var version = ++_loadVersion;
        var service = Service;
        lblRecordCount.Text = "Đang tải...";
        try
        {
            if (reloadTowers || cboToa.Items.Count == 1)
            {
                var towers = await service.GetTowersAsync();
                if (IsDisposed || Disposing || version != _loadVersion) return;

                var previous = cboToa.SelectedItem;
                cboToa.Items.Clear();
                cboToa.Items.Add("Tất cả");
                cboToa.Items.AddRange(towers.Select(t => t.MaToa).ToArray());
                cboToa.SelectedIndex = previous is not null && cboToa.Items.Contains(previous)
                    ? cboToa.Items.IndexOf(previous) : 0;
            }

            var towerId = cboToa.SelectedIndex > 0 ? cboToa.SelectedItem as string : null;
            var status = cboTrangThai.SelectedIndex > 0 ? cboTrangThai.SelectedItem as string : null;
            var contracts = await service.GetContractsAsync(txtTimKiem.Text, towerId, status);
            // Không để kết quả truy vấn cũ ghi đè bộ lọc vừa chọn.
            if (IsDisposed || Disposing || version != _loadVersion) return;
            dgvHopDong.DataSource = contracts;
            lblRecordCount.Text = $"{contracts.Count} hợp đồng";
        }
        catch (Exception ex)
        {
            if (IsDisposed || Disposing || version != _loadVersion) return;
            dgvHopDong.DataSource = null;
            lblRecordCount.Text = "Lỗi tải dữ liệu";
            Error(ex);
        }
    }

    private ContractRoomRow? Selected() => dgvHopDong.CurrentRow?.DataBoundItem as ContractRoomRow;

    private async Task TransferAsync()
    {
        if (_busy) return;
        var row = Selected(); if (row is null) return;
        _busy = true;
        try
        {
            var beds = await Service.GetAvailableBedsAsync(row.ContractId);
            if (IsDisposed || Disposing) return;
            if (beds.Count == 0) { MessageBox.Show(this, "Không có giường trống phù hợp.", "Chuyển phòng"); return; }
            using var dialog = new BedPickerDialog(beds);
            if (dialog.ShowDialog(this) != DialogResult.OK || dialog.SelectedBed is null) return;
            var targetBed = dialog.SelectedBed.BedId;
            var checklist = await AssetService.GetChecklistAsync(row.ContractId);
            if (IsDisposed || Disposing) return;
            using var handover = new HandoverDialog(checklist, "Xác nhận chuyển phòng", async h =>
                await Service.TransferAsync(row.ContractId, targetBed, h.Note, h.AssetsInspected,
                    h.CompensationCollected, h.PaymentMethod, h.Items));
            if (handover.ShowDialog(this) != DialogResult.OK) return;
            await ReloadAsync();
            if (!IsDisposed && !Disposing)
                MessageBox.Show(this, "Đã lưu biên bản bàn giao phòng cũ, nhận phòng mới và cập nhật hợp đồng trong cùng transaction.", "Chuyển phòng", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { if (!IsDisposed && !Disposing) Error(ex, "Không thể chuyển phòng."); }
        finally { _busy = false; }
    }
    private async Task RenewAsync()
    {
        if (_busy) return;
        var row = Selected(); if (row is null) return;
        if (row.Outstanding > 0) { MessageBox.Show(this, $"Hợp đồng còn công nợ {row.Outstanding:N0} đồng. Cần thanh toán trước khi gia hạn.", "Chưa thể gia hạn", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        using var dialog = new RenewalDateDialog(row.End); if (dialog.ShowDialog(this) != DialogResult.OK) return;
        _busy = true;
        try
        {
            await Service.RenewAsync(row.ContractId, dialog.NewEndDate);
            if (IsDisposed || Disposing) return;
            await ReloadAsync();
            if (!IsDisposed && !Disposing)
                MessageBox.Show(this, "Đã gia hạn hợp đồng.", "Gia hạn", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { if (!IsDisposed && !Disposing) Error(ex, "Không thể gia hạn hợp đồng."); }
        finally { _busy = false; }
    }
    private async Task CheckoutAsync()
    {
        if (_busy) return;
        var row = Selected(); if (row is null) return;
        if (row.Outstanding > 0) { MessageBox.Show(this, $"Hợp đồng còn công nợ {row.Outstanding:N0} đồng. Cần thu đủ trước khi trả phòng.", "Chưa thể trả phòng", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        _busy = true;
        try
        {
            var checklist = await AssetService.GetChecklistAsync(row.ContractId);
            if (IsDisposed || Disposing) return;
            using var handover = new HandoverDialog(checklist, "Xác nhận trả phòng", async h =>
                await Service.CheckoutAsync(row.ContractId, h.Note, h.AssetsInspected,
                    h.CompensationCollected, h.PaymentMethod, h.Items));
            if (handover.ShowDialog(this) != DialogResult.OK) return;
            await ReloadAsync();
            if (!IsDisposed && !Disposing)
                MessageBox.Show(this, "Đã lưu biên bản bàn giao, thanh lý hợp đồng và cập nhật giường trống.", "Trả phòng", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { if (!IsDisposed && !Disposing) Error(ex, "Không thể trả phòng."); }
        finally { _busy = false; }
    }
    private RoomAssetHandoverService AssetService => new(() => AppDbContextFactory.Create(_connectionString), _session);
    private async Task ShowHistoryAsync()
    {
        if (_busy) return;
        var row = Selected(); if (row is null) return;
        _busy = true;
        try
        {
            var minutes = await AssetService.GetHistoryAsync(row.ContractId);
            if (IsDisposed || Disposing) return;
            var lines = new List<string>{$"Hợp đồng: {row.ContractId}",$"Sinh viên: {row.StudentName} ({row.StudentId})",$"Phòng/giường hiện tại: {row.RoomId} / {row.BedId}","",
                "LỊCH SỬ HỢP ĐỒNG",string.IsNullOrWhiteSpace(row.History)?"Chưa có ghi chú.":row.History!,"","BIÊN BẢN BÀN GIAO"};
            if (minutes.Count == 0) lines.Add("Chưa có biên bản chi tiết.");
            foreach (var minute in minutes.GroupBy(x => x.MinuteId).Select(x => x.First()))
            {
                lines.Add($"{minute.Type} — {minute.Date:dd/MM/yyyy HH:mm} — phòng {minute.RoomId}, giường {minute.BedId} — người lập: {minute.Recorder}");
                if (!string.IsNullOrWhiteSpace(minute.MinuteNote)) lines.Add($"  Ghi chú: {minute.MinuteNote}");
                foreach (var item in minutes.Where(x => x.MinuteId == minute.MinuteId && x.AssetName is not null))
                    lines.Add($"  • {item.AssetName}: {item.QuantityGiven} ({item.ConditionGiven}) → {item.QuantityNow} ({item.ConditionNow}); bồi thường {item.Compensation:N0} đ{(string.IsNullOrWhiteSpace(item.ItemNote) ? "" : $"; {item.ItemNote}")}");
            }
            using var dialog = new HandoverHistoryDialog(string.Join(Environment.NewLine, lines)); dialog.ShowDialog(this);
        }
        catch (Exception ex) { if (!IsDisposed && !Disposing) Error(ex, "Không thể tải lịch sử bàn giao."); }
        finally { _busy = false; }
    }
    private void Error(Exception ex, string fallback = "Không thể thực hiện thao tác trên hợp đồng.")
    {
        if (ex is not (InvalidOperationException or UnauthorizedAccessException))
            Log.Error(ex, "Lỗi thao tác hợp đồng");
        MessageBox.Show(this, ex is InvalidOperationException or UnauthorizedAccessException ? ex.Message : fallback, "Hợp đồng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}

internal static class ContractDialogLayout
{
    public static void ConfigurePicker(Form dialog, int width, string caption, Control input, string action)
    {
        StandardDialogStyle.ApplyDialogBase(dialog);
        dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
        dialog.AutoSize = true;
        dialog.AutoSizeMode = AutoSizeMode.GrowAndShrink;

        int gap = dialog.LogicalToDeviceUnits(UITheme.Gap);
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = StandardPageStyle.PageBack,
            ColumnCount = 1, RowCount = 3, Padding = new Padding(2 * gap, 2 * gap, 2 * gap, gap)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, dialog.LogicalToDeviceUnits(width)));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var label = new Label { Text = caption, AutoSize = true, Margin = new Padding(0, 0, 0, gap) };
        input.Margin = new Padding(0, 0, 0, gap);
        layout.Controls.Add(label, 0, 0);
        layout.Controls.Add(input, 0, 1);

        var confirm = new Button { Text = action, DialogResult = DialogResult.OK };
        AddActions(dialog, layout, confirm);
        dialog.AcceptButton = confirm;
    }

    public static void AddActions(Form dialog, TableLayoutPanel layout, Button confirm)
    {
        var cancel = new Button { Text = "Hủy", DialogResult = DialogResult.Cancel, CausesValidation = false };
        var dpi = dialog.DeviceDpi;
        StandardDialogStyle.StylePrimaryButton(confirm, dpi);
        StandardDialogStyle.StyleSecondaryButton(cancel, dpi);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill };
        StandardDialogStyle.StyleActionBar(actions, dpi);
        StandardDialogStyle.AddActionButtons(actions, dpi, cancel, confirm);

        layout.Controls.Add(actions, 0, layout.RowCount - 1);
        dialog.Controls.Add(layout);
        dialog.CancelButton = cancel;
        DialogLayout.Configure(dialog, layout, actions);
    }
}

internal sealed class RenewalDateDialog:Form
{
    private readonly DateTimePicker _end=new(){Format=DateTimePickerFormat.Custom,CustomFormat="dd/MM/yyyy",Dock=DockStyle.Top};
    public DateOnly NewEndDate=>DateOnly.FromDateTime(_end.Value);
    public RenewalDateDialog(DateOnly currentEnd)
    {
        Text = "Gia hạn hợp đồng";
        var min = DateTime.Today.AddDays(1);
        var current = currentEnd.ToDateTime(TimeOnly.MinValue);
        if (current >= min) min = current.AddDays(1);
        _end.MinDate = min;
        _end.Value = min;
        ContractDialogLayout.ConfigurePicker(this, 360,
            $"Hợp đồng kết thúc ngày {currentEnd:dd/MM/yyyy}.\r\nChọn ngày kết thúc mới", _end, "Gia hạn");
    }
}

internal sealed class BedPickerDialog:Form
{
    private readonly ComboBox _beds=new(){Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList,FormattingEnabled=true};
    public AvailableBedRow? SelectedBed=>_beds.SelectedItem as AvailableBedRow;
    public BedPickerDialog(List<AvailableBedRow> beds)
    {
        Text = "Chọn giường mới";
        _beds.Format += (_, e) =>
        {
            if (e.ListItem is AvailableBedRow bed)
                e.Value = $"{bed.RoomId} / {bed.BedId} • {bed.TowerName} • {bed.RoomPrice:N0} đ/tháng";
        };
        foreach (var bed in beds) _beds.Items.Add(bed);
        if (_beds.Items.Count > 0) _beds.SelectedIndex = 0;
        ContractDialogLayout.ConfigurePicker(this, 480, "Giường trống phù hợp", _beds, "Chuyển");
    }
}

internal sealed class HandoverDialog:Form
{
    private readonly DataGridView _assets=new(){Dock=DockStyle.Fill,AllowUserToAddRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,SelectionMode=DataGridViewSelectionMode.CellSelect,MultiSelect=false};
    private readonly Label _baselineNotice=new(){Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
    private readonly TextBox _note=new(){MaxLength=180,PlaceholderText="Ghi chú bàn giao hoặc mô tả hư hỏng/mất mát",Width=340};
    private readonly CheckBox _inspected=new(){Text="Đã kiểm tra tài sản và thiết bị phòng",AutoSize=true};
    private readonly CheckBox _collected=new(){Text="Đã lập biên bản và thực thu khoản bồi thường",AutoSize=true};
    private readonly ComboBox _method=new(){DropDownStyle=ComboBoxStyle.DropDownList};
    private readonly Label _compensationTotal=new(){AutoSize=true,Padding=new Padding(0,7,8,0)};
    public string? Note=>string.IsNullOrWhiteSpace(_note.Text)?null:_note.Text.Trim();
    public bool AssetsInspected=>_inspected.Checked;
    public bool CompensationCollected=>_collected.Checked;
    public string PaymentMethod=>_method.Text;
    public IReadOnlyList<HandoverAssetLine> Items { get; private set; } = [];

    private readonly Func<HandoverDialog, Task>? _onConfirm;
    private bool _saving;

    public HandoverDialog(HandoverChecklist checklist, string title, Func<HandoverDialog, Task>? onConfirm = null)
    {
        _onConfirm = onConfirm;
        Text = title;
        StandardDialogStyle.ApplyDialogBase(this);
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        ClientSize = new Size(1060, 680);
        MinimumSize = LogicalToDeviceUnits(new Size(640, 460));
        _method.Items.AddRange(["Tiền mặt","Chuyển khoản VietQR","Chuyển khoản ngân hàng"]);_method.SelectedIndex=0;
        _baselineNotice.Text=checklist.HasSavedBaseline
            ? $"Biên bản nhận phòng gốc: {checklist.BaselineDate:dd/MM/yyyy}. Kiểm tra số lượng và tình trạng thực tế từng món."
            : "Hợp đồng cũ chưa có biên bản nhận phòng. Số liệu danh mục hiện tại được nạp làm mốc; hãy đối chiếu hồ sơ giấy trước khi xác nhận.";
        _baselineNotice.ForeColor = checklist.HasSavedBaseline ? StandardPageStyle.BadgeSuccessFore : StandardPageStyle.BadgeWarningFore;
        StandardDialogStyle.StyleDialogGrid(_assets, DeviceDpi, editable: true);
        BuildAssetGrid(checklist.Items,checklist.HasSavedBaseline);
        var prompt=new Label{Text=$"Đối chiếu tài sản phòng {checklist.RoomId}, giường {checklist.BedId}. Số tiền bồi thường nhập theo từng tài sản.",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
        var add = Button("Thêm tài sản", AddAssetRow);
        StandardDialogStyle.StyleSecondaryButton(add, DeviceDpi);
        var inspection = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(4) };
        inspection.Controls.AddRange([_inspected, add]);
        var noteRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(4) };
        noteRow.Controls.AddRange([new Label { Text = "Ghi chú:", AutoSize = true, Padding = new Padding(0, 7, 0, 0) }, _note]);
        var payment = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(4) };
        var methodLabel = new Label { Text = "Phương thức thu:", AutoSize = true, Padding = new Padding(0, 7, 0, 0) };
        payment.Controls.AddRange([_collected, _compensationTotal, methodLabel, _method]);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), ColumnCount = 1, RowCount = 7 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        for (int i = 3; i < layout.RowCount; i++)
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(prompt, 0, 0);
        layout.Controls.Add(_baselineNotice, 0, 1);
        layout.Controls.Add(_assets, 0, 2);
        layout.Controls.Add(inspection, 0, 3);
        layout.Controls.Add(noteRow, 0, 4);
        layout.Controls.Add(payment, 0, 5);
        var save = new Button { Text = title };
        ContractDialogLayout.AddActions(this, layout, save);
        var cancel = CancelButton as Button;
        save.Click += async (_, _) =>
        {
            if (_saving) return;
            _assets.EndEdit();
            if (!_inspected.Checked) { MessageBox.Show(this, "Hãy xác nhận đã đối chiếu tài sản với biên bản.", "Bàn giao", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (!TryReadItems(out var items)) return;
            var hasDamage = items.Any(HasDamage); var total = items.Sum(x => x.Compensation);
            if (hasDamage && (total <= 0 || !_collected.Checked || (string.IsNullOrWhiteSpace(Note) && items.All(x => string.IsNullOrWhiteSpace(x.Note))))) { MessageBox.Show(this, "Có thiếu/hư hỏng: nhập tiền bồi thường cho tài sản, mô tả và xác nhận đã lập biên bản, thực thu.", "Bàn giao", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (!hasDamage && total > 0) { MessageBox.Show(this, "Chỉ nhập tiền bồi thường cho tài sản bị thiếu hoặc hư hỏng.", "Bàn giao", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            Items = items;
            if (_onConfirm is null)
            {
                DialogResult = DialogResult.OK;
                Close();
                return;
            }
            _saving = true;
            save.Enabled = false;
            if (cancel is not null) cancel.Enabled = false;
            UseWaitCursor = true;
            var saved = false;
            try
            {
                await _onConfirm(this);
                saved = true;
            }
            catch (Exception ex)
            {
                if (ex is not (InvalidOperationException or UnauthorizedAccessException))
                    Log.Error(ex, "Lỗi lưu biên bản bàn giao");
                if (!IsDisposed && !Disposing)
                    MessageBox.Show(this, ex is InvalidOperationException or UnauthorizedAccessException ? ex.Message : "Không lưu được biên bản bàn giao. Vui lòng thử lại.", "Bàn giao", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _saving = false;
                if (!IsDisposed && !Disposing)
                {
                    save.Enabled = true;
                    if (cancel is not null) cancel.Enabled = true;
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
        UpdateCompensationState();
    }

    private static Button Button(string text,Action action){var button=new Button{Text=text,AutoSize=true};button.Click+=(_,_)=>action();return button;}
    private void BuildAssetGrid(IReadOnlyList<HandoverAssetLine> items,bool fixedBaseline)
    {
        _assets.Columns.Add(new DataGridViewTextBoxColumn{Name="Name",HeaderText="Tài sản",FillWeight=145});
        _assets.Columns.Add(new DataGridViewTextBoxColumn{Name="Given",HeaderText="SL giao",FillWeight=55});
        _assets.Columns.Add(new DataGridViewTextBoxColumn{Name="Now",HeaderText="SL thực tế",FillWeight=65});
        _assets.Columns.Add(ConditionColumn("GivenCondition","Tình trạng giao"));
        _assets.Columns.Add(ConditionColumn("NowCondition","Tình trạng hiện tại"));
        _assets.Columns.Add(new DataGridViewTextBoxColumn{Name="Compensation",HeaderText="Bồi thường (đ)",FillWeight=85});
        _assets.Columns.Add(new DataGridViewTextBoxColumn{Name="Note",HeaderText="Ghi chú",FillWeight=125});
        _assets.CellValueChanged+=(_,_)=>UpdateCompensationState();_assets.RowsRemoved+=(_,_)=>UpdateCompensationState();
        _assets.DataError+=(_,e)=>e.ThrowException=false;
        _assets.UserDeletingRow += (_, e) =>
        {
            if (e.Row?.Tag as string == "baseline")
            {
                e.Cancel = true;
                MessageBox.Show(this, "Không được xóa dòng tài sản thuộc biên bản nhận phòng gốc.", "Bàn giao", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        };
        foreach (var item in items)
        {
            var index = _assets.Rows.Add(item.Name, item.QuantityGiven, item.QuantityNow, item.ConditionGiven, item.ConditionNow, item.Compensation, item.Note ?? "");
            if (fixedBaseline)
            {
                _assets.Rows[index].Tag = "baseline";
                _assets.Rows[index].Cells[0].ReadOnly = true;
                _assets.Rows[index].Cells[1].ReadOnly = true;
                _assets.Rows[index].Cells[3].ReadOnly = true;
            }
        }
    }
    private static DataGridViewComboBoxColumn ConditionColumn(string name,string header)
    {
        var column=new DataGridViewComboBoxColumn{Name=name,HeaderText=header,FillWeight=78,DisplayStyle=DataGridViewComboBoxDisplayStyle.DropDownButton};
        column.Items.AddRange("Tốt","Hư hỏng","Mất","Bảo trì");return column;
    }
    private void AddAssetRow()
    {
        var index=_assets.Rows.Add("",0,0,"Tốt","Tốt",0m,"");
        _assets.CurrentCell=_assets.Rows[index].Cells[0];_assets.BeginEdit(true);
    }
    private bool TryReadItems(out List<HandoverAssetLine> items)
    {
        items=[];
        foreach(DataGridViewRow row in _assets.Rows)
        {
            var name=Convert.ToString(row.Cells[0].Value)?.Trim();if(string.IsNullOrEmpty(name))continue;
            if (!int.TryParse(Convert.ToString(row.Cells[1].Value), out var given) || !int.TryParse(Convert.ToString(row.Cells[2].Value), out var now) || given < 0 || now < 0)
            { MessageBox.Show(this, $"Số lượng giao/trả của '{name}' phải là số nguyên không âm.", "Bàn giao", MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
            var compensationText = Convert.ToString(row.Cells[5].Value);
            var compensation = 0m;
            if (!string.IsNullOrWhiteSpace(compensationText) && !decimal.TryParse(compensationText, NumberStyles.Number, CultureInfo.CurrentCulture, out compensation))
            { MessageBox.Show(this, $"Tiền bồi thường của '{name}' không hợp lệ.", "Bàn giao", MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
            if (compensation < 0m)
            { MessageBox.Show(this, $"Tiền bồi thường của '{name}' không được âm.", "Bàn giao", MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
            items.Add(new HandoverAssetLine(name, given, now, Convert.ToString(row.Cells[3].Value) ?? "Tốt", Convert.ToString(row.Cells[4].Value) ?? "Tốt", compensation, Convert.ToString(row.Cells[6].Value)));
        }
        return true;
    }
    private static bool HasDamage(HandoverAssetLine item)=>item.QuantityNow<item.QuantityGiven||item.ConditionNow=="Mất"||(item.ConditionNow=="Hư hỏng"&&item.ConditionGiven!="Hư hỏng")||item.Compensation>0;
    private void UpdateCompensationState()
    {
        if(IsDisposed)return;
        var total=0m;var damaged=false;
        foreach(DataGridViewRow row in _assets.Rows)
        {
            if(row.IsNewRow)continue;
            var name=Convert.ToString(row.Cells[0].Value)?.Trim();
            int.TryParse(Convert.ToString(row.Cells[1].Value),out var given);int.TryParse(Convert.ToString(row.Cells[2].Value),out var now);
            var givenState=Convert.ToString(row.Cells[3].Value)??"Tốt";var nowState=Convert.ToString(row.Cells[4].Value)??"Tốt";
            decimal.TryParse(Convert.ToString(row.Cells[5].Value),NumberStyles.Number,CultureInfo.CurrentCulture,out var amount);total+=amount;
            if(!string.IsNullOrEmpty(name)&&(now<given||nowState=="Mất"||(nowState=="Hư hỏng"&&givenState!="Hư hỏng")||amount>0))damaged=true;
        }
        _compensationTotal.Text=$"Tổng bồi thường: {total:N0} đ";
        _collected.Enabled=damaged;_method.Enabled=damaged;
        if(!damaged)_collected.Checked=false;
    }
}

internal sealed class HandoverHistoryDialog:Form
{
    public HandoverHistoryDialog(string history)
    {
        Text = "Lịch sử hợp đồng và biên bản";
        StandardDialogStyle.ApplyDialogBase(this);
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        ClientSize = new Size(860, 620);
        MinimumSize = new Size(640, 420);
        var dpi = DeviceDpi;
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = StandardPageStyle.PageBack,
            Padding = new Padding(StandardPageStyle.Px(16, dpi)),
            ColumnCount = 1,
            RowCount = 2
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var content = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            WordWrap = true,
            BackColor = Color.White,
            ForeColor = StandardPageStyle.TitleColor,
            Font = StandardPageStyle.CreateBodyFont(),
            Text = history
        };
        var close = new Button { Text = "Đóng", DialogResult = DialogResult.OK };
        StandardDialogStyle.StyleSecondaryButton(close, dpi);
        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill };
        StandardDialogStyle.StyleActionBar(bar, dpi);
        close.Margin = Padding.Empty;
        bar.Controls.Add(close);
        root.Controls.Add(content, 0, 0);
        root.Controls.Add(bar, 0, 1);
        Controls.Add(root);
        AcceptButton = close;
        CancelButton = close;
    }
}
