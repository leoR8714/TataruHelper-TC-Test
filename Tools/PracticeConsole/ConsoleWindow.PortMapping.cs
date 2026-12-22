using System.Globalization;
using System.Linq;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using Moniqi.Control.Protocol;

namespace Moniqi.Desktop
{
    public partial class ConsoleWindow
    {
        private string MappingMode => (RoomNetwork.SelectedItem as ComboBoxItem)?.Tag as string;
        private bool SupportsMapping => current?.capabilities?.Contains(ControlContract.RoomPortMappingFeature) == true;
        private bool SupportsRoomIPv6 => current?.capabilities?.Contains(ControlContract.RoomIPv6Feature) == true;
        private bool SupportsRoomRelay => current?.capabilities?.Contains(ControlContract.RoomRelayFeature) == true;
        private const string UpdateRoomsHint = "請更新外掛並重啟遊戲以使用 6 位邀請碼，或在進階選項中直連建房。";

        private void RenderRoomNetwork(RoomSnapshot room, bool idle)
        {
            RoomMappingStatus.Text = room?.mappingDetail ?? "";
            RoomMappingStatus.Visibility = RoomMappingStatus.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (!idle) return;
            RoomNetwork.IsEnabled = SupportsMapping || SupportsRoomIPv6;
            RoomUpnpMode.IsEnabled = RoomManualMode.IsEnabled = SupportsMapping;
            RoomIPv6Mode.IsEnabled = SupportsRoomIPv6;
            if (MappingMode == "ipv6" ? !SupportsRoomIPv6 : MappingMode != null && !SupportsMapping)
                RoomNetwork.SelectedIndex = 0;
            UpdateRoomNetworkHint();
        }

        private void RoomNetworkChanged(object sender, RoutedEventArgs e)
        {
            if (CreateDirectRoom == null) return;
            if (sender == RoomNetwork && MappingMode == "ipv6" && SupportsRoomIPv6) DetectRoomIPv6();
            UpdateRoomNetworkHint();
        }

        private void RefreshRoomIPv6Clicked(object sender, RoutedEventArgs e) => DetectRoomIPv6();

        private void DetectRoomIPv6()
        {
            var previous = RoomIPv6Address.SelectedItem as string;
            var addresses = RoomIPv6.LocalAddresses().Select(a => a.ToString()).ToArray();
            RoomIPv6Address.ItemsSource = addresses;
            RoomIPv6Address.SelectedItem = addresses.Contains(previous) ? previous : addresses.FirstOrDefault();
            UpdateRoomNetworkHint();
        }

        private void UpdateRoomNetworkHint()
        {
            var mode = MappingMode;
            var automatic = mode == RoomPortMapping.Upnp;
            var ipv6 = mode == "ipv6";
            RoomIPv4Fields.Visibility = ipv6 ? Visibility.Collapsed : Visibility.Visible;
            RoomIPv6Fields.Visibility = RefreshRoomIPv6.Visibility = ipv6 ? Visibility.Visible : Visibility.Collapsed;
            PublicRoomFields.Visibility = mode == null || ipv6 ? Visibility.Collapsed : Visibility.Visible;
            RoomWanAutomatic.Visibility = automatic ? Visibility.Visible : Visibility.Collapsed;
            RoomWanAddress.Visibility = automatic ? Visibility.Collapsed : Visibility.Visible;
            CreateDirectRoom.Content = automatic ? "對映並建立直連房間" : "建立直連房間";
            if (mode == null)
            {
                RoomNetworkHint.Text = "填寫隊友能存取的本機 IPv4。異地可用公網對映、IPv6 直連或虛擬區域網。" +
                    ((!SupportsMapping || !SupportsRoomIPv6) && SupportsRoomAlias ? " 若部分選項不可用，請更新並重新載入練習外掛。" : "");
                return;
            }
            if (ipv6)
            {
                RoomNetworkHint.Text = !IPAddress.TryParse(RoomIPv6Address.SelectedItem as string, out var ip)
                    ? "未檢測到可用的本機 IPv6 地址。請確認寬頻及網路卡已啟用 IPv6，再重新檢測，或改用 IPv4 聯機。"
                    : (RoomIPv6.UniqueLocal(ip) ? "這是本地 IPv6 地址，僅限互通的區域網或虛擬網路。"
                        : "雙方需有可用的公網 IPv6。無需埠對映。") +
                      $"\n請在路由器和電腦允許 TCP {RoomPort.Text.Trim()} 入站。直連未加密，邀請碼只私發給可信隊友。";
                return;
            }
            var outer = string.IsNullOrWhiteSpace(RoomWanPort.Text) ? RoomPort.Text.Trim() : RoomWanPort.Text.Trim();
            var rule = $"TCP {outer} → {RoomAddress.Text.Trim()}:{RoomPort.Text.Trim()}";
            RoomNetworkHint.Text = (automatic
                ? $"需在路由器開啟 UPnP。建房時申請臨時對映，解散時嘗試移除。\n{rule}"
                : $"請先在路由器設定埠轉發，解散後自行關閉。\n{rule}") +
                "\n公網埠留空時與本機相同。直連未加密，邀請碼只私發給可信隊友。";
        }

        private static bool ValidPort(string text, out int port) =>
            int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out port) && port > 0 && port <= 65535;

        private bool TryReadHostOptions(out RoomOptions options)
        {
            options = null;
            if (!ValidPort(RoomPort.Text, out var port)) { Notice.Text = "本機 TCP 埠範圍為 1–65535。"; return false; }
            options = new RoomOptions { address = RoomAddress.Text.Trim(), port = port };
            var mode = MappingMode;
            if (mode == "ipv6")
            {
                if (!SupportsRoomIPv6) { Notice.Text = "請先更新並重新載入支援 IPv6 直連的練習外掛。"; return false; }
                if (!RoomIPv6.TryParse(RoomIPv6Address.SelectedItem as string, out var ip))
                {
                    Notice.Text = "請重新檢測並選擇本機 IPv6 地址，或改用 IPv4 聯機。";
                    return false;
                }
                options.address = ip.ToString();
                return true;
            }
            if (options.address.Contains(":")) { Notice.Text = "使用 IPv6 地址時，請選擇「IPv6 直連」。"; return false; }
            if (mode == null) return true;
            if (!SupportsMapping) { Notice.Text = "請先更新並重新載入支援公網對映的練習外掛。"; return false; }
            var outer = port;
            if (!string.IsNullOrWhiteSpace(RoomWanPort.Text) && !ValidPort(RoomWanPort.Text, out outer))
            {
                Notice.Text = "公網埠範圍為 1–65535，留空時與本機埠相同。";
                return false;
            }
            if (mode == RoomPortMapping.Manual && string.IsNullOrWhiteSpace(RoomWanAddress.Text))
            {
                Notice.Text = "請填寫路由器的公網 IPv4 地址。";
                return false;
            }
            options.portMapping = new RoomPortMapping { mode = mode, publicPort = outer,
                publicAddress = mode == RoomPortMapping.Manual ? RoomWanAddress.Text.Trim() : null };
            return true;
        }
    }
}
