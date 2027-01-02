using System.Threading.RateLimiting;
using Browser.Core;
using Browser.WebApp;
using Microsoft.AspNetCore.RateLimiting;

// Downloads Chromium, and on Linux also installs the system packages it needs
if (args is ["install-browser"])
{
    return Microsoft.Playwright.Program.Main(["install", "--with-deps", "--only-shell", "chromium"]);
}

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddProblemDetails();
var browserOptions = builder.Configuration.GetSection("Browser").Get<BrowserOptions>() ?? new BrowserOptions();
builder.Services.AddSingleton(browserOptions);
builder.Services.AddSingleton<IBrowser, ChromiumBrowser>();
builder.Services.AddTransient<IBrowserService, BrowserService>();
builder.Services.AddHostedService<OutputCleanupService>();
builder.Services.AddRateLimiter(limiter =>
{
    limiter.RejectionStatusCode = StatusCodes.Status503ServiceUnavailable;
    limiter.AddConcurrencyLimiter(RateLimits.Browser, o =>
    {
        o.PermitLimit = browserOptions.MaxConcurrentPages;
        o.QueueLimit = browserOptions.MaxQueuedPages;
        o.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
    });
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();


var app = builder.Build();


// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    // Answers with a problem details body, without the exception itself
    app.UseExceptionHandler(error => error.Run(context => Results.Problem().ExecuteAsync(context)));
    app.UseHsts();
}

// Swagger Configuration
app.UseSwagger();
app.UseSwaggerUI(o =>
{
    o.DocumentTitle = "Browser API";
});

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();


app.Run();
return 0;
