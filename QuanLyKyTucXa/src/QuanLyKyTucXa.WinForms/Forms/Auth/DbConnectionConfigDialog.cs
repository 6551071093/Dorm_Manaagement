using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.SqlClient;
using QuanLyKyTucXa.Infrastructure.Services;
using QuanLyKyTucXa.WinForms.Helpers;
using Serilog;

namespace QuanLyKyTucXa.WinForms.Forms.Auth;

/// <summary>
/// Hộp thoại cấu hình kết nối SQL Server (hỗ trợ cả SQL cục bộ &amp; mạng LAN)
/// kèm chức năng tự động khởi tạo cấu trúc 22 bảng và nạp dữ liệu bàn giao LatestData.sql.
/// </summary>
internal sealed class DbConnectionConfigDialog : Form
{
    private readonly RadioButton _radLocal = new()
    {
        Text = "SQL Server cục bộ (Windows Authentication)",
        AutoSize = true,
        Checked = true
    };

    private readonly RadioButton _radLan = new()
    {
        Text = "SQL Server mạng LAN (Tài khoản SQL)",
        AutoSize = true
    };

    private readonly ComboBox _cboServer = new()
    {
        Dock = DockStyle.Fill,
        DropDownStyle = ComboBoxStyle.DropDown
    };

    private readonly TextBox _txtDatabase = new()
    {
        Dock = DockStyle.Fill,
        Text = "QuanLyKTXDB"
    };

    private readonly TextBox _txtUser = new()
    {
        Dock = DockStyle.Fill,
        PlaceholderText = "Ví dụ: sa hoặc ktx_app"
    };

    private readonly TextBox _txtPassword = new()
    {
        Dock = DockStyle.Fill,
        UseSystemPasswordChar = true,
        PlaceholderText = "Mật khẩu tài khoản SQL"
    };

    private readonly CheckBox _chkShowPassword = new()
    {
        Text = "Hiện mật khẩu",
        AutoSize = true
    };

    private readonly Label _lblStatus = new()
    {
        AutoSize = true,
        MaximumSize = new Size(640, 0),
        Margin = new Padding(2, 8, 2, 4)
    };

    private readonly Button _btnTest = new()
    {
        Text = "Kiểm tra kết nối"
    };

    private readonly Button _btnBootstrap = new()
    {
        Text = "Khởi tạo / Nạp LatestData"
    };

    private readonly Button _btnSave = new()
    {
        Text = "Lưu && Tiếp tục",
        Tag = "primary"
    };

    private readonly Button _btnExit = new()
    {
        Text = "Thoát",
        DialogResult = DialogResult.Cancel
    };

    private readonly bool _openedFromLogin;
    private readonly DatabaseProbeStatus _initialProbeStatus;
    private bool _busy;
    private bool _autoPrompted;

    public string? ConnectionString { get; private set; }
    public bool DatabaseInitialized { get; private set; }

    public DbConnectionConfigDialog(
        string? currentConnectionString,
        string? initialError,
        bool openedFromLogin = false,
        DatabaseProbeStatus initialProbeStatus = DatabaseProbeStatus.ServerConnectionFailed)
    {
        _openedFromLogin = openedFromLogin;
        _initialProbeStatus = initialProbeStatus;

        Text = "KTX Home – Cấu hình kết nối SQL Server";
        StandardDialogStyle.ApplyDialogBase(this, centerScreen: true);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(690, 555);
        MinimumSize = new Size(660, 480);
        CancelButton = _btnExit;

        if (_openedFromLogin)
        {
            _btnExit.Text = "Đóng";
        }

        _cboServer.Items.AddRange([".", "localhost", @".\SQLEXPRESS", @"(localdb)\MSSQLLocalDB"]);

        BuildLayout();

        if (!string.IsNullOrWhiteSpace(initialError))
        {
            SetStatus($"Không thể kết nối với cấu hình hiện tại: {initialError}", isError: true);
        }
        else if (_openedFromLogin)
        {
            SetStatus("Bạn có thể đổi máy chủ SQL Server hoặc bấm \"Khởi tạo / Nạp LatestData\" để nạp lại dữ liệu bàn giao 12 tháng.", isError: false, isNeutral: true);
        }
        else
        {
            SetStatus("Chọn SQL Server cục bộ hoặc mạng LAN, sau đó bấm \"Kiểm tra kết nối\".", isError: false, isNeutral: true);
        }

        LoadFromConnectionString(currentConnectionString);
        UpdateAuthFieldsState();

        _radLocal.CheckedChanged += (_, _) => UpdateAuthFieldsState();
        _radLan.CheckedChanged += (_, _) => UpdateAuthFieldsState();
        _chkShowPassword.CheckedChanged += (_, _) => _txtPassword.UseSystemPasswordChar = !_chkShowPassword.Checked;
        _btnTest.Click += async (_, _) => await TestConnectionClickAsync();
        _btnBootstrap.Click += async (_, _) => await BootstrapClickAsync();
        _btnSave.Click += async (_, _) => await SaveAndContinueClickAsync();
        FormClosing += (_, e) => { if (_busy) e.Cancel = true; };
        Shown += async (_, _) => await AutoPromptIfDatabaseMissingAsync();
    }

