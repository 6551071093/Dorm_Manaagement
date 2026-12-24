# Hướng dẫn Test Nghiệp vụ Thủ công (Sát Frontend WinForms)

> Tài liệu dùng để kiểm thử quy trình đầu-cuối (End-to-End) và ca biên trực tiếp trên giao diện ứng dụng **Quản lý Ký túc xá (KTX Home)** trước khi đóng gói `.exe`.  
> Mọi tên **Menu / Nút bấm / Hộp thoại / Cột bảng** dưới đây khớp chính xác với mã nguồn WinForms hiện tại.

---

## Bước 0 — Chuẩn bị trước khi test trên Visual Studio tím

1. **Cập nhật Trigger & View/SP mới nhất** (an toàn, **không mất dữ liệu**):
   - Mở **SSMS** → kết nối SQL Server cục bộ (`.` hoặc `localhost`).
   - Chạy lần lượt **2 file**:
     - `database/scripts/02_CreateIndexes_Triggers.sql`
     - `database/scripts/03_StoredProcedures_Views.sql`
   - *(Nếu máy mới chưa có DB `QuanLyKTXDB`, chạy đủ 4 file theo thứ tự `01` → `02` → `03` → `04` hoặc `01` → `02` → `03` → `database/snapshots/LatestData.sql`.)*
2. **Mở dự án bằng Visual Studio tím (`QuanLyKyTucXa.slnx`)**:
   - Đảm bảo `QuanLyKyTucXa.WinForms` được đặt làm **Startup Project** (in đậm).
   - Chọn cấu hình **`Debug`**, nhấn **`F5`** để mở màn hình **`KTX Home – Đăng nhập`**.
3. **Danh sách tài khoản test sẵn có:**

| Tài khoản | Mật khẩu | Vai trò |
|---|---|---|
| `admin` | `Admin@123` | Admin (toàn quyền) |
| `nhanvien01` | `NhanVien@123` | Nhân viên (nghiệp vụ) |
| `sv2026001` *(hoặc `sv2026002`, `sv2026003`)* | `SinhVien@123` | Sinh viên (cá nhân) |

---

## Luồng 1 — Đăng nhập, Phân quyền 3 vai trò & Quản lý tài khoản

**Mục tiêu:** Đảm bảo đăng nhập, menu phân quyền (`Admin` / `NhanVien` / `SinhVien`), đổi mật khẩu và khóa/mở khóa tài khoản hoạt động đúng.

- **Bước 1:** Trên **`KTX Home – Đăng nhập` (`FrmLogin`)** -> nhập `admin` / `Admin@123` -> bấm **`Đăng nhập`** -> mở màn hình chính **`Quản lý ký túc xá - Admin`**.
- **Bước 2:** Kiểm tra thanh Menu & Sidebar của **`Admin`**: thấy đầy đủ `Hệ thống`, `Danh mục`, `Nghiệp vụ`, `Thống kê` và nút sidebar `Sinh viên`, `Phòng`, `Duyệt đơn`, `Điện nước`, `Hóa đơn`, `Sự cố`, `Báo cáo`.
- **Bước 3:** Vào **`Hệ thống`** -> **`Quyền hạn của tôi`** -> xác nhận hiện đúng danh sách quyền của **ADMIN** -> bấm **`OK`**.
- **Bước 4:** Vào **`Hệ thống`** -> **`Quản lý tài khoản`** (mở **`FrmNguoiDung`**):
  - Bấm **`＋ Thêm`** (mở **`Tài khoản người dùng`**) -> điền `Tên đăng nhập`, `Họ và tên`, `Vai trò`, `Email nhận OTP`, `Mật khẩu mới`, tick **`Cho phép đăng nhập`** -> bấm **`Lưu tài khoản`**.
  - Chọn tài khoản vừa tạo trên lưới -> bấm **`✎  Sửa`** -> thử đổi họ tên -> bấm **`Lưu tài khoản`**.
  - Chọn tài khoản vừa tạo -> bấm **`Khóa`** -> xác nhận cột **`Trạng thái`** đổi sang trạng thái khóa.
  - Bấm **`Làm mới`** để tải lại lưới.
