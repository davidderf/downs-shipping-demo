var builder = WebApplication.CreateBuilder(args);

var portalOrigin = builder.Configuration["PortalOrigin"];
if (string.IsNullOrWhiteSpace(portalOrigin))
{
    throw new InvalidOperationException(
        "The PortalOrigin setting is missing. Set it to the address of the portal page."
    );
}

// Browsers send the page's address without a trailing slash, and the two must match exactly
var allowedOrigin = portalOrigin.TrimEnd('/');
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.WithOrigins(allowedOrigin))
);

var app = builder.Build();

app.UseCors();

app.MapGet("/api/greeting", (ILogger<Program> logger) =>
    {
        logger.LogDebug("Getting greeting");
        return new GreetingResponse("Hello from the DOWNS API");
    })
    .AllowAnonymous();

app.Run();

internal sealed record GreetingResponse(string Message);
