using System.Globalization;
using QuestBooking.Data;
using QuestBooking.Models;
using QuestBooking.Services;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews(o =>
{
    // Українські повідомлення для помилок прив'язки моделі
    o.ModelBindingMessageProvider.SetValueMustNotBeNullAccessor(_ => "Поле обов'язкове.");
    o.ModelBindingMessageProvider.SetAttemptedValueIsInvalidAccessor((v, f) => $"Значення «{v}» некоректне.");
    o.ModelBindingMessageProvider.SetValueIsInvalidAccessor(v => $"Значення «{v}» некоректне.");
    o.ModelBindingMessageProvider.SetMissingBindRequiredValueAccessor(f => "Поле обов'язкове.");
});

var dbFile = builder.Environment.IsEnvironment("Testing") ? "quest-testing.db" : "quest.db";
builder.Services.AddDbContext<QuestDbContext>(o => o.UseSqlite($"Data Source={dbFile}"));

builder.Services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
builder.Services.AddScoped<ISessionRepository, SessionRepository>();
builder.Services.AddScoped<IBookingRepository, BookingRepository>();
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<IPricingService, PricingService>();
builder.Services.AddScoped<ISchedulingService, SchedulingService>();
builder.Services.AddScoped<IBookingService, BookingService>();

var app = builder.Build();

// Українська культура, але з крапкою як десятковим роздільником — так поле <input type="number"> відправляє числа.
var culture = (CultureInfo)new CultureInfo("uk-UA").Clone();
culture.NumberFormat.NumberDecimalSeparator = ".";
culture.NumberFormat.CurrencyDecimalSeparator = ".";
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(culture),
    SupportedCultures = new[] { culture },
    SupportedUICultures = new[] { culture }
});

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<QuestDbContext>();
    db.Database.EnsureCreated();
    DbSeeder.Seed(db, DateTime.Now);
}

if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
{
    app.UseExceptionHandler("/Home/Error");
}

app.UseStaticFiles();
app.UseRouting();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

public partial class Program { }