- **Bước 5:** Vào **`Hệ thống`** -> **`Đổi mật khẩu`** (mở **`ChangePasswordDialog`**) -> test nhập `Mật khẩu mới` và `Nhập lại` lệch nhau -> xác nhận báo *"Mật khẩu nhập lại chưa khớp."* -> bấm **`Đóng`**.
- **Bước 6:** Vào **`Hệ thống`** -> **`Đăng xuất`** -> quay về **`FrmLogin`**.
- **Bước 7:** Đăng nhập lại bằng **`nhanvien01` / `NhanVien@123`** -> xác nhận **KHÔNG** thấy `Thống kê`, `Quản lý tài khoản`, `Lưu dữ liệu bàn giao`. Sau đó đăng xuất.
- **Bước 8:** Đăng nhập bằng **`sv2026001` / `SinhVien@123`** -> xác nhận màn hình chính chuyển sang tab **`Cá nhân` (`FrmCaNhan`)** với 3 mục `Phòng / Hợp đồng`, `Hóa đơn của tôi`, `Báo hỏng của tôi`. Đăng xuất.

**Kết quả đạt:** Cả 3 vai trò thấy đúng chức năng được phép, đổi mật khẩu / khóa / thêm / sửa tài khoản hoạt động mượt, không lỗi crash.

---

## Luồng 2 — Quản lý Sinh viên & Nhập/Xuất Excel

**Mục tiêu:** Thêm/sửa/lọc sinh viên, kiểm tra quy tắc `Email` không bắt buộc, và luồng Excel Import/Export.

- **Bước 1:** Đăng nhập `admin` -> bấm sidebar **`Sinh viên`** (hoặc `Danh mục` -> `Sinh viên`) -> mở **`Quản lý sinh viên` (`FrmSinhVien`)**.
- **Bước 2:** Bấm **`＋  Thêm`** (mở **`Thêm / Sửa sinh viên`**):
  - Nhập đầy đủ các ô có dấu `*`: `Mã sinh viên *`, `Họ và tên *`, `Ngày sinh *`, `Giới tính *`, `CCCD *` (12 số), `Số điện thoại *` (10 số), `Khoa *`, `Lớp *`.
  - Để trống ô **`Email`** (kiểm tra nghiệp vụ Email tùy chọn).
  - Bấm **`Lưu`** -> xác nhận sinh viên mới xuất hiện trên lưới với trạng thái **`Chờ xếp phòng`**.
- **Bước 3:** Kiểm tra bộ lọc trong **`GroupBox "Bộ lọc"`**:
  - Chọn **`Khoa`** -> xác nhận danh sách **`Lớp`** lọc theo khoa tương ứng.
  - Gõ mã SV vừa tạo vào ô **`Mã SV, họ tên, CCCD, SĐT`** -> bấm **`⌕  Tìm`** -> lưới trả đúng 1 dòng.
- **Bước 4:** Chọn sinh viên vừa tạo -> bấm **`✎  Sửa`** -> bổ sung `Quê quán` -> bấm **`Lưu`** -> xác nhận cập nhật thành công.
- **Bước 5:** Kiểm tra **Excel**:
  - Bấm **`Tải mẫu Excel`** -> lưu file mẫu về Desktop.
  - Mở file mẫu, thêm 1 dòng sinh viên mới hợp lệ (không trùng Mã SV/CCCD/SĐT) -> lưu file.
  - Quay lại app -> bấm **`Nhập Excel`** -> chọn file vừa sửa -> mở **`Xem trước nhập Excel sinh viên` (`StudentImportPreviewDialog`)** -> kiểm tra dòng hợp lệ -> bấm **`Xác nhận nhập`**.
  - Bấm **`Xuất Excel`** -> lưu file `.xlsx` -> mở file kiểm tra tiếng Việt UTF-8 không lỗi font và đủ cột.

**Kết quả đạt:** Thêm không cần Email thành công; lọc Khoa/Lớp đúng; Import Excel có màn xem trước và chỉ nạp dòng hợp lệ; Export Excel mở tốt bằng Excel.

---

## Luồng 3 — Quản lý Tòa nhà, Phòng, Giường & Tài sản phòng

**Mục tiêu:** Đảm bảo tự động sinh giường theo sức chứa phòng, sơ đồ màu giường và quản lý tài sản phòng.

- **Bước 1:** Vào **`Danh mục`** -> **`Tòa nhà`** (`FrmToaNha`):
  - Kiểm tra danh sách tòa hiện có -> thử **`Thêm`** 1 tòa test -> **`Lưu`** -> gõ vào ô tìm kiếm -> bấm **`Tìm kiếm`** -> sau đó chọn tòa test bấm **`Xóa`** nếu không dùng tiếp.
