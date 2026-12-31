# Hướng dẫn Build & Đóng gói (.exe) trên Visual Studio Tím

> Hình thức đóng gói chuẩn: **Self-contained Folder (`win-x64`)** — kèm sẵn .NET 10 Runtime trong 1 thư mục, máy khác giải nén là chạy được ngay (không cần cài .NET Runtime).  
> Hỗ trợ **cả 2 mô hình SQL Server** trên máy đích: **SQL cục bộ** và **SQL mạng LAN**.

---

## 1. Checklist chuẩn bị trước khi Publish

1. Đã chạy xong bộ test nghiệp vụ trong [huong-dan-test-nghiep-vu.md](../testing/huong-dan-test-nghiep-vu.md) và fix hết lỗi (nếu có).
2. Kiểm tra file **`src/QuanLyKyTucXa.WinForms/appsettings.json`** chỉ chứa chuỗi kết nối mặc định sạch:
   ```json
   {
     "ConnectionStrings": {
       "KtxDb": "Server=localhost;Database=QuanLyKTXDB;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True"
     }
   }
   ```
3. **Quan trọng (Bảo mật P0-1):** File `appsettings.local.json` (nếu có chứa mật khẩu Gmail App Password trên máy lập trình) đã được cấu hình `<CopyToPublishDirectory>Never</CopyToPublishDirectory>` trong `.csproj`, nên sẽ **KHÔNG** bị chép vào thư mục Publish.

---

## 2. Thao tác Publish từng bước trên Visual Studio tím

Dự án đã có sẵn Publish Profile:  
`src/QuanLyKyTucXa.WinForms/Properties/PublishProfiles/FolderProfile-WinX64-SelfContained.pubxml`

