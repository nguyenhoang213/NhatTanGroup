using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace NhatTanMail.Data;

public sealed class ProtectedUserStore(MailDb db, IdentityErrorDescriber errors, IDataProtectionProvider protection)
    : UserStore<MailUser, IdentityRole, MailDb>(db, errors)
{
    private const string Prefix = "protected:";

    public override Task SetTokenAsync(MailUser user, string loginProvider, string name, string? value,
        CancellationToken cancellationToken) =>
        base.SetTokenAsync(user, loginProvider, name, value is null ? null :
            Prefix + Protector(user, loginProvider, name).Protect(value), cancellationToken);

    public override async Task<string?> GetTokenAsync(MailUser user, string loginProvider, string name,
        CancellationToken cancellationToken)
    {
        var value = await base.GetTokenAsync(user, loginProvider, name, cancellationToken);
        return value is not null && value.StartsWith(Prefix, StringComparison.Ordinal)
            ? Protector(user, loginProvider, name).Unprotect(value[Prefix.Length..])
            : value;
    }

    private IDataProtector Protector(MailUser user, string provider, string name) =>
        protection.CreateProtector("NhatTanMail.IdentityToken.v1", user.Id, provider, name);
}
