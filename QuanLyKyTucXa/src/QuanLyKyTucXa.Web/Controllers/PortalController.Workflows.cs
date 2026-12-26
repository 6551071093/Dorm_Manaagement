using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKyTucXa.Infrastructure;
using QuanLyKyTucXa.Infrastructure.Security;
using QuanLyKyTucXa.Infrastructure.Services;
namespace QuanLyKyTucXa.Web.Controllers;
public partial class PortalController {
 [Authorize(Roles="Admin,NhanVien"),HttpGet]
 public async Task<IActionResult> Review(){await access.Require(AppPermission.ApproveApplications);return View(await new DangKyKtxService(access.Db,access.Session).SearchAsync(null,"Chờ duyệt"));}
 [Authorize(Roles="Admin,NhanVien"),HttpGet]
 public async Task<IActionResult> Approve(int id){await access.Require(AppPermission.ApproveApplications);ViewBag.Id=id;try{return View(await new DangKyKtxService(access.Db,access.Session).GetAvailableBedsAsync(id));}catch(InvalidOperationException ex){TempData["Notice"]=ex.Message;return RedirectToAction(nameof(Review));}}
 [Authorize(Roles="Admin,NhanVien"),HttpPost]
 public async Task<IActionResult> Approve(int id,string maGiuong,DateOnly start,DateOnly end,decimal deposit){await access.Require(AppPermission.ApproveApplications);if(!ModelState.IsValid){TempData["Notice"]="Ngày hoặc số tiền không hợp lệ.";return RedirectToAction(nameof(Approve),new{id});}try{await new DangKyKtxService(access.Db,access.Session).ApproveAsync(id,maGiuong,start,end,deposit,access.Session!.UserId);TempData["Notice"]="Đã duyệt đơn và tạo hợp đồng lưu trú.";return RedirectToAction(nameof(Review));}catch(InvalidOperationException ex){TempData["Notice"]=ex.Message;return RedirectToAction(nameof(Approve),new{id});}}
 [Authorize(Roles="Admin,NhanVien"),HttpPost]
 public async Task<IActionResult> Reject(int id,string reason){await access.Require(AppPermission.ApproveApplications);try{await new DangKyKtxService(access.Db,access.Session).RejectAsync(id,reason,access.Session!.UserId);TempData["Notice"]="Đã từ chối đơn.";}catch(InvalidOperationException ex){TempData["Notice"]=ex.Message;}return RedirectToAction(nameof(Review));}
 [Authorize(Roles="Admin"),HttpGet]
 public async Task<IActionResult> EditRoom(string? id){await access.Require(AppPermission.ConfigureRooms);var service=new PhongGiuongService(access.Db,access.Session);ViewBag.Towers=await service.GetTowersAsync();ViewBag.New=string.IsNullOrEmpty(id);return View(string.IsNullOrEmpty(id)?new Phong{SoChoToiDa=4,Tang=1,LoaiPhong="Phòng 4 người",TrangThai="Còn chỗ"}:await service.GetAsync(id));}
 [Authorize(Roles="Admin"),HttpPost]
 public async Task<IActionResult> EditRoom([Bind("MaPhong,MaToa,TenPhong,Tang,LoaiPhong,SoChoToiDa,GiaPhong,TrangThai,GhiChu")]Phong value,bool isNew){await access.Require(AppPermission.ConfigureRooms);var service=new PhongGiuongService(access.Db,access.Session);ViewBag.New=isNew;ViewBag.Towers=await service.GetTowersAsync();if(!ModelState.IsValid){ViewBag.Error="Kiểm tra lại thông tin phòng và giá tiền.";return View(value);}try{await service.SaveAsync(value,isNew);TempData["Notice"]="Đã lưu phòng và đồng bộ giường.";return RedirectToAction(nameof(Rooms));}catch(InvalidOperationException ex){ViewBag.Error=ex.Message;return View(value);}}
 [Authorize(Roles="SinhVien"),HttpGet] public IActionResult Report()=>View();
 [Authorize(Roles="SinhVien"),HttpPost] public async Task<IActionResult> Report(string title,string description){try{await new PersonalService(access.Db,access.Session!).ReportIncidentAsync(title,description);TempData["Notice"]="Đã gửi báo hỏng.";return RedirectToAction(nameof(Personal));}catch(InvalidOperationException ex){ViewBag.Error=ex.Message;return View();}}
 [HttpGet] public IActionResult ChangePassword()=>View();
 [HttpPost] public async Task<IActionResult> ChangePassword(string currentPassword,string password,string confirm){try{if(password!=confirm)throw new InvalidOperationException("Mật khẩu xác nhận không khớp.");await access.Auth().ChangePasswordAsync(access.Session!,currentPassword,password);TempData["Notice"]="Đã đổi mật khẩu.";return RedirectToAction(nameof(Index));}catch(InvalidOperationException ex){ViewBag.Error=ex.Message;return View();}}
}