# Database QuanLyKTXDB

Ứng dụng dùng **một database `QuanLyKTXDB`**. Toàn bộ 22 bảng, index, trigger, view, stored procedure và dữ liệu danh mục đã được gộp gọn vào 4 script chính **`01` → `02` → `03` → `04`**.

## Các file trong `database/scripts/`

| File | Khi nào dùng |
|---|---|
| `01_CreateDatabase_Tables.sql` | Tạo database `QuanLyKTXDB` và **đầy đủ 22 bảng** (gồm cả tài khoản, OTP, danh mục Khoa/Ngành/Lớp, tài sản phòng & biên bản bàn giao). *Có `DROP TABLE` cũ — không chạy lại trên dữ liệu đang dùng.* |
| `02_CreateIndexes_Triggers.sql` | Tạo toàn bộ Index (gồm 2 Filtered Unique Index hợp đồng và 3 index tài sản/bàn giao) và 3 Triggers sau `01`. |
| `03_StoredProcedures_Views.sql` | Tạo 4 Views và 4 Stored Procedures sau `02`. |
| `04_InsertSampleData.sql` | Nạp dữ liệu mẫu hoàn chỉnh (tài khoản demo, sinh viên, phòng/giường, hóa đơn mẫu và danh mục Khoa/Ngành/Lớp UTC2). *Xóa dữ liệu cũ trước khi nạp.* |
| `06_ResetDemoAccounts.sql` | Tùy chọn đặt lại mật khẩu Admin và bốn tài khoản demo; chỉ chạy khi muốn reset mật khẩu và thu hồi OTP cũ. |

*(Hai file nâng cấp cũ `05_UpdateSchema_Catalog.sql` và `07_UpdateSchema_RoomAssetsHandover.sql` đã được gộp vào `01`/`02`/`04` và xóa bỏ.)*

## Lộ trình nạp SQL cho database mới (4 bước)

1. Kết nối SQL Server của máy mình bằng SSMS.
2. Chạy lần lượt **4 file** (bảo toàn tiếng Việt UTF-8):
   - **`01_CreateDatabase_Tables.sql`**
   - **`02_CreateIndexes_Triggers.sql`**
   - **`03_StoredProcedures_Views.sql`**
   - **`04_InsertSampleData.sql`** *(hoặc thay bước 4 bằng **[snapshots/LatestData.sql](snapshots/LatestData.sql)** nếu muốn dùng bản dữ liệu bàn giao mới nhất của nhóm)*.
3. Cấu hình SQL instance của máy nhận trong `appsettings.local.json` (tham khảo `src/QuanLyKyTucXa.WinForms/appsettings.local.example.json`); chọn `QuanLyKyTucXa.WinForms` làm Startup Project và chạy.

## Máy đang có database và dữ liệu

- Nếu DB cũ từng thiếu bảng từ các đợt trước (ví dụ báo thiếu `dbo.TaiKhoanDangNhap`, `dbo.TaiKhoanOtp`, danh mục Khoa/Ngành/Lớp hoặc bảng tài sản/biên bản): hãy **sao lưu dữ liệu nếu cần**, sau đó chạy lại bộ **`01` → `02` → `03` → `04`** (hoặc `01` → `02` → `03` → `LatestData.sql`).
- Nếu chỉ cần đồng bộ Trigger, View và Stored Procedure mới mà giữ nguyên dữ liệu: chỉ chạy lại **`02_CreateIndexes_Triggers.sql`** và **`03_StoredProcedures_Views.sql`**.
- **Không chạy lại `01` hoặc `04`** trên máy có dữ liệu thật chưa sao lưu.
- **`06_ResetDemoAccounts.sql`** dành riêng cho reset tài khoản demo (có thể chạy riêng phần A hoặc B trong SSMS).

## Tài khoản demo

| Tài khoản | Mật khẩu | Vai trò |
|---|---|---|
| `admin` | `Admin@123` | Admin |
| `nhanvien01` | `NhanVien@123` | Nhân viên |
| `sv2026001`, `sv2026002`, `sv2026003` | `SinhVien@123` | Sinh viên |

Script `04` và `LatestData.sql` dùng các mật khẩu trên. Ứng dụng không tự reset mật khẩu khi mở.

## Bàn giao lần tiếp theo

Admin chọn **Hệ thống → Lưu dữ liệu bàn giao**, lưu đè `database/snapshots/LatestData.sql`, xem lại rồi commit/push cùng code. Người nhận pull và nhập bản này vào database demo. Chỉ pull Git không tự đồng bộ dữ liệu SQL.

Chi tiết: **[Hướng dẫn bàn giao](../docs/BanGiaoDuLieu.md)** và **[Phân quyền](../docs/PhanQuyen_KhoaDangNhap.md)**.
