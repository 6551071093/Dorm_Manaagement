using QuanLyKyTucXa.Infrastructure.Security;
using QuanLyKyTucXa.Infrastructure.Services;
using QuanLyKyTucXa.WinForms.Helpers;

namespace QuanLyKyTucXa.WinForms.Forms.Incidents;

/// <summary>
/// Hộp thoại tiếp nhận phản ánh sự cố mới hoặc cập nhật tiến độ & chi phí sửa chữa.
/// </summary>
public sealed class IncidentEditDialog : Form
{
    private readonly SuCoService _service;
    private readonly IncidentListRow? _existing;
    private readonly ErrorProvider _errorProvider = new();

    private readonly ComboBox _cboPhong = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _cboSinhVien = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtTieuDe = new() { MaxLength = 200 };
    private readonly TextBox _txtMoTa = new() { Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, Height = 92 };
    private readonly ComboBox _cboUuTien = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _cboTrangThai = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _txtNguoiXuLy = new() { MaxLength = 100 };
    private readonly NumericUpDown _numChiPhi = new()
    {
        Minimum = 0,
        Maximum = 1_000_000_000m,
        Increment = 50_000m,
        ThousandsSeparator = true,
        DecimalPlaces = 0
    };
    private readonly DateTimePicker _dtpNgayXuLy = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy HH:mm" };
    private readonly Button _btnLuu = new() { Text = "Lưu", Tag = "primary" };
    private readonly Button _btnHuy = new() { Text = "Hủy", DialogResult = DialogResult.Cancel };

    public int? SavedIncidentId { get; private set; }

    public IncidentEditDialog(SuCoService service, IncidentListRow? existing, AuthSession? session)
    {
        _service = service;
        _existing = existing;

        Text = existing is null ? "Tiếp nhận sự cố mới" : $"Xử lý sự cố #{existing.MaSuCo}";
        StandardDialogStyle.ApplyDialogBase(this);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(620, existing is null ? 470 : 600);

        _errorProvider.ContainerControl = this;

        BuildLayout(session);
        Load += IncidentEditDialog_Load;
    }

    private void BuildLayout(AuthSession? session)
    {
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

        var scroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = StandardPageStyle.PageBack,
            Margin = Padding.Empty
        };

