global using CinemaTicketingSystem;
global using CinemaTicketingSystem.Models;
global using CinemaTicketingSystem.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// MVC
builder.Services.AddControllersWithViews();

var sharedConnection = builder.Configuration.GetConnectionString("SharedCinemaTicketingSystem");
string connectionString;
if (!string.IsNullOrWhiteSpace(sharedConnection))
{
    var sharedSql = new SqlConnectionStringBuilder(sharedConnection);
    if (string.IsNullOrWhiteSpace(sharedSql.DataSource) ||
        sharedSql.DataSource.StartsWith("(localdb)", StringComparison.OrdinalIgnoreCase) ||
        !string.IsNullOrWhiteSpace(sharedSql.AttachDBFilename))
        throw new InvalidOperationException("For a shared database, set the SQL Server and database name. Attach DB.mdf on that server first.");

    connectionString = sharedConnection;
}
else
{
    // The practical's portable setup uses the DB.mdf next to the project file.
    // Give each checkout a distinct LocalDB catalog name to avoid attach conflicts.
    var dataFile = Path.Combine(builder.Environment.ContentRootPath, "DB.mdf");
    var folderKey = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
        System.Text.Encoding.UTF8.GetBytes(dataFile.ToUpperInvariant())))[..12];
    var portableSql = new SqlConnectionStringBuilder
    {
        DataSource = @"(LocalDB)\MSSQLLocalDB",
        InitialCatalog = $"CinemaTicketingSystem_{folderKey}",
        AttachDBFilename = dataFile,
        IntegratedSecurity = true
    };
    var localOverride = builder.Configuration.GetConnectionString("CinemaTicketingSystem");
    connectionString = string.IsNullOrWhiteSpace(localOverride) ? portableSql.ConnectionString : localOverride;
}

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

        // Runs on every request: if the account was blocked (or deleted) by an admin,
        // drop the login cookie immediately instead of waiting for it to expire.
        options.Events.OnValidatePrincipal = async context =>
        {
            var idClaim = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

            if (!int.TryParse(idClaim, out var id))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync();
                return;
            }

            var db = context.HttpContext.RequestServices.GetRequiredService<DB>();
            var ok = await db.Users.AsNoTracking().AnyAsync(u => u.Id == id && !u.IsBlocked);

            if (!ok)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync();
            }
        };
    });

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

// AJAX lists (search / sort / paging) load a partial view from the SAME URL
// as the full page, then history.replaceState() that URL. Without this, the
// browser may cache the partial and show it alone (no layout / CSS) on Back.
app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        var headers = context.Response.Headers;
        headers.Append("Vary", "X-Requested-With");
        if (context.Request.Headers.XRequestedWith == "XMLHttpRequest")
        {
            headers.CacheControl = "no-store, no-cache, must-revalidate";
        }
        return Task.CompletedTask;
    });
    await next();
});

// Movie status follows the release date (checked at most once per minute)
var lastStatusRefresh = DateTime.MinValue;
app.Use(async (context, next) =>
{
    if (DateTime.Now - lastStatusRefresh > TimeSpan.FromMinutes(1))
    {
        lastStatusRefresh = DateTime.Now;
        context.RequestServices.GetRequiredService<DB>().RefreshMovieStatus();
    }
    await next();
});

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
