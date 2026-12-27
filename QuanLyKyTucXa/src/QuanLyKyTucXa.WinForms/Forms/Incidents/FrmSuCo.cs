using Serilog;
using QuanLyKyTucXa.WinForms.Helpers;
using QuanLyKyTucXa.Infrastructure.Data.Context;
using QuanLyKyTucXa.Infrastructure.Security;
using QuanLyKyTucXa.Infrastructure.Services;

namespace QuanLyKyTucXa.WinForms.Forms.Incidents;

/// <summary>
/// Màn hình tiếp nhận, theo dõi xử lý và ghi nhận chi phí sửa chữa sự cố cơ sở vật chất.
/// </summary>
public sealed class FrmSuCo : Form
{
    private readonly string _connectionString;
    private readonly AuthSession? _session;
    private bool _loading;

    private TableLayoutPanel _root = null!;
    private Label _lblTitle = null!;
    private GroupBox _grpFilters = null!;
    private FlowLayoutPanel _flpFilters = null!;
    private Panel _pnlBottom = null!;

    private readonly ComboBox _cboTrangThai = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _cboUuTien = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtKeyword = new() { PlaceholderText = "Phòng, tiêu đề, sinh viên, người xử lý..." };
    private readonly Button _btnTim = new() { Text = "Tìm kiếm", Tag = "primary" };
    private readonly Button _btnLamMoi = new() { Name = "btnLamMoi", Text = "Làm mới" };

