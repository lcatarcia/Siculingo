using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace Siculingo.Api.Features.Notifications;

public sealed class StudyPushOptions
{
    public bool Enabled { get; init; }
    public string VapidSubject { get; init; } = "";
    public string VapidPublicKey { get; init; } = "";
    public string VapidPrivateKey { get; init; } = "";
    public string DispatchToken { get; init; } = "";

    public bool IsConfigured() =>
        DispatchToken.Length is >= 32 and <= 256 &&
        Uri.TryCreate(VapidSubject, UriKind.Absolute, out var subject) &&
        subject.Scheme is "mailto" or "https" &&
        TryReadKey(VapidPublicKey, 65, out var publicKey) && publicKey[0] == 4 &&
        TryReadKey(VapidPrivateKey, 32, out _);

    public bool Authorizes(string? token) =>
        token is { Length: >= 32 and <= 256 } && CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(DispatchToken)),
            SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public static bool IsPushEndpoint(string? endpoint) =>
        endpoint is { Length: > 0 and <= 2048 } &&
        Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps && uri.Port == 443 && uri.UserInfo.Length == 0 &&
        uri.Fragment.Length == 0 && uri.HostNameType == UriHostNameType.Dns && uri.AbsoluteUri.Length <= 2048 &&
        (uri.IdnHost == "fcm.googleapis.com" &&
            (uri.AbsolutePath.StartsWith("/fcm/send/", StringComparison.Ordinal) ||
             uri.AbsolutePath.StartsWith("/wp/", StringComparison.Ordinal)) ||
         uri.IdnHost == "updates.push.services.mozilla.com" ||
         uri.IdnHost.EndsWith(".push.apple.com", StringComparison.Ordinal) ||
         uri.IdnHost.EndsWith(".notify.windows.com", StringComparison.Ordinal));

    public static bool ValidSubscriptionKeys(string? key, string? auth)
    {
        if (!TryReadKey(key, 65, out var publicKey) || publicKey[0] != 4 || !TryReadKey(auth, 16, out _))
            return false;
        try
        {
            using var point = ECDiffieHellman.Create(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                Q = new ECPoint { X = publicKey[1..33], Y = publicKey[33..65] }
            });
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static bool TryReadKey(string? value, int length, out byte[] decoded)
    {
        decoded = [];
        if (value is null || value.Length != (length * 4 + 2) / 3 ||
            value.Any(ch => !char.IsAsciiLetterOrDigit(ch) && ch is not ('-' or '_')))
            return false;
        decoded = WebEncoders.Base64UrlDecode(value);
        return decoded.Length == length && WebEncoders.Base64UrlEncode(decoded) == value;
    }
}
