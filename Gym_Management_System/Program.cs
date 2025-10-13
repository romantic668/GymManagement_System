using Microsoft.AspNetCore.StaticFiles;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.FileProviders;
using System.Runtime.InteropServices;

using GymManagement.Data;
using GymManagement.Helpers;
using GymManagement.Models;
using GymManagement.Services;

using DinkToPdf;
using DinkToPdf.Contracts;

var builder = WebApplication.CreateBuilder(args);

// ------------------------------
// Enable DinkToPdf only on Windows (disabled on Linux/Fly)
// ------------------------------
if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
{
  var context = new CustomAssemblyLoadContext();
  var wkhtmltoxPath = Path.Combine(builder.Environment.WebRootPath, "lib", "pdf", "libwkhtmltox.dll");
  context.LoadUnmanagedLibrary(wkhtmltoxPath);

  builder.Services.AddSingleton<IConverter>(new SynchronizedConverter(new PdfTools()));
  builder.Services.AddScoped<PdfService>();
}

// MVC
builder.Services.AddControllersWithViews();

// DB
builder.Services.AddDbContext<AppDbContext>(options =>
{
  options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection"));
  options.EnableSensitiveDataLogging();
});

// Identity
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

// Cookie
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

// Google Auth（Fly 上建议用 secrets 配置）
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

var app = builder.Build();

// Forward proxy headers (required on Fly.io)
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
  ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});

// Auto-migrate on startup
using (var scope = app.Services.CreateScope())
{
  var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
  db.Database.Migrate();
}

// Seed default data on first start (when no users exist)
using (var scope = app.Services.CreateScope())
{
  var services = scope.ServiceProvider;
  var userManager = services.GetRequiredService<UserManager<User>>();

  if (!userManager.Users.Any())
  {
    await SeedUsers.InitializeAsync(services);
    await SeedSessions.InitializeAsync(services, clearBeforeSeed: false);
    Console.WriteLine("✅ Seeded default users & sessions on first start.");
  }
}

// Manual seeding entry point:dotnet run seeddata [--clearsessions]
if (args.Length > 0 && args[0].Equals("seeddata", StringComparison.OrdinalIgnoreCase))
{
  bool clearSessions = args.Contains("--clearsessions");

  using var scope2 = app.Services.CreateScope();
  var services2 = scope2.ServiceProvider;

  await SeedUsers.InitializeAsync(services2);
  await SeedSessions.InitializeAsync(services2, clearBeforeSeed: clearSessions);

  Console.WriteLine($"✅ Seeding completed {(clearSessions ? "with session cleanup" : "without session cleanup")}.");
  return;
}

// Pipelines
if (!app.Environment.IsDevelopment())
{
  app.UseExceptionHandler("/Home/Error");
  app.UseHsts();
}

app.UseHttpsRedirection();

// --- PWA static mapping start ---
var contentTypeProvider = new FileExtensionContentTypeProvider();
contentTypeProvider.Mappings[".webmanifest"] = "application/manifest+json";

app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.Equals("/service-worker.js", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
        ctx.Response.Headers["Pragma"] = "no-cache";
        ctx.Response.Headers["Expires"] = "0";
    }
    await next();
});

app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = contentTypeProvider
});
// --- PWA static mapping end ---


// Avatar upload directory (no-cache)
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
