using Downs.SignIn.Handlers;
using Downs.SignIn.Models;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Downs.SignIn.Pages;

// The page checks the form's token itself, to show the page again instead of a bare error
[IgnoreAntiforgeryToken]
internal sealed class SignInModel(
    SignInHandler handler,
    IAntiforgery antiforgery,
    SignInSettings settings
) : PageModel
{
    [FromQuery]
    public string? ReturnAddress { get; set; }

    public string? Problem { get; private set; }

    public IActionResult OnGet() =>
        SignInPaths.CanReturnTo(ReturnAddress) ? Page() : RedirectToPortal();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!SignInPaths.CanReturnTo(ReturnAddress))
        {
            return RedirectToPortal();
        }

        if (!await antiforgery.IsRequestValidAsync(HttpContext))
        {
            Problem = Messages.Trouble;
            return Page();
        }

        // Not parameters of this method, because those turn a password of only spaces into nothing
        var form = await Request.ReadFormAsync(HttpContext.RequestAborted);
        var result = await handler.HandleAsync(
            form["username"],
            form["password"],
            HttpContext.RequestAborted
        );
        if (result.SessionId is { } sessionId)
        {
            await SessionCookie.WriteAsync(HttpContext, sessionId);
            return Redirect(ReturnAddress!);
        }

        Problem = result.Outcome == SignInOutcome.Refused ? Messages.Refused : Messages.Trouble;
        return Page();
    }

    private RedirectResult RedirectToPortal() => Redirect(settings.PortalOrigin.AbsoluteUri);
}
