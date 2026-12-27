using System.Security.Cryptography;
using BunnyYTList.Api.YouTube;
using Microsoft.AspNetCore.DataProtection;

namespace BunnyYTList.Api.Auth;

public class TokenProtector(IDataProtectionProvider provider)
{
    private readonly IDataProtector _protector = provider.CreateProtector("google-refresh-token");

    public string Encrypt(string token) => _protector.Protect(token);

    public string Decrypt(string encryptedToken)
    {
        try
        {
            return _protector.Unprotect(encryptedToken);
        }
        catch (CryptographicException e)
        {
            // The key changed or was lost. A new login stores a readable token again.
            throw new YouTubeException(YouTubeError.ReconnectRequired, e);
        }
    }
}
