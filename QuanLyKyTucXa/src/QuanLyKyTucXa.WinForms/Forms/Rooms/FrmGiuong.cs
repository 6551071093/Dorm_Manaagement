using System.Drawing;
using Serilog;
using QuanLyKyTucXa.Infrastructure.Security;
using QuanLyKyTucXa.Infrastructure.Services;
using QuanLyKyTucXa.WinForms.Helpers;

namespace QuanLyKyTucXa.WinForms.Forms.Rooms;

public sealed class FrmGiuong : Form
{
    private readonly string _connectionString;
    private readonly AuthSession? _session;
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill,
        AutoGenerateColumns = true
    };
    private readonly FlowLayoutPanel _roomMap = new()
    {
        Dock = DockStyle.Top,
        Height = 250,
        AutoScroll = true,
        WrapContents = true,
        Padding = new Padding(8),
        BackColor = Color.White
    };
    private readonly TextBox _search = new() { Width = 220, PlaceholderText = "Mã giường, phòng, tòa" };
    private readonly ComboBox _statusFilter = new() { Width = 140, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _status = new() { Width = 135, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Label _lblSelectedBed = new() { AutoSize = true, Text = "Chọn 1 giường bên dưới để đổi trạng thái" };
    private readonly Button _find = new() { Text = "Tìm" };
    private readonly Button _save = new() { Text = "Cập nhật trạng thái" };
    private readonly Button _add = new() { Text = "Thêm giường" };
    private readonly Button _delete = new() { Text = "Xóa giường" };
    private readonly Button _assets = new() { Text = "Tài sản phòng" };
    private readonly Button _refresh = new() { Name = "btnLamMoi", Text = "Làm mới" };
    private readonly Button _close = new() { Text = "Đóng" };
    private readonly Label _lblCount = new() { AutoSize = true, Text = "0 giường" };
    private readonly ToolTip _bedToolTip = new();
    private bool _busy;

    public event EventHandler? ReturnHomeRequested;

    private RoomOperationsService Service => new(
        () => QuanLyKyTucXa.Infrastructure.Data.Context.AppDbContextFactory.Create(_connectionString), _session);

    public FrmGiuong(string connectionString, AuthSession? session)
    {
        _connectionString = connectionString;
        _session = session;
        Text = "Quản lý giường";
        Width = 1140;
        Height = 760;
        StartPosition = FormStartPosition.CenterParent;
        KeyPreview = true;
        _statusFilter.Items.AddRange(["Tất cả", "Trống", "Đang sử dụng", "Hỏng", "Bảo trì"]);
        _statusFilter.SelectedIndex = 0;
        _status.Items.AddRange(["Trống", "Hỏng", "Bảo trì"]);
        _status.SelectedIndex = 0;
        BuildUi();
        Load += async (_, _) => await ReloadAsync();
    }

    public Task RefreshViewAsync() => ReloadAsync();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _bedToolTip.Dispose();
        }
        base.Dispose(disposing);
    }

    private void BuildUi()
    {
        StandardPageStyle.StyleGrid(_grid, DeviceDpi);
        _grid.SelectionChanged += (_, _) => UpdateEditor();
        _grid.DataBindingComplete += (_, _) => { SetGridHeaders(); UpdateEditor(); };
        _grid.CellFormatting += (_, e) => StandardPageStyle.ApplyStatusBadge(_grid, e, "Status");

        var filterFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(0, StandardPageStyle.Px(4, DeviceDpi), 0, 0)
        };
        _search.Margin = new Padding(0, StandardPageStyle.Px(4, DeviceDpi), StandardPageStyle.Px(8, DeviceDpi), 0);
        _search.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await ReloadAsync();
        };
        var filterStatusLabel = new Label { Text = "Lọc trạng thái", AutoSize = true, Margin = new Padding(StandardPageStyle.Px(4, DeviceDpi), StandardPageStyle.Px(8, DeviceDpi), StandardPageStyle.Px(6, DeviceDpi), 0) };
        _statusFilter.Margin = new Padding(0, StandardPageStyle.Px(4, DeviceDpi), StandardPageStyle.Px(12, DeviceDpi), 0);
        StandardPageStyle.StylePrimaryButton(_find, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_save, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_refresh, DeviceDpi);
        _find.Margin = new Padding(0, StandardPageStyle.Px(2, DeviceDpi), StandardPageStyle.Px(8, DeviceDpi), 0);
        _refresh.Margin = new Padding(0, StandardPageStyle.Px(2, DeviceDpi), 0, 0);

        _find.Click += async (_, _) => await ReloadAsync();
        _statusFilter.SelectionChangeCommitted += async (_, _) => await ReloadAsync();
        _refresh.Click += async (_, _) => await ReloadAsync();

        filterFlow.Controls.AddRange([_search, _find, filterStatusLabel, _statusFilter, _refresh]);

        var canConfigure = AuthPolicy.Can(_session, AppPermission.ConfigureRooms);
        var statusBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = Color.FromArgb(238, 243, 250),
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(StandardPageStyle.Px(10, DeviceDpi), StandardPageStyle.Px(6, DeviceDpi), StandardPageStyle.Px(10, DeviceDpi), StandardPageStyle.Px(6, DeviceDpi)),
            Visible = canConfigure
        };
        _lblSelectedBed.ForeColor = StandardPageStyle.TitleColor;
        _lblSelectedBed.Margin = new Padding(0, StandardPageStyle.Px(7, DeviceDpi), StandardPageStyle.Px(16, DeviceDpi), 0);
        var targetStatusLabel = new Label
        {
            Text = "Đổi trạng thái:",
            AutoSize = true,
            Margin = new Padding(0, StandardPageStyle.Px(7, DeviceDpi), StandardPageStyle.Px(6, DeviceDpi), 0)
        };
        _status.Margin = new Padding(0, StandardPageStyle.Px(3, DeviceDpi), StandardPageStyle.Px(8, DeviceDpi), 0);
        _status.SelectedIndexChanged += (_, _) => UpdateStatusButton();
        _save.Margin = new Padding(0, StandardPageStyle.Px(1, DeviceDpi), 0, 0);
        _save.Click += async (_, _) => await SaveAsync();
        statusBar.Controls.AddRange([_lblSelectedBed, targetStatusLabel, _status, _save]);

        var legend = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = false,
            Height = StandardPageStyle.Px(36, DeviceDpi),
            Padding = new Padding(StandardPageStyle.Px(8, DeviceDpi), StandardPageStyle.Px(7, DeviceDpi), 0, 0),
            ForeColor = StandardPageStyle.MutedColor,
            TextAlign = ContentAlignment.MiddleLeft,
            Text = "Sơ đồ giường  •  Xanh: trống     Đỏ: đang sử dụng     Cam: hỏng     Xám: bảo trì"
        };

        var body = new Panel { Dock = DockStyle.Fill, BackColor = StandardPageStyle.PageBack };
        body.Controls.Add(_grid);
        body.Controls.Add(statusBar);
        body.Controls.Add(_roomMap);
        body.Controls.Add(legend);

        StandardPageStyle.StylePrimaryButton(_add, DeviceDpi);
        StandardPageStyle.StyleDangerButton(_delete, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_assets, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_close, DeviceDpi);

        _add.Click += async (_, _) => await AddAsync();
        _add.Visible = AuthPolicy.Can(_session, AppPermission.ConfigureRooms);
        _delete.Click += async (_, _) => await DeleteAsync();
        _delete.Visible = AuthPolicy.Can(_session, AppPermission.DeleteRooms);
        _assets.Click += async (_, _) => await ManageAssetsAsync();
        _assets.Visible = AuthPolicy.Can(_session, AppPermission.ManageRooms);
        _close.Click += (_, _) => ReturnHomeRequested?.Invoke(this, EventArgs.Empty);

        StandardPageStyle.CreateFourRowShell(
            this,
            "Quản lý giường",
            filterFlow,
            body,
            _lblCount,
            [_close, _delete, _assets, _add]);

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
        SetHeader("BedId", "Mã giường");
        SetHeader("RoomId", "Mã phòng");
        SetHeader("TowerName", "Tòa nhà");
        SetHeader("BedName", "Tên giường");
        SetHeader("Position", "Vị trí");
        SetHeader("Status", "Trạng thái");
    }

    private void SetHeader(string property, string title)
    {
        if (_grid.Columns[property] is { } column) column.HeaderText = title;
    }

    private async Task ReloadAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var beds = await Service.GetBedsAsync(_search.Text, _statusFilter.SelectedItem as string);
            if (IsDisposed || Disposing) return;
            _grid.DataSource = beds;
            _lblCount.Text = $"{beds.Count:N0} giường";
            RenderRoomMap(beds);
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing) ShowError(ex, "Không tải được danh sách giường.");
        }
        finally
        {
            _busy = false;
            if (!IsDisposed && !Disposing) UpdateEditor();
        }
    }

    private void RenderRoomMap(List<BedManagementRow> beds)
    {
        _roomMap.SuspendLayout();
        try
        {
            while (_roomMap.Controls.Count > 0)
            {
                var control = _roomMap.Controls[0];
                _roomMap.Controls.RemoveAt(0);
                control.Dispose();
            }
            foreach (var room in beds.GroupBy(x => new { x.RoomId, x.TowerName })
                         .OrderBy(x => x.Key.TowerName).ThenBy(x => x.Key.RoomId))
            {
                var card = new GroupBox
                {
                    Text = $"Phòng {room.Key.RoomId}  •  {room.Key.TowerName}",
                    Width = 350,
                    Height = 215,
                    Margin = new Padding(5),
                    Padding = new Padding(7)
                };
                var bedsPanel = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    AutoScroll = true,
                    WrapContents = true,
                    Padding = new Padding(2)
                };
                foreach (var bed in room.OrderBy(x => x.BedId))
                {
                    var color = bed.Status switch
                    {
                        "Trống" => Color.FromArgb(211, 239, 218),
                        "Đang sử dụng" => Color.FromArgb(250, 214, 216),
                        "Hỏng" => Color.FromArgb(255, 226, 194),
                        "Bảo trì" => Color.FromArgb(224, 228, 233),
                        _ => Color.White
                    };
                    var tile = new Button
                    {
                        Text = $"{bed.BedName}\n{bed.Status}",
                        Tag = bed.BedId,
                        Width = 132,
                        Height = 48,
                        Margin = new Padding(3),
                        BackColor = color,
                        UseVisualStyleBackColor = false,
                        FlatStyle = FlatStyle.Flat,
                        AccessibleName = $"{bed.RoomId}, {bed.BedName}, {bed.Status}"
                    };
                    tile.FlatAppearance.BorderColor = Color.FromArgb(185, 194, 205);
                    tile.Click += (_, _) => SelectBed(bed.BedId);
                    _bedToolTip.SetToolTip(tile, $"{bed.BedId} — {bed.RoomId} — {bed.Status}");
                    bedsPanel.Controls.Add(tile);
                }
                card.Controls.Add(bedsPanel);
                _roomMap.Controls.Add(card);
            }
        }
        finally
        {
            _roomMap.ResumeLayout(true);
        }
    }

    private void SelectBed(string bedId)
    {
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.DataBoundItem is not BedManagementRow bed || bed.BedId != bedId) continue;
            _grid.ClearSelection();
            _grid.CurrentCell = row.Cells[0];
            row.Selected = true;
            _grid.FirstDisplayedScrollingRowIndex = row.Index;
            _grid.Focus();
            return;
        }
    }

    private void UpdateEditor()
    {
        var bed = _grid.CurrentRow?.DataBoundItem as BedManagementRow;
        _add.Enabled = !_busy && AuthPolicy.Can(_session, AppPermission.ConfigureRooms);
        _delete.Enabled = bed?.Status == "Trống";
        if (bed is null)
        {
            _lblSelectedBed.Text = "Chọn 1 giường bên dưới để đổi trạng thái";
            _status.Enabled = false;
            _status.SelectedIndex = -1;
        }
        else if (bed.Status == "Đang sử dụng")
        {
            _lblSelectedBed.Text = $"Giường đang chọn: {bed.BedId} (Đang sử dụng — đổi qua Hợp đồng)";
            _status.Enabled = false;
            _status.SelectedIndex = -1;
        }
        else
        {
            _lblSelectedBed.Text = $"Giường đang chọn: {bed.BedId} ({bed.Status})";
            _status.Enabled = true;
            if (_status.Items.Contains(bed.Status)) _status.SelectedItem = bed.Status;
            else _status.SelectedIndex = 0;
        }
        UpdateStatusButton();
    }

    private void UpdateStatusButton()
    {
        var bed = _grid.CurrentRow?.DataBoundItem as BedManagementRow;
        var targetStatus = _status.SelectedItem as string;
        _save.Enabled = bed is not null && bed.Status != "Đang sử dụng"
            && targetStatus is not null && targetStatus != bed.Status;
    }

    private async Task AddAsync()
    {
        if (_busy) return;
        var currentBed = _grid.CurrentRow?.DataBoundItem as BedManagementRow;
        List<BedAdditionRoomOption> rooms;
        try
        {
            rooms = await Service.GetRoomsForBedAdditionAsync();
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing) ShowError(ex, "Không tải được danh sách phòng.");
            return;
        }
        if (IsDisposed || Disposing) return;
        if (rooms.Count == 0)
        {
            MessageBox.Show(this, "Chưa có phòng đang hoạt động để thêm giường.", "Giường", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        using var dialog = new BedPositionDialog(rooms, currentBed?.RoomId);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.SelectedRoomId is null) return;
        try
        {
            await Service.AddBedAsync(dialog.SelectedRoomId, dialog.Position!);
            await ReloadAsync();
            if (!IsDisposed && !Disposing)
                MessageBox.Show(this, $"Đã thêm giường mới ({dialog.Position}) vào phòng {dialog.SelectedRoomId}.", "Giường", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async Task DeleteAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not BedManagementRow bed) return;
        if (MessageBox.Show(this, $"Xóa giường {bed.BedId}? Chỉ xóa được giường trống chưa có lịch sử hợp đồng.",
                "Xác nhận xóa", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        try
        {
            await Service.DeleteBedAsync(bed.BedId);
            await ReloadAsync();
            if (!IsDisposed && !Disposing)
                MessageBox.Show(this, $"Đã xóa giường {bed.BedId}.", "Giường", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async Task SaveAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not BedManagementRow bed) return;
        var targetStatus = _status.SelectedItem as string;
        if (targetStatus is null || bed.Status == "Đang sử dụng" || targetStatus == bed.Status) return;
        try
        {
            await Service.SetBedConditionAsync(bed.BedId, targetStatus);
            await ReloadAsync();
            if (!IsDisposed && !Disposing)
                MessageBox.Show(this, $"Đã cập nhật trạng thái giường {bed.BedId} thành \"{targetStatus}\".", "Giường", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async Task ManageAssetsAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not BedManagementRow bed) return;
        using var dialog = new RoomAssetsDialog(_connectionString, _session, bed.RoomId);
        dialog.ShowDialog(this);
    }

    private void ShowError(Exception ex, string fallback = "Không thực hiện được thao tác trên giường.")
    {
        if (ex is not (InvalidOperationException or UnauthorizedAccessException))
            Log.Error(ex, "Lỗi thao tác giường");
        MessageBox.Show(this, ex is InvalidOperationException or UnauthorizedAccessException ? ex.Message : fallback, "Giường", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}

internal sealed class BedPositionDialog : Form
{
    private readonly ComboBox _room = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, FormattingEnabled = true };
    private readonly RadioButton _lower = new() { Text = "Tầng dưới", AutoSize = true, Checked = true };
    private readonly RadioButton _upper = new() { Text = "Tầng trên", AutoSize = true };
    private readonly Label _note = new() { AutoSize = true };
    private readonly Button _save = new() { Text = "Thêm giường" };
    private readonly Button _cancel = new() { Text = "Hủy", DialogResult = DialogResult.Cancel };

    public string? SelectedRoomId => (_room.SelectedItem as BedAdditionRoomOption)?.MaPhong;
    public string? Position => _lower.Checked ? "Tầng dưới" : _upper.Checked ? "Tầng trên" : null;

    public BedPositionDialog(IReadOnlyList<BedAdditionRoomOption> rooms, string? defaultRoomId)
    {
        Text = "Thêm giường mới";
        StandardDialogStyle.ApplyDialogBase(this);
        FormBorderStyle = FormBorderStyle.FixedDialog;

        var dpi = DeviceDpi;
        int Px(int value) => StandardPageStyle.Px(value, dpi);

        ClientSize = new Size(Px(530), Px(235));

        _room.DropDownWidth = Px(400);
        _room.Margin = new Padding(0, Px(6), 0, Px(8));
        _room.Format += (_, e) =>
        {
            if (e.ListItem is BedAdditionRoomOption r)
                e.Value = $"{r.MaPhong} • {r.TenToa} ({r.SoGiuongHienTai}/8 giường)";
        };
        foreach (var room in rooms) _room.Items.Add(room);
        var defaultIndex = -1;
        if (!string.IsNullOrWhiteSpace(defaultRoomId))
        {
            for (var i = 0; i < rooms.Count; i++)
            {
                if (string.Equals(rooms[i].MaPhong, defaultRoomId, StringComparison.OrdinalIgnoreCase))
                {
                    defaultIndex = i;
                    break;
                }
            }
        }
        if (defaultIndex < 0)
        {
            for (var i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].SoGiuongHienTai < 8)
                {
                    defaultIndex = i;
                    break;
                }
            }
        }
        if (rooms.Count > 0) _room.SelectedIndex = defaultIndex >= 0 ? defaultIndex : 0;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = StandardPageStyle.PageBack,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(Px(20), Px(18), Px(20), Px(16))
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var fields = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = StandardPageStyle.PageBack,
            ColumnCount = 2,
            RowCount = 3,
            Margin = Padding.Empty
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(115)));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var positionFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            BackColor = StandardPageStyle.PageBack,
            Margin = new Padding(0, Px(6), 0, Px(8))
        };
        _lower.Margin = new Padding(0, Px(2), Px(24), 0);
        _upper.Margin = new Padding(0, Px(2), 0, 0);
        positionFlow.Controls.Add(_lower);
        positionFlow.Controls.Add(_upper);

        _note.Margin = new Padding(0, Px(8), 0, Px(6));

        fields.Controls.Add(CreateCaption("Phòng *", dpi), 0, 0);
        fields.Controls.Add(_room, 1, 0);
        fields.Controls.Add(CreateCaption("Vị trí *", dpi), 0, 1);
        fields.Controls.Add(positionFlow, 1, 1);
        fields.Controls.Add(CreateCaption("Trạng thái", dpi), 0, 2);
        fields.Controls.Add(_note, 1, 2);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill };
        StandardDialogStyle.StyleActionBar(actions, dpi);
        StandardDialogStyle.StyleSecondaryButton(_cancel, dpi);
        StandardDialogStyle.StylePrimaryButton(_save, dpi);
        _save.Click += (_, _) =>
        {
            if (_room.SelectedItem is not BedAdditionRoomOption room)
            {
                MessageBox.Show(this, "Hãy chọn phòng cần thêm giường.", "Thiếu phòng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _room.Focus();
                return;
            }
            if (room.SoGiuongHienTai >= 8)
            {
                MessageBox.Show(this, $"Phòng {room.MaPhong} đã đủ tối đa 8/8 giường. Hãy chọn phòng khác.", "Đã đạt giới hạn", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _room.Focus();
                return;
            }
            if (Position is null)
            {
                MessageBox.Show(this, "Hãy chọn Tầng dưới hoặc Tầng trên.", "Thiếu vị trí", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _lower.Focus();
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        };
        StandardDialogStyle.AddActionButtons(actions, dpi, _cancel, _save);

        _room.SelectedIndexChanged += (_, _) => UpdateRoomNote();
        UpdateRoomNote();

        root.Controls.Add(fields, 0, 0);
        root.Controls.Add(actions, 0, 1);
        Controls.Add(root);
        AcceptButton = _save;
        CancelButton = _cancel;

        void FitDialogHeight()
        {
            var currentDpi = DeviceDpi;
            int Scale(int value) => StandardPageStyle.Px(value, currentDpi);
            var targetWidth = Scale(530);
            var contentWidth = Math.Max(Scale(260), targetWidth - root.Padding.Horizontal);
            fields.PerformLayout();
            actions.PerformLayout();
            var fieldsHeight = fields.GetPreferredSize(new Size(contentWidth, 0)).Height;
            var actionsHeight = actions.GetPreferredSize(new Size(contentWidth, 0)).Height;
            var targetHeight = root.Padding.Vertical + fieldsHeight + actionsHeight + Scale(14);
            ClientSize = new Size(targetWidth, targetHeight);
            MinimumSize = Size;
        }

        Load += (_, _) => FitDialogHeight();
        DpiChanged += (_, _) => FitDialogHeight();
        Shown += (_, _) => _room.Focus();
    }

    private static Label CreateCaption(string text, int dpi) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(0, StandardPageStyle.Px(6, dpi), StandardPageStyle.Px(8, dpi), StandardPageStyle.Px(6, dpi))
    };

    private void UpdateRoomNote()
    {
        if (_room.SelectedItem is not BedAdditionRoomOption room)
        {
            _note.Text = "Mặc định: Trống";
            _note.ForeColor = StandardPageStyle.MutedColor;
            _save.Enabled = false;
            return;
        }

        if (room.SoGiuongHienTai >= 8)
        {
            _note.Text = "Phòng đã đủ 8/8 giường — hãy chọn phòng khác";
            _note.ForeColor = StandardPageStyle.BadgeWarningFore;
            _save.Enabled = false;
        }
        else
        {
            _note.Text = $"Mặc định: Trống  •  Sau khi thêm: {room.SoGiuongHienTai + 1}/8 giường";
            _note.ForeColor = StandardPageStyle.MutedColor;
            _save.Enabled = true;
        }
    }
}

internal sealed class RoomAssetsDialog : Form
{
    private const string DisplayCodeColumn = "DisplayCode";
    private readonly string _connectionString;
    private readonly AuthSession? _session;
    private readonly string _roomId;
    private int? _selectedAssetId;
    private bool _resettingFields;
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AutoGenerateColumns = true,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false
    };
    private readonly TextBox _name = new() { Width = 210, PlaceholderText = "Tên tài sản" };
    private readonly NumericUpDown _quantity = new() { Width = 90, Minimum = 1, Maximum = 10000, Value = 1, ThousandsSeparator = true };
    private readonly ComboBox _condition = new() { Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _note = new() { Width = 230, MaxLength = 255, PlaceholderText = "Ghi chú" };
    private RoomAssetHandoverService Service => new(() => QuanLyKyTucXa.Infrastructure.Data.Context.AppDbContextFactory.Create(_connectionString), _session);

    public RoomAssetsDialog(string connectionString, AuthSession? session, string roomId)
    {
        _connectionString = connectionString;
        _session = session;
        _roomId = roomId;
        Text = $"Tài sản phòng {_roomId}";
        StandardDialogStyle.ApplyDialogBase(this);
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        ClientSize = new Size(980, 580);
        MinimumSize = new Size(820, 500);
        var dpi = DeviceDpi;
        _condition.Items.AddRange(["Tốt", "Hư hỏng", "Bảo trì"]);
        _condition.SelectedIndex = 0;
        StandardDialogStyle.StyleDialogGrid(_grid, dpi);
        _grid.AutoGenerateColumns = true;
        _grid.DataBindingComplete += (_, _) => SetHeaders();
        _grid.SelectionChanged += (_, _) => SelectCurrent();
        _grid.Sorted += (_, _) => UpdateDisplayedCodes();

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = StandardPageStyle.PageBack,
            Padding = new Padding(StandardPageStyle.Px(16, dpi)),
            ColumnCount = 1,
            RowCount = 3
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var fields = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = StandardPageStyle.PageBack,
            Padding = new Padding(0, 0, 0, StandardPageStyle.Px(8, dpi))
        };
        fields.Controls.AddRange([
            new Label { Text = "Tên", AutoSize = true, Margin = new Padding(0, 6, 6, 4) }, _name,
            new Label { Text = "Số lượng", AutoSize = true, Margin = new Padding(8, 6, 6, 4) }, _quantity,
            _condition, _note
        ]);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill };
        StandardDialogStyle.StyleActionBar(actions, dpi);
        var add = Button("Thêm mới", ResetFields);
        var save = Button("Lưu", async () => await SaveAsync());
        var delete = Button("Xóa", async () => await DeleteAsync());
        var refresh = Button("Làm mới", async () => await ReloadAsync());
        var close = Button("Đóng", Close);
        StandardDialogStyle.StyleSecondaryButton(add, dpi);
        StandardDialogStyle.StylePrimaryButton(save, dpi);
        StandardDialogStyle.StyleDangerButton(delete, dpi);
        StandardDialogStyle.StyleSecondaryButton(refresh, dpi);
        StandardDialogStyle.StyleSecondaryButton(close, dpi);
        add.Visible = save.Visible = AuthPolicy.Can(_session, AppPermission.ConfigureRooms);
        delete.Visible = AuthPolicy.Can(_session, AppPermission.DeleteRooms);
        StandardDialogStyle.AddActionButtons(actions, dpi, close, refresh, delete, save, add);

        root.Controls.Add(fields, 0, 0);
        root.Controls.Add(_grid, 0, 1);
        root.Controls.Add(actions, 0, 2);
        Controls.Add(root);
        CancelButton = close;
        Load += async (_, _) => await ReloadAsync();
    }

    private static Button Button(string text, Action action)
    {
        var button = new Button { Text = text, AutoSize = true };
        button.Click += (_, _) => action();
        return button;
    }

    private void SetHeaders()
    {
        if (_grid.Columns["AssetId"] is { } idColumn) idColumn.Visible = false;
        if (!_grid.Columns.Contains(DisplayCodeColumn))
        {
            _grid.Columns.Insert(0, new DataGridViewTextBoxColumn
            {
                Name = DisplayCodeColumn,
                HeaderText = "Mã",
                ReadOnly = true,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
        }
        Header("RoomId", "Phòng"); Header("Name", "Tên tài sản");
        Header("Quantity", "Số lượng"); Header("Condition", "Tình trạng"); Header("Note", "Ghi chú");
        UpdateDisplayedCodes();
    }

    private void UpdateDisplayedCodes()
    {
        if (!_grid.Columns.Contains(DisplayCodeColumn)) return;
        for (var i = 0; i < _grid.Rows.Count; i++)
        {
            var row = _grid.Rows[i];
            if (!row.IsNewRow) row.Cells[DisplayCodeColumn].Value = i + 1;
        }
    }

    private void Header(string key, string value)
    {
        if (_grid.Columns[key] is { } column) column.HeaderText = value;
    }

    private async Task ReloadAsync()
    {
        try { _grid.DataSource = await Service.GetRoomAssetsAsync(_roomId); }
        catch (Exception ex) { ShowError(ex); }
    }

    private void SelectCurrent()
    {
        if (_resettingFields || _grid.CurrentRow?.DataBoundItem is not RoomAssetRow row) return;
        _selectedAssetId = row.AssetId;
        _name.Text = row.Name;
        _quantity.Value = row.Quantity;
        _condition.SelectedItem = row.Condition;
        _note.Text = row.Note ?? "";
    }

    private void ResetFields()
    {
        _resettingFields = true;
        try
        {
            _selectedAssetId = null;
            _grid.ClearSelection();
            _grid.CurrentCell = null;
            _name.Clear();
            _quantity.Value = 1;
            _condition.SelectedItem = "Tốt";
            _note.Clear();
        }
        finally { _resettingFields = false; }
        _name.Focus();
    }

    private async Task SaveAsync()
    {
        var isNew = _selectedAssetId is null;
        var assetName = _name.Text.Trim();
        try
        {
            await Service.SaveRoomAssetAsync(new RoomAssetRow(_selectedAssetId ?? 0, _roomId, _name.Text,
                (int)_quantity.Value, _condition.Text, _note.Text), isNew);
            await ReloadAsync();
            ResetFields();
            if (!IsDisposed && !Disposing)
                MessageBox.Show(this, isNew ? $"Đã thêm tài sản '{assetName}'." : $"Đã cập nhật tài sản '{assetName}'.", "Tài sản phòng", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async Task DeleteAsync()
    {
        if (_selectedAssetId is not int id) return;
        var assetName = _name.Text;
        if (MessageBox.Show(this, $"Xóa tài sản '{assetName}' khỏi phòng {_roomId}? Biên bản cũ vẫn được lưu.",
                "Xác nhận xóa", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        try
        {
            await Service.DeleteRoomAssetAsync(id, _roomId);
            await ReloadAsync();
            ResetFields();
            if (!IsDisposed && !Disposing)
                MessageBox.Show(this, $"Đã xóa tài sản '{assetName}'.", "Tài sản phòng", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void ShowError(Exception ex) => MessageBox.Show(this, ex.Message, "Tài sản phòng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
