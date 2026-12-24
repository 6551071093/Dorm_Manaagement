namespace QuanLyKyTucXa.WinForms.Helpers;

/// <summary>
/// Quy chuẩn giao diện thống nhất cho hộp thoại / pop-up biểu mẫu theo mẫu StudentEditDialog.
/// </summary>
internal static class StandardDialogStyle
{
    public static void ApplyDialogBase(Form form, bool centerScreen = false)
    {
        form.BackColor = StandardPageStyle.PageBack;
        form.ForeColor = StandardPageStyle.TitleColor;
        form.Font = StandardPageStyle.CreateBodyFont();
        form.AutoScaleDimensions = new SizeF(96F, 96F);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        form.MaximizeBox = false;
        form.MinimizeBox = false;
        form.ShowIcon = false;
        form.StartPosition = centerScreen ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
    }

    public static void StylePrimaryButton(Button button, int deviceDpi = 96) =>
        StandardPageStyle.StylePrimaryButton(button, deviceDpi);

    public static void StyleSecondaryButton(Button button, int deviceDpi = 96) =>
        StandardPageStyle.StyleSecondaryButton(button, deviceDpi);

    public static void StyleDangerButton(Button button, int deviceDpi = 96) =>
        StandardPageStyle.StyleDangerButton(button, deviceDpi);

    public static void StyleActionBar(FlowLayoutPanel bar, int deviceDpi = 96)
    {
        bar.FlowDirection = FlowDirection.RightToLeft;
        bar.WrapContents = false;
        bar.AutoSize = true;
        bar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        bar.BackColor = StandardPageStyle.PageBack;
        bar.Padding = new Padding(0, StandardPageStyle.Px(8, deviceDpi), 0, 0);
    }

    /// <summary>
    /// Thêm các nút vào thanh hành động RightToLeft theo thứ tự từ phải sang trái
    /// và tự động tạo khoảng cách giữa mọi cặp nút liền kề.
    /// </summary>
    public static void AddActionButtons(FlowLayoutPanel bar, int deviceDpi, params Button[] buttonsRightToLeft)
    {
        var gap = StandardPageStyle.Px(10, deviceDpi);
        for (var i = 0; i < buttonsRightToLeft.Length; i++)
        {
            var button = buttonsRightToLeft[i];
            button.Margin = i == 0 ? Padding.Empty : new Padding(0, 0, gap, 0);
            bar.Controls.Add(button);
        }
    }

    public static void StyleDialogGrid(DataGridView dgv, int deviceDpi = 96, bool editable = false)
    {
        StandardPageStyle.StyleGrid(dgv, deviceDpi);
        if (editable)
        {
            dgv.ReadOnly = false;
            dgv.AllowUserToDeleteRows = true;
            dgv.SelectionMode = DataGridViewSelectionMode.CellSelect;
        }
    }
}
