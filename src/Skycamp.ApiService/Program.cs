using Skycamp.ApiService.Configuration;
using Skycamp.ApiService.Hubs;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddPersistence();
builder.AddCaching();
builder.AddApiAuthentication();
builder.AddBackgroundJobs();
builder.AddMessaging();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSignalR();
builder.Services.AddApiEndpoints();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.UseApiEndpoints();
app.UseBackgroundJobs();
app.MapDefaultEndpoints();
app.MapHub<FeedHub>("/hubs/feed", options => options.CloseOnAuthenticationExpiration = true);

app.Run();
