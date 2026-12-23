# MA TRẬN TEST CASE (`docs/testing/test-cases.md`)

Tài liệu ánh xạ 1-1 giữa kịch bản kiểm thử nghiệp vụ và bộ test tự động xUnit trong [`tests/QuanLyKyTucXa.Tests/`](../../tests/QuanLyKyTucXa.Tests/).

## 1. Tổng quan Kiến trúc Kiểm thử 2 Tầng

| Tầng | Trait xUnit | Yêu cầu SQL Server | Cơ sở dữ liệu | Mục đích |
|---|---|:---:|---|---|
| **Unit Test** | `Category=Unit` | Không | Không | Kiểm tra nhanh mật khẩu, validation, Excel ClosedXML, công thức chia tiền và đồng bộ hằng trạng thái với SQL `CHECK`. Chạy mặc định trên CI. |
| **SQL Integration Test** | `Category=SqlIntegration` | Có (`localhost` hoặc env `KTX_TEST_SERVER`) | **`QuanLyKTXDB_Test`** *(tách biệt hoàn toàn `QuanLyKTXDB` demo)* | Kiểm tra schema, Trigger, View, SP, Filtered Unique Index, phân quyền RBAC, giao dịch liên phân hệ và ADO.NET báo cáo. |

## 2. Bảng Test Case Matrix

### 2.1. Xác thực, Mật khẩu & Phân quyền (`TC-AUTH`)

| ID | Tầng | Tiền điều kiện | Đầu vào | Kết quả mong đợi | Hàm test xUnit |
|---|---|---|---|---|---|
| `TC-AUTH-01` | Unit | Không | `"Ktx@2026!"` (băm 2 lần) | Chuỗi băm có prefix `PBKDF2-SHA256$600000$`, 4 phần, salt ngẫu nhiên (2 lần khác nhau). | `PasswordHashTests.Create_ProducesPbkdf2Sha256With600kAndRandomSalt` |
| `TC-AUTH-02` | Unit | Hash PBKDF2 hợp lệ | Mật khẩu đúng / sai | Đúng trả `true`, `needsUpgrade = false`; sai trả `false`. | `PasswordHashTests.Verify_CorrectAndWrongPassword_WorksWithoutUpgrade` |
| `TC-AUTH-03` | Unit | Hash SHA-256 64-hex cũ | Mật khẩu đúng / sai | Đúng trả `true`, `needsUpgrade = true`; sai trả `false`. | `PasswordHashTests.Verify_LegacySha256HexHash_ReturnsTrueAndRequestsUpgrade` |
| `TC-AUTH-04` | Unit | Không | Mật khẩu yếu (`""`, ngắn, thiếu hoa/thường/số/ký tự đặc biệt, có dấu cách) / mạnh | Yếu ném `InvalidOperationException`; mạnh (`Ktx@2026!`) hợp lệ. | `PasswordHashTests.ValidateNew_RejectsWeakPasswords` / `ValidateNew_AcceptsStrongPassword` |
| `TC-AUTH-05` | Unit | Không | Username, Họ tên, Email hợp lệ & không hợp lệ | Chuẩn hóa khoảng trắng / chữ thường; chặn ký tự sai, `..`, `.invalid`. | `AccountValidationTests.Username_*` / `FullName_*` / `Email_*` |
| `TC-AUTH-06` | SqlIntegration | DB test đã nạp mẫu `04` | `admin`, `nhanvien01`, `sv2026001` | Đăng nhập đúng 3 role, `StudentId = SV2026001` cho SV. | `AuthAndRbacTests.Login_AllThreeRoles_Succeeds` |
| `TC-AUTH-07` | SqlIntegration | DB test đã nạp mẫu `04` | Username không tồn tại vs mật khẩu sai | Trả cùng 1 thông báo lỗi (chống dò tên đăng nhập). | `AuthAndRbacTests.Login_InvalidUsernameOrPassword_ReturnsUnifiedMessage` |
| `TC-AUTH-08` | SqlIntegration | DB test đã nạp mẫu `04` | Sai 5 lần → Admin mở khóa → Đăng nhập lại | Khóa cả DB lẫn in-memory; mở khóa xong đăng nhập lại được ngay. | `AuthAndRbacTests.Login_LocksAfterFiveFailures_AndAdminUnlockClearsBothDbAndMemory` |
| `TC-AUTH-09` | SqlIntegration | Phiên `SinhVien` (`sv2026001`) | Gọi API quản trị user, cấu hình phòng, đăng ký hộ `SV2026002` | Bị chặn bằng `UnauthorizedAccessException` (chống IDOR). | `AuthAndRbacTests.StudentRole_BlockedFromAdminAndStaffActions_AndIsolatedByMaSv` |

### 2.2. Hồ sơ Sinh viên & Excel (`TC-RES`)

