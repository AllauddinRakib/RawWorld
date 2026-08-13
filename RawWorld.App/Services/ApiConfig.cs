namespace RawWorld.App.Services;

using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

/// <summary>
/// Single source of truth for where the API lives and how its certificate is trusted.
/// </summary>
public static class ApiConfig
{
#if DEBUG
    // 10.0.2.2 is the Android emulator's alias for the host machine's localhost,
    // where `dotnet run` serves the API with a self-signed development certificate.
    public const string BaseUrl = "https://10.0.2.2:7055";
    private const string DevHost = "10.0.2.2";
#else
    // Point this at the deployed API's publicly trusted HTTPS endpoint before shipping.
    public const string BaseUrl = "https://api.rawworld.example.com";
#endif

    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Builds the transport used for every API call.
    /// </summary>
    public static HttpMessageHandler CreateTransport()
    {
        var handler = new HttpClientHandler
        {
            AutomaticDecompression = System.Net.DecompressionMethods.All
        };

#if DEBUG
        // Accept the self-signed dev certificate for the emulator host ONLY. The
        // previous blanket `=> true` accepted every certificate from every host,
        // which disables TLS entirely and allows silent interception. Any other
        // host still goes through normal chain validation even in Debug builds.
        handler.ServerCertificateCustomValidationCallback = ValidateDevCertificate;
#endif
        return handler;
    }

#if DEBUG
    private static bool ValidateDevCertificate(HttpRequestMessage request,
        X509Certificate2? certificate, X509Chain? chain, SslPolicyErrors errors)
    {
        if (errors == SslPolicyErrors.None) return true;
        return string.Equals(request.RequestUri?.Host, DevHost, StringComparison.OrdinalIgnoreCase);
    }
#endif
}