- **Bước 2:** Vào **`Danh mục`** -> **`Phòng`** (`FrmPhong`):
  - Bấm **`＋  Thêm`** (mở **`Thêm / Sửa phòng`**).
  - Nhập `Mã phòng *`, `Tên phòng *`, chọn `Tòa nhà *`, `Tầng *`, `Loại phòng *`, `Sức chứa *` (ví dụ `4`), `Giá phòng (đ) *`.
  - Bấm **`Lưu`**.
  - **Kiểm tra:** Vào **`Danh mục`** -> **`Giường`** (`FrmGiuong`) -> lọc theo `Mã phòng` vừa tạo -> xác nhận hệ thống đã tự tạo đúng **4 giường** màu **Xanh (trống)**.
- **Bước 3:** Trên **`Quản lý giường` (`FrmGiuong`)**:
  - Chọn 1 giường trống -> thử **`Cập nhật trạng thái`** sang bảo trì/hỏng -> xác nhận màu chuyển **Xám/Cam**, sau đó đổi lại **Trống**.
  - Bấm **`Tài sản phòng`** -> thêm 1 tài sản mẫu (VD: `Bàn học`, `Số lượng`: `4`, tình trạng bình thường) -> bấm lưu để dùng cho bước trả phòng ở Luồng 5.
- **Bước 4:** Quay lại **`FrmPhong`** -> chọn phòng -> **`✎  Sửa`** -> thử tick **`Đang sửa chữa`** -> **`Lưu`** -> kiểm tra trạng thái phòng đổi sang đang sửa chữa trên lưới và trên sơ đồ Dashboard -> bỏ tick và **`Lưu`** lại.

**Kết quả đạt:** Số giường đồng bộ theo `Sức chứa`, màu giường đổi đúng trạng thái, tài sản phòng lưu thành công.

---

## Luồng 4 — Đăng ký KTX → Tra cứu → Duyệt / Từ chối đơn & Lập Hợp đồng

**Mục tiêu:** Đi hết quy trình từ lúc nộp đơn đăng ký đến lúc duyệt đơn tự động tạo hợp đồng hiệu lực.

- **Bước 1:** Vào **`Nghiệp vụ`** -> **`Đăng ký KTX`** (`FrmDangKyKtx`):
  - Chọn `Sinh viên *` (chọn sinh viên trạng thái **`Chờ xếp phòng`** vừa tạo ở Luồng 2).
  - Chọn `Phòng đề xuất` (phòng còn trống), nhập `Học kỳ *`, `Năm học *`, `Ghi chú`.
  - Bấm **`Gửi đơn đăng ký`**.
- **Bước 2:** Vào **`Nghiệp vụ`** -> **`Tra cứu đơn`** (`FrmTraCuuDangKy`):
  - Nhập Mã SV vào ô tìm kiếm -> bấm **`⌕  Tìm`** -> xác nhận đơn mới có trạng thái **`Chờ duyệt`**.
- **Bước 3 (Nhánh Từ chối):** Vào **`Nghiệp vụ`** -> **`Duyệt đơn`** (`FrmDuyetDon`):
  - Tạo thêm 1 đơn nháp khác nếu muốn giữ đơn chính -> chọn đơn nháp -> bấm **`Từ chối`** (mở **`Lý do từ chối` / `ReasonDialog`**) -> nhập lý do -> bấm **`Xác nhận từ chối`**.
  - Kiểm tra trong **`Tra cứu đơn`**: đơn chuyển sang **`Từ chối`** kèm ghi chú lý do.
- **Bước 4 (Nhánh Duyệt lập hợp đồng):** Trên **`FrmDuyetDon`**:
  - Chọn đơn chính của sinh viên -> bấm **`Duyệt lập hợp đồng`** (mở **`Duyệt đơn` / `ApprovalDialog`**).
  - Chọn **`Giường trống`**, ngày **`Bắt đầu`**, ngày **`Kết thúc`** (lớn hơn ngày bắt đầu), **`Tiền cọc (VNĐ)`** (VD: `500,000`).
  - Bấm **`Duyệt và lập hợp đồng`**.
- **Bước 5:** Kiểm tra liên kết dữ liệu:
  - Vào **`Quản lý sinh viên`**: sinh viên đổi trạng thái sang **`Đang ở`**.
  - Vào **`Quản lý giường`**: giường được chọn đổi sang màu **Đỏ (đang sử dụng)**.
  - Vào **`Nghiệp vụ`** -> **`Hợp đồng`** (`FrmHopDong`): xuất hiện hợp đồng mới đang hiệu lực.

