using System.Data;
using Microsoft.EntityFrameworkCore;
using QuanLyKyTucXa.Infrastructure.Data.Context;
using QuanLyKyTucXa.Infrastructure.Security;

namespace QuanLyKyTucXa.Infrastructure.Services;

public sealed record InvoiceRow(
    string MaHoaDon,
    string MaHopDong,
    string MaSv,
    string TenSinhVien,
    string MaPhong,
    int Thang,
    int Nam,
    decimal TongTien,
    decimal DaThanhToan,
    decimal ConNo,
    DateOnly HanThanhToan,
    string TrangThai,
    DateTime NgayLap,
    string? GhiChu);

public sealed record InvoiceDetailLine(
    int MaChiTiet,
    string LoaiTien,
    decimal SoLuong,
    decimal DonGia,
    decimal ThanhTien,
    string? GhiChu);

public sealed record PaymentHistoryRow(
    int MaThanhToan,
    DateTime NgayThanhToan,
    decimal SoTien,
    string PhuongThuc,
    string? MaGiaoDich,
    string? NguoiThu,
    string? GhiChu);

public sealed record InvoiceDetailData(
    InvoiceRow Invoice,
    List<InvoiceDetailLine> Items,
    List<PaymentHistoryRow> Payments);

public sealed record InvoiceGenerationSummary(
    int RoomsProcessed,
    int InvoicesCreated,
    int InvoicesUpdated,
    int InvoicesSkippedPaid,
    int InvoicesSkippedExisting,
    List<string> Messages);

public sealed record InvoiceGenerationProgress(int CurrentRoom, int TotalRooms, string RoomId);

public sealed class HoaDonService(Func<AppDbContext> createDb, AuthSession? session = null)
{
    private static readonly string[] AllowedPaymentMethods =
    [
        "Tiền mặt",
        "Chuyển khoản VietQR",
        "Chuyển khoản ngân hàng"
    ];

