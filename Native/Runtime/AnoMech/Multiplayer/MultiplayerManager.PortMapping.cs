using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Moniqi.Control.Protocol;

namespace AnoMech.Multiplayer;

public sealed partial class MultiplayerManager
{
    internal Func<IPAddress, CancellationToken, Task<IRoomGateway>> DiscoverRoomGateway { get; init; } = UpnpRoomGateway.DiscoverAsync;
    internal Func<IPAddress[]> LocalRoomIPv6Addresses { get; init; } = RoomIPv6.LocalAddresses;
    private IPEndPoint? advertisedRoom;
    private RoomPortLease? roomLease;
    private Task<bool>? retiringLease;
    private int retiringLocalPort;
    private long checkIPv6At;
    private Task<bool>? checkingIPv6;
    private bool missingIPv6;
    private string? mappingDetail;
    private string? cleanupWarning;

    internal string? RoomMappingDetail
    {
        get
        {
            var detail = missingIPv6 ? PracticeFault.Address6.WithDetail("原 IPv6 地址已不可用，已暫停分享邀請碼。若地址已變更，請在本輪結束後重新建房。") : mappingDetail;
            return cleanupWarning == null ? detail : detail == null ? cleanupWarning : cleanupWarning + "\n" + detail;
        }
    }
    internal bool PreparingRoomMapping => roomLease is { EverMapped: false };
    internal string? FullInvite => IsLan ? SessionCode != null ? HostedLanInvite?.Encode() : null :
        IsHost && projectRelayRoom ? SessionCode :
        IsHost && Embedded.IsRunning && !missingIPv6 && SessionCode is { } code && advertisedRoom is { } endpoint
        ? new RoomInvite(endpoint.Address, (ushort)endpoint.Port, code).ToString() : null;

    internal string? CreateRoom(string? address, int port, RoomPortMapping? mapping = null)
    {
        if (InSession) return "請先離開當前房間。";
        if (address?.StartsWith(RoomOptions.LanPrefix, StringComparison.Ordinal) == true)
        {
            var selected = address[RoomOptions.LanPrefix.Length..];
            if (mapping != null || port is < 0 or > 65535) return "區域網房間埠無效。";
            if (!RoomLan.TryHost(selected, out var localIp)) return RoomGuide.InvalidAddress;
            if ((port == 0 || port == retiringLocalPort) && retiringLease is { IsCompleted: false }) return "上一個房間正在關閉埠對映，請稍後重試。";
            HostLan(new(localIp, port));
            return null;
        }
        if (address == RoomOptions.BuiltInRelay)
        {
            if (port != 0 || mapping != null) return "普通房間不需要設定埠或對映。";
            LeaveSession();
            HostSessionCore(DefaultRelay.Url, projectRoom: true);
            return null;
        }
        if (address?.Contains(':') == true)
        {
            if (mapping != null) return "IPv6 直連無需埠對映，請選擇「IPv6 直連」。";
            if (!RoomIPv6.TryParse(address, out var ipv6))
                return PracticeFault.Address6.WithDetail("請輸入本機可用的 IPv6 單播地址。迴環、鏈路本地和帶區域編號的地址無法用於邀請。");
            if (!LocalRoomIPv6Addresses().Contains(ipv6))
                return PracticeFault.Address6.WithDetail("此 IPv6 地址當前未分配給本機，請重新檢測地址，或改用 IPv4 聯機。");
            if (HostEmbeddedSession(port, ipv6) is { } failure) return failure;
            advertisedRoom = new IPEndPoint(ipv6, Embedded.Port);
            checkIPv6At = NowMs + 30000;
            mappingDetail = $"IPv6 直連 · TCP {advertisedRoom}。" + (RoomIPv6.UniqueLocal(ipv6)
                ? "這是本地 IPv6 地址，僅供同一區域網或互通的虛擬網路使用。"
                : "請確認雙方網路均支援 IPv6，房主的路由器和電腦允許此埠入站。");
            return null;
        }
        if (!IPAddress.TryParse(address, out var ip) || !RoomInvite.Usable(ip) || ip.ToString() != address)
            return "請輸入完整的 IPv4 地址。";
        if (mapping != null && mapping.mode is not (RoomPortMapping.Upnp or RoomPortMapping.Manual))
            return "請選擇有效的公網對映方式。";
        if (mapping is { publicPort: < 1 or > 65535 }) return "公網埠範圍為 1 至 65535。";
        IPAddress? wan = null;
        if (mapping?.mode == RoomPortMapping.Manual &&
            (!IPAddress.TryParse(mapping.publicAddress, out wan) || wan.ToString() != mapping.publicAddress || !RoomInvite.PublicIPv4(wan)))
            return "請填寫路由器的公網 IPv4。若寬頻沒有公網 IPv4，可改用 IPv6 直連或虛擬區域網。";

        // A late UPnP add could otherwise expose a newly opened LAN listener.
        if (mapping?.mode != RoomPortMapping.Upnp && port == retiringLocalPort && retiringLease is { IsCompleted: false })
            return "正在清理上一個房間的公網對映，請稍後重試或更換本機 TCP 埠。";
        if (HostEmbeddedSession(port) is { } error) return error;
        var local = new IPEndPoint(ip, Embedded.Port);
        if (mapping == null) advertisedRoom = local;
        else if (mapping.mode == RoomPortMapping.Manual)
        {
            advertisedRoom = new IPEndPoint(wan!, mapping.publicPort);
            mappingDetail = $"手動對映 · TCP {advertisedRoom} → {local}。請確認轉發和防火牆已配置，解散後請自行關閉規則。";
        }
        else
        {
            roomLease = new RoomPortLease(local, mapping.publicPort, DiscoverRoomGateway);
            mappingDetail = $"正在向本機閘道器申請 UPnP 對映 · TCP {mapping.publicPort} → {local}…";
        }
        return null;
    }

