using Serilog;
using Microsoft.EntityFrameworkCore;
using QuanLyKyTucXa.Infrastructure.Data.Context;
using QuanLyKyTucXa.Infrastructure.Security;
using QuanLyKyTucXa.Infrastructure.Services;
using QuanLyKyTucXa.WinForms.Forms.Auth;
using QuanLyKyTucXa.WinForms.Forms.Residents;
using QuanLyKyTucXa.WinForms.Forms.Users;

namespace QuanLyKyTucXa.WinForms.Forms.Main;

public partial class FrmMain
{
    private readonly AuthSession? _session;
    private Task<bool>? _sessionCheck;
    private bool _dbErrorShowing;
    private DateTime _lastDbErrorUtc = DateTime.MinValue;
    public bool LogoutRequested { get; private set; }

    private void ConfigureAuthenticationUi()
    {
        if (_session is null) return;
        Text = "Quản lý ký túc xá - " + _session.RoleDisplayName;
        lblProfileName.Text = _session.Username;
        lblProfileRole.Text = _session.RoleDisplayName;
        lblProfileAvatar.Text = new string(_session.Username.Take(2).ToArray()).ToUpperInvariant();
        classicAccountText.Text = $"Tài khoản: {_session.Username} ({_session.RoleDisplayName}) | {DateTime.Today:dd/MM/yyyy}";

        var users = new ToolStripMenuItem("Quản lý tài khoản") { Name = "mnuUsers", Visible = _session.IsAdmin };
        users.Click += (_, _) => ShowUsers();

        var handoff = new ToolStripMenuItem("Lưu dữ liệu bàn giao") { Name = "mnuDataHandoff", Visible = _session.IsAdmin };
        handoff.Click += async (_, _) => await SaveDataHandoffAsync(handoff);
        mnuSystem.DropDownItems.Add(handoff);

        var password = new ToolStripMenuItem("Đổi mật khẩu") { Name = "mnuChangePassword" };
        password.Click += (_, _) =>
        {
            if (_session?.IsActive != true) return;
            using var dialog = new ChangePasswordDialog(new AuthService(() => AppDbContextFactory.Create(_connectionString)), _session);
            if (dialog.ShowDialog(this) == DialogResult.OK)
                MessageBox.Show(this, "Đã đổi mật khẩu.", "Tài khoản", MessageBoxButtons.OK, MessageBoxIcon.Information);
            if (_session?.IsActive != true)
            {
                RequestLogout();
                return;
            }
        };

        var logout = new ToolStripMenuItem("Đăng xuất") { Name = "mnuLogout" };
        logout.Click += (_, _) => RequestLogout();

        mnuSystem.DropDownItems.Insert(1, users);
        mnuSystem.DropDownItems.Insert(2, password);
        mnuSystem.DropDownItems.Insert(3, logout);
        mnuSystem.DropDownItems.Insert(4, new ToolStripSeparator());

        var staff = _session.IsStaff;
        mnuCatalog.Visible = staff;
        mnuContracts.Visible = mnuApprove.Visible = mnuUtility.Visible = staff;
        tsStudents.Visible = tsContracts.Visible = staff;
        btnHeaderAdd.Visible = staff;
        _searchShell.Visible = staff;

        // Phân quyền thanh điều hướng
        btnNavStudents.Visible = staff;
        btnNavApprovals.Visible = staff;
        btnNavUtilities.Visible = staff;
        btnOpenStudents.Visible = btnOpenRooms.Visible = btnOpenApprovals.Visible = staff;

        // Báo cáo & Thống kê: Chỉ dành cho Admin
        var canViewReports = AuthPolicy.Can(_session, AppPermission.ViewReports);
        mnuReports.Visible = btnNavReports.Visible = canViewReports;

        var permissions = new ToolStripMenuItem("Quyền hạn của tôi") { Name = "mnuMyPermissions" };
        permissions.Click += (_, _) =>
        {
            var detail = _session.IsAdmin
                ? "ADMIN\n• Quản lý tài khoản, phân quyền và mở khóa đăng nhập.\n• Thêm, sửa, xóa phòng và hồ sơ sinh viên.\n• Nhập Excel, xem báo cáo và lưu dữ liệu bàn giao.\n• Đăng ký, duyệt/từ chối đơn và các nghiệp vụ ký túc xá."
                : _session.IsStaff
                ? "NHÂN VIÊN\n• Xem, thêm và sửa hồ sơ sinh viên; xuất danh sách Excel.\n• Xem/tìm phòng, giường, hợp đồng; đăng ký, duyệt hoặc từ chối đơn.\n• Ghi chỉ số điện nước, lập hóa đơn, thu tiền và xử lý sự cố.\n\nChỉ Admin: quản lý tài khoản/phân quyền, xóa dữ liệu, cấu hình tòa–phòng–bảng giá, nhập Excel, báo cáo thống kê và dữ liệu bàn giao."
                : "SINH VIÊN\n• Xem phòng, hợp đồng, hóa đơn và báo hỏng của chính mình.\n• Đăng ký KTX, tra cứu đơn của mình và gửi báo hỏng.\n• Đổi mật khẩu cá nhân.\n\nKhông xem hồ sơ người khác, không duyệt đơn, sửa phòng hoặc quản lý tài khoản.";
            MessageBox.Show(this, detail, "Quyền hạn tài khoản", MessageBoxButtons.OK, MessageBoxIcon.Information);
        };
        mnuSystem.DropDownItems.Add(permissions);

        var roleInfo = new ToolStripMenuItem("Quyền: " + _session.RoleDisplayName) { Enabled = false };
        mnuSystem.DropDownItems.Insert(0, roleInfo);

        if (_session.IsStudent)
        {
            mnuHome.Text = mnuDashboard.Text = "Thông tin cá nhân";
            tsRooms.Text = "Phòng của tôi";
            tsInvoices.Text = "Hóa đơn của tôi";
            tsIncidents.Text = "Báo hỏng của tôi";
            tabDashboard.Text = "Cá nhân";
            tabDashboard.Controls.Remove(pnlHome);
            pnlHome.Visible = false;

            btnNavHome.Text = "🏠  Cá nhân";
            btnNavRooms.Visible = false;
            btnNavInvoices.Visible = true;
            btnNavInvoices.Text = "🧾  Hóa đơn của tôi";
            btnNavIncidents.Visible = true;
            btnNavIncidents.Text = "🛠️  Báo hỏng của tôi";
            btnNavRegistration.Visible = true;
            btnNavLookup.Visible = true;
        }
        else
        {
            btnNavHome.Text = "🏠  Tổng quan";
            btnNavRooms.Visible = true;
            btnNavInvoices.Visible = true;
            btnNavInvoices.Text = "🧾  Hóa đơn";
            btnNavIncidents.Visible = true;
            btnNavIncidents.Text = "🛠️  Sự cố";
            btnNavUtilities.Visible = true;
            btnNavUtilities.Text = "⚡  Điện nước";
            btnNavRegistration.Visible = true;
            btnNavLookup.Visible = true;
        }
    }

