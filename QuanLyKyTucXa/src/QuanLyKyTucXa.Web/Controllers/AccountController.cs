using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using QuanLyKyTucXa.Infrastructure.Security;
namespace QuanLyKyTucXa.Web.Controllers;
public class AccountController(WebAccess access,IMemoryCache cache):Controller {
 [HttpGet] public IActionResult Login()=>View();
 [HttpPost] public async Task<IActionResult> Login(string username,string password){
  try {var session=await access.Auth().LoginAsync(username,password);var token=Guid.NewGuid().ToString("N");
   cache.Set(token,session,TimeSpan.FromHours(8));
   var identity=new ClaimsIdentity(new[]{new Claim("ticket",token),new Claim(ClaimTypes.Name,session.FullName),new Claim(ClaimTypes.Role,session.Role)},CookieAuthenticationDefaults.AuthenticationScheme);
   await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,new ClaimsPrincipal(identity));return RedirectToAction("Index","Portal");
  }catch(InvalidOperationException ex){ViewBag.Error=ex.Message;}catch {ViewBag.Error="Không kết nối được dữ liệu. Kiểm tra SQL Server và cấu hình web.";}
  return View();
 }
 [Authorize,HttpPost] public async Task<IActionResult> Logout(){var token=User.FindFirst("ticket")?.Value;if(token is not null){access.Session?.SignOut();cache.Remove(token);}await HttpContext.SignOutAsync();return RedirectToAction(nameof(Login));}
 [HttpGet] public IActionResult Register()=>View();
 [HttpPost] public async Task<IActionResult> Register(string username,string fullName,string email,string password,string confirm){try{if(password!=confirm)throw new InvalidOperationException("Mật khẩu xác nhận không khớp.");await access.Auth().RegisterAsync(username,fullName,password,email);TempData["Notice"]="Đăng ký thành công. Liên hệ Admin liên kết hồ sơ và kích hoạt tài khoản.";return RedirectToAction(nameof(Login));}catch(InvalidOperationException ex){ViewBag.Error=ex.Message;}catch{ViewBag.Error="Không đăng ký được. Kiểm tra kết nối dữ liệu.";}return View();}
 [HttpGet] public IActionResult Denied(){Response.StatusCode=403;return Content("Bạn không có quyền sử dụng chức năng này.");}
 [HttpGet] public IActionResult Error(){Response.StatusCode=500;return Content("Không hoàn tất được yêu cầu. Vui lòng thử lại hoặc liên hệ quản trị viên.");}
}