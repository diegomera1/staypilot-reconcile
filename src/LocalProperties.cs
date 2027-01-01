using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace StayPilot.Review;

public sealed partial class LocalProperties
{
    private readonly string _bruma;
    private readonly string _rio;

    [GeneratedRegex(@"\A[0-9a-f]{64}\z", RegexOptions.CultureInvariant)]
    private static partial Regex KeySyntax();

    public LocalProperties(IConfiguration settings)
    {
        _bruma = settings["REVIEW_BRUMA_KEY"] ?? "";
        _rio = settings["REVIEW_RIO_KEY"] ?? "";
        if ((_bruma.Length != 0 && !KeySyntax().IsMatch(_bruma))
            || (_rio.Length != 0 && !KeySyntax().IsMatch(_rio))
            || (_bruma.Length != 0 && _bruma == _rio))
            throw new InvalidOperationException("Configure two distinct local service identities with scripts/keys.py");
    }

    public bool Allows(string property, HttpRequest request)
    {
        var key = property switch { "BRUMA" => _bruma, "RIO" => _rio, _ => "" };
        var supplied = request.Headers.Authorization;
        if (key.Length == 0 || supplied.Count != 1 || supplied[0] is not string header
            || !header.StartsWith("Bearer ", StringComparison.Ordinal)
            || !KeySyntax().IsMatch(header[7..])) return false;
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(key),
            Encoding.ASCII.GetBytes(header[7..]));
    }
}