**Kết quả đạt:** Duyệt đơn tạo hợp đồng, cập nhật giường & sinh viên đồng bộ; từ chối lưu rõ lý do.

---

## Luồng 5 — Vòng đời Hợp đồng (Gia hạn, Chuyển phòng, Trả phòng & Bồi thường)

**Mục tiêu:** Kiểm tra đầy đủ 3 nghiệp vụ chính trên `FrmHopDong` mới nhất sau PR #20.

- **Bước 1:** Vào **`Nghiệp vụ`** -> **`Hợp đồng`** (`FrmHopDong`) -> lọc theo **`Tòa`**, **`Trạng thái`**, hoặc gõ Mã SV/Mã HĐ -> bấm **`⌕  Tìm`**.
- **Bước 2 (Gia hạn):** Chọn hợp đồng vừa tạo -> bấm **`✎  Gia hạn`** (mở **`Gia hạn hợp đồng`**) -> chọn ngày kết thúc mới lớn hơn ngày hiện tại -> xác nhận lưu -> kiểm tra cột ngày kết thúc đã cập nhật.
- **Bước 3 (Chuyển phòng):** Chọn hợp đồng -> bấm **`⇄  Chuyển phòng`** (mở **`Chọn giường mới`**) -> chọn 1 giường trống khác -> xác nhận.
  - **Kiểm tra:** Vào **`FrmGiuong`** xác nhận **giường cũ đã về Trống (Xanh)** và **giường mới sang Đang sử dụng (Đỏ)**.
- **Bước 4 (Lịch sử / Bàn giao):** Chọn hợp đồng -> bấm **`Lịch sử / Bàn giao`** -> kiểm tra hiển thị lịch sử hợp đồng & biên bản bàn giao.
- **Bước 5 (Trả phòng & Bồi thường tài sản):** Chọn 1 hợp đồng **test riêng** (không phải hợp đồng bạn muốn giữ để test Hóa đơn ở Luồng 6):
  - Bấm **`Trả phòng`** (mở **`HandoverDialog`**).
  - Trong bảng tài sản: sửa cột **`SL thực tế`** nhỏ hơn **`SL giao`** và nhập số tiền vào cột **`Bồi thường (đ)`** (VD: `150000`).
  - Tick **`Đã kiểm tra tài sản và thiết bị phòng`** (và nếu đã thu ngoài: tick **`Đã lập biên bản và thực thu khoản bồi thường`** / chọn **`Phương thức thu:`**).
  - Nhập **`Ghi chú:`** -> bấm xác nhận lưu.
  - **Kiểm tra:** Hợp đồng kết thúc, giường về Trống, sinh viên về trạng thái rời phòng/đã trả phòng; khoản bồi thường được ghi nhận (nếu giữ sang hóa đơn tháng sẽ có dòng **`BT-...`**).

**Kết quả đạt:** Bộ lọc `Tòa`/`Trạng thái` mượt, không giật lưới; chuyển phòng đổi trạng thái 2 giường đúng; biên bản trả phòng lưu đúng số liệu.

---

## Luồng 6 — Bảng giá, Điện nước, Hóa đơn (Gộp `BT-...`) & Thanh toán VietQR

**Mục tiêu:** Đi hết chuỗi nghiệp vụ tài chính: đơn giá → ghi chỉ số → lập hóa đơn → gộp bồi thường → thu tiền / VietQR.

- **Bước 1:** Vào **`Danh mục`** -> **`Bảng giá và dịch vụ`** (`FrmBangGia`):
  - Kiểm tra có đủ đơn giá đang áp dụng cho **Điện** và **Nước**.
  - Thử **`Thêm`** 1 dịch vụ phụ (VD: `Gửi xe máy`, đơn vị `tháng`, đơn giá `50000`, tick **`Đang áp dụng`**) -> bấm **`Lưu`**.
- **Bước 2:** Vào **`Điện nước`** -> **`Nhập chỉ số điện nước`** (`FrmChiSoDienNuoc`):
  - Bấm **`Ghi chỉ số`** -> chọn phòng đang có hợp đồng hiệu lực -> chọn tháng/năm.
  - Kiểm tra dòng gợi ý chỉ số kỳ trước tự nạp.
  - Nhập chỉ số điện cuối >= đầu và chỉ số nước cuối >= đầu -> bấm **`Lưu`**.
