# KTX Home Web

Project ASP.NET Core MVC riêng, dùng chung Domain/Application/Infrastructure và database với WinForms.

Chạy trong Visual Studio: mở solution, chọn QuanLyKyTucXa.Web làm Startup Project rồi F5. Hoặc dotnet run --project src/QuanLyKyTucXa.Web --urls http://localhost:5180.

Đã có: đăng nhập bằng tài khoản thật, đăng ký tài khoản chờ kích hoạt, phiên riêng từng trình duyệt, kiểm tra lại quyền/mật khẩu/trạng thái tài khoản ở máy chủ, dashboard số liệu SQL, CRUD sinh viên qua SinhVienService, danh sách phòng, gửi và tra cứu đơn, sinh viên xem dữ liệu cá nhân của mình.

Chưa chuyển hết từ WinForms: quên/đổi mật khẩu OTP, quản lý tài khoản, sửa phòng, duyệt/từ chối đơn trên web, nhập/xuất Excel, nghiệp vụ hóa đơn/điện nước/sự cố cho nhân viên, dashboard sơ đồ phòng và báo cáo.

appsettings.local.json chỉ lưu cấu hình database của máy, không commit. Không sao chép mật khẩu SMTP vào code. Không tạo hoặc reset database khi khởi động web. Dữ liệu CRUD web lưu trực tiếp vào database hiện có.

Phiên đăng nhập lưu trong bộ nhớ máy chủ, hết hạn sau 8 giờ và mất khi khởi động lại. Mở lại trình duyệt sẽ yêu cầu đăng nhập. Khi triển khai nhiều máy chủ cần thay kho phiên dùng chung. Bản hiện tại phục vụ chạy localhost; chưa triển khai Internet. Khi đưa online cần HTTPS, quản lý secrets, cấu hình Data Protection và máy chủ SQL phù hợp.