| ID | Tầng | Tiền điều kiện | Đầu vào | Kết quả mong đợi | Hàm test xUnit |
|---|---|---|---|---|---|
| `TC-RES-01` | Unit | Không | Hồ sơ `SinhVien` có Email trống / hợp lệ / sai / CCCD hoặc SĐT sai | Email trống → `null`; hợp lệ → chữ thường; sai định dạng ném lỗi. | `AccountValidationTests.SinhVienValidateAndNormalize_AllowsEmptyEmail_AndValidatesWhenProvided` |
| `TC-RES-02` | Unit | Không | Xuất mẫu + 2 SV (1 có Email, 1 Email trống) | Đọc lại bằng `SinhVienExcelService.Read` khớp 100%, 0 lỗi. | `SinhVienExcelServiceTests.WriteTemplate_And_ReadBack_MatchesColumnsAndAllowsEmptyEmail` |
| `TC-RES-03` | Unit | File Excel tạm | Ô chứa công thức `="SV"&"2099099"` | Chặn không nạp dòng, trả lỗi công thức. | `SinhVienExcelServiceTests.Read_RejectsFormulaCells` |
| `TC-RES-04` | Unit | File Excel tạm | Ngày dạng `DateTime` (OADate), `dd/MM/yyyy`, `yyyy-MM-dd` | Đọc chính xác cả 3 định dạng thành `DateOnly`. | `SinhVienExcelServiceTests.Read_HandlesExcelDateTimeAndFormattedDateStrings` |
| `TC-RES-05` | Unit | File Excel chỉ có header | Đường dẫn file tạm | Trả lỗi `"File chưa có dữ liệu sinh viên."`. | `SinhVienExcelServiceTests.Read_EmptyDataSheet_ReturnsError` |
| `TC-RES-06` | SqlIntegration | Phiên Admin | Thêm SV Email rỗng → Sửa có Email → Xóa | Lưu `null`, cập nhật chữ thường, xóa thành công. | `ResidentAndRoomLifecycleTests.SinhVien_Crud_WithEmptyAndValidEmail` |

### 2.3. Phòng, Giường, Hợp đồng & Bàn giao (`TC-ROOM`)

| ID | Tầng | Tiền điều kiện | Đầu vào | Kết quả mong đợi | Hàm test xUnit |
|---|---|---|---|---|---|
| `TC-ROOM-01` | SqlIntegration | Có tài sản phòng `A1-102`, SV `SV2026006` | Nộp đơn → Staff duyệt đơn | Trigger cập nhật `Giuong = 'Đang sử dụng'`, `SinhVien = 'Đang ở'`, tăng sĩ số phòng, tạo biên bản `'Nhận phòng'`. | `ResidentAndRoomLifecycleTests.FullOnboardingFlow_TriggersSyncBedRoomStudentAndCreatesEntryMinute` |
| `TC-ROOM-02` | SqlIntegration | Có hợp đồng hiệu lực | Chèn thêm hợp đồng hiệu lực trùng giường / trùng SV | Bị 2 Filtered Unique Index chặn. | `ResidentAndRoomLifecycleTests.FilteredUniqueIndexes_BlockDuplicateActiveContractForBedOrStudent` |
| `TC-ROOM-03` | SqlIntegration | Phòng `A1-101` đang có SV ở | Đổi `TrangThai = 'Đang sửa chữa'` | Ném `InvalidOperationException`. | `ResidentAndRoomLifecycleTests.PhongGiuongService_BlocksSettingOccupiedRoomToRepairing` |
| `TC-ROOM-04` | SqlIntegration | Có biên bản `'Nhận phòng'` & `'Chuyển phòng'` có bồi thường | Gọi `GetChecklistAsync` & `RenewAsync` | Checklist gốc chỉ lấy `'Nhận phòng'` với `Compensation = 0`; gia hạn cập nhật ngày kết thúc. | `ResidentAndRoomLifecycleTests.HandoverChecklist_UsesOnlyEntryMinuteBaseline_WithZeroCompensation` |

### 2.4. Biểu phí, Điện nước & Hóa đơn (`TC-BILL`)

