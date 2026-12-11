global using CinemaTicketingSystem;
global using CinemaTicketingSystem.Models;
global using CinemaTicketingSystem.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// MVC
builder.Services.AddControllersWithViews();

// Database — SQL Server Express LocalDB (file-based: DB.mdf in project folder)
// Initial Catalog lets EF create the .mdf automatically if it does not exist.
var connectionString = builder.Configuration.GetConnectionString("CinemaTicketingSystem") ?? $@"
    Data Source=(LocalDB)\MSSQLLocalDB;
    Initial Catalog=CinemaTicketingSystem;
    AttachDbFilename={builder.Environment.ContentRootPath}\DB.mdf;
";
builder.Services.AddSqlServer<DB>(connectionString);

// Shared helper
builder.Services.AddScoped<Helper>();
builder.Services.AddScoped<BookingMessages>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<PaymentConfirmation>();
builder.Services.AddHttpClient<BookingPayments>(client =>
{
    client.BaseAddress = new Uri("https://api.stripe.com/v1/");
    client.Timeout = TimeSpan.FromSeconds(12);
});
builder.Services.AddHostedService<CheckoutExpiry>();

// Security — manual cookie-based authentication (NOT ASP.NET Core Identity)
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
    });

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// Apply pending migrations + insert sample data (only if tables are empty)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<DB>();
    var hp = scope.ServiceProvider.GetRequiredService<Helper>();
    db.Database.Migrate();
    Seeder.Seed(db, hp, app.Environment.WebRootPath);
}

app.MapDefaultControllerRoute();

app.Run();
