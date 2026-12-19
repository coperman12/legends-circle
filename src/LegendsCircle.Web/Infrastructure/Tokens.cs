using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace LegendsCircle.Web.Infrastructure;

/// <summary>Identity tokens contain characters that do not survive URLs; they travel base64url-encoded.</summary>
public static class Tokens
{
    public static string Encode(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    public static string? Decode(string? code)
    {
        if (string.IsNullOrEmpty(code))
        {
            return null;
        }

        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