| ID | Tầng | Tiền điều kiện | Đầu vào | Kết quả mong đợi | Hàm test xUnit |
|---|---|---|---|---|---|
| `TC-BILL-01` | Unit | Không | Tổng tiền `100_000`, `100_001`, `55_555`... chia `count` | Tổng các phần luôn bằng đúng `total`, chênh lệch giữa 2 phần ≤ `1`. | `StatusConstantsAndCalculationsTests.SplitShare_DistributesRemainderWithoutRoundingLoss` |
| `TC-BILL-02` | SqlIntegration | Thêm `"Phí sạc xe điện"`, `"Nước uống đóng bình"`, giá điện năm sau | Tra `GetActiveUtilityRatesAsync(today)` và `(nextYear)` | Khớp đúng đơn giá điện (`kWh`) / nước (`m³`) theo `NgayApDung`, bỏ qua dịch vụ phụ. | `BillingUtilitiesAndCrossModuleTests.UtilityRates_FiltersByEffectiveDate_AndIgnoresNonUtilityServices` |
| `TC-BILL-03` | SqlIntegration | Chuyển phòng có bồi thường tháng M (`BT-...` đã thu) | Ghi chỉ số + lập hóa đơn tháng M | Gộp bổ sung 3 dòng Tiền phòng/Điện/Nước vào cùng hóa đơn, giữ nguyên `ThanhToan` bồi thường, tính đúng `ConNo`. | `BillingUtilitiesAndCrossModuleTests.MonthlyBilling_MergesIntoCompensationOnlyInvoice_PreservingPaymentAndRecalculatingDebt` |
| `TC-BILL-04` | SqlIntegration | Hóa đơn chưa thu + phụ phí tay `"Phí gửi xe đạp"` | Chạy `GenerateForRoomAsync(..., recalculateUnpaid: true)` | Phụ phí thêm tay được bảo toàn nguyên vẹn. | `BillingUtilitiesAndCrossModuleTests.RecalculateUnpaid_PreservesManualExtraCharge` |
| `TC-BILL-05` | SqlIntegration | Hóa đơn chưa thu | Hủy hóa đơn → chèn thêm dòng chi tiết | Bị loại khỏi `vw_CongNoHoaDon`; Trigger không đổi trạng thái `'Hủy'`. | `BillingUtilitiesAndCrossModuleTests.CancelInvoice_ExcludedFromDebtView_AndTriggersDoNotResurrect` |

### 2.5. Sự cố, Báo cáo ADO.NET & Cơ sở dữ liệu (`TC-INC`, `TC-RPT`, `TC-SQL`)

| ID | Tầng | Tiền điều kiện | Đầu vào | Kết quả mong đợi | Hàm test xUnit |
|---|---|---|---|---|---|
| `TC-INC-01` | SqlIntegration | Phiên `SinhVien` + `NhanVien` | SV gửi báo hỏng → Staff cập nhật `'Đã giải quyết'` + `150_000đ` | Lưu và tìm lại đúng trạng thái, mức ưu tiên và chi phí sửa chữa. | `IncidentsAndAdoNetReportsTests.StudentReportsIncident_AndStaffResolvesWithCost` |
| `TC-RPT-01` | SqlIntegration | Phiên Admin + thêm tòa `"A"` | Gọi 5 phương thức `AdoBaoCaoRepository` + lọc `MaToa = "A"` | Năm trống `2019` trả 12 tháng = 0; `ConNo >= 0`; lọc `MaToa` chính xác không dính `"A1"`. | `IncidentsAndAdoNetReportsTests.AdoBaoCaoRepository_AllFiveMethods_AndExactMaToaFiltering` |
| `TC-SQL-01` | Unit | Script `01` & `07` | Đọc `CHECK` constraints đối chiếu hằng C# | Khớp 100% chuỗi trạng thái/ưu tiên/tình trạng/loại biên bản. | `StatusConstantsAndCalculationsTests.StatusConstants_MatchSqlCheckConstraints` |
| `TC-SQL-02` | SqlIntegration | `QuanLyKTXDB_Test` | Đếm metadata SQL Server | Đủ `22` bảng, `4` Views, `4` SPs, `3` Triggers (`is_disabled = 0`), `2` Filtered Unique Indexes. | `DatabaseSchemaAndHandoffTests.Schema_HasAllExpectedTablesViewsProceduresTriggersAndFilteredIndexes` |
| `TC-SQL-03` | SqlIntegration | Dữ liệu tài sản & biên bản (`07`) | `DataHandoffService.ExportAsync` → nạp lại lên `QuanLyKTXDB_Test` | Script chứa `USE [QuanLyKTXDB];` và 3 bảng `07`, nạp lại 0 lỗi FK và bảo toàn dữ liệu. | `DatabaseSchemaAndHandoffTests.DataHandoffService_ExportsAndReimportsIncludingScript07Tables` |

## 3. Hướng dẫn Chạy Kiểm thử

### Visual Studio (Test Explorer)
1. Mở menu **Test → Test Explorer**.
2. Để chạy nhanh không cần SQL Server: lọc theo Trait `Category:Unit` rồi bấm **Run**.
3. Để chạy đầy đủ cả Integration Test (cần SQL Server local đang chạy): bấm **Run All Tests** (tự tạo/reset riêng `QuanLyKTXDB_Test`, không đụng `QuanLyKTXDB`).

### Dòng lệnh (`dotnet test`)
```powershell
# Chỉ chạy Unit Test (giống GitHub Actions CI)
dotnet test tests/QuanLyKyTucXa.Tests/QuanLyKyTucXa.Tests.csproj -c Release --filter "Category!=SqlIntegration"

# Chạy toàn bộ (Unit + SQL Integration trên QuanLyKTXDB_Test)
dotnet test tests/QuanLyKyTucXa.Tests/QuanLyKyTucXa.Tests.csproj
```
*(Nếu SQL Server dùng instance khác `localhost`, đặt biến môi trường `KTX_TEST_SERVER`, ví dụ `$env:KTX_TEST_SERVER = "(localdb)\MSSQLLocalDB"`.)*
