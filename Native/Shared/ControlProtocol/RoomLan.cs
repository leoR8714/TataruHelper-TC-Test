#nullable enable
using System;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace Moniqi.Control.Protocol
{
    public static class RoomGuide
    {
        public const string Local = "同機雙開時，房主填 127.0.0.1。同一路由器下，房主填自己的區域網 IPv4。異地聯機時，全隊任選下面一種方式。";
        public const string UuHost = "房主打開網易 UU 加速器，在「雲聯機」點「立即建立」，選擇「通用聯機房」。複製右上角的房間 ID 發給隊員。";
        public const string UuGuest = "隊員在 UU 的「加入房間」裡輸入房間 ID，點「立即加入」。確認全隊在同一房間，聯機期間保持 UU 和雲聯機視窗運行。";
        public const string UuAddress = "房主在右側成員列表點自己的頭像，選「複製 IP 地址」。";
        public const string Radmin = "全隊安裝並打開 Radmin，點電源按鈕切換到在線。房主在「網路」中建立網路，私發網路名稱和密碼。隊員在「加入網路」中填寫。房主使用主視窗中自己電腦名下方的 IP。";
        public const string Practice = "全隊進入旅館。區域網房間由房主填自己的 IP，點「建立區域網房間」並私發小隊密鑰。也可點「建立中繼房間」，把 6 位邀請碼發給隊友。隊員貼上對應的邀請碼或密鑰後加入。選好職業和站位後，房主點「全隊入場」。";
        public const string Table = "全隊進入旅館。房主把自己的 IP 貼到「房主虛擬 IP」，點「建立牌桌」並私發牌桌密鑰。牌友只貼密鑰，點「加入牌桌」。入座後由房主發牌。";
        public const string DifferentIp = "每台電腦的虛擬 IP 通常不同。只有房主填自己的 IP，隊員無需填寫。";
        internal const string KeyHint = "請貼上房主在模擬器裡複製的小隊密鑰。UU 房間 ID 只在 UU 裡使用。";
        internal const string InvalidAddress = "請填寫房主自己的虛擬 IP 或區域網 IPv4。同機雙開請填 127.0.0.1。";
        internal const string Unavailable = "此 IP 在房主電腦上不可用。請確認已加入網路，再複製房主自己的 IP。";
    }

    internal static class RoomLan
    {
        // A literal host address only. Reject shortened, octal, IPv6 and wildcard forms.
        internal static bool TryHost(string? text, out IPAddress ip)
        {
            var value = text?.Trim();
            ip = IPAddress.None;
            if (value == null || value.Length < 7 || value.Length > 15 || !IPAddress.TryParse(value, out var parsed) ||
                parsed.ToString() != value || !Usable(parsed)) return false;
            ip = parsed;
            return true;
        }

        internal static bool Usable(IPAddress ip)
        {
            if (ip.AddressFamily != AddressFamily.InterNetwork) return false;
            var b = ip.GetAddressBytes();
            return ip.Equals(IPAddress.Loopback) || b[0] == 10 || b[0] == 26 || b[0] == 172 && b[1] >= 16 && b[1] <= 31 ||
                b[0] == 192 && b[1] == 168 || b[0] == 100 && b[1] >= 64 && b[1] <= 127 ||
                b[0] == 198 && (b[1] == 18 || b[1] == 19);
        }
    }

    // One endpoint, a random join token and the pinned certificate. The checksum
    // detects pasting errors. Authentication is performed by the TLS transport.
    internal static class RoomLanKey
    {
        private const int PayloadLength = 55, CheckLength = 4;
        private static string Pack(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        internal static string Encode(string prefix, IPEndPoint host, byte[] token, byte[] fingerprint)
        {
            if (!RoomLan.Usable(host.Address) || host.Port == 0 || token.Length != 16 || fingerprint.Length != 32)
                throw new ArgumentException("Invalid LAN room.");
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

        internal static bool TryDecode(string? text, string prefix, out IPEndPoint endpoint, out byte[] token, out byte[] fingerprint)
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
            if (!RoomLan.Usable(ip) || port == 0) return false;
            endpoint = new IPEndPoint(ip, port);
            token = new byte[16];
            fingerprint = new byte[32];
            Array.Copy(bytes, 7, token, 0, token.Length);
            Array.Copy(bytes, 23, fingerprint, 0, fingerprint.Length);
            return true;
        }
    }
}
