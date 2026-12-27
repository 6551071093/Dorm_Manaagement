using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.SqlClient;
using QuanLyKyTucXa.WinForms.Helpers;

namespace QuanLyKyTucXa.WinForms.Forms.Auth;

/// <summary>
/// Hộp thoại cấu hình kết nối SQL Server (hỗ trợ cả SQL cục bộ &amp; mạng LAN)
/// tự động hiển thị khi ứng dụng không kết nối được database lúc khởi động.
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
        MaximumSize = new Size(590, 0),
        Margin = new Padding(2, 8, 2, 4)
    };

    private readonly Button _btnTest = new()
    {
        Text = "Kiểm tra kết nối"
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

    private bool _busy;

    public string? ConnectionString { get; private set; }

    public DbConnectionConfigDialog(string? currentConnectionString, string? initialError)
    {
        Text = "KTX Home – Cấu hình kết nối SQL Server";
        StandardDialogStyle.ApplyDialogBase(this, centerScreen: true);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(640, 540);
        MinimumSize = new Size(540, 460);
        CancelButton = _btnExit;

        _cboServer.Items.AddRange([".", "localhost", @".\SQLEXPRESS", @"(localdb)\MSSQLLocalDB"]);

        BuildLayout();

        if (!string.IsNullOrWhiteSpace(initialError))
        {
            SetStatus($"Không thể kết nối với cấu hình hiện tại: {initialError}", isError: true);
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
        _btnSave.Click += async (_, _) => await SaveAndContinueClickAsync();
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
            MaximumSize = new Size(StandardPageStyle.Px(590, dpi), 0),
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
        StandardDialogStyle.StyleSecondaryButton(_btnExit, dpi);
        StandardDialogStyle.AddActionButtons(buttons, dpi, _btnSave, _btnTest, _btnExit);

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
        try
        {
            var (ok, error, version) = await TryConnectCoreAsync(connStr, timeoutSeconds: 5);
            if (IsDisposed || Disposing) return;

            if (ok)
            {
                SetStatus($"Kết nối thành công tới SQL Server (phiên bản {version}).", isError: false);
            }
            else
            {
                SetStatus(error ?? "Không kết nối được SQL Server.", isError: true);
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
        try
        {
            var (ok, error, _) = await TryConnectCoreAsync(connStr, timeoutSeconds: 5);
            if (IsDisposed || Disposing) return;

            if (!ok)
            {
                SetStatus(error ?? "Không thể kết nối SQL Server. Vui lòng kiểm tra lại thông tin.", isError: true);
                return;
            }

            SaveConnectionStringToLocalSettings(connStr);
            ConnectionString = connStr;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing)
            {
                SetStatus($"Kết nối được nhưng không lưu được appsettings.local.json: {ex.Message}", isError: true);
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
        var (ok, error, _) = await TryConnectCoreAsync(connectionString, timeoutSeconds);
        return (ok, error);
    }

    private static async Task<(bool Ok, string? Error, string? Version)> TryConnectCoreAsync(
        string connectionString,
        int timeoutSeconds)
    {
        try
        {
            var builder = new SqlConnectionStringBuilder(connectionString)
            {
                ConnectTimeout = timeoutSeconds
            };

            await using var conn = new SqlConnection(builder.ConnectionString);
            await conn.OpenAsync();
            return (true, null, conn.ServerVersion);
        }
        catch (SqlException ex)
        {
            return (false, FormatSqlError(ex), null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message, null);
        }
    }

    private static string FormatSqlError(SqlException ex) => ex.Number switch
    {
        4060 => "Kết nối được SQL Server nhưng không tìm thấy database QuanLyKTXDB (hoặc tài khoản chưa có quyền truy cập). Hãy nạp script SQL trước.",
        18456 => "Sai tài khoản hoặc mật khẩu SQL Server (Error 18456).",
        2 or 53 or -1 => "Không tìm thấy máy chủ SQL Server. Kiểm tra tên Server/IP, dịch vụ SQL Server (MSSQLSERVER) đã chạy chưa, hoặc Firewall cổng 1433.",
        _ => $"Lỗi SQL Server ({ex.Number}): {ex.Message}"
    };
}
