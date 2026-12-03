using Microsoft.AspNetCore.Components.Web;
using Microsoft.FluentUI.AspNetCore.Components;
using Microsoft.Net.Http.Headers;
using Skycamp.Web.Api;
using Skycamp.Web.Authentication;
using Skycamp.Web.Components;
using Skycamp.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<BrowserState>();
builder.Services.AddScoped<WorkspaceContext>();
builder.Services.AddScoped<TimeZoneService>();
builder.Services.AddTransient<DashboardLoader>();
builder.Services.AddScoped<FeedConnectionFactory>();
builder.Services.AddScoped<NotificationCenter>();

// Add service defaults & Aspire client integrations.
builder.AddServiceDefaults();
builder.AddRedisOutputCache("cache");

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    // The state of the prerendered page reaches the circuit in a single message.
    .AddHubOptions(options => options.MaximumReceiveMessageSize = 256 * 1024)
    .RegisterPersistentService<BrowserState>(RenderMode.InteractiveServer)
    .RegisterPersistentService<WorkspaceContext>(RenderMode.InteractiveServer);
builder.Services.AddRazorPages();

builder.AddSkycampAuthentication();

builder.Services.AddHttpClient();
builder.Services.AddApiClients();

builder.Services.AddFluentUIComponents();

var app = builder.Build();

app.UseSecurityHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// Only for page loads. A missing script or a rejected form post needs no page.
app.UseWhen(
    context => HttpMethods.IsGet(context.Request.Method) && AcceptsHtml(context.Request),
    pages => pages.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true));

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.UseAntiforgery();

app.UseOutputCache();

app.MapStaticAssets();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode(options => options.ContentSecurityFrameAncestorsPolicy = "'none'");
app.MapRazorPages();

app.MapDefaultEndpoints();

app.Run();

static bool AcceptsHtml(HttpRequest request) =>
    request.GetTypedHeaders().Accept.Any(accept => accept.MediaType.Equals("text/html", StringComparison.OrdinalIgnoreCase));
