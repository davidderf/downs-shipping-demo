using Downs.Modules.Users.Extensions;
using Downs.OperationsPortal.Api.Accounts;
using Downs.OperationsPortal.Api.CommitVersion;
using Downs.OperationsPortal.Api.KeyVault;
using Downs.OperationsPortal.Api.SignIn;
using Downs.SignIn.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddKeyVault();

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
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(allowedOrigin).WithHeaders("Authorization").WithMethods("GET", "POST")
    )
);

var connectionString = builder.Configuration.GetConnectionString("Downs");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "The ConnectionStrings:Downs setting must say how to connect to the database."
    );
}

builder.Services.AddUsersModule(connectionString);
builder.Services.AddSignIn(PortalSignIn.CreateSettings(builder.Configuration, portalAddress));
builder.Services.AddAccounts();

// Without this, unreadable JSON shows error details in Development
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);

builder.Services.AddSingleton<GetCommitVersionHandler>();

var app = builder.Build();

app.UseCors();

// Before the key is checked, so that guesses count too
app.UseRateLimiter();

app.UseSignInFiles();
app.UseSignIn();

app.MapGet("/api/greeting", (ILogger<Program> logger) =>
{
    logger.LogDebug("Getting greeting");
    return new GreetingResponse("Hello from the DOWNS API");
});

app.MapAccountsEndpoints();
app.MapCommitVersionEndpoints();

app.Run();

internal sealed record GreetingResponse(string Message);
