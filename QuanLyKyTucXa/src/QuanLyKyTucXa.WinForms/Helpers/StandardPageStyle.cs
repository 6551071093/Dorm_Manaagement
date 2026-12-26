using System.Reflection;

namespace QuanLyKyTucXa.WinForms.Helpers;

/// <summary>
/// Quy chuẩn giao diện thống nhất theo mẫu FrmSinhVien (spec.md §4.1).
/// </summary>
internal static class StandardPageStyle
{
    public static readonly Color PageBack = Color.FromArgb(246, 246, 250);
    public static readonly Color TitleColor = Color.FromArgb(35, 40, 48);
    public static readonly Color MutedColor = Color.FromArgb(100, 112, 128);
    public static readonly Color GridHeaderBack = Color.FromArgb(231, 237, 248);
    public static readonly Color GridAltRowBack = Color.FromArgb(249, 249, 253);
    public static readonly Color GridColor = Color.FromArgb(216, 221, 230);
    public static readonly Color GridSelectBack = Color.FromArgb(189, 221, 248);
    public static readonly Color GridSelectFore = Color.FromArgb(35, 60, 80);

    public static readonly Color PrimaryBack = Color.FromArgb(23, 101, 183);
    public static readonly Color PrimaryBorder = Color.FromArgb(17, 82, 151);
    public static readonly Color SecondaryBorder = Color.FromArgb(169, 175, 184);
    public static readonly Color DangerColor = Color.FromArgb(163, 51, 60);
    public static readonly Color DangerHoverBack = Color.FromArgb(253, 236, 236);

    public static readonly Color BadgeSuccessBack = Color.FromArgb(232, 246, 234);
    public static readonly Color BadgeSuccessFore = Color.FromArgb(53, 104, 63);
    public static readonly Color BadgeWarningBack = Color.FromArgb(255, 244, 224);
    public static readonly Color BadgeWarningFore = Color.FromArgb(170, 104, 25);
    public static readonly Color BadgeDangerBack = Color.FromArgb(253, 236, 236);
    public static readonly Color BadgeDangerFore = Color.FromArgb(163, 51, 60);
    public static readonly Color BadgeNeutralBack = Color.FromArgb(237, 240, 245);
    public static readonly Color BadgeNeutralFore = Color.FromArgb(100, 112, 128);

    public static int Px(int value, int deviceDpi) => (int)Math.Round(value * deviceDpi / 96.0);

    public static Font CreateTitleFont() => new("Segoe UI", 20F, FontStyle.Bold);
    public static Font CreateBodyFont() => new("Segoe UI", 11F, FontStyle.Regular);
    public static Font CreateHeaderFont() => new("Segoe UI", 11F, FontStyle.Bold);

    public static void EnableDoubleBuffering(DataGridView dgv)
    {
        var property = typeof(DataGridView).GetProperty(
            "DoubleBuffered",
            BindingFlags.Instance | BindingFlags.NonPublic);
        property?.SetValue(dgv, true, null);
    }

    public static void StylePageForm(Form form)
    {
        form.BackColor = PageBack;
        form.ForeColor = TitleColor;
        form.Font = CreateBodyFont();
        form.AutoScaleDimensions = new SizeF(96F, 96F);
        form.AutoScaleMode = AutoScaleMode.Dpi;
    }