- **Bước 3:** Vào **`Nghiệp vụ`** -> **`Hóa đơn`** (`FrmHoaDon`):
  - Bấm **`Lập 1 phòng`** (hoặc **`Lập hàng loạt`**) cho tháng/năm vừa ghi chỉ số.
  - Chọn hóa đơn vừa lập -> xem khung **`Chi tiết khoản thu của hóa đơn đang chọn`**: kiểm tra có đủ dòng **tiền phòng**, **tiền điện**, **tiền nước**.
  - *(Kiểm tra nghiệp vụ gộp bồi thường)*: Nếu trong cùng `(MaHopDong, Thang, Nam)` đã có dòng bồi thường **`BT-...`** (hoặc bấm **`Thêm phụ phí`** thêm 1 khoản phụ phí) -> xác nhận **gộp chung trong cùng 1 hóa đơn tháng**, **không** tạo lỗi trùng hóa đơn, và khi chọn tick **`Tính lại hóa đơn chưa có giao dịch thanh toán`** rồi lập lại thì **khoản phụ phí/bồi thường vẫn được giữ nguyên**.
- **Bước 4:** Chọn hóa đơn còn nợ -> bấm **`Thu tiền / VietQR`** (mở **`FrmThanhToan`**):
  - Bấm **`Tạo mã VietQR`** -> nếu có Internet, ảnh QR hiện lên đúng số tiền & nội dung *(nếu mất mạng sẽ báo lỗi thân thiện và vẫn cho thu tiền mặt bình thường)*.
  - Nhập **`Mã tham chiếu ngân hàng (nếu có)`** và **`Ghi chú thu tiền`** -> bấm **`Xác nhận đã thu tiền`**.
  - Kiểm tra khung **`Lịch sử thanh toán`** xuất hiện giao dịch vừa thu.
- **Bước 5:** Đóng `FrmThanhToan` -> trên **`FrmHoaDon`** xác nhận hóa đơn chuyển sang **`Đã thanh toán`**, `Còn nợ = 0`.

**Kết quả đạt:** Tính tiền điện/nước đúng theo đơn giá hiệu lực; không mất phụ phí/bồi thường khi tính lại; thu tiền cập nhật trạng thái hóa đơn tức thì qua Trigger.

---

## Luồng 7 — Tiếp nhận & Xử lý Sự cố (2 chiều Sinh viên ↔ Nhân viên)

**Mục tiêu:** Sinh viên gửi báo hỏng, nhân viên/admin nhìn thấy trên Dashboard và cập nhật xử lý.

- **Bước 1:** Đăng xuất -> đăng nhập **`sv2026001` / `SinhVien@123`**.
- **Bước 2:** Trên màn hình **`Cá nhân` (`FrmCaNhan`)** -> bấm **`Gửi báo hỏng`** (mở **`Gửi báo hỏng phòng đang ở` / `ReportIncidentDialog`**).
- **Bước 3:** Nhập **`Tiêu đề *`** (VD: `Hỏng bóng đèn phòng tắm`) và **`Mô tả *`** -> bấm **`Gửi báo hỏng`**.
- **Bước 4:** Chuyển sang mục **`Báo hỏng của tôi`** trên `FrmCaNhan` -> xác nhận thấy phiếu vừa gửi.
- **Bước 5:** Đăng xuất -> đăng nhập **`nhanvien01` / `NhanVien@123`** (hoặc `admin`).
- **Bước 6:** Kiểm tra khung **`Sự cố đang mở`** trên Dashboard -> thấy sự cố vừa báo.
- **Bước 7:** Bấm sidebar **`Sự cố`** (hoặc `Nghiệp vụ` -> `Sự cố`) -> mở **`Quản lý sự cố` (`FrmSuCo`)** -> chọn dòng sự cố vừa báo -> bấm **`Cập nhật xử lý`** -> đổi trạng thái sang `Đang xử lý` / `Hoàn tất`, nhập ghi chú -> bấm **`Lưu`**.
- **Bước 8:** Quay lại Dashboard -> xác nhận thẻ **`Sự cố đang mở`** giảm đi 1 (nếu đã đổi sang `Hoàn tất`).

**Kết quả đạt:** Thông tin sự cố đồng bộ tức thì giữa tài khoản Sinh viên, Nhân viên và Dashboard.

---

