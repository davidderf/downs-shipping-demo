using Downs.SignIn.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Downs.SignIn.Pages;

internal sealed class SignOutTroubleModel(SignInSettings settings) : PageModel
{
    [FromQuery]
    public string? ReturnAddress { get; set; }

    public IActionResult OnGet() =>
        SignInPaths.CanReturnToSignOut(ReturnAddress)
            ? Page()
            : Redirect(settings.PortalOrigin.AbsoluteUri);
}
