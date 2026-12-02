using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace BlazorApp.Infrastructure.Auth;

/// <summary>Stand-in for AD so the app can be run locally without the SASO service.
/// Refuses to start outside the Development environment.</summary>
public class DevAdAuthenticator : IAdAuthenticator
{
    private readonly AdOptions _o;

    public DevAdAuthenticator(IOptions<AdOptions> options, IHostEnvironment env)
    {
        if (!env.IsDevelopment())
            throw new InvalidOperationException("Ad:Mode = Dev is only allowed in the Development environment.");
        _o = options.Value;
    }

    public Task<AdUser?> AuthenticateAsync(string userName, string password, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(_o.DevPassword)) return Task.FromResult<AdUser?>(null);

        var ok = CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(password)),
            SHA256.HashData(Encoding.UTF8.GetBytes(_o.DevPassword)));

        var email = userName.Contains('@') ? userName : $"{userName}@{_o.EmailDomain}";
        return Task.FromResult<AdUser?>(ok ? new AdUser(userName, email) : null);
    }
}
