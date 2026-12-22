namespace Kmila.Shared.Services.Api;

/// <summary>
/// Tier 5.2 Phase B follow-up — cross-host holder for the bearer token
/// gating <c>/api/v1</c>. Volatile references so read/write from different
/// threads are atomic; both endpoint filters (Kmila.Web Minimal APIs) and the
/// MAUI HttpListener dispatcher read it per request.
///
/// Persisted value is <see cref="Kmila.Shared.Models.AppSettings.KEY_LOCAL_API_TOKEN"/>.
/// Hosts hydrate at startup; the Settings page calls <see cref="Set"/> when
/// the user regenerates or clears the token so changes take effect without
/// restarting the host.
///
/// Empty string / null both map to "no token required" (dev-parity default).
/// Until the saved setting is read, or when reading it failed, the API fails
/// closed (v3.2.4 J8): <see cref="Unavailable"/> says why and the gate answers
/// 503 instead of serving the API without the token the user configured.
/// </summary>
public sealed class LocalApiTokenProvider
{
    private volatile string? _token;
    private volatile string? _unavailable = "the API token has not been loaded yet (the host is starting); retry in a moment";

    /// <summary>A new random bearer token: 32 random bytes as URL-safe base64 (for /api/v1 and for agents).</summary>
    public static string NewToken() => Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))
        .TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>Currently active token, or null when auth is disabled.</summary>
    public string? Current => _token;

    /// <summary>Why the token is not known (still loading, or the setting could not be read); null once it is.</summary>
    public string? Unavailable => _unavailable;

    /// <summary>Update the cached token. Empty / whitespace / null all
    /// disable auth. Safe to call from any thread.</summary>
    public void Set(string? token)
    {
        _token = string.IsNullOrWhiteSpace(token) ? null : token;
        _unavailable = null;
    }

    /// <summary>The saved token could not be read: the API stays closed and answers with <paramref name="reason"/>.</summary>
    public void Fail(string reason)
    {
        _token = null;
        _unavailable = $"the API token could not be loaded ({reason}); the local API is closed until it is set again in Settings → API";
    }
}