    private readonly DataGridView _dgvSuCo = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        MultiSelect = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
    };

    private readonly Button _btnThem = new() { Text = "+ Tiếp nhận sự cố", Tag = "primary" };
    private readonly Button _btnXuLy = new() { Text = "Cập nhật xử lý" };
    private readonly Button _btnXoa = new() { Text = "Xóa", Tag = "danger" };
    private readonly Button _btnDong = new() { Text = "Đóng" };
    private readonly Label _lblCount = new() { AutoSize = true, Tag = "muted" };

    public event EventHandler? ReturnHomeRequested;

    public int VisibleIncidentCount => _dgvSuCo.Rows.Count;

    private SuCoService Service => new(() => AppDbContextFactory.Create(_connectionString), _session);

    public FrmSuCo(string connectionString, AuthSession? session = null)
    {
        _connectionString = connectionString;
        _session = session;
        Text = "Quản lý sự cố";
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        BuildUi();
        StandardPageStyle.StylePageForm(this);
        StandardPageStyle.StyleGrid(_dgvSuCo, DeviceDpi);
        _lblTitle.Font = StandardPageStyle.CreateTitleFont();
        _lblTitle.ForeColor = StandardPageStyle.TitleColor;
        _lblCount.Font = StandardPageStyle.CreateBodyFont();
        _lblCount.ForeColor = StandardPageStyle.MutedColor;
        StandardPageStyle.StylePrimaryButton(_btnTim, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_btnLamMoi, DeviceDpi);
        StandardPageStyle.StylePrimaryButton(_btnThem, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_btnXuLy, DeviceDpi);
        StandardPageStyle.StyleDangerButton(_btnXoa, DeviceDpi);
        StandardPageStyle.StyleSecondaryButton(_btnDong, DeviceDpi);
        Load += async (_, _) => await RefreshViewAsync();
    }

    public Task RefreshViewAsync() => LoadDataAsync();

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

        _lblTitle = new Label
        {
            Text = "Quản lý sự cố",
            Dock = DockStyle.Fill,
            Tag = "title",
            TextAlign = ContentAlignment.MiddleLeft
        };
        _root.Controls.Add(_lblTitle, 0, 0);

        _grpFilters = new GroupBox { Text = "Bộ lọc", Dock = DockStyle.Fill };
        _flpFilters = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };

        _cboTrangThai.Items.Add("Tất cả");
        _cboTrangThai.Items.AddRange(SuCoService.StatusOptions);
        _cboTrangThai.SelectedIndex = 0;

        _cboUuTien.Items.Add("Tất cả");
        _cboUuTien.Items.AddRange(SuCoService.PriorityOptions);
        _cboUuTien.SelectedIndex = 0;

        _cboTrangThai.SelectedIndexChanged += async (_, _) => await LoadDataAsync();
        _cboUuTien.SelectedIndexChanged += async (_, _) => await LoadDataAsync();
        _txtKeyword.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await LoadDataAsync();
        };

        _btnTim.Click += async (_, _) => await LoadDataAsync();
        _btnLamMoi.Click += async (_, _) => await LoadDataAsync();

        _flpFilters.Controls.AddRange([
            MakeFilterLabel("Trạng thái:"), _cboTrangThai,
            MakeFilterLabel("Ưu tiên:"), _cboUuTien,
            MakeFilterLabel("Từ khóa:"), _txtKeyword,
            _btnTim, _btnLamMoi
        ]);
        _grpFilters.Controls.Add(_flpFilters);
        _root.Controls.Add(_grpFilters, 0, 1);

        _dgvSuCo.CellFormatting += FormatIncidentCells;
        _dgvSuCo.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0) await EditSelectedAsync();
        };
        _root.Controls.Add(_dgvSuCo, 0, 2);

        _pnlBottom = new Panel { Dock = DockStyle.Fill };
        _lblCount.Anchor = AnchorStyles.Left;

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };

        _btnXoa.Visible = AuthPolicy.Can(_session, AppPermission.ConfigureRooms);
        _btnThem.Click += async (_, _) => await CreateIncidentAsync();
        _btnXuLy.Click += async (_, _) => await EditSelectedAsync();
        _btnXoa.Click += async (_, _) => await DeleteSelectedAsync();
        _btnDong.Click += (_, _) => ReturnHomeRequested?.Invoke(this, EventArgs.Empty);

        actions.Controls.AddRange([_btnThem, _btnXuLy, _btnXoa, _btnDong]);
        _pnlBottom.Controls.Add(_lblCount);
        _pnlBottom.Controls.Add(actions);
        _root.Controls.Add(_pnlBottom, 0, 3);

        Controls.Add(_root);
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

            _lblTitle.Margin = Space(0, 0, 0, 4);
            _grpFilters.Margin = Space(0, 0, 0, 12);
            _grpFilters.Padding = Space(12, 6, 12, 8);
            _flpFilters.Padding = Space(0, 4, 0, 0);

            _cboTrangThai.Width = Px(140);
            _cboUuTien.Width = Px(125);
            _txtKeyword.Width = Px(220);
            _cboTrangThai.Margin = _cboUuTien.Margin = _txtKeyword.Margin = Space(0, 3, 12, 0);

            _btnTim.Size = new Size(Px(88), Px(32));
            _btnLamMoi.Size = new Size(Px(88), Px(32));
            _btnTim.Margin = Space(0, 0, 8, 0);
            _btnLamMoi.Margin = Space(0, 0, 0, 0);

            _pnlBottom.Padding = Space(0, 10, 0, 0);
            _lblCount.Location = new Point(Px(2), Px(18));

            _btnThem.Size = new Size(Px(148), Px(34));
            _btnXuLy.Size = new Size(Px(132), Px(34));
            _btnXoa.Size = new Size(Px(82), Px(34));
            _btnDong.Size = new Size(Px(82), Px(34));
            _btnThem.Margin = _btnXuLy.Margin = _btnXoa.Margin = Space(0, 0, 8, 0);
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
        Margin = new Padding(0, 7, 6, 0)
    };

    private async Task LoadDataAsync()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            var result = await Service.SearchAsync(
                _cboTrangThai.Text,
                _cboUuTien.Text,
                _txtKeyword.Text);

            _dgvSuCo.DataSource = result.Rows;
            ConfigureGridColumns();

            var openCount = result.Stats.MoiTiepNhan + result.Stats.DangXuLy;
            _lblCount.Text = $"Hiển thị {result.Rows.Count:N0} sự cố  •  Chưa xong: {openCount:N0}  •  Tổng chi phí sửa: {result.Stats.TongChiPhi:N0} đ";
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, ex.Message, "Sự cố", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Không tải được danh sách sự cố");
            MessageBox.Show(this, "Không tải được danh sách sự cố từ cơ sở dữ liệu.", "Sự cố", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _loading = false;
        }
    }

    private void ConfigureGridColumns()
    {
        SetColumn("MaSuCo", "Mã", 45);
        SetColumn("MaPhong", "Phòng", 75);
        HideColumn("TenToa");
        HideColumn("MaSv");
        SetColumn("TenSinhVien", "Sinh viên báo", 130);
        SetColumn("TieuDe", "Tiêu đề sự cố", 220);
        HideColumn("MoTa");
        SetColumn("MucDoUuTien", "Ưu tiên", 90);
        SetColumn("NgayBao", "Ngày báo", 120, "dd/MM/yyyy HH:mm");
        HideColumn("NgayXuLy");
        SetColumn("TrangThai", "Trạng thái", 110);
        SetColumn("NguoiXuLy", "Người xử lý", 125);
        SetColumn("ChiPhiSuaChua", "Chi phí sửa", 110, "N0", DataGridViewContentAlignment.MiddleRight);
    }

    private void HideColumn(string name)
    {
        if (_dgvSuCo.Columns[name] is { } col) col.Visible = false;
    }

    private void SetColumn(
        string name,
        string header,
        float fillWeight,
        string? format = null,
        DataGridViewContentAlignment alignment = DataGridViewContentAlignment.MiddleLeft)
    {
        if (_dgvSuCo.Columns[name] is not { } col) return;
        col.Visible = true;
        col.HeaderText = header;
        col.FillWeight = fillWeight;
        col.DefaultCellStyle.Alignment = alignment;
        if (!string.IsNullOrEmpty(format))
            col.DefaultCellStyle.Format = format;
    }

    private void FormatIncidentCells(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0) return;
        var property = _dgvSuCo.Columns[e.ColumnIndex].DataPropertyName;
        var text = Convert.ToString(e.Value);

        if (property == "TrangThai")
        {
            (e.CellStyle.BackColor, e.CellStyle.ForeColor) = text switch
            {
                "Đã giải quyết" => (Color.FromArgb(232, 246, 234), Color.FromArgb(21, 128, 61)),
                "Đang xử lý" => (Color.FromArgb(224, 242, 254), Color.FromArgb(3, 105, 161)),
                "Mới tiếp nhận" => (Color.FromArgb(255, 244, 224), Color.FromArgb(180, 83, 9)),
                _ => (Color.FromArgb(237, 240, 245), Color.FromArgb(100, 112, 128))
            };
        }
        else if (property == "MucDoUuTien")
        {
            (e.CellStyle.BackColor, e.CellStyle.ForeColor) = text switch
            {
                "Khẩn cấp" => (Color.FromArgb(255, 228, 234), Color.FromArgb(190, 18, 60)),
                "Bình thường" => (Color.FromArgb(239, 246, 255), Color.FromArgb(29, 78, 216)),
                _ => (Color.FromArgb(243, 244, 246), Color.FromArgb(75, 85, 99))
            };
        }
        else
        {
            return;
        }

        e.CellStyle.SelectionBackColor = e.CellStyle.BackColor;
        e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
    }

    private IncidentListRow? SelectedRow() => _dgvSuCo.CurrentRow?.DataBoundItem as IncidentListRow;

    private async Task CreateIncidentAsync()
    {
        using var dialog = new IncidentEditDialog(Service, null, _session);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        await LoadDataAsync();
        SelectIncidentRow(dialog.SavedIncidentId);
        if (!IsDisposed && !Disposing)
            MessageBox.Show(this, $"Đã tiếp nhận sự cố #{dialog.SavedIncidentId}.", "Sự cố", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task EditSelectedAsync()
    {
        var row = SelectedRow();
        if (row is null)
        {
            MessageBox.Show(this, "Vui lòng chọn một sự cố trong danh sách.", "Sự cố", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new IncidentEditDialog(Service, row, _session);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        await LoadDataAsync();
        SelectIncidentRow(dialog.SavedIncidentId);
        if (!IsDisposed && !Disposing)
            MessageBox.Show(this, $"Đã cập nhật sự cố #{row.MaSuCo}.", "Sự cố", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task DeleteSelectedAsync()
    {
        var row = SelectedRow();
        if (row is null)
        {
            MessageBox.Show(this, "Vui lòng chọn sự cố cần xóa.", "Sự cố", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (MessageBox.Show(this, $"Xóa sự cố #{row.MaSuCo} ({row.TieuDe})?", "Xác nhận xóa",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        try
        {
            await Service.DeleteAsync(row.MaSuCo);
            await LoadDataAsync();
            if (!IsDisposed && !Disposing)
                MessageBox.Show(this, $"Đã xóa sự cố #{row.MaSuCo}.", "Sự cố", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, ex.Message, "Sự cố", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void SelectIncidentRow(int? id)
    {
        if (id is null) return;
        foreach (DataGridViewRow row in _dgvSuCo.Rows)
        {
            if (row.DataBoundItem is not IncidentListRow item || item.MaSuCo != id.Value) continue;
            _dgvSuCo.ClearSelection();
            _dgvSuCo.CurrentCell = row.Cells.Cast<DataGridViewCell>().First(c => c.Visible);
            row.Selected = true;
            _dgvSuCo.FirstDisplayedScrollingRowIndex = row.Index;
            break;
        }
    }
}
