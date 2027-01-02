using Browser.Core;
using Browser.WebApp;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(
    builder.Configuration.GetSection("Browser").Get<BrowserOptions>() ?? new BrowserOptions());
builder.Services.AddTransient<IBrowserService, BrowserService>();
builder.Services.AddHostedService<OutputCleanupService>();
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

app.MapControllers();


app.Run();