using System.Drawing.Printing;
using QuanLyKyTucXa.Infrastructure.Services;

namespace QuanLyKyTucXa.WinForms.Forms.Reports;

/// <summary>
/// Tài liệu in Hóa đơn cá nhân KTX dùng cho PrintPreviewDialog (Chương 8).
/// </summary>
internal sealed class InvoicePrintDocument : PrintDocument
{
    private readonly InvoicePrintData _invoice;

    public InvoicePrintDocument(InvoicePrintData invoice)
    {
        _invoice = invoice;
        DocumentName = $"HoaDon_{invoice.MaHoaDon}";
    }

    protected override void OnPrintPage(PrintPageEventArgs e)
    {
        base.OnPrintPage(e);
        if (e.Graphics is null) return;

        var g = e.Graphics;
        var left = e.MarginBounds.Left;
        var right = e.MarginBounds.Right;
        var width = e.MarginBounds.Width;
        float y = e.MarginBounds.Top;

        using var fOrg = new Font("Segoe UI", 10F, FontStyle.Bold);
        using var fTitle = new Font("Segoe UI", 16F, FontStyle.Bold);
        using var fSub = new Font("Segoe UI", 10F, FontStyle.Italic);
        using var fSection = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        using var fBody = new Font("Segoe UI", 9.5F);
        using var fBold = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        using var penBorder = new Pen(Color.FromArgb(148, 163, 184), 1f);
        using var penHeavy = new Pen(Color.FromArgb(14, 34, 64), 1.6f);
        using var headerBg = new SolidBrush(Color.FromArgb(232, 238, 247));
        using var ink = new SolidBrush(Color.FromArgb(15, 23, 42));
        using var muted = new SolidBrush(Color.FromArgb(71, 85, 105));

        g.DrawString("BAN QUẢN LÝ KÝ TÚC XÁ SINH VIÊN", fOrg, ink, left, y);
        var printDate = $"Ngày in: {DateTime.Now:dd/MM/yyyy HH:mm}";
        var printDateSize = g.MeasureString(printDate, fBody);
        g.DrawString(printDate, fBody, muted, right - printDateSize.Width, y);
        y += 26;

        g.DrawLine(penHeavy, left, y, right, y);
        y += 14;

        using (var sfCenter = new StringFormat { Alignment = StringAlignment.Center })
        {
            g.DrawString("PHIẾU BÁO / HÓA ĐƠN TIỀN PHÒNG & DỊCH VỤ", fTitle, ink, new RectangleF(left, y, width, 30), sfCenter);
            y += 30;
            g.DrawString($"Kỳ thu: Tháng {_invoice.Thang:D2}/{_invoice.Nam}   •   Mã hóa đơn: {_invoice.MaHoaDon}", fSub, muted, new RectangleF(left, y, width, 22), sfCenter);
            y += 30;
        }

        // Student & Room info box
        var infoBox = new RectangleF(left, y, width, 96);
        g.DrawRectangle(penBorder, infoBox.X, infoBox.Y, infoBox.Width, infoBox.Height);
        var col2 = left + width * 0.52f;

        g.DrawString($"Sinh viên: {_invoice.TenSinhVien} ({_invoice.MaSv})", fBold, ink, left + 12, y + 10);
        g.DrawString($"Lớp / Khoa: {_invoice.Lop} - {_invoice.Khoa}", fBody, ink, left + 12, y + 34);
        g.DrawString($"Hợp đồng: {_invoice.MaHopDong}", fBody, ink, left + 12, y + 58);

        g.DrawString($"Phòng: {_invoice.TenPhong} ({_invoice.MaPhong}) - {_invoice.TenToa}", fBold, ink, col2, y + 10);
        g.DrawString($"Hạn thanh toán: {_invoice.HanThanhToan:dd/MM/yyyy}", fBody, ink, col2, y + 34);
        g.DrawString($"Trạng thái: {_invoice.TrangThai}", fBold, ink, col2, y + 58);
        y += 116;

        // Table Header
        var cols = new[]
        {
            (Title: "STT", Width: 45f, Align: StringAlignment.Center),
            (Title: "Khoản thu", Width: 145f, Align: StringAlignment.Near),
            (Title: "Số lượng", Width: 75f, Align: StringAlignment.Far),
            (Title: "Đơn giá", Width: 95f, Align: StringAlignment.Far),
            (Title: "Thành tiền", Width: 110f, Align: StringAlignment.Far),
            (Title: "Ghi chú", Width: width - 470f, Align: StringAlignment.Near)
        };

        const float rowH = 28f;
        var headerRect = new RectangleF(left, y, width, rowH);
        g.FillRectangle(headerBg, headerRect);
        g.DrawRectangle(penBorder, headerRect.X, headerRect.Y, headerRect.Width, headerRect.Height);

        var x = (float)left;
        foreach (var col in cols)
        {
            using var sf = new StringFormat { Alignment = col.Align, LineAlignment = StringAlignment.Center };
            g.DrawString(col.Title, fBold, ink, new RectangleF(x + 6, y, col.Width - 12, rowH), sf);
            x += col.Width;
            if (x < right - 1) g.DrawLine(penBorder, x, y, x, y + rowH);
        }
        y += rowH;

        for (var i = 0; i < _invoice.Lines.Count; i++)
        {
            var line = _invoice.Lines[i];
            g.DrawRectangle(penBorder, left, y, width, rowH);
            string[] values =
            [
                (i + 1).ToString(),
                line.LoaiTien,
                line.SoLuong.ToString("0.##"),
                line.DonGia.ToString("N0"),
                line.ThanhTien.ToString("N0"),
                line.GhiChu ?? ""
            ];

            x = left;
            for (var c = 0; c < cols.Length; c++)
            {
                using var sf = new StringFormat
                {
                    Alignment = cols[c].Align,
                    LineAlignment = StringAlignment.Center,
                    Trimming = StringTrimming.EllipsisCharacter
                };
                g.DrawString(values[c], fBody, ink, new RectangleF(x + 6, y, cols[c].Width - 12, rowH), sf);
                x += cols[c].Width;
                if (x < right - 1) g.DrawLine(penBorder, x, y, x, y + rowH);
            }
            y += rowH;
        }

        y += 16;

        // Summary block
        var summaryX = left + width * 0.52f;
        g.DrawString("Tổng tiền hóa đơn:", fBold, ink, summaryX, y);
        DrawRight(g, $"{_invoice.TongTien:N0} đ", fBold, ink, right, y);
        y += 24;

        g.DrawString("Đã thanh toán:", fBody, ink, summaryX, y);
        DrawRight(g, $"{_invoice.DaThanhToan:N0} đ", fBody, ink, right, y);
        y += 24;

        g.DrawLine(penBorder, summaryX, y, right, y);
        y += 8;

        g.DrawString("Số tiền còn nợ:", fSection, ink, summaryX, y);
        DrawRight(g, $"{_invoice.ConNo:N0} đ", fSection, ink, right, y);
        y += 42;

        if (!string.IsNullOrWhiteSpace(_invoice.GhiChu))
        {
            g.DrawString($"Ghi chú: {_invoice.GhiChu}", fSub, muted, left, y);
            y += 30;
        }

        // Signature section
        y = Math.Max(y + 20, e.MarginBounds.Bottom - 110);
        g.DrawString("Người nộp tiền", fBold, ink, left + 50, y);
        g.DrawString("Người lập phiếu", fBold, ink, right - 180, y);
        y += 20;
        g.DrawString("(Ký, ghi rõ họ tên)", fSub, muted, left + 42, y);
        g.DrawString("(Ký, ghi rõ họ tên)", fSub, muted, right - 188, y);

        e.HasMorePages = false;
    }