- **Bước 1:** Mở **`QuanLyKyTucXa.slnx`** bằng **Visual Studio tím**.
- **Bước 2:** Trên thanh công cụ trên cùng, chuyển cấu hình từ `Debug` sang **`Release`**.
- **Bước 3:** Vào menu **`Build`** -> **`Clean Solution`** -> sau đó **`Build Solution`** (xác nhận Output báo `0 failed`).
- **Bước 4:** Trong cửa sổ **Solution Explorer** -> chuột phải vào project **`QuanLyKyTucXa.WinForms`** -> chọn **`Publish...`**.
- **Bước 5:** Kiểm tra khung profile đã chọn **`FolderProfile-WinX64-SelfContained`**:
  - `Configuration`: **`Release | Any CPU`**
  - `Target framework`: **`net10.0-windows`**
  - `Deployment mode`: **`Self-contained`**
  - `Target runtime`: **`win-x64`**
  - `Target location`: `bin\Release\net10.0-windows\win-x64\publish\`
- **Bước 6:** Bấm nút **`Publish`** (góc trên bên phải) -> chờ khoảng 20–60 giây cho tới khi báo **`Publish succeeded`**.
- **Bước 7:** Bấm link **`Open folder`** (hoặc **`Navigate`**) cạnh `Target location` để mở thư mục chứa file **`QuanLyKyTucXa.WinForms.exe`**.
- **Bước 8 (Kiểm tra nhanh):** Trong thư mục `publish/` vừa xuất:
  - Có `QuanLyKyTucXa.WinForms.exe` và `appsettings.json`.
  - **KHÔNG** có file `appsettings.local.json` của máy dev.

---

## 3. Đóng gói thư mục bàn giao mang sang máy khác

Tạo 1 thư mục gọn, ví dụ **`KTXHome_Release/`**, copy vào đúng 3 phần sau rồi nén `.zip`:

```text
KTXHome_Release/
├── app/                              # Copy toàn bộ nội dung thư mục publish/
│   ├── QuanLyKyTucXa.WinForms.exe
│   ├── appsettings.json
│   └── ... (các file .dll runtime)
├── database/                         # Copy thư mục database/scripts/ và snapshots/
│   ├── scripts/
│   │   ├── 01_CreateDatabase_Tables.sql
│   │   ├── 02_CreateIndexes_Triggers.sql
│   │   ├── 03_StoredProcedures_Views.sql
│   │   ├── 04_InsertSampleData.sql
│   │   ├── 06_ResetDemoAccounts.sql
│   │   └── setup-db-may-dich.ps1
│   └── snapshots/
│       └── LatestData.sql
└── appsettings.local.example.json    # File mẫu nếu máy đích cần bật Email OTP
```

> **Lưu ý:** **Không** đặt thư mục `app/` vào `C:\Program Files\` vì tài khoản thường không có quyền ghi vào `Logs/` và `appsettings.local.json` tại đó. Nên giải nén ra `D:\KTXHome\app\` hoặc `C:\KTXHome\app\`.

---

## 4. Triển khai trên máy đích

### Kịch bản A — SQL Server cục bộ trên máy đích (mỗi máy độc lập)

- **Bước 1:** Cài **SQL Server Express** (khuyên dùng) hoặc **SQL Server LocalDB** trên máy đích.
- **Bước 2 (Nạp DB `QuanLyKTXDB`):** Chọn 1 trong 2 cách:
  - **Cách 1 (Nhanh bằng script):** Mở PowerShell tại `KTXHome_Release\database\scripts\`:
    - Nếu SQL mặc định (`.`):
      ```powershell
      powershell -ExecutionPolicy Bypass -File .\setup-db-may-dich.ps1 -ServerInstance "." -DataMode Latest
      ```
    - Nếu SQL Express (`.\SQLEXPRESS`):
      ```powershell
      powershell -ExecutionPolicy Bypass -File .\setup-db-may-dich.ps1 -ServerInstance ".\SQLEXPRESS" -DataMode Latest
      ```
    - Mặc định là **`-DataMode Latest`** (nạp `LatestData.sql`); chỉ dùng `-DataMode Sample` khi thư mục `scripts/` có kèm `04_InsertSampleData.sql`.
  - **Cách 2 (Bằng SSMS):** Mở SSMS -> kết nối SQL Server -> mở và chạy lần lượt **`01` → `02` → `03` → `04`** (hoặc thay `04` bằng `LatestData.sql` sau khi chọn dropdown DB `QuanLyKTXDB`).
- **Bước 3:** Chạy **`KTXHome_Release\app\QuanLyKyTucXa.WinForms.exe`**.
  - Nếu tên instance đúng là `localhost`, app vào thẳng **`KTX Home – Đăng nhập`**.
  - Nếu tên instance khác (VD: `.\SQLEXPRESS` hoặc `(localdb)\MSSQLLocalDB`), hộp thoại **`KTX Home – Cấu hình kết nối SQL Server`** sẽ tự bật lên -> chọn chế độ **`SQL Server cục bộ (Windows Authentication)`** -> chọn/gõ Server -> bấm **`Kiểm tra kết nối`** -> bấm **`Lưu & Tiếp tục`**.

### Kịch bản B — Kết nối về 1 máy chủ SQL Server chung trong mạng LAN

- **Trên máy chủ chứa SQL Server:**
  1. Mở **SQL Server Configuration Manager** -> **SQL Server Network Configuration** -> **Protocols for ...** -> **Enable `TCP/IP`**.
  2. Double-click **`TCP/IP`** -> tab **IP Addresses** -> kéo xuống **`IPAll`** -> xóa `TCP Dynamic Ports`, đặt `TCP Port` = **`1433`** -> Restart dịch vụ **SQL Server**.
  3. Mở **Windows Defender Firewall** -> thêm Inbound Rule cho **Port TCP `1433`**.
  4. Bật chế độ **Mixed Mode Authentication** (SQL Server and Windows Authentication) và tạo 1 SQL Login có quyền trên `QuanLyKTXDB`. *(Nếu nối qua VPN thay vì LAN, xem thêm `docs/DungChungDatabase_QuaVPN.md`.)*
- **Trên máy trạm chạy app `.exe`:**
  1. Giải nén `KTXHome_Release\app\` vào `D:\KTXHome\app\`.
  2. Chạy **`QuanLyKyTucXa.WinForms.exe`** -> khi hộp thoại **`KTX Home – Cấu hình kết nối SQL Server`** hiện lên:
     - Chọn **`SQL Server mạng LAN (Tài khoản SQL)`**.
     - **Máy chủ / IP:** VD `192.168.1.10,1433`.
     - **Database:** `QuanLyKTXDB`.
     - Nhập **Tài khoản SQL** & **Mật khẩu SQL**.
     - Bấm **`Kiểm tra kết nối`** -> xác nhận báo thành công -> bấm **`Lưu & Tiếp tục`**.
  3. Cấu hình sẽ tự lưu vào `appsettings.local.json` cạnh file `.exe`, các lần mở sau vào thẳng màn hình đăng nhập.

### Tùy chọn bật Email OTP & VietQR trên máy đích

- **VietQR:** Chỉ cần máy đích có kết nối Internet là bấm **`Tạo mã VietQR`** được ngay (không cần key cấu hình).
- **Email OTP (Quên mật khẩu):** Copy `appsettings.local.example.json` vào cạnh `QuanLyKyTucXa.WinForms.exe`, đổi tên thành **`appsettings.local.json`** (hoặc bổ sung section `"Email"` vào file `appsettings.local.json` đã có), điền Gmail + **App Password** riêng của máy/đơn vị sử dụng.

---

## 5. Xử lý lỗi thường gặp khi chạy `.exe` trên máy khác

| Hiện tượng lỗi | Nguyên nhân | Cách khắc phục |
|---|---|---|
| Windows hiện màn xanh *"Windows protected your PC"* | File `.exe` chưa ký số (code signing) | Bấm **`More info`** -> **`Run anyway`**. |
| Báo *"Không tìm thấy máy chủ SQL Server"* | Dịch vụ SQL chưa bật, sai tên instance hoặc chặn port 1433 | Mở `services.msc` -> Start **SQL Server**; kiểm tra lại `.\SQLEXPRESS` / Firewall TCP `1433`. |
| Báo lỗi **4060** *(không tìm thấy database)* | Chưa nạp script tạo `QuanLyKTXDB` | Chạy `setup-db-may-dich.ps1` hoặc chạy 4 script SQL trên SSMS. |
| Báo lỗi **18456** | Sai tài khoản / mật khẩu SQL hoặc chưa bật Mixed Mode | Kiểm tra SQL Login & bật SQL Server and Windows Authentication trên máy chủ. |
| Không lưu được `appsettings.local.json` / không ghi được `Logs/` | Đặt thư mục app trong `C:\Program Files\` | Di chuyển thư mục `app/` sang `D:\KTXHome\app\` hoặc `C:\KTXHome\app\`. |
| Chữ tiếng Việt trong DB bị lỗi `?` | Chạy script SQL sai encoding | Luôn dùng `sqlcmd -f 65001` (script `setup-db-may-dich.ps1` đã cấu hình sẵn) hoặc mở file UTF-8 trong SSMS. |