    internal LanInvite? HostedLanInvite => IsHost && relay is LanRoomConnection { IsConnected: true } lan ? lan.Invite : null;

    internal void HostLan(IPEndPoint local)
    {
        LeaveSession();
        lanEndpoint = local;
        HostSessionCore($"lan://{local}");
    }

    private void TickRoomMapping()
    {
        if (retiringLease is { IsCompleted: true } closed)
        {
            cleanupWarning = closed.IsCompletedSuccessfully && closed.Result ? null :
                PracticeFault.Cleanup.WithDetail("未能確認上次的 UPnP 規則已移除，請到路由器檢查並關閉遺留的 Moniqi 規則。");
            retiringLease = null;
        }
        if (advertisedRoom?.Address is { AddressFamily: AddressFamily.InterNetworkV6 } ipv6)
        {
            TickIPv6Address(ipv6);
            return;
        }
        // Do not open the gateway before /host succeeds or race an earlier room's deletion.
        if (roomLease is not { } lease || SessionCode == null || retiringLease != null) return;
        if (!lease.Tick(NowMs)) return;
        if (lease.Error is { } error)
        {
            if (!lease.EverMapped)
            {
                LeaveSessionInternal(notifyOthers: false);
                ConnectionError = PracticeFault.Mapping.WithDetail("公網對映失敗。" + error);
            }
            else
            {
                // Losing the gateway must not end an ongoing pull or evict connected peers.
                StopRoomMapping();
                mappingDetail = PracticeFault.Renewal.WithDetail("公網對映已中斷，舊邀請碼可能失效。" + error + " 請在本輪結束後重新建房。");
            }
        }
        else if (lease.PublicEndpoint is { } endpoint)
        {
            if (endpoint.Equals(advertisedRoom)) return;
            mappingDetail = (lease.AddressChanged ? "公網地址已變化，請重新複製邀請碼。" : "") +
                $"UPnP 已對映 · TCP {endpoint} → {lease.Local}。請確認防火牆允許入站，外網連通性需由隊友驗證。";
            advertisedRoom = endpoint;
        }
        else
        {
            advertisedRoom = null;
            mappingDetail = "正在重新確認公網對映，暫停分享邀請碼…";
        }
        LobbyChanged?.Invoke();
    }

    // A temporary address can expire while the lobby is open. Never switch to a
    // different interface without the host choosing it, or evict a connected player.
    private void TickIPv6Address(IPAddress address)
    {
        if (checkingIPv6 == null)
        {
            if (NowMs < checkIPv6At) return;
            var addresses = LocalRoomIPv6Addresses;
            checkingIPv6 = Task.Run(() => addresses().Contains(address));
            return;
        }
        if (!checkingIPv6.IsCompleted) return;
        var missing = !checkingIPv6.IsCompletedSuccessfully || !checkingIPv6.Result;
        checkingIPv6 = null;
        checkIPv6At = NowMs + 30000;
        if (missing == missingIPv6) return;
        missingIPv6 = missing;
        LobbyChanged?.Invoke();
    }

    private void StopRoomMapping()
    {
        if (roomLease is { } lease)
        {
            // A cancelled host can be waiting for the previous room's cleanup.
            if (lease.Started)
            {
                retiringLocalPort = lease.Local.Port;
                retiringLease = lease.StopAsync();
            }
            else lease.CancelBeforeStart();
        }
        checkingIPv6 = null;
        missingIPv6 = false;
        roomLease = null;
        advertisedRoom = null;
        mappingDetail = null;
    }
}