    public static void StyleGrid(DataGridView dgv, int deviceDpi = 96)
    {
        EnableDoubleBuffering(dgv);
        dgv.ReadOnly = true;
        dgv.AllowUserToAddRows = false;
        dgv.AllowUserToDeleteRows = false;
        dgv.AllowUserToResizeRows = false;
        dgv.RowHeadersVisible = false;
        dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        dgv.MultiSelect = false;
        dgv.BackgroundColor = Color.White;
        dgv.BorderStyle = BorderStyle.FixedSingle;
        dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        dgv.GridColor = GridColor;
        dgv.EnableHeadersVisualStyles = false;
        dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        dgv.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        dgv.ColumnHeadersHeight = Px(42, deviceDpi);
        dgv.RowTemplate.Height = Px(44, deviceDpi);
        dgv.Font = CreateBodyFont();

        dgv.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = GridHeaderBack,
            ForeColor = TitleColor,
            SelectionBackColor = GridHeaderBack,
            SelectionForeColor = TitleColor,
            Font = CreateHeaderFont(),
            Alignment = DataGridViewContentAlignment.MiddleLeft,
            WrapMode = DataGridViewTriState.False,
            Padding = new Padding(Px(6, deviceDpi), 0, Px(6, deviceDpi), 0)
        };
        dgv.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.White,
            ForeColor = TitleColor,
            SelectionBackColor = GridSelectBack,
            SelectionForeColor = GridSelectFore,
            Font = CreateBodyFont(),
            WrapMode = DataGridViewTriState.False,
            Padding = new Padding(Px(6, deviceDpi), 0, Px(6, deviceDpi), 0)
        };
        dgv.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = GridAltRowBack,
            ForeColor = TitleColor,
            SelectionBackColor = GridSelectBack,
            SelectionForeColor = GridSelectFore
        };
    }

    public static void ApplyStatusBadge(
        DataGridView dgv,
        DataGridViewCellFormattingEventArgs e,
        params string[] columnNames)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.CellStyle is null) return;
        var col = dgv.Columns[e.ColumnIndex];
        var matched = columnNames.Any(name =>
            string.Equals(col.Name, name, StringComparison.OrdinalIgnoreCase)
            || string.Equals(col.DataPropertyName, name, StringComparison.OrdinalIgnoreCase));
        if (!matched) return;

        var status = (Convert.ToString(e.Value) ?? "").Trim();
        Color back;
        Color fore;

        if (status is "Hoạt động" or "Đang ở" or "Trống" or "Còn chỗ" or "Hiệu lực"
            or "Đã thanh toán" or "Đã duyệt" or "Đã giải quyết" or "Đã xử lý"
            or "Đã thu" or "Đang áp dụng" or "Tốt" or "Thấp")
        {
            back = BadgeSuccessBack;
            fore = BadgeSuccessFore;
        }
        else if (status is "Quá hạn" or "Từ chối" or "Hủy" or "Đã hủy" or "Hư hỏng"
                 or "Hỏng" or "Mất" or "Khẩn cấp" or "Đã khóa" or "Dừng hoạt động"
                 or "Ngừng áp dụng")
        {
            back = BadgeDangerBack;
            fore = BadgeDangerFore;
        }
        else if (status is "Chưa thanh toán" or "Thanh toán một phần" or "Chờ duyệt"
                 or "Chờ xếp phòng" or "Đang xử lý" or "Mới tiếp nhận" or "Bảo trì"
                 or "Đang sửa chữa" or "Cao" or "Đang sử dụng" or "Đã đầy")
        {
            back = BadgeWarningBack;
            fore = BadgeWarningFore;
        }
        else
        {
            back = BadgeNeutralBack;
            fore = BadgeNeutralFore;
        }

        e.CellStyle.BackColor = back;
        e.CellStyle.ForeColor = fore;
        e.CellStyle.SelectionBackColor = back;
        e.CellStyle.SelectionForeColor = fore;
    }

    public static void StylePrimaryButton(Button button, int deviceDpi = 96)
    {
        button.AutoSize = false;
        button.UseVisualStyleBackColor = false;
        button.FlatStyle = FlatStyle.Flat;
        button.BackColor = PrimaryBack;
        button.ForeColor = Color.White;
        button.Font = CreateBodyFont();
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = PrimaryBorder;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(19, 89, 163);
        button.FlatAppearance.MouseDownBackColor = PrimaryBorder;
        button.Cursor = Cursors.Hand;
        button.Height = Px(36, deviceDpi);
        button.Width = Math.Max(Px(92, deviceDpi), TextRenderer.MeasureText(button.Text, button.Font).Width + Px(28, deviceDpi));
    }

    public static void StyleSecondaryButton(Button button, int deviceDpi = 96)
    {
        button.AutoSize = false;
        button.UseVisualStyleBackColor = false;
        button.FlatStyle = FlatStyle.Flat;
        button.BackColor = Color.White;
        button.ForeColor = TitleColor;
        button.Font = CreateBodyFont();
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = SecondaryBorder;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 244, 249);
        button.FlatAppearance.MouseDownBackColor = GridHeaderBack;
        button.Cursor = Cursors.Hand;
        button.Height = Px(36, deviceDpi);
        button.Width = Math.Max(Px(84, deviceDpi), TextRenderer.MeasureText(button.Text, button.Font).Width + Px(26, deviceDpi));
    }

    public static void StyleDangerButton(Button button, int deviceDpi = 96)
    {
        button.AutoSize = false;
        button.UseVisualStyleBackColor = false;
        button.FlatStyle = FlatStyle.Flat;
        button.BackColor = Color.White;
        button.ForeColor = DangerColor;
        button.Font = CreateBodyFont();
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = DangerColor;
        button.FlatAppearance.MouseOverBackColor = DangerHoverBack;
        button.FlatAppearance.MouseDownBackColor = Color.FromArgb(249, 218, 218);
        button.Cursor = Cursors.Hand;
        button.Height = Px(36, deviceDpi);
        button.Width = Math.Max(Px(88, deviceDpi), TextRenderer.MeasureText(button.Text, button.Font).Width + Px(26, deviceDpi));
    }

    public static TableLayoutPanel CreateFourRowShell(
        Form form,
        string titleText,
        Control filterContent,
        Control bodyContent,
        Label recordCountLabel,
        IEnumerable<Button> rightActionButtons,
        ProgressBar? progress = null,
        int filterHeight = 94)
    {
        var dpi = form.DeviceDpi;
        StylePageForm(form);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = PageBack,
            Padding = new Padding(Px(20, dpi), Px(14, dpi), Px(20, dpi), Px(12, dpi))
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(58, dpi)));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(filterHeight, dpi)));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(56, dpi)));

        var title = new Label
        {
            Text = titleText,
            Dock = DockStyle.Fill,
            Font = CreateTitleFont(),
            ForeColor = TitleColor,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 0, 0, Px(6, dpi))
        };
        root.Controls.Add(title, 0, 0);

        var grpFilters = new GroupBox
        {
            Text = "Bộ lọc",
            Dock = DockStyle.Fill,
            Font = CreateBodyFont(),
            ForeColor = TitleColor,
            BackColor = PageBack,
            Margin = new Padding(0, 0, 0, Px(14, dpi)),
            Padding = new Padding(Px(14, dpi), Px(6, dpi), Px(12, dpi), Px(8, dpi))
        };
        filterContent.Dock = DockStyle.Fill;
        grpFilters.Controls.Add(filterContent);
        root.Controls.Add(grpFilters, 0, 1);

        bodyContent.Dock = DockStyle.Fill;
        root.Controls.Add(bodyContent, 0, 2);

        var pnlActions = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = PageBack,
            Padding = new Padding(0, Px(12, dpi), 0, 0)
        };

        var leftFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = PageBack
        };
        recordCountLabel.AutoSize = true;
        recordCountLabel.Font = CreateBodyFont();
        recordCountLabel.ForeColor = MutedColor;
        recordCountLabel.Margin = new Padding(0, Px(7, dpi), Px(12, dpi), 0);
        leftFlow.Controls.Add(recordCountLabel);
        if (progress is not null)
        {
            progress.Margin = new Padding(0, Px(8, dpi), Px(8, dpi), 0);
            leftFlow.Controls.Add(progress);
        }

        var rightFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = PageBack
        };
        foreach (var btn in rightActionButtons)
        {
            btn.Margin = new Padding(Px(9, dpi), 0, 0, 0);
            rightFlow.Controls.Add(btn);
        }

        pnlActions.Controls.Add(leftFlow);
        pnlActions.Controls.Add(rightFlow);
        root.Controls.Add(pnlActions, 0, 3);

        form.Controls.Add(root);
        return root;
    }
}
