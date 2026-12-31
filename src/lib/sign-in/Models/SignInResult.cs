namespace Downs.SignIn.Models;

internal enum SignInOutcome
{
    SignedIn,
    Refused,
    Trouble,
}

/// <param name="SessionId">Set only when the person is signed in.</param>
internal sealed record SignInResult(SignInOutcome Outcome, Guid? SessionId = null);
