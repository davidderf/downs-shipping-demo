using Downs.OperationsPortal.Api.CommitVersion;

var builder = WebApplication.CreateBuilder(args);

// Anything but a full address is refused, because "*" would let every website read the responses
if (
    !Uri.TryCreate(builder.Configuration["PortalOrigin"], UriKind.Absolute, out var portalAddress)
    || (portalAddress.Scheme != Uri.UriSchemeHttp && portalAddress.Scheme != Uri.UriSchemeHttps)
)
{
    throw new InvalidOperationException(
        "The PortalOrigin setting must be the address of the portal page, such as https://portal.example.com."
    );
}

// Browsers send the page's address without a trailing slash, and the two must match exactly
var allowedOrigin = portalAddress.GetLeftPart(UriPartial.Authority);
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.WithOrigins(allowedOrigin))
);

builder.Services.AddSingleton<GetCommitVersionHandler>();

var app = builder.Build();

app.UseCors();

app.MapGet("/api/greeting", (ILogger<Program> logger) =>
    {
        logger.LogDebug("Getting greeting");
        return new GreetingResponse("Hello from the DOWNS API");
    })
    .AllowAnonymous();

app.MapCommitVersionEndpoints();

app.Run();

internal sealed record GreetingResponse(string Message);
