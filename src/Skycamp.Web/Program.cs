using Microsoft.FluentUI.AspNetCore.Components;
using Skycamp.Web.Api;
using Skycamp.Web.Authentication;
using Skycamp.Web.Components;
using Skycamp.Web.Services;

var builder = WebApplication.CreateBuilder(args);

//General services
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<WorkspaceStateService>();
builder.Services.AddScoped<TimeZoneService>();
builder.Services.AddScoped<FeedConnectionFactory>();

// Add service defaults & Aspire client integrations.
builder.AddServiceDefaults();
builder.AddRedisOutputCache("cache");

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddRazorPages();

builder.AddSkycampAuthentication();

builder.Services.AddHttpClient();
builder.Services.AddApiClients();

builder.Services.AddFluentUIComponents();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.UseAntiforgery();

app.UseOutputCache();

app.MapStaticAssets();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();
app.MapRazorPages();

app.MapDefaultEndpoints();

app.Run();
