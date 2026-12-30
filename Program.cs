using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Recruit_Pro;
using Recruit_Pro.Business_Logic_Layer;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add<AuditTrail>();
});
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Authentications/Index";
        options.AccessDeniedPath = "/Authentications/Index";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    })
    .AddCookie("PanelCookie", options =>
    {
        options.LoginPath = "/Panel/Login";
        options.Cookie.Name = "RecruitPro.Panel";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.Events.OnValidatePrincipal = context =>
        {
            var id = context.Principal?.FindFirst("interviewer_id")?.Value;
            var version = context.Principal?.FindFirst("panel_credential_version")?.Value;
            if (!int.TryParse(id, out int interviewerId) ||
                !PanelCredentials.IsCurrent(interviewerId, version))
                context.RejectPrincipal();
            return Task.CompletedTask;
        };
    })
    .AddCookie(Recruit_Pro.Controllers.CeoController.Scheme, options =>
    {
        options.LoginPath = "/Ceo/Login";
        options.Cookie.Name = "RecruitPro.Ceo";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.Events.OnValidatePrincipal = context =>
        {
            var id = context.Principal?.FindFirst("ceo_id")?.Value;
            var version = context.Principal?.FindFirst("panel_credential_version")?.Value;
            if (!int.TryParse(id, out int ceoId) || !PanelCredentials.IsCurrent(ceoId, version) ||
                !Recruit_Pro.Data_Access_Layer.CeoDAL.IsAccount(ceoId))
                context.RejectPrincipal();
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization(options =>
{
    options.DefaultPolicy = new AuthorizationPolicyBuilder(CookieAuthenticationDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser().RequireClaim("recruiter_id").Build();
    options.FallbackPolicy = options.DefaultPolicy;
    options.AddPolicy("CEO", new AuthorizationPolicyBuilder(Recruit_Pro.Controllers.CeoController.Scheme)
        .RequireAuthenticatedUser().RequireClaim("ceo_id").Build());
    options.AddPolicy("Panel", new AuthorizationPolicyBuilder("PanelCookie")
        .RequireAuthenticatedUser().RequireClaim("interviewer_id").Build());
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("sign-in", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1)
        }));
});
builder.Services.AddHttpClient<OllamaClient>();
builder.Services.AddScoped<DegreeClassifier>();
builder.Services.AddScoped<AdvertisementScreening>();
builder.Services.AddSingleton<ScreeningRuns>();
builder.Services.AddHostedService(services => services.GetRequiredService<ScreeningRuns>());

SqlHelper.ConnectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("DefaultConnection is missing from configuration.");

var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Dashboard/Error");
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/Dashboard/Status", "?code={0}");
app.UseHttpsRedirection();
app.UseRouting();
app.UseRateLimiter();

app.Use(async (context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.XFrameOptions = "DENY";
    context.Response.Headers["Referrer-Policy"] = "same-origin";
    await next();
});

app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets().AllowAnonymous();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
