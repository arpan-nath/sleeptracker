// Services/Identity/AuthenticatorSetup.cs — mise en place de l'application d'authentification (issue #50) : clé lisible
// par groupes de quatre et QR code SVG de l'URI otpauth://, générés côté serveur (QRCoder, licence MIT) pour fonctionner
// sans JavaScript. Le QR reste noir sur blanc, même en thème sombre : les applications le lisent mieux ainsi.
using System.Globalization;
using System.Text;
using QRCoder;

namespace sleeptracker.Services.Identity;

public static class AuthenticatorSetup
{
    public const string Issuer = "SleepTrack";

    /// <summary>« abcd efgh ijkl … » : plus facile à recopier à la main.</summary>
    public static string FormatKey(string key)
    {
        var result = new StringBuilder();
        for (var i = 0; i < key.Length; i += 4)
        {
            if (i > 0) result.Append(' ');
            result.Append(key.AsSpan(i, Math.Min(4, key.Length - i)));
        }
        return result.ToString().ToLowerInvariant();
    }

    /// <summary>URI standard lue par les applications d'authentification (TOTP, 6 chiffres, 30 s).</summary>
    public static string Uri(string email, string key) =>
        string.Create(CultureInfo.InvariantCulture,
            $"otpauth://totp/{System.Uri.EscapeDataString(Issuer)}:{System.Uri.EscapeDataString(email)}?secret={key}&issuer={System.Uri.EscapeDataString(Issuer)}&digits=6");

    /// <summary>QR code SVG de l'URI (dessiné côté serveur, sans script).</summary>
    public static string QrSvg(string uri)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(uri, QRCodeGenerator.ECCLevel.Q);
        return new SvgQRCode(data).GetGraphic(5, "#000000", "#ffffff", drawQuietZones: true);
    }
}