        var fields = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = StandardPageStyle.PageBack,
            ColumnCount = 2,
            RowCount = _existing is null ? 5 : 9
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, StandardPageStyle.Px(150, dpi)));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        _cboUuTien.Items.AddRange(SuCoService.PriorityOptions);
        _cboUuTien.SelectedItem = _existing?.MucDoUuTien ?? "Bình thường";
        _txtMoTa.MinimumSize = new Size(0, StandardPageStyle.Px(96, dpi));

        var row = 0;
        AddRow(fields, row++, "Phòng *", _cboPhong);
        AddRow(fields, row++, "Sinh viên báo", _cboSinhVien);
        AddRow(fields, row++, "Tiêu đề *", _txtTieuDe);
        AddRow(fields, row++, "Mô tả chi tiết *", _txtMoTa);
        AddRow(fields, row++, "Mức ưu tiên *", _cboUuTien);

        if (_existing is not null)
        {
            _cboTrangThai.Items.AddRange(SuCoService.StatusOptions);
            _cboTrangThai.SelectedItem = _existing.TrangThai;
            _cboTrangThai.SelectedIndexChanged += (_, _) =>
                _dtpNgayXuLy.Enabled = _cboTrangThai.Text is not "Mới tiếp nhận";

            _txtNguoiXuLy.Text = string.IsNullOrWhiteSpace(_existing.NguoiXuLy)
                ? (session?.FullName ?? session?.Username ?? "")
                : _existing.NguoiXuLy;
            _numChiPhi.Value = Math.Clamp(_existing.ChiPhiSuaChua, _numChiPhi.Minimum, _numChiPhi.Maximum);
            _dtpNgayXuLy.Value = _existing.NgayXuLy ?? DateTime.Now;
            _dtpNgayXuLy.Enabled = _cboTrangThai.Text is not "Mới tiếp nhận";

            AddRow(fields, row++, "Trạng thái *", _cboTrangThai);
            AddRow(fields, row++, "Người xử lý", _txtNguoiXuLy);
            AddRow(fields, row++, "Chi phí sửa (đ)", _numChiPhi);
            AddRow(fields, row++, "Ngày xử lý", _dtpNgayXuLy);
        }

        scroll.Controls.Add(fields);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill };
        StandardDialogStyle.StyleActionBar(actions, dpi);
        StandardDialogStyle.StylePrimaryButton(_btnLuu, dpi);
        StandardDialogStyle.StyleSecondaryButton(_btnHuy, dpi);
        _btnLuu.Click += Save_Click;
        StandardDialogStyle.AddActionButtons(actions, dpi, _btnHuy, _btnLuu);

        root.Controls.Add(scroll, 0, 0);
        root.Controls.Add(actions, 0, 1);

        Controls.Add(root);
        AcceptButton = _btnLuu;
        CancelButton = _btnHuy;
    }

    private static void AddRow(TableLayoutPanel panel, int row, string caption, Control control)
    {
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var label = new Label
        {
            Text = caption,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 6, 8, 6)
        };
        control.Dock = DockStyle.Fill;
        control.Margin = new Padding(0, 4, 0, 4);
        panel.Controls.Add(label, 0, row);
        panel.Controls.Add(control, 1, row);
    }

    private async void IncidentEditDialog_Load(object? sender, EventArgs e)
    {
        try
        {
            if (_existing is null)
            {
                var rooms = await _service.GetRoomsAsync();
                _cboPhong.DisplayMember = nameof(IncidentRoomOption.Display);
                _cboPhong.ValueMember = nameof(IncidentRoomOption.MaPhong);
                _cboPhong.DataSource = rooms;
                _cboPhong.SelectedIndexChanged += async (_, _) => await LoadStudentsForSelectedRoomAsync();
                await LoadStudentsForSelectedRoomAsync();
            }
            else
            {
                _cboPhong.Items.Add(_existing.MaPhong);
                _cboPhong.SelectedIndex = 0;
                _cboPhong.Enabled = false;

                var studentDisplay = string.IsNullOrWhiteSpace(_existing.MaSv)
                    ? "(Không gắn sinh viên)"
                    : $"{_existing.MaSv} - {_existing.TenSinhVien}";
                _cboSinhVien.Items.Add(studentDisplay);
                _cboSinhVien.SelectedIndex = 0;
                _cboSinhVien.Enabled = false;

                _txtTieuDe.Text = _existing.TieuDe;
                _txtTieuDe.ReadOnly = true;
                _txtMoTa.Text = _existing.MoTa;
                _txtMoTa.ReadOnly = true;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Không tải được danh sách phòng: " + ex.Message, "Sự cố", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task LoadStudentsForSelectedRoomAsync()
    {
        if (_cboPhong.SelectedValue is not string maPhong || string.IsNullOrWhiteSpace(maPhong))
        {
            _cboSinhVien.DataSource = null;
            return;
        }

        var students = await _service.GetStudentsInRoomAsync(maPhong);
        _cboSinhVien.DisplayMember = nameof(IncidentStudentOption.Display);
        _cboSinhVien.ValueMember = nameof(IncidentStudentOption.MaSv);
        _cboSinhVien.DataSource = students;
    }

    private async void Save_Click(object? sender, EventArgs e)
    {
        if (!ValidateInputs()) return;

        _btnLuu.Enabled = false;
        try
        {
            if (_existing is null)
            {
                var maPhong = Convert.ToString(_cboPhong.SelectedValue) ?? string.Empty;
                var maSv = _cboSinhVien.SelectedValue as string;
                SavedIncidentId = await _service.CreateAsync(new IncidentCreateInput(
                    maPhong,
                    maSv,
                    _txtTieuDe.Text,
                    _txtMoTa.Text,
                    _cboUuTien.Text));
            }
            else
            {
                DateTime? ngayXuLy = _cboTrangThai.Text == "Mới tiếp nhận" ? null : _dtpNgayXuLy.Value;
                await _service.UpdateHandlingAsync(new IncidentUpdateInput(
                    _existing.MaSuCo,
                    _cboUuTien.Text,
                    _cboTrangThai.Text,
                    _txtNguoiXuLy.Text,
                    _numChiPhi.Value,
                    ngayXuLy));
                SavedIncidentId = _existing.MaSuCo;
            }

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, ex.Message, "Sự cố", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception)
        {
            MessageBox.Show(this, "Không thể lưu thông tin sự cố. Vui lòng kiểm tra kết nối cơ sở dữ liệu.", "Sự cố", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (!IsDisposed) _btnLuu.Enabled = true;
        }
    }

    private bool ValidateInputs()
    {
        _errorProvider.Clear();
        var valid = true;

        if (_existing is null)
        {
            if (string.IsNullOrWhiteSpace(Convert.ToString(_cboPhong.SelectedValue)))
            {
                _errorProvider.SetError(_cboPhong, "Vui lòng chọn phòng.");
                valid = false;
            }
            if (string.IsNullOrWhiteSpace(_txtTieuDe.Text))
            {
                _errorProvider.SetError(_txtTieuDe, "Vui lòng nhập tiêu đề sự cố.");
                valid = false;
            }
            if (string.IsNullOrWhiteSpace(_txtMoTa.Text))
            {
                _errorProvider.SetError(_txtMoTa, "Vui lòng nhập mô tả chi tiết.");
                valid = false;
            }
        }
        else if (_cboTrangThai.Text is "Đang xử lý" or "Đã giải quyết" && string.IsNullOrWhiteSpace(_txtNguoiXuLy.Text))
        {
            _errorProvider.SetError(_txtNguoiXuLy, "Vui lòng nhập tên người phụ trách xử lý.");
            valid = false;
        }

        return valid;
    }
}