    private bool RequireUi(AppPermission permission)
    {
        if (AuthPolicy.Can(_session, permission)) return true;
        MessageBox.Show(this, "Bạn chưa đăng nhập hoặc không có quyền mở chức năng này.", "Phân quyền", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    private Task<bool> EnsureSessionAsync()
    {
        if (_sessionCheck is { IsCompleted: false }) return _sessionCheck;
        return _sessionCheck = ValidateSessionAsync();
    }

    private async Task<bool> ValidateSessionAsync()
    {
        if (_session?.IsActive != true) { RequestLogout(); return false; }
        try
        {
            await using var db = AppDbContextFactory.Create(_connectionString);
            await AuthPolicy.RequireAsync(db, _session, _session.IsStudent ? AppPermission.Personal : AppPermission.Staff);
            return !IsDisposed && !Disposing;
        }
        catch (UnauthorizedAccessException ex)
        {
            if (!IsDisposed && !Disposing) { MessageBox.Show(this, ex.Message, "Phiên đăng nhập", MessageBoxButtons.OK, MessageBoxIcon.Warning); RequestLogout(); }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Không xác nhận được phiên đăng nhập trên FrmMain");
            if (!IsDisposed && !Disposing && !_dbErrorShowing && (DateTime.UtcNow - _lastDbErrorUtc) >= TimeSpan.FromSeconds(10))
            {
                _dbErrorShowing = true;
                try
                {
                    MessageBox.Show(this, "Không xác nhận được phiên đăng nhập. Kiểm tra kết nối rồi thử lại.", "Kết nối", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                finally
                {
                    _lastDbErrorUtc = DateTime.UtcNow;
                    _dbErrorShowing = false;
                }
            }
        }
        return false;
    }

    private void RequestLogout()
    {
        if (IsDisposed || Disposing) return;
        LogoutRequested = true;
        _session?.SignOut();
        Close();
    }

    private void ShowUsers()
    {
        if (!RequireUi(AppPermission.ManageUsers) || _session is null) return;
        var form = new FrmNguoiDung(_connectionString, _session);
        form.ReturnHomeRequested += (_, _) => CloseCurrentTab();
        ShowChild(form, "Tài khoản", "Quản lý người dùng và phân quyền");
    }

    private async void ShowPersonal(string? section = null)
    {
        if (!RequireUi(AppPermission.Personal) || _session is null) return;
        var form = tabDashboard.Controls.OfType<FrmCaNhan>().FirstOrDefault();
        if (form is null)
        {
            form = new FrmCaNhan(_connectionString, _session) { TopLevel = false, FormBorderStyle = FormBorderStyle.None, Dock = DockStyle.Fill };
            tabDashboard.Controls.Add(form);
            form.Show();
        }
        _activeChild = form;
        tabWorkspace.SelectedTab = tabDashboard;
        form.SelectSection(section);
        await form.RefreshViewAsync();
    }
}
