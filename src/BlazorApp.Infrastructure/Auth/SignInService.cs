using System.Security.Cryptography;
using System.Text;
using BlazorApp.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BlazorApp.Infrastructure.Auth;

public enum SignInStatus { Success, InvalidCredentials, NotRegistered, ServiceUnavailable }

public record SignInResult(SignInStatus Status, AppUser? User = null);

public interface ISignInService
{
    Task<SignInResult> SignInAsync(string userName, string password, CancellationToken ct = default);
}

public class SignInService(
    IAdAuthenticator ad,
    IDbContextFactory<AppDbContext> dbFactory,
    IOptions<AdOptions> options,
    ILogger<SignInService> logger) : ISignInService
{
    public async Task<SignInResult> SignInAsync(string userName, string password, CancellationToken ct = default)
    {
        userName = userName.Trim();
        if (userName.Length == 0 || password.Length == 0)
            return new SignInResult(SignInStatus.InvalidCredentials);

        AdUser? adUser;
        try
        {
            adUser = await ad.AuthenticateAsync(userName, password, ct);
        }
        catch (AdServiceException ex)
        {
            logger.LogError(ex, "Sign-in could not reach the directory service (attempt {Attempt})", Fingerprint(userName));
            return new SignInResult(SignInStatus.ServiceUnavailable);
        }
        if (adUser is null)
        {
            // The typed name is NOT logged: users sometimes type their password in this field.
            logger.LogWarning("Sign-in rejected by the directory service (attempt {Attempt})", Fingerprint(userName));
            return new SignInResult(SignInStatus.InvalidCredentials);
        }

        // AD proved who they are; the app DB decides whether they may use it.
        var email = adUser.Email;
        if (string.IsNullOrWhiteSpace(email))
            email = userName.Contains('@') ? userName : $"{userName}@{options.Value.EmailDomain}";

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var user = await db.Users.AsNoTracking().Include(u => u.Roles).ThenInclude(r => r.Role)
            .FirstOrDefaultAsync(u => u.Email == email && u.IsActive, ct);

        if (user is null)
        {
            // Safe to log the e-mail here: the directory already proved this is a real account.
            logger.LogWarning("Sign-in denied: {Email} passed the directory check but is not a registered, active user", email);
            return new SignInResult(SignInStatus.NotRegistered);
        }

        logger.LogInformation("Signed in {Email} (user id {UserId})", user.Email, user.Id);
        return new SignInResult(SignInStatus.Success, user);
    }

    /// <summary>Non-reversible tag so repeated attempts can be correlated without logging what was typed.</summary>
    private static string Fingerprint(string typed) =>
        $"{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(typed)))[..8]}/len={typed.Length}";
}
