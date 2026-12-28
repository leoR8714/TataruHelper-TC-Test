#nullable enable
using System;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace Starlit.Hall
{
    // Hall-only LAN helpers. Practice rooms stay on the existing 6-character relay.
    public static class HallRoomGuide
    {
        public const string Table = "全隊進入旅館。房主把自己的 IP 貼到「房主虛擬 IP」，點「建立牌桌」並私發牌桌密鑰。牌友只貼密鑰，點「加入牌桌」。入座後由房主發牌。";
        public const string InvalidAddress = "請填寫房主自己的虛擬 IP 或區域網 IPv4。同機雙開請填 127.0.0.1。";
        public const string Unavailable = "此 IP 在房主電腦上不可用。請確認已加入網路，再複製房主自己的 IP。";
        public const string KeyHint = "請貼上房主在遊戲大廳複製的牌桌密鑰。";
    }

    public static class HallLanHost
    {
        public static bool TryHost(string? text, out IPAddress ip)
        {
            var value = text?.Trim();
            ip = IPAddress.None;
            if (value == null || value.Length < 7 || value.Length > 15 || !IPAddress.TryParse(value, out var parsed) ||
                parsed.ToString() != value || !Usable(parsed)) return false;
            ip = parsed;
            return true;
        }

        public static bool Usable(IPAddress ip)
        {
            if (ip.AddressFamily != AddressFamily.InterNetwork) return false;
            var b = ip.GetAddressBytes();
            return ip.Equals(IPAddress.Loopback) || b[0] == 10 || b[0] == 26 || b[0] == 172 && b[1] >= 16 && b[1] <= 31 ||
                b[0] == 192 && b[1] == 168 || b[0] == 100 && b[1] >= 64 && b[1] <= 127 ||
                b[0] == 198 && (b[1] == 18 || b[1] == 19);
        }
    }

    public static class HallLanKey
    {
        private const int PayloadLength = 55, CheckLength = 4;
        private static string Pack(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        public static string Encode(string prefix, IPEndPoint host, byte[] token, byte[] fingerprint)
        {
            if (!HallLanHost.Usable(host.Address) || host.Port == 0 || token.Length != 16 || fingerprint.Length != 32)
                throw new ArgumentException("Invalid hall LAN table.");
            var bytes = new byte[PayloadLength + CheckLength];
            bytes[0] = (byte)prefix[2];
            host.Address.GetAddressBytes().CopyTo(bytes, 1);
            bytes[5] = (byte)(host.Port >> 8);
            bytes[6] = (byte)host.Port;
            token.CopyTo(bytes, 7);
            fingerprint.CopyTo(bytes, 23);
            using (var sha = SHA256.Create())
                Array.Copy(sha.ComputeHash(bytes, 0, PayloadLength), 0, bytes, PayloadLength, CheckLength);
            return prefix + Pack(bytes);
        }

        public static bool TryDecode(string? text, string prefix, out IPEndPoint endpoint, out byte[] token, out byte[] fingerprint)
        {
            endpoint = null!;
            token = fingerprint = Array.Empty<byte>();
            if (text == null || text.Length != prefix.Length + 79 || !text.StartsWith(prefix, StringComparison.Ordinal)) return false;
            var body = text.Substring(prefix.Length);
            byte[] bytes;
            try { bytes = Convert.FromBase64String(body.Replace('-', '+').Replace('_', '/') + "="); }
            catch (FormatException) { return false; }
            if (bytes.Length != PayloadLength + CheckLength || bytes[0] != prefix[2] || Pack(bytes) != body) return false;
            using (var sha = SHA256.Create())
            {
                var digest = sha.ComputeHash(bytes, 0, PayloadLength);
                for (var i = 0; i < CheckLength; ++i) if (digest[i] != bytes[PayloadLength + i]) return false;
            }
            var ip = new IPAddress(new[] { bytes[1], bytes[2], bytes[3], bytes[4] });
            var port = bytes[5] * 256 + bytes[6];
            if (!HallLanHost.Usable(ip) || port == 0) return false;
            endpoint = new IPEndPoint(ip, port);
            token = new byte[16];
            fingerprint = new byte[32];
            Array.Copy(bytes, 7, token, 0, token.Length);
            Array.Copy(bytes, 23, fingerprint, 0, fingerprint.Length);
            return true;
        }
    }
}
