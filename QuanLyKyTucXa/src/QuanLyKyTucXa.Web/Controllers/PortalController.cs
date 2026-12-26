using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using QuanLyKyTucXa.Infrastructure;
using QuanLyKyTucXa.Infrastructure.Security;
using QuanLyKyTucXa.Infrastructure.Services;
using QuanLyKyTucXa.Web.Models;
namespace QuanLyKyTucXa.Web.Controllers;
[Authorize]
public partial class PortalController(WebAccess access):Controller {
 public override async Task OnActionExecutionAsync(ActionExecutingContext context,ActionExecutionDelegate next){
  if(access.Session is null){context.Result=RedirectToAction("Login","Account");return;}
  try{await access.Require(access.Session.IsStudent?AppPermission.Personal:AppPermission.Staff);}
  catch(UnauthorizedAccessException){context.Result=RedirectToAction("Login","Account");return;}
  catch{context.Result=StatusCode(503,"Không kết nối được database. Vui lòng kiểm tra SQL Server.");return;}
  ViewBag.IsStudent=access.Session.IsStudent;ViewBag.IsAdmin=access.Session.IsAdmin;ViewBag.Role=access.Session.RoleDisplayName;
  await next();
 }
 public IActionResult LogoutExpired()=>RedirectToAction("Login","Account");
 public async Task<IActionResult> Index(){if(access.Session!.IsStudent)return RedirectToAction(nameof(Personal));await using var db=access.Db();return View(new DashboardModel(await db.SinhViens.CountAsync(),await db.Phongs.CountAsync(),await db.Giuongs.CountAsync(),await db.Giuongs.CountAsync(x=>x.TrangThai=="Trống"),await db.DangKyKtxes.CountAsync(x=>x.TrangThai=="Chờ duyệt")));}
 [Authorize(Roles="Admin,NhanVien")]
 public async Task<IActionResult> Students(string? q,string? khoa){await access.Require(AppPermission.ManageResidents);await using var db=access.Db();var query=db.SinhViens.AsNoTracking();if(!string.IsNullOrWhiteSpace(q))query=query.Where(s=>s.MaSv.Contains(q)||s.HoTen.Contains(q)||s.Cccd.Contains(q)||s.SoDienThoai.Contains(q));if(!string.IsNullOrWhiteSpace(khoa))query=query.Where(s=>s.Khoa==khoa);ViewBag.Faculties=await db.SinhViens.Select(s=>s.Khoa).Distinct().OrderBy(s=>s).ToListAsync();ViewBag.Query=q;return View(await query.OrderBy(s=>s.MaSv).Take(500).ToListAsync());}
 [Authorize(Roles="Admin,NhanVien"),HttpGet]
 public async Task<IActionResult> EditStudent(string? id){await access.Require(AppPermission.ManageResidents);ViewBag.New=string.IsNullOrEmpty(id);return View(string.IsNullOrEmpty(id)?new SinhVien{NgaySinh=DateOnly.FromDateTime(DateTime.Today.AddYears(-18)),GioiTinh="Nam"}:await new SinhVienService(access.Db,access.Session).GetAsync(id));}
 [Authorize(Roles="Admin,NhanVien"),HttpPost]
 public async Task<IActionResult> EditStudent([Bind("MaSv,HoTen,NgaySinh,GioiTinh,Cccd,SoDienThoai,Email,Lop,Khoa,QueQuan")]SinhVien value,bool isNew){await access.Require(AppPermission.ManageResidents);ViewBag.New=isNew;try{await new SinhVienService(access.Db,access.Session).SaveAsync(value,isNew);TempData["Notice"]="Đã lưu hồ sơ sinh viên.";return RedirectToAction(nameof(Students));}catch(InvalidOperationException ex){ViewBag.Error=ex.Message;}return View(value);}
 [Authorize(Roles="Admin"),HttpPost]
 public async Task<IActionResult> DeleteStudent(string id){await access.Require(AppPermission.DeleteResidents);try{await new SinhVienService(access.Db,access.Session).DeleteAsync(id);TempData["Notice"]="Đã xóa sinh viên.";}catch(InvalidOperationException ex){TempData["Notice"]=ex.Message;}return RedirectToAction(nameof(Students));}
 [Authorize(Roles="Admin,NhanVien")]
 public async Task<IActionResult> Rooms(string? q){ViewBag.Rooms=true;await access.Require(AppPermission.ManageRooms);await using var db=access.Db();var rows=await db.Phongs.AsNoTracking().Where(p=>q==null||p.MaPhong.Contains(q)).OrderBy(p=>p.MaPhong).Select(p=>new{p.MaPhong,p.MaToa,p.Tang,p.SoChoToiDa,p.GiaPhong,p.TrangThai,Empty=p.Giuongs.Count(g=>g.TrangThai=="Trống")}).ToListAsync();return View("Table",new TableModel("Quản lý phòng",["Mã phòng","Tòa","Tầng","Giường trống","Giá phòng/tháng","Trạng thái"],rows.Select(p=>new[]{p.MaPhong,p.MaToa,p.Tang.ToString(),$"{p.Empty}/{p.SoChoToiDa}",p.GiaPhong.ToString("N0"),p.TrangThai}).ToList()));}
 public async Task<IActionResult> Applications(string? q,string? status){var rows=await new DangKyKtxService(access.Db,access.Session).SearchAsync(q,status);ViewBag.Applications=true;return View("Table",new TableModel("Đơn đăng ký KTX",["Mã đơn","Mã SV","Họ tên","Phòng đề xuất","Học kỳ","Năm học","Trạng thái"],rows.Select(x=>new[]{x.MaDangKy.ToString(),x.MaSv,x.HoTen,x.MaPhong??"—",x.HocKy.ToString(),x.NamHoc,x.TrangThai}).ToList()));}
 [HttpGet] public async Task<IActionResult> RegisterDorm(){var service=new DangKyKtxService(access.Db,access.Session);ViewBag.Students=await service.GetEligibleStudentsAsync();return View();}
 [HttpPost] public async Task<IActionResult> RegisterDorm(string maSv,int hocKy,string namHoc,string? ghiChu){try{await new DangKyKtxService(access.Db,access.Session).SubmitAsync(maSv,null,hocKy,namHoc,ghiChu);TempData["Notice"]="Đã gửi đơn đăng ký.";return RedirectToAction(nameof(Applications));}catch(InvalidOperationException ex){ViewBag.Error=ex.Message;}ViewBag.Students=await new DangKyKtxService(access.Db,access.Session).GetEligibleStudentsAsync();return View();}
 public async Task<IActionResult> Personal(){if(!access.Session!.IsStudent)return RedirectToAction(nameof(Index));return View(await new PersonalService(access.Db,access.Session).LoadAsync());}
}