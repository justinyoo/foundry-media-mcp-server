using System.Security.Cryptography;

using ModelContextProtocol;

namespace FoundryMediaMcp;

/// <summary>
/// On Linux, .NET uses the OpenSSL library of the system for HTTPS, and ends the process if it cannot load it.
/// </summary>
internal static class OpenSsl
{
    public static void EnsureAvailableFor(Uri target)
    {
        if (target.Scheme == Uri.UriSchemeHttps)
        {
            EnsureAvailable();
        }
    }

    public static void EnsureAvailable()
    {
        // On Linux, IsSupported only tells whether .NET could load libssl. HTTPS requests use the result of the
        // same attempt, so this needs no list of library names that could differ from the one in .NET.
        if (OperatingSystem.IsLinux() && !AesGcm.IsSupported)
        {
            throw new McpException(
                "HTTPS requests need OpenSSL, but libssl could not be loaded. Install the packages openssl and ca-certificates, for example with 'apt-get install openssl ca-certificates', and then restart the server.");
        }
    }
}
