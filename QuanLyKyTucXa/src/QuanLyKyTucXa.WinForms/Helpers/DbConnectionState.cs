namespace QuanLyKyTucXa.WinForms.Helpers;

/// <summary>
/// Giữ chuỗi kết nối SQL hiện hành để màn hình Đăng nhập có thể đổi máy chủ
/// hoặc khởi tạo lại dữ liệu mà không cần khởi động lại ứng dụng.
/// </summary>
public sealed class DbConnectionState(string connectionString)
{
    public string ConnectionString { get; set; } = connectionString;
}
