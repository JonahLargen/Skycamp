using Skycamp.ApiService.Configuration;
using Skycamp.ApiService.Hubs;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddTrustedProxies();
builder.AddPersistence();
builder.AddCaching();
builder.AddApiAuthentication();
builder.AddBackgroundJobs();
builder.AddMessaging();
builder.AddOperations();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddFeedHub(builder.Configuration.GetConnectionString("cache"));
builder.Services.AddApiEndpoints();

var app = builder.Build();

app.UseTrustedProxies();
app.UseSecurityHeaders();
app.UseResponseCompression();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRequestTimeouts();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.UseApiEndpoints();
app.UseBackgroundJobs();
app.MapDefaultEndpoints();
app.MapHub<FeedHub>($"{OperationsExtensions.HubPath}/feed", options => options.CloseOnAuthenticationExpiration = true)
    .DisableRequestTimeout();

app.Run();
