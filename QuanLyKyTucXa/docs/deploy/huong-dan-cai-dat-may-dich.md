# Hướng dẫn Cài đặt & Chạy Phần mềm KTX Home trên Máy Đích

> Dành cho máy tính nhận gói bàn giao **`KTXHome_Release`** (đã đóng gói sẵn .NET 10 Runtime — không cần cài Visual Studio hay .NET Runtime).

---

## Bước 1 — Giải nén gói bàn giao

Giải nén thư mục **`KTXHome_Release\`** vào ổ đĩa dữ liệu (ví dụ `D:\KTXHome_Release\` hoặc `C:\KTXHome_Release\`).

> **Lưu ý quan trọng:** **Không** copy vào `C:\Program Files\` để tránh Windows chặn quyền ghi thư mục `Logs\` và file cấu hình `appsettings.local.json`.

Cấu trúc chuẩn của gói bàn giao sau khi giải nén:

```text
KTXHome_Release\
├── app\                              # Chứa QuanLyKyTucXa.WinForms.exe, appsettings.json và các file .dll
├── database\
│   ├── scripts\                      # Bộ script SQL (01, 02, 03, 05, 06, 07, 08) và setup-db-may-dich.ps1
│   └── snapshots\                    # File dữ liệu bàn giao LatestData.sql
└── appsettings.local.example.json    # File mẫu cấu hình nếu cần bật gửi Email OTP
```

---

## Bước 2 — Thiết lập kết nối Database (Chọn 1 trong 2 kịch bản)

### Kịch bản A — Chạy SQL Server cục bộ ngay trên máy này *(khuyên dùng khi chạy độc lập / demo)*

1. Đảm bảo máy đã cài **SQL Server** (bản mặc định `MSSQLSERVER`, **SQL Server Express** hoặc **LocalDB**) và có **`sqlcmd`** (hoặc **SSMS**).
2. Nạp cơ sở dữ liệu **`QuanLyKTXDB`** theo **1 trong 3 cách**:
   - **Cách 1 — Tự động ngay trên phần mềm `.exe` *(khuyên dùng — không cần PowerShell hay SSMS)*:**
     1. Mở thẳng file **`KTXHome_Release\app\QuanLyKyTucXa.WinForms.exe`**.
     2. Nếu máy **chưa có `QuanLyKTXDB`** (hoặc dùng `.\SQLEXPRESS` / LocalDB): phần mềm sẽ bật hộp thoại **`KTX Home – Cấu hình kết nối SQL Server`** và tự hỏi xác nhận khởi tạo. Bấm **`Yes`** → phần mềm tự tạo cấu trúc 22 bảng và nạp dữ liệu bàn giao **`LatestData.sql`** (579 bản ghi - 12 tháng) chỉ trong vài giây rồi vào thẳng màn **`Đăng nhập`**.
     3. Nếu máy **đã có sẵn `QuanLyKTXDB` cũ** và muốn nạp đè sang **`LatestData.sql`**: tại màn hình **`Đăng nhập`**, bấm link **`Cấu hình CSDL`** ở góc dưới → bấm nút **`Khởi tạo / Nạp LatestData`** → xác nhận **`Yes`**.
   - **Cách 2 — Chạy nhanh bằng PowerShell (dự phòng khi máy có `sqlcmd`):**  
     Mở PowerShell tại thư mục `KTXHome_Release\database\scripts\` và chạy lệnh tương ứng:
     - Nếu cài **SQL Server mặc định** (`localhost` / `.`):
       ```powershell
       powershell -ExecutionPolicy Bypass -File .\setup-db-may-dich.ps1 -ServerInstance "localhost" -DataMode Latest
       ```
     - Nếu cài **SQL Server Express**:
       ```powershell
       powershell -ExecutionPolicy Bypass -File .\setup-db-may-dich.ps1 -ServerInstance ".\SQLEXPRESS" -DataMode Latest
       ```
     - Nếu cài **LocalDB**:
       ```powershell
       powershell -ExecutionPolicy Bypass -File .\setup-db-may-dich.ps1 -ServerInstance "(localdb)\MSSQLLocalDB" -DataMode Latest
       ```
     > **Lưu ý về `-DataMode`:**
     > - Mặc định là `Latest` — nạp dữ liệu bàn giao đầy đủ 12 tháng (`database\snapshots\LatestData.sql`).
     > - `Sample`: chỉ dùng khi thư mục `scripts\` có kèm `04_InsertSampleData.sql`.
     > - *Cảnh báo:* Nếu máy đã có sẵn `QuanLyKTXDB` cũ (ví dụ dữ liệu mẫu cũ), chạy script này sẽ tạo lại bảng chuẩn mới nhất và nạp đè dữ liệu bàn giao `LatestData.sql` (xóa dữ liệu cũ). Chỉ bỏ qua bước 2 nếu `QuanLyKTXDB` trên máy đã đúng phiên bản dữ liệu cần dùng.
   - **Cách 3 — Chạy thủ công trên SSMS (dự phòng khi không có `sqlcmd`):**  
     Mở SSMS → kết nối SQL Server → mở và Execute lần lượt:
     1. `01_CreateDatabase_Tables.sql`
     2. `02_CreateIndexes_Triggers.sql`
     3. `03_StoredProcedures_Views.sql`
     4. `05_LimitRoomCapacity.sql`
     5. Chọn database `QuanLyKTXDB` rồi chạy `database\snapshots\LatestData.sql`
     6. `08_CompleteAcademicCatalog2026.sql`
3. Mở file **`KTXHome_Release\app\QuanLyKyTucXa.WinForms.exe`**.
4. Kiểm tra kết nối lần đầu:
   - Nếu SQL Server là `localhost` (`.`), phần mềm sẽ vào thẳng màn hình **`KTX Home – Đăng nhập`**.
   - Nếu dùng instance khác (VD: `.\SQLEXPRESS` hoặc `(localdb)\MSSQLLocalDB`), hộp thoại **`KTX Home – Cấu hình kết nối SQL Server`** sẽ tự bật → chọn **`SQL Server cục bộ (Windows Authentication)`** → chọn/nhập tên Server → bấm **`Kiểm tra kết nối`** → báo thành công thì bấm **`Lưu & Tiếp tục`**.

---

### Kịch bản B — Kết nối tới máy chủ SQL Server chung trong mạng LAN

1. **Máy trạm không cần cài SQL Server.**  
   *(Yêu cầu phía máy chủ SQL đã bật TCP/IP cổng `1433`, mở Firewall Inbound TCP `1433`, bật chế độ **Mixed Mode Authentication** và tạo SQL Login có quyền trên `QuanLyKTXDB`.)*
2. Mở file **`KTXHome_Release\app\QuanLyKyTucXa.WinForms.exe`**.
3. Khi hộp thoại **`KTX Home – Cấu hình kết nối SQL Server`** tự bật lên:
   - Chọn **`SQL Server mạng LAN (Tài khoản SQL)`**.
   - Nhập **Máy chủ / IP:** `<IP_máy_chủ>,1433` *(VD: `192.168.1.10,1433`)*.
   - Nhập **Database:** `QuanLyKTXDB`.
   - Nhập **Tài khoản SQL** và **Mật khẩu SQL** được cấp.
   - Bấm **`Kiểm tra kết nối`** → báo thành công thì bấm **`Lưu & Tiếp tục`**.
4. Cấu hình sẽ tự lưu vào `appsettings.local.json` trong thư mục `app\`, các lần mở sau sẽ vào thẳng màn hình đăng nhập.

---

## Bước 3 — Đăng nhập kiểm tra

| Tài khoản | Mật khẩu | Vai trò |
|---|---|---|
| `admin` | `Admin@123` | Admin (toàn quyền) |
| `nhanvien01` | `NhanVien@123` | Nhân viên (nghiệp vụ) |
| `sv2026001` *(hoặc `sv2026002`, `sv2026003`)* | `SinhVien@123` | Sinh viên (cá nhân) |

---

## Tùy chọn mở rộng

- **VietQR (tạo mã QR thanh toán):** Chỉ cần máy có kết nối Internet là sử dụng được ngay, không cần cấu hình thêm.
- **Email OTP (quên mật khẩu / xác thực):** Copy `appsettings.local.example.json` vào thư mục `app\`, đổi tên thành **`appsettings.local.json`** (hoặc bổ sung mục `"Email"` vào file `appsettings.local.json` đã có) rồi điền Gmail và **App Password** riêng.

---

## Xử lý lỗi thường gặp

| Hiện tượng lỗi | Nguyên nhân | Cách khắc phục |
|---|---|---|
| Windows hiện màn xanh *"Windows protected your PC"* | File `.exe` chưa ký số | Bấm **`More info`** → **`Run anyway`**. |
| Không tìm thấy máy chủ SQL Server | Dịch vụ SQL chưa chạy, sai tên instance hoặc bị chặn cổng `1433` | Mở `services.msc` → Start **SQL Server**; kiểm tra đúng tên instance (`localhost` / `.\SQLEXPRESS`) hoặc Firewall TCP `1433`. |
| Báo lỗi **4060** *(không mở được database)* | Chưa khởi tạo `QuanLyKTXDB` | Chạy lại `setup-db-may-dich.ps1` (`-DataMode Latest`) hoặc chạy bộ file SQL trên SSMS. |
| Báo lỗi **18456** *(Login failed)* | Sai User/Password SQL hoặc chưa bật Mixed Mode | Kiểm tra lại SQL Login và bật *SQL Server and Windows Authentication* trên máy chủ. |
| Không lưu được cấu hình hoặc không ghi được `Logs\` | Đặt thư mục `app\` trong `C:\Program Files\` | Di chuyển sang `D:\KTXHome_Release\app\` hoặc `C:\KTXHome_Release\app\`. |
| Tiếng Việt bị lỗi dấu `?` trong dữ liệu | Chạy script SQL sai mã hóa UTF-8 | Dùng `setup-db-may-dich.ps1` (đã đặt sẵn `-f 65001`) hoặc mở file chuẩn UTF-8 trên SSMS. |