    private static void DrawRight(Graphics g, string text, Font font, Brush brush, float right, float y)
    {
        var size = g.MeasureString(text, font);
        g.DrawString(text, font, brush, right - size.Width, y);
    }
}

/// <summary>
/// Tài liệu in bảng báo cáo tổng hợp nhiều trang dùng cho PrintPreviewDialog.
/// </summary>
internal sealed class GridReportPrintDocument : PrintDocument
{
    private readonly string _title;
    private readonly string _subtitle;
    private readonly string[] _headers;
    private readonly IReadOnlyList<string[]> _rows;
    private readonly float[]? _columnWeights;
    private int _rowIndex;
    private int _pageNumber;

    public GridReportPrintDocument(
        string title,
        string subtitle,
        string[] headers,
        IReadOnlyList<string[]> rows,
        float[]? columnWeights = null)
    {
        _title = title;
        _subtitle = subtitle;
        _headers = headers;
        _rows = rows;
        _columnWeights = columnWeights;
        DocumentName = "BaoCao_KTX";
        DefaultPageSettings.Landscape = headers.Length > 7;
    }

    protected override void OnBeginPrint(PrintEventArgs e)
    {
        base.OnBeginPrint(e);
        _rowIndex = 0;
        _pageNumber = 0;
    }

    protected override void OnPrintPage(PrintPageEventArgs e)
    {
        base.OnPrintPage(e);
        if (e.Graphics is null) return;

        _pageNumber++;
        var g = e.Graphics;
        var left = (float)e.MarginBounds.Left;
        var width = (float)e.MarginBounds.Width;
        var bottom = (float)e.MarginBounds.Bottom;
        var y = (float)e.MarginBounds.Top;

        using var fTitle = new Font("Segoe UI", 14F, FontStyle.Bold);
        using var fSub = new Font("Segoe UI", 9F, FontStyle.Italic);
        using var fHead = new Font("Segoe UI", 8.5F, FontStyle.Bold);
        using var fCell = new Font("Segoe UI", 8.5F);
        using var ink = new SolidBrush(Color.FromArgb(15, 23, 42));
        using var muted = new SolidBrush(Color.FromArgb(71, 85, 105));
        using var headerFill = new SolidBrush(Color.FromArgb(232, 238, 247));
        using var border = new Pen(Color.FromArgb(148, 163, 184), 0.8f);
        using var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };

