#nullable enable
namespace QuanLyKyTucXa.WinForms.Forms.Rooms;

partial class FrmHopDong
{
    private System.ComponentModel.IContainer? components;
    private TableLayoutPanel tlpRoot = null!;
    private Label lblTitle = null!;
    private GroupBox grpFilters = null!;
    private FlowLayoutPanel flpFilters = null!;
    private FlowLayoutPanel flpToa = null!;
    private Label lblToa = null!;
    private ComboBox cboToa = null!;
    private FlowLayoutPanel flpTrangThai = null!;
    private Label lblTrangThai = null!;
    private ComboBox cboTrangThai = null!;
    private FlowLayoutPanel flpTimKiem = null!;
    private TextBox txtTimKiem = null!;
    private Button btnTim = null!;
    private DataGridView dgvHopDong = null!;
    private Label lblRecordCount = null!;
    private FlowLayoutPanel flpActions = null!;
    private Button btnChuyenPhong = null!;
    private Button btnGiaHan = null!;
    private Button btnTraPhong = null!;
    private Button btnLichSu = null!;
    private Button btnLamMoi = null!;
    private Button btnDong = null!;
    private ToolTip toolTip = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing) components?.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        tlpRoot = new TableLayoutPanel();
        lblTitle = new Label();
        grpFilters = new GroupBox();
        flpFilters = new FlowLayoutPanel();
        flpToa = new FlowLayoutPanel();
        lblToa = new Label();
        cboToa = new ComboBox();
        flpTrangThai = new FlowLayoutPanel();
        lblTrangThai = new Label();
        cboTrangThai = new ComboBox();
        flpTimKiem = new FlowLayoutPanel();
        txtTimKiem = new TextBox();
        btnTim = new Button();
        dgvHopDong = new DataGridView();
        lblRecordCount = new Label();
        flpActions = new FlowLayoutPanel();
        btnChuyenPhong = new Button();
        btnGiaHan = new Button();
        btnTraPhong = new Button();
        btnLichSu = new Button();
        btnLamMoi = new Button();
        btnDong = new Button();
        toolTip = new ToolTip(components);
        tlpRoot.SuspendLayout();
        grpFilters.SuspendLayout();
        flpFilters.SuspendLayout();
        flpToa.SuspendLayout();
        flpTrangThai.SuspendLayout();
        flpTimKiem.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)dgvHopDong).BeginInit();
        flpActions.SuspendLayout();
        SuspendLayout();
        //
        // tlpRoot
        //
        tlpRoot.ColumnCount = 2;
        tlpRoot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        tlpRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        tlpRoot.Controls.Add(lblTitle, 0, 0);
        tlpRoot.Controls.Add(grpFilters, 0, 1);
        tlpRoot.Controls.Add(dgvHopDong, 0, 2);
        tlpRoot.Controls.Add(lblRecordCount, 0, 3);
        tlpRoot.Controls.Add(flpActions, 1, 3);
        tlpRoot.Dock = DockStyle.Fill;
        tlpRoot.Name = "tlpRoot";
        tlpRoot.Padding = new Padding(20, 14, 20, 12);
        tlpRoot.RowCount = 4;
        tlpRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 58F));
        tlpRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 94F));
        tlpRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        tlpRoot.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tlpRoot.Size = new Size(1100, 620);
        tlpRoot.TabIndex = 0;
        //
        // lblTitle
        //
        tlpRoot.SetColumnSpan(lblTitle, 2);
        lblTitle.Dock = DockStyle.Fill;
        lblTitle.Font = new Font("Segoe UI", 20F, FontStyle.Bold);
        lblTitle.ForeColor = Color.FromArgb(35, 40, 48);
        lblTitle.Margin = new Padding(0, 0, 0, 6);
        lblTitle.Name = "lblTitle";
        lblTitle.TabIndex = 0;
        lblTitle.Text = "Quản lý hợp đồng";
        lblTitle.TextAlign = ContentAlignment.MiddleLeft;
        //
        // grpFilters
        //
        tlpRoot.SetColumnSpan(grpFilters, 2);
        grpFilters.Controls.Add(flpFilters);
        grpFilters.Dock = DockStyle.Fill;
        grpFilters.Margin = new Padding(0, 0, 0, 14);
        grpFilters.Name = "grpFilters";
        grpFilters.Padding = new Padding(14, 8, 12, 10);
        grpFilters.TabIndex = 1;
        grpFilters.TabStop = false;
        grpFilters.Text = "Bộ lọc";
        //
        // flpFilters
        //
        flpFilters.Controls.Add(flpToa);
        flpFilters.Controls.Add(flpTrangThai);
        flpFilters.Controls.Add(flpTimKiem);
        flpFilters.Dock = DockStyle.Fill;
        flpFilters.Margin = new Padding(0);
        flpFilters.Name = "flpFilters";
        flpFilters.Padding = new Padding(0, 3, 0, 0);
        flpFilters.TabIndex = 0;
        //
        // flpToa
        //
        flpToa.AutoSize = true;
        flpToa.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        flpToa.Controls.Add(lblToa);
        flpToa.Controls.Add(cboToa);
        flpToa.Margin = new Padding(0, 0, 12, 4);
        flpToa.Name = "flpToa";
        flpToa.TabIndex = 0;
        flpToa.WrapContents = false;
        lblToa.AutoSize = true;
        lblToa.Margin = new Padding(0);
        lblToa.MinimumSize = new Size(44, 32);
        lblToa.Name = "lblToa";
        lblToa.Text = "Tòa";
        lblToa.TextAlign = ContentAlignment.MiddleLeft;
        cboToa.DropDownStyle = ComboBoxStyle.DropDownList;
        cboToa.Margin = new Padding(0, 3, 0, 0);
        cboToa.Name = "cboToa";
        cboToa.Size = new Size(160, 28);
        cboToa.TabIndex = 0;
        //
        // flpTrangThai
        //
        flpTrangThai.AutoSize = true;
        flpTrangThai.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        flpTrangThai.Controls.Add(lblTrangThai);
        flpTrangThai.Controls.Add(cboTrangThai);
        flpTrangThai.Margin = new Padding(0, 0, 12, 4);
        flpTrangThai.Name = "flpTrangThai";
        flpTrangThai.TabIndex = 1;
        flpTrangThai.WrapContents = false;
        lblTrangThai.AutoSize = true;
        lblTrangThai.Margin = new Padding(0);
        lblTrangThai.MinimumSize = new Size(90, 32);
        lblTrangThai.Name = "lblTrangThai";
        lblTrangThai.Text = "Trạng thái";
        lblTrangThai.TextAlign = ContentAlignment.MiddleLeft;
        cboTrangThai.DropDownStyle = ComboBoxStyle.DropDownList;
        cboTrangThai.Margin = new Padding(0, 3, 0, 0);
        cboTrangThai.Name = "cboTrangThai";
        cboTrangThai.Size = new Size(160, 28);
        cboTrangThai.TabIndex = 0;
        //
        // flpTimKiem
        //
        flpTimKiem.AutoSize = true;
        flpTimKiem.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        flpTimKiem.Controls.Add(txtTimKiem);
        flpTimKiem.Controls.Add(btnTim);
        flpTimKiem.Margin = new Padding(0);
        flpTimKiem.Name = "flpTimKiem";
        flpTimKiem.TabIndex = 2;
        flpTimKiem.WrapContents = false;
        txtTimKiem.AccessibleName = "Tìm hợp đồng";
        txtTimKiem.Margin = new Padding(0, 3, 12, 0);
        txtTimKiem.Name = "txtTimKiem";
        txtTimKiem.PlaceholderText = "Mã HĐ, mã SV, tên sinh viên, mã phòng";
        txtTimKiem.Size = new Size(292, 27);
        txtTimKiem.TabIndex = 0;
        toolTip.SetToolTip(txtTimKiem, "Nhập mã hợp đồng, mã sinh viên, tên sinh viên hoặc mã phòng rồi nhấn Enter hoặc bấm Tìm.");
        btnTim.Margin = new Padding(0);
        btnTim.Name = "btnTim";
        btnTim.Size = new Size(88, 34);
        btnTim.TabIndex = 1;
        btnTim.Tag = "primary";
        btnTim.Text = "⌕  Tìm";
        //
        // dgvHopDong
        //
        tlpRoot.SetColumnSpan(dgvHopDong, 2);
        dgvHopDong.AllowUserToAddRows = false;
        dgvHopDong.AllowUserToDeleteRows = false;
        dgvHopDong.BackgroundColor = Color.FromArgb(246, 246, 250);
        dgvHopDong.Dock = DockStyle.Fill;
        dgvHopDong.Margin = new Padding(0);
        dgvHopDong.Name = "dgvHopDong";
        dgvHopDong.ReadOnly = true;
        dgvHopDong.RowHeadersVisible = false;
        dgvHopDong.TabIndex = 2;
        //
        // lblRecordCount
        //
        lblRecordCount.AutoSize = true;
        lblRecordCount.Dock = DockStyle.Fill;
        lblRecordCount.ForeColor = Color.FromArgb(100, 112, 128);
        lblRecordCount.Margin = new Padding(0, 12, 0, 0);
        lblRecordCount.Name = "lblRecordCount";
        lblRecordCount.TabIndex = 3;
        lblRecordCount.Text = "0 hợp đồng";
        lblRecordCount.TextAlign = ContentAlignment.MiddleLeft;
        //
        // flpActions
        //
        flpActions.AutoSize = true;
        flpActions.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        flpActions.Controls.Add(btnDong);
        flpActions.Controls.Add(btnLamMoi);
        flpActions.Controls.Add(btnLichSu);
        flpActions.Controls.Add(btnTraPhong);
        flpActions.Controls.Add(btnGiaHan);
        flpActions.Controls.Add(btnChuyenPhong);
        flpActions.Dock = DockStyle.Fill;
        flpActions.FlowDirection = FlowDirection.RightToLeft;
        flpActions.Margin = new Padding(0);
        flpActions.Name = "flpActions";
        flpActions.Padding = new Padding(0, 12, 0, 0);
        flpActions.TabIndex = 4;
        btnChuyenPhong.Margin = new Padding(9, 0, 0, 8);
        btnChuyenPhong.Name = "btnChuyenPhong";
        btnChuyenPhong.Size = new Size(144, 36);
        btnChuyenPhong.TabIndex = 0;
        btnChuyenPhong.Tag = "primary";
        btnChuyenPhong.Text = "⇄  Chuyển phòng";
        btnGiaHan.Margin = new Padding(9, 0, 0, 8);
        btnGiaHan.Name = "btnGiaHan";
        btnGiaHan.Size = new Size(100, 36);
        btnGiaHan.TabIndex = 1;
        btnGiaHan.Text = "✎  Gia hạn";
        btnTraPhong.Margin = new Padding(9, 0, 0, 8);
        btnTraPhong.Name = "btnTraPhong";
        btnTraPhong.Size = new Size(100, 36);
        btnTraPhong.TabIndex = 2;
        btnTraPhong.Tag = "danger";
        btnTraPhong.Text = "Trả phòng";
        btnLichSu.Margin = new Padding(9, 0, 0, 8);
        btnLichSu.Name = "btnLichSu";
        btnLichSu.Size = new Size(154, 36);
        btnLichSu.TabIndex = 3;
        btnLichSu.Text = "Lịch sử / Bàn giao";
        btnLamMoi.Margin = new Padding(9, 0, 0, 8);
        btnLamMoi.Name = "btnLamMoi";
        btnLamMoi.Size = new Size(104, 36);
        btnLamMoi.TabIndex = 4;
        btnLamMoi.Text = "↻  Làm mới";
        btnDong.Margin = new Padding(9, 0, 0, 8);
        btnDong.Name = "btnDong";
        btnDong.Size = new Size(84, 36);
        btnDong.TabIndex = 5;
        btnDong.Text = "Đóng";
        //
        // FrmHopDong
        //
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScroll = true;
        BackColor = Color.FromArgb(246, 246, 250);
        ClientSize = new Size(1100, 620);
        Controls.Add(tlpRoot);
        Font = new Font("Segoe UI", 11F);
        Name = "FrmHopDong";
        StartPosition = FormStartPosition.CenterParent;
        Text = "Quản lý hợp đồng";
        flpToa.ResumeLayout(false);
        flpToa.PerformLayout();
        flpTrangThai.ResumeLayout(false);
        flpTrangThai.PerformLayout();
        flpTimKiem.ResumeLayout(false);
        flpTimKiem.PerformLayout();
        flpFilters.ResumeLayout(false);
        flpFilters.PerformLayout();
        grpFilters.ResumeLayout(false);
        grpFilters.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)dgvHopDong).EndInit();
        flpActions.ResumeLayout(false);
        tlpRoot.ResumeLayout(false);
        tlpRoot.PerformLayout();
        ResumeLayout(false);
    }
}
