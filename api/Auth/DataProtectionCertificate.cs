using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace BunnyYTList.Api.Auth;

// The certificate is only a container for the key that encrypts the Data Protection keys.
// It has nothing to do with HTTPS.
public static class DataProtectionCertificate
{
    public static string Generate()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=BunnyYTList", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(20));

        return Convert.ToBase64String(certificate.Export(X509ContentType.Pfx));
    }

    public static X509Certificate2 Load(string base64) =>
        X509CertificateLoader.LoadPkcs12(Convert.FromBase64String(base64), password: null);
}
