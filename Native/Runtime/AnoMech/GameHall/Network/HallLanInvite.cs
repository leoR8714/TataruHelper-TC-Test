using System;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using Starlit.Hall;

namespace Starlit.Online;

// Hall-only invitation. Practice rooms keep 6-character relay codes and MQ1/MQ6 invites.
internal sealed class HallLanInvite(IPEndPoint endpoint, byte[] token, byte[] fingerprint, bool compact = false)
{
    internal IPEndPoint Endpoint { get; } = endpoint;
    internal byte[] Token { get; } = token;
    internal byte[] Fingerprint { get; } = fingerprint;
    internal string Id => Convert.ToHexString(Fingerprint.AsSpan(0, 8));

    private string? encoded;
    internal string Encode(string prefix = HallProtocol.InvitePrefix)
    {
        if (!compact)
            return $"{prefix}{Convert.ToHexString(Endpoint.Address.GetAddressBytes())}-{Endpoint.Port:X4}-{Convert.ToHexString(Token)}-{Convert.ToHexString(Fingerprint)}";
        if (encoded?.StartsWith(HallProtocol.KeyPrefix, StringComparison.Ordinal) != true)
            encoded = HallLanKey.Encode(HallProtocol.KeyPrefix, Endpoint, Token, Fingerprint);
        return encoded;
    }

    internal static bool TryParse(string? value, out HallLanInvite? invite, string prefix = HallProtocol.InvitePrefix)
    {
        invite = null;
        var text = value?.Trim();
        if (HallLanKey.TryDecode(text, HallProtocol.KeyPrefix, out var host, out var secret, out var pin))
        {
            invite = new(host, secret, pin, compact: true);
            return true;
        }
        if (text is not { Length: HallProtocol.InviteLength } ||
            !text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
        var parts = text.Split('-');
        if (parts.Length != 5 ||
            parts[1].Length != 8 || parts[2].Length != 4 || parts[3].Length != 32 || parts[4].Length != 64 ||
            !ushort.TryParse(parts[2], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var port) || port == 0)
            return false;
        try
        {
            var ip = new IPAddress(Convert.FromHexString(parts[1]));
            if (!HallLanHost.Usable(ip) || ip.GetAddressBytes() is [169, 254, _, _]) return false;
            invite = new(new(ip, port), Convert.FromHexString(parts[3]), Convert.FromHexString(parts[4]));
            return true;
        }
        catch (FormatException) { return false; }
    }
}