    private void BuildLayout()
    {
        var dpi = DeviceDpi;
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = StandardPageStyle.PageBack,
            Padding = new Padding(StandardPageStyle.Px(18, dpi))
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = StandardPageStyle.PageBack,
            Margin = new Padding(0, 0, 0, StandardPageStyle.Px(10, dpi))
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        header.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var lblTitle = new Label
        {
            Text = "Cấu hình kết nối cơ sở dữ liệu",
            AutoSize = true,
            Font = new Font("Segoe UI", 14F, FontStyle.Bold),
            ForeColor = StandardPageStyle.TitleColor,
            Margin = new Padding(0, 0, 0, StandardPageStyle.Px(2, dpi))
        };
        var lblSub = new Label
        {
            Text = "Thiết lập máy chủ SQL Server chứa database QuanLyKTXDB (lưu vào appsettings.local.json).",
            AutoSize = true,
            MaximumSize = new Size(StandardPageStyle.Px(640, dpi), 0),
            ForeColor = StandardPageStyle.MutedColor,
            Margin = Padding.Empty
        };
        header.Controls.Add(lblTitle, 0, 0);
        header.Controls.Add(lblSub, 0, 1);

        var scroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = StandardPageStyle.PageBack,
            Margin = Padding.Empty
        };
        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = StandardPageStyle.PageBack
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var grpMode = new GroupBox
        {
            Text = "Chế độ kết nối",
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = StandardPageStyle.PageBack,
            ForeColor = StandardPageStyle.TitleColor,
            Margin = new Padding(0, 0, 0, StandardPageStyle.Px(10, dpi)),
            Padding = new Padding(StandardPageStyle.Px(12, dpi), StandardPageStyle.Px(6, dpi), StandardPageStyle.Px(12, dpi), StandardPageStyle.Px(8, dpi))
        };
        var modeFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = StandardPageStyle.PageBack
        };
        _radLocal.Margin = new Padding(0, 4, StandardPageStyle.Px(20, dpi), 4);
        _radLan.Margin = new Padding(0, 4, 0, 4);
        modeFlow.Controls.Add(_radLocal);
        modeFlow.Controls.Add(_radLan);
        grpMode.Controls.Add(modeFlow);

        var grpFields = new GroupBox
        {
            Text = "Thông tin máy chủ SQL Server",
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = StandardPageStyle.PageBack,
            ForeColor = StandardPageStyle.TitleColor,
            Margin = Padding.Empty,
            Padding = new Padding(StandardPageStyle.Px(12, dpi), StandardPageStyle.Px(8, dpi), StandardPageStyle.Px(12, dpi), StandardPageStyle.Px(10, dpi))
        };
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 5,
            BackColor = StandardPageStyle.PageBack
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, StandardPageStyle.Px(145, dpi)));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        for (var i = 0; i < 5; i++)
        {
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        _cboServer.Margin = new Padding(0, 4, 0, 4);
        _txtDatabase.Margin = new Padding(0, 4, 0, 4);
        _txtUser.Margin = new Padding(0, 4, 0, 4);
        _txtPassword.Margin = new Padding(0, 4, 0, 4);
        _chkShowPassword.Margin = new Padding(0, 4, 0, 4);

        grid.Controls.Add(MakeFieldLabel("Máy chủ / IP *"), 0, 0);
        grid.Controls.Add(_cboServer, 1, 0);
        grid.Controls.Add(MakeFieldLabel("Database *"), 0, 1);
        grid.Controls.Add(_txtDatabase, 1, 1);
        grid.Controls.Add(MakeFieldLabel("Tài khoản SQL"), 0, 2);
        grid.Controls.Add(_txtUser, 1, 2);
        grid.Controls.Add(MakeFieldLabel("Mật khẩu SQL"), 0, 3);
        grid.Controls.Add(_txtPassword, 1, 3);
        grid.Controls.Add(new Label { AutoSize = true }, 0, 4);
        grid.Controls.Add(_chkShowPassword, 1, 4);
        grpFields.Controls.Add(grid);

        content.Controls.Add(grpMode, 0, 0);
        content.Controls.Add(grpFields, 0, 1);
        scroll.Controls.Add(content);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill };
        StandardDialogStyle.StyleActionBar(buttons, dpi);
        StandardDialogStyle.StylePrimaryButton(_btnSave, dpi);
        StandardDialogStyle.StyleSecondaryButton(_btnTest, dpi);
        StandardDialogStyle.StyleSecondaryButton(_btnBootstrap, dpi);
        StandardDialogStyle.StyleSecondaryButton(_btnExit, dpi);
        StandardDialogStyle.AddActionButtons(buttons, dpi, _btnSave, _btnTest, _btnBootstrap, _btnExit);

        root.Controls.Add(header, 0, 0);
        root.Controls.Add(scroll, 0, 1);
        root.Controls.Add(_lblStatus, 0, 2);
        root.Controls.Add(buttons, 0, 3);

        Controls.Add(root);
    }

    private static Label MakeFieldLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(0, 6, 8, 6)
    };

    private async Task AutoPromptIfDatabaseMissingAsync()
    {
        if (_autoPrompted || _openedFromLogin || _initialProbeStatus != DatabaseProbeStatus.ServerReadyDatabaseMissing)
            return;

        _autoPrompted = true;
        if (!DatabaseBootstrapService.TryFindDatabaseDirectory(null, out _, out _))
            return;

        if (!TryBuildConnectionString(out var connStr, out _))
            return;

        var dbName = GetDatabaseName(connStr);
        var confirm = MessageBox.Show(
            this,
            $"Máy chủ SQL Server kết nối thành công nhưng chưa có database '{dbName}'.\n\n" +
            "Bạn có muốn phần mềm tự động khởi tạo cấu trúc 22 bảng và nạp dữ liệu bàn giao LatestData.sql (579 bản ghi - 12 tháng) ngay bây giờ không?",
            "Khởi tạo cơ sở dữ liệu tự động",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes)
            return;

        await RunBootstrapAsync(connStr, closeAfterSuccess: true);
    }

    private void LoadFromConnectionString(string? currentConnectionString)
    {
        if (string.IsNullOrWhiteSpace(currentConnectionString))
        {
            _cboServer.Text = "localhost";
            _txtDatabase.Text = "QuanLyKTXDB";
            _radLocal.Checked = true;
            return;
        }

        try
        {
            var builder = new SqlConnectionStringBuilder(currentConnectionString);
            _cboServer.Text = string.IsNullOrWhiteSpace(builder.DataSource) ? "localhost" : builder.DataSource;
            _txtDatabase.Text = string.IsNullOrWhiteSpace(builder.InitialCatalog) ? "QuanLyKTXDB" : builder.InitialCatalog;

            if (builder.IntegratedSecurity)
            {
                _radLocal.Checked = true;
            }
            else
            {
                _radLan.Checked = true;
                _txtUser.Text = builder.UserID;
                _txtPassword.Text = builder.Password;
            }
        }
        catch
        {
            _cboServer.Text = "localhost";
            _txtDatabase.Text = "QuanLyKTXDB";
            _radLocal.Checked = true;
        }
    }

    private void UpdateAuthFieldsState()
    {
        var isLan = _radLan.Checked;
        _txtUser.Enabled = isLan;
        _txtPassword.Enabled = isLan;
        _chkShowPassword.Enabled = isLan;
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        _radLocal.Enabled = !busy;
        _radLan.Enabled = !busy;
        _cboServer.Enabled = !busy;
        _txtDatabase.Enabled = !busy;
        _txtUser.Enabled = !busy && _radLan.Checked;
        _txtPassword.Enabled = !busy && _radLan.Checked;
        _chkShowPassword.Enabled = !busy && _radLan.Checked;
        _btnTest.Enabled = !busy;
        _btnBootstrap.Enabled = !busy;
        _btnSave.Enabled = !busy;
        _btnExit.Enabled = !busy;
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
    }

    private void SetStatus(string message, bool isError, bool isNeutral = false)
    {
        _lblStatus.Text = message;
        _lblStatus.ForeColor = isNeutral
            ? StandardPageStyle.MutedColor
            : isError
                ? StandardPageStyle.DangerColor
                : StandardPageStyle.BadgeSuccessFore;
    }

    private bool TryBuildConnectionString(out string connectionString, out string error)
    {
        connectionString = string.Empty;
        error = string.Empty;

        var server = _cboServer.Text.Trim();
        var database = _txtDatabase.Text.Trim();

        if (string.IsNullOrWhiteSpace(server))
        {
            error = "Vui lòng nhập tên máy chủ hoặc địa chỉ IP SQL Server.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(database))
        {
            error = "Vui lòng nhập tên database (mặc định: QuanLyKTXDB).";
            return false;
        }

        var builder = new SqlConnectionStringBuilder
        {
            DataSource = server,
            InitialCatalog = database,
            TrustServerCertificate = true,
            MultipleActiveResultSets = true,
            ConnectTimeout = 5
        };

        if (_radLocal.Checked)
        {
            builder.IntegratedSecurity = true;
        }
        else
        {
            var user = _txtUser.Text.Trim();
            if (string.IsNullOrWhiteSpace(user))
            {
                error = "Chế độ SQL Server mạng LAN yêu cầu nhập Tài khoản SQL.";
                return false;
            }

            builder.IntegratedSecurity = false;
            builder.UserID = user;
            builder.Password = _txtPassword.Text;
        }

        connectionString = builder.ConnectionString;
        return true;
    }

    private async Task TestConnectionClickAsync()
    {
        if (_busy) return;
        if (!TryBuildConnectionString(out var connStr, out var buildError))
        {
            SetStatus(buildError, isError: true);
            return;
        }

        SetBusy(true);
        SetStatus("Đang kiểm tra kết nối tới SQL Server...", isError: false, isNeutral: true);
        DatabaseProbeResult probe;
        try
        {
            probe = await DatabaseBootstrapService.ProbeAsync(connStr, timeoutSeconds: 5);
        }
        finally
        {
            if (!IsDisposed && !Disposing)
            {
                SetBusy(false);
            }
        }

        if (IsDisposed || Disposing) return;

        if (probe.Status == DatabaseProbeStatus.DatabaseReady)
        {
            SetStatus($"Kết nối thành công tới SQL Server (phiên bản {probe.ServerVersion}).", isError: false);
            return;
        }

        if (probe.Status == DatabaseProbeStatus.ServerReadyDatabaseMissing &&
            DatabaseBootstrapService.TryFindDatabaseDirectory(null, out _, out _))
        {
            SetStatus($"Kết nối được SQL Server nhưng chưa có database {probe.DatabaseName}.", isError: true);
            var confirm = MessageBox.Show(
                this,
                $"Kết nối được SQL Server nhưng chưa có database '{probe.DatabaseName}'.\n\n" +
                "Bạn có muốn tự động khởi tạo cấu trúc 22 bảng và nạp dữ liệu bàn giao LatestData.sql ngay bây giờ không?",
                "Khởi tạo cơ sở dữ liệu tự động",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm == DialogResult.Yes)
            {
                await RunBootstrapAsync(connStr, closeAfterSuccess: false);
            }
            return;
        }

        SetStatus(probe.ErrorMessage ?? "Không kết nối được SQL Server.", isError: true);
    }

    private async Task BootstrapClickAsync()
    {
        if (_busy) return;
        if (!TryBuildConnectionString(out var connStr, out var buildError))
        {
            SetStatus(buildError, isError: true);
            return;
        }

        if (!DatabaseBootstrapService.TryFindDatabaseDirectory(null, out _, out var dirError))
        {
            SetStatus(dirError, isError: true);
            MessageBox.Show(this, dirError, "Thiếu thư mục SQL", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        SetBusy(true);
        SetStatus("Đang kiểm tra trạng thái SQL Server...", isError: false, isNeutral: true);
        DatabaseProbeResult probe;
        try
        {
            probe = await DatabaseBootstrapService.ProbeAsync(connStr, timeoutSeconds: 5);
        }
        finally
        {
            if (!IsDisposed && !Disposing)
            {
                SetBusy(false);
            }
        }

        if (IsDisposed || Disposing) return;

        if (probe.Status == DatabaseProbeStatus.ServerConnectionFailed)
        {
            SetStatus(probe.ErrorMessage ?? "Không kết nối được SQL Server.", isError: true);
            return;
        }

        var server = _cboServer.Text.Trim();
        DialogResult confirm;
        if (probe.Status == DatabaseProbeStatus.ServerReadyDatabaseMissing)
        {
            confirm = MessageBox.Show(
                this,
                $"Máy chủ '{server}' chưa có database '{probe.DatabaseName}'.\n\n" +
                "Phần mềm sẽ tạo cấu trúc chuẩn 22 bảng và nạp dữ liệu bàn giao LatestData.sql (579 bản ghi - 12 tháng).\n\nTiếp tục?",
                "Khởi tạo cơ sở dữ liệu",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
        }
        else
        {
            confirm = MessageBox.Show(
                this,
                $"Database '{probe.DatabaseName}' đã tồn tại trên máy chủ '{server}'.\n\n" +
                "Thao tác này sẽ TẠO LẠI cấu trúc chuẩn 22 bảng và XÓA ĐÈ toàn bộ dữ liệu hiện tại bằng bản bàn giao LatestData.sql (579 bản ghi - 12 tháng).\n\n" +
                "Bạn có chắc chắn muốn tiếp tục không?",
                "Xác nhận nạp đè LatestData.sql",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
        }

        if (confirm != DialogResult.Yes)
            return;

        await RunBootstrapAsync(connStr, closeAfterSuccess: false);
    }

    private async Task SaveAndContinueClickAsync()
    {
        if (_busy) return;
        if (!TryBuildConnectionString(out var connStr, out var buildError))
        {
            SetStatus(buildError, isError: true);
            return;
        }

        SetBusy(true);
        SetStatus("Đang xác minh kết nối trước khi lưu...", isError: false, isNeutral: true);
        DatabaseProbeResult probe;
        try
        {
            probe = await DatabaseBootstrapService.ProbeAsync(connStr, timeoutSeconds: 5);
        }
        finally
        {
            if (!IsDisposed && !Disposing)
            {
                SetBusy(false);
            }
        }

        if (IsDisposed || Disposing) return;

        if (probe.Status == DatabaseProbeStatus.ServerReadyDatabaseMissing &&
            DatabaseBootstrapService.TryFindDatabaseDirectory(null, out _, out _))
        {
            SetStatus($"Kết nối được SQL Server nhưng chưa có database {probe.DatabaseName}.", isError: true);
            var confirm = MessageBox.Show(
                this,
                $"Kết nối được SQL Server nhưng chưa có database '{probe.DatabaseName}'.\n\n" +
                "Bạn có muốn tự động khởi tạo cấu trúc 22 bảng và nạp dữ liệu bàn giao LatestData.sql ngay rồi tiếp tục đăng nhập không?",
                "Khởi tạo cơ sở dữ liệu tự động",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm == DialogResult.Yes)
            {
                await RunBootstrapAsync(connStr, closeAfterSuccess: true);
            }
            return;
        }

        if (probe.Status != DatabaseProbeStatus.DatabaseReady)
        {
            SetStatus(probe.ErrorMessage ?? "Không thể kết nối SQL Server. Vui lòng kiểm tra lại thông tin.", isError: true);
            return;
        }

        try
        {
            SaveConnectionStringToLocalSettings(connStr);
            ConnectionString = connStr;
            _busy = false;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            SetStatus($"Kết nối được nhưng không lưu được appsettings.local.json: {ex.Message}", isError: true);
        }
    }

    private async Task RunBootstrapAsync(string connStr, bool closeAfterSuccess)
    {
        SetBusy(true);
        var progress = new Progress<string>(msg =>
        {
            if (!IsDisposed && !Disposing)
            {
                SetStatus(msg, isError: false, isNeutral: true);
            }
        });

        try
        {
            await DatabaseBootstrapService.InitializeLatestDatabaseAsync(
                connStr,
                baseDirectory: null,
                progress: progress);

            if (IsDisposed || Disposing) return;

            SaveConnectionStringToLocalSettings(connStr);
            ConnectionString = connStr;
            DatabaseInitialized = true;

            var dbName = GetDatabaseName(connStr);
            Log.Information("Đã khởi tạo database {Database} và nạp LatestData.sql từ hộp thoại cấu hình.", dbName);

            SetStatus($"Đã khởi tạo database {dbName} và nạp LatestData.sql thành công.", isError: false);

            if (closeAfterSuccess)
            {
                _busy = false;
                DialogResult = DialogResult.OK;
                Close();
                return;
            }

            MessageBox.Show(
                this,
                $"Đã khởi tạo thành công cấu trúc 22 bảng và nạp dữ liệu bàn giao LatestData.sql vào database '{dbName}'.\n\n" +
                "Tài khoản demo: admin / Admin@123 | nhanvien01 / NhanVien@123 | sv2026001 / SinhVien@123",
                "Khởi tạo thành công",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Lỗi tự động khởi tạo database từ hộp thoại cấu hình");
            if (!IsDisposed && !Disposing)
            {
                SetStatus(ex.Message, isError: true);
                MessageBox.Show(
                    this,
                    ex.Message,
                    "Khởi tạo cơ sở dữ liệu thất bại",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
        finally
        {
            if (!IsDisposed && !Disposing)
            {
                SetBusy(false);
            }
        }
    }

    private static string GetDatabaseName(string connectionString)
    {
        try
        {
            var builder = new SqlConnectionStringBuilder(connectionString);
            return string.IsNullOrWhiteSpace(builder.InitialCatalog) ? "QuanLyKTXDB" : builder.InitialCatalog.Trim();
        }
        catch
        {
            return "QuanLyKTXDB";
        }
    }

    private static void SaveConnectionStringToLocalSettings(string connectionString)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.local.json");
        JsonObject root;

        if (File.Exists(path))
        {
            var existingJson = File.ReadAllText(path);
            root = JsonNode.Parse(existingJson)?.AsObject() ?? new JsonObject();
        }
        else
        {
            root = new JsonObject();
        }

        if (root["ConnectionStrings"] is not JsonObject connStrings)
        {
            connStrings = new JsonObject();
            root["ConnectionStrings"] = connStrings;
        }

        connStrings["KtxDb"] = connectionString;

        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(path, root.ToJsonString(options) + Environment.NewLine);
    }

    public static async Task<(bool Ok, string? Error)> TryConnectAsync(string connectionString, int timeoutSeconds = 5)
    {
        var probe = await DatabaseBootstrapService.ProbeAsync(connectionString, timeoutSeconds);
        return (probe.Status == DatabaseProbeStatus.DatabaseReady, probe.ErrorMessage);
    }
}
