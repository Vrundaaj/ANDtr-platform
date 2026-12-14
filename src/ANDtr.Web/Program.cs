// FILE: Program.cs (BACK END). The app starts here: we set everything up, then run the website.
using ANDtr.Web.Data;
using ANDtr.Web.Models;
using ANDtr.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

// Create the builder that collects all the settings and services.
var builder = WebApplication.CreateBuilder(args);

// Read the database address from appsettings.json. Stop with an error if it is missing.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
// Connect Entity Framework to our SQLite database.
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// Set up Microsoft Identity, which handles users, passwords, roles and login.
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(IdentitySetup.ConfigureOptions)
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager<ApplicationSignInManager>()
    .AddClaimsPrincipalFactory<ApplicationClaimsPrincipalFactory>()
    .AddDefaultTokenProviders();

// Check the user on every request, so a deactivated user is signed out at once (A3).
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
// Settings for the login cookie (how the browser remembers who is logged in).
builder.Services.ConfigureApplicationCookie(options =>
{
    // Where to send people who are not logged in, who log out, or who have no permission.
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";

    // Sign out after 30 minutes without activity, so an unattended session cannot be reused.
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    options.SlidingExpiration = true;
});

// Register our own classes, so ASP.NET can hand them to controllers (dependency injection).
builder.Services.AddScoped<NoticeImporter>();
builder.Services.AddScoped<DevDataSeeder>();
builder.Services.AddScoped<PrivacyDemoSeeder>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<OrganisationService>();
builder.Services.AddScoped<ReviewReassignmentService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<SharedReviewService>();
builder.Services.AddSingleton<AccessReportService>();

// Pages are never cached, so the Back button after logout cannot show private data.
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new ResponseCacheAttribute { NoStore = true, Location = ResponseCacheLocation.None }));

// Build the app from all the settings above.
var app = builder.Build();

// On a developer's computer only: fill the database with test data.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();

    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<DevDataSeeder>().SeedAsync();
    await scope.ServiceProvider.GetRequiredService<PrivacyDemoSeeder>().SeedAsync();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// The steps every request goes through: force HTTPS, find the route, check permission.
app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

// Saves each signed-in user's "last seen" time, shown as "Online" / "last seen ..." to admins.
app.UseMiddleware<LastSeenMiddleware>();

// Serve CSS, JavaScript and images from wwwroot.
app.MapStaticAssets();

// URL pattern for the admin area, e.g. /Admin/Users/Edit/5.
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// URL pattern for all other pages, e.g. /Account/Login.
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// Start the website.
app.Run();
