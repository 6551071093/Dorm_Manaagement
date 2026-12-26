using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using QuanLyKyTucXa.Infrastructure.Data.Context;
using QuanLyKyTucXa.Infrastructure.Security;
using QuanLyKyTucXa.Infrastructure.Services;
using QuanLyKyTucXa.Web;
var builder=WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("appsettings.local.json",optional:true).AddEnvironmentVariables();
builder.Services.AddControllersWithViews(o=>o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddMemoryCache();builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<WebAccess>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o=>{
 o.LoginPath="/Account/Login";o.AccessDeniedPath="/Account/Denied";
 o.Cookie.Name="KtxHome.Web";o.Cookie.HttpOnly=true;o.Cookie.SameSite=SameSiteMode.Lax;
 o.Cookie.SecurePolicy=CookieSecurePolicy.SameAsRequest;o.ExpireTimeSpan=TimeSpan.FromHours(8);o.SlidingExpiration=false;
});
builder.Services.AddAuthorization();
var app=builder.Build();
if(!app.Environment.IsDevelopment()){app.UseExceptionHandler("/Account/Error");app.UseHsts();}
app.UseStaticFiles();app.UseRouting();app.UseAuthentication();app.UseAuthorization();
app.MapControllerRoute("default","{controller=Portal}/{action=Index}/{id?}");
app.Run();
namespace QuanLyKyTucXa.Web {
 public sealed class WebAccess(IConfiguration config,IHttpContextAccessor http,IMemoryCache cache) {
  public QuanLyKyTucXa.Infrastructure.Data.Context.AppDbContext Db()=>AppDbContextFactory.Create(config.GetConnectionString("KtxDb")??throw new InvalidOperationException("Chưa cấu hình database cho web."));
  public AuthSession? Session=>cache.Get<AuthSession>(http.HttpContext?.User.FindFirst("ticket")?.Value??"missing");
  public AuthService Auth()=>new(Db,new SmtpOtpEmailSender(new(config["Email:Host"]??"smtp.gmail.com",int.TryParse(config["Email:Port"],out var p)?p:587,config["Email:Username"]??"",config["Email:Password"]??"",config["Email:FromAddress"]??"",config["Email:FromName"]??"KTX Home")));
  public async Task Require(AppPermission permission){await using var db=Db();await AuthPolicy.RequireAsync(db,Session,permission);}
 }
}