    public async Task<List<InvoiceRow>> ListAsync(
        int? thang = null,
        int? nam = null,
        string? maPhong = null,
        string? trangThai = null,
        string? keyword = null)
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);

        var today = DateOnly.FromDateTime(DateTime.Today);
        var query = db.HoaDons.AsNoTracking().AsQueryable();

        if (thang is int m) query = query.Where(x => x.Thang == m);
        if (nam is int y) query = query.Where(x => x.Nam == y);
        if (!string.IsNullOrWhiteSpace(maPhong))
        {
            var room = maPhong.Trim();
            query = query.Where(x => x.MaPhong == room);
        }
        if (!string.IsNullOrWhiteSpace(trangThai) && trangThai != "Tất cả")
        {
            var status = trangThai.Trim();
            if (status == "Quá hạn")
            {
                query = query.Where(x =>
                    x.TrangThai == "Quá hạn" ||
                    (x.TrangThai == "Chưa thanh toán" && x.HanThanhToan < today));
            }
            else
            {
                query = query.Where(x => x.TrangThai == status);
            }
        }
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var key = keyword.Trim();
            query = query.Where(x =>
                x.MaHoaDon.Contains(key) ||
                x.MaSv.Contains(key) ||
                x.MaSvNavigation.HoTen.Contains(key) ||
                x.MaPhong.Contains(key));
        }

        return await query
            .OrderByDescending(x => x.Nam)
            .ThenByDescending(x => x.Thang)
            .ThenBy(x => x.MaPhong)
            .ThenBy(x => x.MaSv)
            .Select(x => new InvoiceRow(
                x.MaHoaDon,
                x.MaHopDong,
                x.MaSv,
                x.MaSvNavigation.HoTen,
                x.MaPhong,
                x.Thang,
                x.Nam,
                x.TongTien,
                x.ThanhToans.Sum(t => (decimal?)t.SoTien) ?? 0m,
                x.TongTien - (x.ThanhToans.Sum(t => (decimal?)t.SoTien) ?? 0m) > 0m
                    ? x.TongTien - (x.ThanhToans.Sum(t => (decimal?)t.SoTien) ?? 0m)
                    : 0m,
                x.HanThanhToan,
                x.TrangThai,
                x.NgayLap,
                x.GhiChu))
            .ToListAsync();
    }

    public async Task<InvoiceDetailData> GetDetailAsync(string maHoaDon)
    {
        var id = (maHoaDon ?? "").Trim();
        if (id.Length == 0) throw new InvalidOperationException("Chưa chọn hóa đơn.");

        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);
        return await LoadDetailInternalAsync(db, id);
    }

    public async Task<List<PriceRow>> GetExtraChargeOptionsAsync()
    {
        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);

        return await db.BangGia.AsNoTracking()
            .Where(x => x.TrangThai)
            .OrderBy(x => x.TenDichVu)
            .Select(x => new PriceRow(x.MaBangGia, x.TenDichVu, x.DonViTinh, x.DonGia, x.NgayApDung, x.TrangThai))
            .ToListAsync();
    }

    public async Task<InvoiceGenerationSummary> GenerateForRoomAsync(
        string maPhong,
        int thang,
        int nam,
        DateOnly hanThanhToan,
        bool recalculateUnpaid = false)
    {
        var roomId = (maPhong ?? "").Trim();
        if (roomId.Length == 0) throw new InvalidOperationException("Vui lòng chọn phòng.");
        ValidatePeriodAndDueDate(thang, nam, hanThanhToan);

        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);

        return await GenerateRoomInternalAsync(db, roomId, thang, nam, hanThanhToan, recalculateUnpaid);
    }

    public async Task<InvoiceGenerationSummary> GenerateBulkAsync(
        int thang,
        int nam,
        DateOnly hanThanhToan,
        bool recalculateUnpaid = false,
        IProgress<InvoiceGenerationProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ValidatePeriodAndDueDate(thang, nam, hanThanhToan);

        List<string> roomIds;
        await using (var db = createDb())
        {
            await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);
            roomIds = await db.ChiSoDienNuocs.AsNoTracking()
                .Where(x => x.Thang == thang && x.Nam == nam)
                .OrderBy(x => x.MaPhong)
                .Select(x => x.MaPhong)
                .Distinct()
                .ToListAsync(cancellationToken);
        }

        if (roomIds.Count == 0)
            throw new InvalidOperationException($"Chưa có phòng nào được chốt chỉ số điện nước cho tháng {thang:D2}/{nam}.");

        var created = 0;
        var updated = 0;
        var skippedPaid = 0;
        var skippedExisting = 0;
        var messages = new List<string>();

        for (var i = 0; i < roomIds.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var roomId = roomIds[i];
            progress?.Report(new InvoiceGenerationProgress(i + 1, roomIds.Count, roomId));

            try
            {
                await using var roomDb = createDb();
                await AuthPolicy.RequireAsync(roomDb, session, AppPermission.Staff);
                var result = await GenerateRoomInternalAsync(roomDb, roomId, thang, nam, hanThanhToan, recalculateUnpaid);
                created += result.InvoicesCreated;
                updated += result.InvoicesUpdated;
                skippedPaid += result.InvoicesSkippedPaid;
                skippedExisting += result.InvoicesSkippedExisting;
                messages.AddRange(result.Messages);
            }
            catch (InvalidOperationException ex)
            {
                messages.Add($"Phòng {roomId}: {ex.Message}");
            }
        }

        return new InvoiceGenerationSummary(roomIds.Count, created, updated, skippedPaid, skippedExisting, messages);
    }

    public async Task<InvoiceDetailData> AddExtraChargeAsync(
        string maHoaDon,
        int maBangGia,
        decimal soLuong,
        string? ghiChu)
    {
        var id = (maHoaDon ?? "").Trim();
        if (id.Length == 0) throw new InvalidOperationException("Chưa chọn hóa đơn.");
        if (soLuong <= 0 || soLuong > 10000)
            throw new InvalidOperationException("Số lượng phải lớn hơn 0 và tối đa 10.000.");
        var note = string.IsNullOrWhiteSpace(ghiChu) ? null : ghiChu.Trim();
        if (note?.Length > 200)
            throw new InvalidOperationException("Ghi chú khoản thu tối đa 200 ký tự.");

        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var invoice = await db.HoaDons.AsNoTracking()
            .Where(x => x.MaHoaDon == id)
            .Select(x => new
            {
                x.MaHoaDon,
                x.TrangThai,
                x.TongTien,
                DaThu = x.ThanhToans.Sum(t => (decimal?)t.SoTien) ?? 0m
            })
            .SingleOrDefaultAsync()
            ?? throw new InvalidOperationException("Hóa đơn không còn tồn tại.");

        if (invoice.TrangThai == "Hủy")
            throw new InvalidOperationException("Không thể thêm khoản thu cho hóa đơn đã hủy.");
        if (invoice.TrangThai == "Đã thanh toán" || (invoice.TongTien > 0 && invoice.DaThu >= invoice.TongTien))
            throw new InvalidOperationException("Chỉ thêm phụ phí cho hóa đơn chưa thanh toán đủ.");

        var price = await db.BangGia.AsNoTracking()
            .SingleOrDefaultAsync(x => x.MaBangGia == maBangGia && x.TrangThai)
            ?? throw new InvalidOperationException("Dịch vụ biểu phí không tồn tại hoặc đã ngừng áp dụng.");

        var lineTotal = Math.Round(soLuong * price.DonGia, 0, MidpointRounding.AwayFromZero);
        db.ChiTietHoaDons.Add(new ChiTietHoaDon
        {
            MaHoaDon = id,
            LoaiTien = price.TenDichVu.Length > 50 ? price.TenDichVu[..50] : price.TenDichVu,
            SoLuong = Math.Round(soLuong, 2, MidpointRounding.AwayFromZero),
            DonGia = price.DonGia,
            ThanhTien = lineTotal,
            GhiChu = note ?? $"Đơn vị: {price.DonViTinh}"
        });

        await db.SaveChangesAsync();
        await tx.CommitAsync();

        await using var readDb = createDb();
        return await LoadDetailInternalAsync(readDb, id);
    }

    public async Task CancelInvoiceAsync(string maHoaDon, string lyDo)
    {
        var id = (maHoaDon ?? "").Trim();
        var reason = (lyDo ?? "").Trim();
        if (id.Length == 0) throw new InvalidOperationException("Chưa chọn hóa đơn.");
        if (reason.Length is < 1 or > 200)
            throw new InvalidOperationException("Lý do hủy hóa đơn phải từ 1 đến 200 ký tự.");

        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var invoice = await db.HoaDons.SingleOrDefaultAsync(x => x.MaHoaDon == id)
            ?? throw new InvalidOperationException("Hóa đơn không còn tồn tại.");

        if (invoice.TrangThai == "Hủy")
            throw new InvalidOperationException("Hóa đơn này đã bị hủy trước đó.");

        if (await db.ThanhToans.AnyAsync(t => t.MaHoaDon == id))
            throw new InvalidOperationException("Không thể hủy hóa đơn đã phát sinh giao dịch thanh toán.");

        invoice.TrangThai = "Hủy";
        var cancelNote = $"Hủy hóa đơn: {reason}";
        invoice.GhiChu = string.IsNullOrWhiteSpace(invoice.GhiChu)
            ? (cancelNote.Length > 255 ? cancelNote[..255] : cancelNote)
            : AppendNote(invoice.GhiChu, cancelNote, 255);

        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task<InvoiceDetailData> RecordPaymentAsync(
        string maHoaDon,
        decimal soTien,
        string phuongThuc,
        string? maGiaoDich,
        string? ghiChu)
    {
        var id = (maHoaDon ?? "").Trim();
        var method = (phuongThuc ?? "").Trim();
        var txCode = string.IsNullOrWhiteSpace(maGiaoDich) ? null : maGiaoDich.Trim();
        var note = string.IsNullOrWhiteSpace(ghiChu) ? null : ghiChu.Trim();

        if (id.Length == 0) throw new InvalidOperationException("Chưa chọn hóa đơn.");
        if (soTien <= 0) throw new InvalidOperationException("Số tiền thu phải lớn hơn 0.");
        if (!AllowedPaymentMethods.Contains(method, StringComparer.Ordinal))
            throw new InvalidOperationException("Phương thức thanh toán không hợp lệ.");
        if (txCode?.Length > 100)
            throw new InvalidOperationException("Mã giao dịch tối đa 100 ký tự.");
        if (note?.Length > 255)
            throw new InvalidOperationException("Ghi chú thanh toán tối đa 255 ký tự.");

        await using var db = createDb();
        await AuthPolicy.RequireAsync(db, session, AppPermission.Staff);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var invoice = await db.HoaDons.AsNoTracking()
            .Where(x => x.MaHoaDon == id)
            .Select(x => new
            {
                x.MaHoaDon,
                x.TrangThai,
                x.TongTien,
                DaThu = x.ThanhToans.Sum(t => (decimal?)t.SoTien) ?? 0m
            })
            .SingleOrDefaultAsync()
            ?? throw new InvalidOperationException("Hóa đơn không còn tồn tại.");

        if (invoice.TrangThai == "Hủy")
            throw new InvalidOperationException("Không thể thu tiền cho hóa đơn đã hủy.");

        var outstanding = Math.Max(0m, invoice.TongTien - invoice.DaThu);
        if (outstanding <= 0m)
            throw new InvalidOperationException("Hóa đơn này đã thanh toán đủ.");
        if (soTien > outstanding)
            throw new InvalidOperationException($"Số tiền thu ({soTien:N0} đ) không được vượt quá công nợ còn lại ({outstanding:N0} đ).");

        var collector = string.IsNullOrWhiteSpace(session?.FullName) ? session?.Username : session.FullName.Trim();
        if (collector?.Length > 100) collector = collector[..100];

        db.ThanhToans.Add(new ThanhToan
        {
            MaHoaDon = id,
            NgayThanhToan = DateTime.Now,
            SoTien = Math.Round(soTien, 2, MidpointRounding.AwayFromZero),
            PhuongThuc = method,
            MaGiaoDich = txCode,
            NguoiThu = collector,
            GhiChu = note
        });

        await db.SaveChangesAsync();
        await tx.CommitAsync();

        // Đọc lại bằng DbContext mới (AsNoTracking) để lấy TrangThai mới do Trigger SQL cập nhật.
        await using var readDb = createDb();
        return await LoadDetailInternalAsync(readDb, id);
    }

    private async Task<InvoiceGenerationSummary> GenerateRoomInternalAsync(
        AppDbContext db,
        string roomId,
        int thang,
        int nam,
        DateOnly hanThanhToan,
        bool recalculateUnpaid)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var reading = await db.ChiSoDienNuocs.AsNoTracking()
            .SingleOrDefaultAsync(x => x.MaPhong == roomId && x.Thang == thang && x.Nam == nam)
            ?? throw new InvalidOperationException($"Chưa có chỉ số điện nước tháng {thang:D2}/{nam} cho phòng {roomId}.");

        var contracts = await db.HopDongs.AsNoTracking()
            .Where(h => h.TrangThai == "Hiệu lực" && h.MaGiuongNavigation.MaPhong == roomId)
            .OrderBy(h => h.MaSv)
            .Select(h => new { h.MaHopDong, h.MaSv, h.TienPhongThang })
            .ToListAsync();

        if (contracts.Count == 0)
            throw new InvalidOperationException($"Phòng {roomId} hiện không có sinh viên nào có hợp đồng hiệu lực.");

        var dienTieuThu = reading.ChiSoDienCuoi - reading.ChiSoDienDau;
        var nuocTieuThu = reading.ChiSoNuocCuoi - reading.ChiSoNuocDau;
        var periodEnd = new DateOnly(nam, thang, DateTime.DaysInMonth(nam, thang));
        var rates = await DienNuocService.ReadActiveUtilityRatesAsync(db, periodEnd);

        if (dienTieuThu > 0 && rates.ElectricityPrice <= 0)
            throw new InvalidOperationException("Chưa có đơn giá Tiền điện đang áp dụng trong Bảng giá.");
        if (nuocTieuThu > 0 && rates.WaterPrice <= 0)
            throw new InvalidOperationException("Chưa có đơn giá Tiền nước đang áp dụng trong Bảng giá.");

        var totalElectricCost = Math.Round(dienTieuThu * rates.ElectricityPrice, 0, MidpointRounding.AwayFromZero);
        var totalWaterCost = Math.Round(nuocTieuThu * rates.WaterPrice, 0, MidpointRounding.AwayFromZero);
        var studentCount = contracts.Count;

        var created = 0;
        var updated = 0;
        var skippedPaid = 0;
        var skippedExisting = 0;
        var messages = new List<string>();
        var periodNote = $"Hóa đơn tháng {thang:D2}/{nam}";

        for (var i = 0; i < studentCount; i++)
        {
            var contract = contracts[i];
            var electricShare = SplitShare(totalElectricCost, studentCount, i);
            var waterShare = SplitShare(totalWaterCost, studentCount, i);

            var existing = await db.HoaDons
                .Where(h => h.MaHopDong == contract.MaHopDong && h.Thang == thang && h.Nam == nam)
                .Select(h => new
                {
                    h.MaHoaDon,
                    h.TrangThai,
                    h.GhiChu,
                    HasPayments = h.ThanhToans.Any(),
                    HasStandardLines = h.ChiTietHoaDons.Any(c =>
                        c.LoaiTien == "Tiền phòng" || c.LoaiTien == "Tiền điện" || c.LoaiTien == "Tiền nước")
                })
                .SingleOrDefaultAsync();

            if (existing is not null)
            {
                if (existing.TrangThai != "Hủy")
                {
                    if (!existing.HasStandardLines)
                    {
                        // Hóa đơn bồi thường (BT-...) cùng kỳ: gộp bổ sung dòng Tiền phòng + Điện nước,
                        // giữ nguyên các dòng bồi thường và ThanhToan đã thu để Trigger SQL tính lại TongTien/ConNo.
                        var mergedNote = string.IsNullOrWhiteSpace(existing.GhiChu)
                            ? periodNote
                            : existing.GhiChu.Contains(periodNote, StringComparison.OrdinalIgnoreCase)
                                ? existing.GhiChu
                                : $"{existing.GhiChu} | {periodNote}";
                        if (mergedNote.Length > 255) mergedNote = mergedNote[..255];

                        await db.HoaDons
                            .Where(h => h.MaHoaDon == existing.MaHoaDon)
                            .ExecuteUpdateAsync(s => s
                                .SetProperty(h => h.MaPhong, roomId)
                                .SetProperty(h => h.HanThanhToan, hanThanhToan)
                                .SetProperty(h => h.GhiChu, mergedNote));

                        AddStandardDetailLines(
                            db,
                            existing.MaHoaDon,
                            contract.TienPhongThang,
                            dienTieuThu,
                            rates.ElectricityPrice,
                            electricShare,
                            nuocTieuThu,
                            rates.WaterPrice,
                            waterShare,
                            studentCount);

                        await db.SaveChangesAsync();
                        updated++;
                        messages.Add($"{existing.MaHoaDon} ({contract.MaSv}): đã gộp bổ sung tiền phòng và điện nước vào hóa đơn hiện có.");
                        continue;
                    }

                    if (existing.HasPayments || existing.TrangThai == "Đã thanh toán")
                    {
                        skippedPaid++;
                        messages.Add($"{existing.MaHoaDon} ({contract.MaSv}): đã có thanh toán, giữ nguyên.");
                        continue;
                    }
                    if (!recalculateUnpaid)
                    {
                        skippedExisting++;
                        continue;
                    }

                    // Chỉ xóa 3 dòng tự động; bảo toàn khoản bồi thường tài sản và mọi phụ phí thêm tay.
                    await db.ChiTietHoaDons
                        .Where(c => c.MaHoaDon == existing.MaHoaDon
                            && (c.LoaiTien == "Tiền phòng" || c.LoaiTien == "Tiền điện" || c.LoaiTien == "Tiền nước"))
                        .ExecuteDeleteAsync();

                    await db.HoaDons
                        .Where(h => h.MaHoaDon == existing.MaHoaDon)
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(h => h.MaPhong, roomId)
                            .SetProperty(h => h.HanThanhToan, hanThanhToan)
                            .SetProperty(h => h.GhiChu, periodNote));

                    AddStandardDetailLines(
                        db,
                        existing.MaHoaDon,
                        contract.TienPhongThang,
                        dienTieuThu,
                        rates.ElectricityPrice,
                        electricShare,
                        nuocTieuThu,
                        rates.WaterPrice,
                        waterShare,
                        studentCount);

                    await db.SaveChangesAsync();
                    updated++;
                    continue;
                }

                // Hóa đơn cũ đã Hủy vẫn giữ cặp khóa UQ_HoaDon_HopDong_Thang_Nam -> tái sử dụng an toàn.
                await db.ChiTietHoaDons
                    .Where(c => c.MaHoaDon == existing.MaHoaDon)
                    .ExecuteDeleteAsync();

                await db.HoaDons
                    .Where(h => h.MaHoaDon == existing.MaHoaDon)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(h => h.MaPhong, roomId)
                        .SetProperty(h => h.HanThanhToan, hanThanhToan)
                        .SetProperty(h => h.TrangThai, "Chưa thanh toán")
                        .SetProperty(h => h.NgayLap, DateTime.Now)
                        .SetProperty(h => h.GhiChu, periodNote));

                AddStandardDetailLines(
                    db,
                    existing.MaHoaDon,
                    contract.TienPhongThang,
                    dienTieuThu,
                    rates.ElectricityPrice,
                    electricShare,
                    nuocTieuThu,
                    rates.WaterPrice,
                    waterShare,
                    studentCount);

                await db.SaveChangesAsync();
                created++;
                continue;
            }

            var invoiceId = await BuildUniqueInvoiceIdAsync(db, nam, thang, contract.MaSv);
            db.HoaDons.Add(new HoaDon
            {
                MaHoaDon = invoiceId,
                MaHopDong = contract.MaHopDong,
                MaSv = contract.MaSv,
                MaPhong = roomId,
                Thang = thang,
                Nam = nam,
                TongTien = 0m,
                HanThanhToan = hanThanhToan,
                TrangThai = "Chưa thanh toán",
                NgayLap = DateTime.Now,
                GhiChu = periodNote
            });

            AddStandardDetailLines(
                db,
                invoiceId,
                contract.TienPhongThang,
                dienTieuThu,
                rates.ElectricityPrice,
                electricShare,
                nuocTieuThu,
                rates.WaterPrice,
                waterShare,
                studentCount);

            await db.SaveChangesAsync();
            created++;
        }

        await tx.CommitAsync();
        return new InvoiceGenerationSummary(1, created, updated, skippedPaid, skippedExisting, messages);
    }

    private static void AddStandardDetailLines(
        AppDbContext db,
        string invoiceId,
        decimal roomPrice,
        int electricUsed,
        decimal electricUnitPrice,
        decimal electricShare,
        int waterUsed,
        decimal waterUnitPrice,
        decimal waterShare,
        int studentCount)
    {
        db.ChiTietHoaDons.Add(new ChiTietHoaDon
        {
            MaHoaDon = invoiceId,
            LoaiTien = "Tiền phòng",
            SoLuong = 1m,
            DonGia = roomPrice,
            ThanhTien = roomPrice,
            GhiChu = "Tiền phòng theo hợp đồng"
        });

        // Bảng ChiTietHoaDon có CHECK (SoLuong > 0): chỉ chèn dòng điện/nước khi có tiêu thụ.
        if (electricUsed > 0)
        {
            var qty = Math.Max(0.01m, Math.Round((decimal)electricUsed / studentCount, 2, MidpointRounding.AwayFromZero));
            db.ChiTietHoaDons.Add(new ChiTietHoaDon
            {
                MaHoaDon = invoiceId,
                LoaiTien = "Tiền điện",
                SoLuong = qty,
                DonGia = electricUnitPrice,
                ThanhTien = electricShare,
                GhiChu = $"Điện phòng: {electricUsed} kWh chia {studentCount} người"
            });
        }

        if (waterUsed > 0)
        {
            var qty = Math.Max(0.01m, Math.Round((decimal)waterUsed / studentCount, 2, MidpointRounding.AwayFromZero));
            db.ChiTietHoaDons.Add(new ChiTietHoaDon
            {
                MaHoaDon = invoiceId,
                LoaiTien = "Tiền nước",
                SoLuong = qty,
                DonGia = waterUnitPrice,
                ThanhTien = waterShare,
                GhiChu = $"Nước phòng: {waterUsed} m3 chia {studentCount} người"
            });
        }
    }

    private static decimal SplitShare(decimal total, int count, int index)
    {
        if (total <= 0m) return 0m;
        var baseShare = Math.Floor(total / count);
        var remainder = (long)(total - baseShare * count);
        return index < remainder ? baseShare + 1m : baseShare;
    }

    private static async Task<string> BuildUniqueInvoiceIdAsync(AppDbContext db, int nam, int thang, string maSv)
    {
        var baseId = $"HD-{nam:D4}{thang:D2}-{maSv}";
        if (baseId.Length > 30) baseId = baseId[..30];
        if (!await db.HoaDons.AnyAsync(x => x.MaHoaDon == baseId)) return baseId;

        for (var i = 1; i <= 99; i++)
        {
            var suffix = $"-{i}";
            var prefix = baseId.Length + suffix.Length > 30 ? baseId[..(30 - suffix.Length)] : baseId;
            var candidate = prefix + suffix;
            if (!await db.HoaDons.AnyAsync(x => x.MaHoaDon == candidate)) return candidate;
        }

        return $"HD-{nam:D4}{thang:D2}-{Guid.NewGuid().ToString("N")[..18].ToUpperInvariant()}";
    }

    private static async Task<InvoiceDetailData> LoadDetailInternalAsync(AppDbContext db, string maHoaDon)
    {
        var invoice = await db.HoaDons.AsNoTracking()
            .Where(x => x.MaHoaDon == maHoaDon)
            .Select(x => new InvoiceRow(
                x.MaHoaDon,
                x.MaHopDong,
                x.MaSv,
                x.MaSvNavigation.HoTen,
                x.MaPhong,
                x.Thang,
                x.Nam,
                x.TongTien,
                x.ThanhToans.Sum(t => (decimal?)t.SoTien) ?? 0m,
                x.TongTien - (x.ThanhToans.Sum(t => (decimal?)t.SoTien) ?? 0m) > 0m
                    ? x.TongTien - (x.ThanhToans.Sum(t => (decimal?)t.SoTien) ?? 0m)
                    : 0m,
                x.HanThanhToan,
                x.TrangThai,
                x.NgayLap,
                x.GhiChu))
            .SingleOrDefaultAsync()
            ?? throw new InvalidOperationException("Không tìm thấy hóa đơn.");

        var items = await db.ChiTietHoaDons.AsNoTracking()
            .Where(x => x.MaHoaDon == maHoaDon)
            .OrderBy(x => x.MaChiTiet)
            .Select(x => new InvoiceDetailLine(x.MaChiTiet, x.LoaiTien, x.SoLuong, x.DonGia, x.ThanhTien, x.GhiChu))
            .ToListAsync();

        var payments = await db.ThanhToans.AsNoTracking()
            .Where(x => x.MaHoaDon == maHoaDon)
            .OrderByDescending(x => x.NgayThanhToan)
            .ThenByDescending(x => x.MaThanhToan)
            .Select(x => new PaymentHistoryRow(
                x.MaThanhToan,
                x.NgayThanhToan,
                x.SoTien,
                x.PhuongThuc,
                x.MaGiaoDich,
                x.NguoiThu,
                x.GhiChu))
            .ToListAsync();

        return new InvoiceDetailData(invoice, items, payments);
    }

    private static void ValidatePeriodAndDueDate(int thang, int nam, DateOnly hanThanhToan)
    {
        if (thang is < 1 or > 12)
            throw new InvalidOperationException("Tháng lập hóa đơn phải từ 1 đến 12.");
        if (nam is < 2020 or > 2100)
            throw new InvalidOperationException("Năm lập hóa đơn phải từ 2020 trở lên.");
        if (hanThanhToan < new DateOnly(2020, 1, 1))
            throw new InvalidOperationException("Hạn thanh toán không hợp lệ.");
    }

    private static string AppendNote(string existing, string added, int maxLength)
    {
        const string separator = " | ";
        if (added.Length >= maxLength) return added[^maxLength..];
        var keep = maxLength - separator.Length - added.Length;
        if (keep <= 0) return added;
        var prefix = existing.Length > keep ? existing[..keep] : existing;
        return prefix + separator + added;
    }
}
