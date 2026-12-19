using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;

namespace LegendsCircle.Web.Infrastructure;

/// <summary>Identity errors in the site languages. Only the ones our password and user rules can produce.</summary>
public sealed class LocalizedIdentityErrorDescriber(IStringLocalizer<SharedResource> t) : IdentityErrorDescriber
{
    public override IdentityError DefaultError() => Error(nameof(DefaultError), t["Identity.Default"]);
    public override IdentityError ConcurrencyFailure() => Error(nameof(ConcurrencyFailure), t["Identity.Default"]);
    public override IdentityError PasswordMismatch() => Error(nameof(PasswordMismatch), t["Identity.PasswordMismatch"]);
    public override IdentityError InvalidToken() => Error(nameof(InvalidToken), t["Identity.InvalidToken"]);
    public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), t["Identity.InvalidEmail"]);
    public override IdentityError InvalidUserName(string? userName) => Error(nameof(InvalidUserName), t["Identity.InvalidEmail"]);
    public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), t["Identity.Duplicate"]);
    public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), t["Identity.Duplicate"]);
    public override IdentityError PasswordTooShort(int length) => Error(nameof(PasswordTooShort), t["Identity.PasswordTooShort", length]);
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
        Error(nameof(PasswordRequiresUniqueChars), t["Identity.PasswordUniqueChars", uniqueChars]);

    private static IdentityError Error(string code, string description) => new() { Code = code, Description = description };
}
