namespace BlazorApp.Infrastructure.Auth;

public record AdUser(string? FullName, string? Email);

public interface IAdAuthenticator
{
    /// <summary>Returns the AD profile when the credentials are valid, null when they are not.
    /// Throws <see cref="AdServiceException"/> when the directory service cannot be reached.</summary>
    Task<AdUser?> AuthenticateAsync(string userName, string password, CancellationToken ct = default);
}

public class AdServiceException(string message, Exception? inner = null) : Exception(message, inner);