## Luồng 8 — Thống kê Dashboard, Báo cáo & In ấn, Lưu dữ liệu bàn giao

**Mục tiêu:** Xác nhận tầng ADO.NET Stored Procedure, in ấn `PrintPreviewDialog`, xuất Excel báo cáo và backup `LatestData.sql`.

- **Bước 1:** Đăng nhập **`admin` / `Admin@123`**.
- **Bước 2:** Vào **`Thống kê`** -> **`Biểu đồ Dashboard`** (mở **`DashboardForm`**):
  - Xác nhận hiển thị đủ chỉ số tổng quan & biểu đồ theo năm.
  - Đổi giá trị **`Năm:`** -> xác nhận biểu đồ và số liệu cập nhật lại không lỗi.
- **Bước 3:** Bấm **`Mở Báo cáo & In ấn`** (hoặc menu `Thống kê` -> `Báo cáo & In ấn`) -> mở **`FrmBaoCao`**:
  - Chọn loại báo cáo/bộ lọc trong **`Bộ lọc báo cáo`** -> bấm **`Xem`** -> xác nhận lưới có dữ liệu.
  - Bấm **`In hóa đơn`** hoặc **`In báo cáo`** -> xác nhận mở hộp thoại xem trước khi in (`PrintPreviewDialog`), bố cục rõ ràng không mất chữ.
  - Bấm **`Xuất Excel`** -> lưu file `.xlsx` và mở kiểm tra.
- **Bước 4:** Vào **`Hệ thống`** -> **`Lưu dữ liệu bàn giao`** -> xác nhận gợi ý lưu file **`LatestData.sql`**.

**Kết quả đạt:** Biểu đồ ADO.NET tải nhanh đúng số; PrintPreview & Excel hoạt động tốt.

---

## Mục 9 — Checklist Ca Biên & Lỗi Trọng Yếu (Negative Tests)

Đánh dấu `[x]` khi test xong từng ca:

- [ ] **Chặn trùng hợp đồng sinh viên (`UQ_HopDong_SinhVien_HieuLuc`):** Dùng SV đang ở (đã có HĐ hiệu lực) vào `Đăng ký KTX` hoặc `Duyệt đơn` -> phải bị chặn và báo lỗi thân thiện.
- [ ] **Chặn chỉ số điện/nước ngược:** Trên `FrmChiSoDienNuoc`, nhập chỉ số cuối **nhỏ hơn** chỉ số đầu -> phải báo *"Chỉ số điện cuối nhỏ hơn chỉ số đầu"* / *"Chỉ số nước cuối nhỏ hơn chỉ số đầu"* và không cho lưu.
- [ ] **Hủy hóa đơn không tính vào công nợ:** Trên `FrmHoaDon`, chọn 1 hóa đơn chưa thu -> bấm **`Hủy hóa đơn`** -> thử bấm `Xác nhận hủy` khi **để trống lý do** (phải chặn) -> nhập lý do -> xác nhận hủy -> kiểm tra **`Hóa đơn còn nợ`** trên Dashboard và `vw_CongNoHoaDon` **giảm đi đúng 1** (không tính hóa đơn đã hủy).
- [ ] **Khóa đăng nhập khi sai mật khẩu nhiều lần:** Trên `FrmLogin`, thử nhập sai mật khẩu của tài khoản test nhiều lần liên tiếp -> xác nhận bị khóa tạm thời -> đăng nhập `admin` vào **`FrmNguoiDung`** xem cột **`Số lần sai`** & **`Khóa do đăng nhập`** và mở khóa lại được.
- [ ] **Chặn quyền `NhanVien`:** Đăng nhập `nhanvien01` -> xác nhận không thấy/không mở được `Quản lý tài khoản`, `Thống kê`, `Nhập Excel`, nút `Xóa`.
- [ ] **Cấu hình DB khi mất kết nối (`DbConnectionConfigDialog`):** Đổi tạm `"Server=localhost"` trong `appsettings.json` thành `"Server=KHONG_TON_TAI"` -> nhấn **`F5`** -> xác nhận hộp thoại **`KTX Home – Cấu hình kết nối SQL Server`** tự bật lên -> chọn lại `localhost` -> bấm **`Kiểm tra kết nối`** (báo thành công) -> bấm **`Lưu & Tiếp tục`** -> app vào thẳng **`FrmLogin`** bình thường *(nhớ sửa lại `appsettings.json` hoặc xóa file `appsettings.local.json` trong `bin\` sau khi test xong)*.
