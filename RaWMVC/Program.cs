using RaWMVC.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Seeders;
using RaWMVC.Services;

// var builder = WebApplication.CreateBuilder(args);
// var connectionString = builder.Configuration.GetConnectionString("RaWMVCContextConnection") ?? 
//     throw new InvalidOperationException("Connection string 'RaWMVCContextConnection' not found.");

//** Thay đổi code để chạy demo **//
var builder = WebApplication.CreateBuilder(args);

var rawConnectionString =
    builder.Configuration.GetConnectionString("RaWDbConnection")
    ?? throw new InvalidOperationException(
        "Connection string 'RaWDbConnection' not found.");

var identityConnectionString =
    builder.Configuration.GetConnectionString("RaWIdentityConnection")
    ?? throw new InvalidOperationException(
        "Connection string 'RaWIdentityConnection' not found.");
 //** Kết thúc thay đổi ở đây ** //

// Add services to the container.
builder.Services.AddControllersWithViews();

builder.Services.AddDistributedMemoryCache();

builder.Services.AddSignalR();

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromSeconds(10);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// AddContext
// builder.Services.AddDbContext<RaWDbContext>();
// builder.Services.AddDbContext<RaWIdentityContext>();

// ** AddContext để thay đổi code demo ** //
builder.Services.AddDbContext<RaWDbContext>(options =>
    options.UseSqlServer(rawConnectionString));

builder.Services.AddDbContext<RaWIdentityContext>(options =>
    options.UseSqlServer(identityConnectionString));

//** Kết thúc thay đổi ở đây ** //


builder.Services.AddDefaultIdentity<RaWMVCUser>(options => options.SignIn.RequireConfirmedAccount = true)
    //.AddDefaultTokenProviders()
    .AddRoles<RaWMVCRole>()
    .AddEntityFrameworkStores<RaWIdentityContext>();

builder.Services.Configure<IdentityOptions>(options =>
{
    //=== Password settings. ===//
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequiredLength = 8;
    // số lượng ký tự đặc biệt
    options.Password.RequiredUniqueChars = 1;

    //=== Lockout settings.===//
    options.Lockout.MaxFailedAccessAttempts = 5; //số lượng đăng nhập thất bại
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(180); // thời gian ở lại trong trang
    options.Lockout.AllowedForNewUsers = true;

    //=== User settings. ===//
    options.User.AllowedUserNameCharacters =
    "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+";
    options.SignIn.RequireConfirmedAccount = false; //không yêu cầu xác nhận tài khoản người dùng
    options.User.RequireUniqueEmail = false; // không được sử dụng email làm tên đăng nhập
});

// Phase 12: Disable automatic story deletion
// to preserve restored demonstration data.

// builder.Services.AddHostedService<StoryDeletionService>();

builder.Services.AddLogging(config =>
{
    config.AddConsole();
    config.AddDebug();
});

builder.Services.ConfigureApplicationCookie(options =>
{
    //=== Cookie settings ===//
    options.Cookie.HttpOnly = true;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(180);

    options.LoginPath = "/Identity/Account/Login";
    options.AccessDeniedPath = "/Identity/Account/AccessDenied";
    options.SlidingExpiration = true;
});

builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<Microsoft.AspNetCore.Identity.UI.Services.IEmailSender, RaWMVC.Services.RawMailpitSender>();
builder.Services.AddScoped<Microsoft.AspNetCore.Identity.IUserConfirmation<RaWMVCUser>, RaWMVC.Services.RawEmailConfirmation>();
builder.Services.Configure<IdentityOptions>(o => o.SignIn.RequireConfirmedAccount = true);
builder.Services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(1));
var app = builder.Build();

if (args.Contains("--backfill-demo-emails"))
{
    if (!app.Environment.IsDevelopment() || args.Any(a => a.StartsWith("--seed-")))
        throw new InvalidOperationException("Email backfill requires Development and no other seed command.");
    await DemoDataSeeder.BackfillEmailsAsync(app.Services);
    return;
}

// =========================================
// PHASE 12 - STANDALONE REPORT SEEDING
// =========================================

if (args.Contains("--seed-reports"))
{
    if (args.Contains("--seed-demo") ||
        args.Contains("--seed-notifications"))
    {
        throw new InvalidOperationException(
            "Use only one seeding command at a time.");
    }

    if (!app.Environment.IsDevelopment())
    {
        throw new InvalidOperationException(
            "Report seeding is only allowed " +
            "in the Development environment.");
    }

    await DemoDataSeeder.SeedReportsAsync(
        app.Services);

    return;
}
// =============================================
// Standalone Notification Seeder
// =============================================
if (args.Contains("--seed-notifications"))
{
    if (args.Contains("--seed-demo"))
    {
        throw new InvalidOperationException(
            "Use only one seeding mode at a time.");
    }

    if (!app.Environment.IsDevelopment())
    {
        throw new InvalidOperationException(
            "Notification seeding is only allowed " +
            "in the Development environment.");
    }

    await DemoDataSeeder.SeedNotificationsAsync(
        app.Services);

    return;
}

// ===== DEMO DATA SEEDER =====
if (args.Contains("--seed-demo"))
{
    if (!app.Environment.IsDevelopment())
    {
        throw new InvalidOperationException(
            "Demo seeding is only allowed in Development.");
    }

    await DemoDataSeeder.SeedAsync(app.Services);

    return;
}
// ===== END DEMO DATA SEEDER =====

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// Kiểm quyền đăng nhập trước
app.UseAuthentication();
// Đăng nhập
app.UseAuthorization();

app.UseSession();


app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapRazorPages();
app.Run();
