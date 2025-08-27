using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication;
using GymManagement.Helpers;
using GymManagement.Data;
using GymManagement.Models;
using GymManagement.Services;
using Microsoft.Extensions.FileProviders;
using DinkToPdf;
using DinkToPdf.Contracts;
using System.Runtime.InteropServices;

var builder = WebApplication.CreateBuilder(args);

// -----------------------------------------------------
// 仅在 Windows 下启用 DinkToPdf（Linux/Fly 上先禁用）
// -----------------------------------------------------
if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
{
  // 本地 Windows：手动加载 dll，并注册 PDF 服务
  var context = new CustomAssemblyLoadContext();
  var wkhtmltoxPath = Path.Combine(builder.Environment.WebRootPath, "lib", "pdf", "libwkhtmltox.dll");
  context.LoadUnmanagedLibrary(wkhtmltoxPath);

  builder.Services.AddSingleton<IConverter>(new SynchronizedConverter(new PdfTools()));
  builder.Services.AddScoped<PdfService>();
}
// Linux/Fly：不要注册 IConverter/PdfService（否则缺少 .so 会崩）
// 如果某些控制器依赖 PdfService，请在动作里判断平台后再使用，或做 try-resolve 兜底。

// Register services
builder.Services.AddControllersWithViews();

// ⚠️ 你原来这里又注册了一次 IConverter（重复）——删除！
// builder.Services.AddSingleton(typeof(IConverter), new SynchronizedConverter(new PdfTools()));

builder.Services.AddDbContext<AppDbContext>(options =>
{
  options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection"));
  options.EnableSensitiveDataLogging(); // 调试用
});

builder.Services.AddIdentity<User, IdentityRole>(options =>
{
  options.Password.RequireDigit = true;
  options.Password.RequiredLength = 6;
  options.Password.RequireNonAlphanumeric = true;
  options.Password.RequireUppercase = true;
  options.Password.RequireLowercase = true;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
  options.LoginPath = "/Account/Login";
  options.AccessDeniedPath = "/Account/AccessDenied";
  options.ExpireTimeSpan = TimeSpan.FromDays(14);
  options.SlidingExpiration = true;
  options.Cookie.IsEssential = true;

  options.Events.OnValidatePrincipal = async context =>
  {
    if (context.Principal == null)
    {
      context.RejectPrincipal();
      await context.HttpContext.SignOutAsync();
      return;
    }
    var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<User>>();
    var user = await userManager.GetUserAsync(context.Principal);
    if (user == null)
    {
      context.RejectPrincipal();
      await context.HttpContext.SignOutAsync();
    }
  };
});

// Google 登录（确保在 Fly secrets 里配置 ClientId/ClientSecret；没配的话别访问该登录路径）
builder.Services.AddAuthentication()
    .AddGoogle(options =>
    {
      options.ClientId = builder.Configuration["Authentication:Google:ClientId"]!;
      options.ClientSecret = builder.Configuration["Authentication:Google:ClientSecret"]!;
      options.CallbackPath = "/signin-google";
    });

builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<UserService>();

// ⚠️ 这里你又重复注册了一次 IConverter ——删除！
// builder.Services.AddSingleton(typeof(IConverter), new SynchronizedConverter(new PdfTools()));
// 上面 Windows 分支里已经处理过

// 如果你在 Windows 分支里没注册 PdfService（比如本地也不需要 PDF），可以注释掉这一行
// builder.Services.AddScoped<PdfService>();

var app = builder.Build();

// 启动即自动迁移（生产/开发都执行，确保 /data/gym.db 有表）
using (var scope = app.Services.CreateScope())
{
  var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
  db.Database.Migrate();
}

// 可选命令行播种入口（保留）
if (args.Length > 0 && args[0].ToLower() == "seeddata")
{
  bool clearSessions = args.Contains("--clearsessions");

  using var scope = app.Services.CreateScope();
  var services = scope.ServiceProvider;

  await SeedUsers.InitializeAsync(services);
  await SeedSessions.InitializeAsync(services, clearBeforeSeed: clearSessions);

  Console.WriteLine($"✅ Seeding completed {(clearSessions ? "with session cleanup" : "without session cleanup")}.");
  return;
}

// Web app setup
if (!app.Environment.IsDevelopment())
{
  app.UseExceptionHandler("/Home/Error");
  app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

// 静态资源：头像上传路径 + 禁用缓存
app.UseStaticFiles(new StaticFileOptions
{
  FileProvider = new PhysicalFileProvider(
        Path.Combine(builder.Environment.WebRootPath, "uploads", "profile")),
  RequestPath = "/uploads/profile",
  OnPrepareResponse = ctx =>
  {
    ctx.Context.Response.Headers.Append("Cache-Control", "no-cache, no-store, must-revalidate");
    ctx.Context.Response.Headers.Append("Pragma", "no-cache");
    ctx.Context.Response.Headers.Append("Expires", "0");
  }
});

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// Routes
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Admin}/{action=Dashboard}/{id?}");

app.MapControllerRoute(
    name: "customer",
    pattern: "Customer/{action=Dashboard}/{id?}",
    defaults: new { controller = "Customer" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