        g.DrawString(_title, fTitle, ink, left, y);
        y += 26;
        g.DrawString(_subtitle, fSub, muted, left, y);
        y += 24;

        var colCount = Math.Max(1, _headers.Length);
        var colWidths = ComputeColumnWidths(width, colCount);
        var headerHeight = MeasureRowHeight(g, _headers, fHead, colWidths, sf);

        g.FillRectangle(headerFill, left, y, width, headerHeight);
        g.DrawRectangle(border, left, y, width, headerHeight);
        var colX = left;
        for (var c = 0; c < colCount; c++)
        {
            var cw = colWidths[c];
            var cellRect = new RectangleF(colX + 4, y + 2, Math.Max(8f, cw - 8), headerHeight - 4);
            g.DrawString(_headers[c], fHead, ink, cellRect, sf);
            if (c > 0) g.DrawLine(border, colX, y, colX, y + headerHeight);
            colX += cw;
        }
        y += headerHeight;

        var drawnOnPage = 0;
        while (_rowIndex < _rows.Count)
        {
            var values = _rows[_rowIndex];
            var rowHeight = MeasureRowHeight(g, values, fCell, colWidths, sf);
            if (y + rowHeight > bottom - 22 && drawnOnPage > 0)
                break;

            g.DrawRectangle(border, left, y, width, rowHeight);
            colX = left;
            for (var c = 0; c < colCount; c++)
            {
                var cw = colWidths[c];
                var cellText = c < values.Length ? values[c] : "";
                var cellRect = new RectangleF(colX + 4, y + 2, Math.Max(8f, cw - 8), rowHeight - 4);
                g.DrawString(cellText, fCell, ink, cellRect, sf);
                if (c > 0) g.DrawLine(border, colX, y, colX, y + rowHeight);
                colX += cw;
            }
            y += rowHeight;
            _rowIndex++;
            drawnOnPage++;
        }

        var footer = $"Trang {_pageNumber}  •  Tổng số dòng: {_rows.Count:N0}";
        g.DrawString(footer, fSub, muted, left, bottom - 16);

        e.HasMorePages = _rowIndex < _rows.Count;
    }

    private float[] ComputeColumnWidths(float totalWidth, int colCount)
    {
        var weights = new float[colCount];
        if (_columnWeights is { Length: > 0 } && _columnWeights.Length == colCount)
        {
            for (var c = 0; c < colCount; c++)
                weights[c] = Math.Max(1f, _columnWeights[c]);
        }
        else
        {
            var sampleCount = Math.Min(30, _rows.Count);
            for (var c = 0; c < colCount; c++)
            {
                var maxLen = _headers[c].Length;
                for (var r = 0; r < sampleCount; r++)
                {
                    if (c < _rows[r].Length && _rows[r][c].Length > maxLen)
                        maxLen = _rows[r][c].Length;
                }
                weights[c] = Math.Clamp(maxLen, 6, 36);
            }
        }

        var minWidth = Math.Max(42f, Math.Min(72f, totalWidth / colCount * 0.65f));
        var remaining = Math.Max(0f, totalWidth - minWidth * colCount);
        var weightSum = weights.Sum();
        var widths = new float[colCount];
        for (var c = 0; c < colCount; c++)
            widths[c] = minWidth + (weightSum > 0f ? remaining * (weights[c] / weightSum) : 0f);
        return widths;
    }

    private static float MeasureRowHeight(Graphics g, string[] cells, Font font, float[] colWidths, StringFormat sf)
    {
        var maxHeight = 0f;
        for (var c = 0; c < colWidths.Length; c++)
        {
            var text = c < cells.Length ? cells[c] : "";
            if (string.IsNullOrEmpty(text)) continue;
            var size = g.MeasureString(text, font, new SizeF(Math.Max(16f, colWidths[c] - 8f), 200f), sf);
            if (size.Height > maxHeight) maxHeight = size.Height;
        }
        return Math.Clamp(maxHeight + 8f, 28f, 48f);
    }
}
