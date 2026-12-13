using Hotel.Core.Interfaces;
using Hotel.Data;
using Hotel.Data.Logging;
using Hotel.Data.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Serilog;

// 1. Fichiers logs (même configuration que le Desktop)
LogConfig.Init();

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();

// 2. Base de données : même HotelDbContext que le back-office
var connectionString = builder.Configuration.GetConnectionString("Default")!;
var serverVersion = ServerVersion.AutoDetect(connectionString);
builder.Services.AddDbContext<HotelDbContext>(options => options.UseMySql(connectionString, serverVersion));

// 3. Services partagés (projet Hotel.Data)
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<ClientService>();
builder.Services.AddScoped<RoomService>();
builder.Services.AddScoped<ReservationService>();

// 4. E-mail : paramètres lus dans la section "Email" de appsettings.json
var emailSettings = builder.Configuration.GetSection("Email").Get<EmailSettings>() ?? new EmailSettings();
builder.Services.AddSingleton(emailSettings);
builder.Services.AddScoped<IEmailService, EmailService>();

// 5. Connexion par cookie (le client reste connecté après le login)
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";         // page affichée si on n'est pas connecté
        options.AccessDeniedPath = "/Account/Login";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
    });

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();   // qui est connecté ?
app.UseAuthorization();    // a-t-il le droit ?

app.MapStaticAssets();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

Log.Information("Démarrage du site web (front-office)");
app.Run();
Log.CloseAndFlush();
