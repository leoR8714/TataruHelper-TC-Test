using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Moniqi.Desktop
{
    public partial class ConsoleWindow
    {
        private static string ChairDirectory => Path.Combine(EnvironmentInstaller.DataPath, "BabyChair");
        private readonly Dictionary<string, ChairProfile> chairProfiles = new Dictionary<string, ChairProfile>();
        private readonly ChairTone chairTone = new ChairTone();
        private bool importingChair;
        private bool chairReady;
        private DateTime nextChairSearch;
        private Task chairSearch = Task.CompletedTask;
        private string autoHideEndpoint;

        private void InitializeChair()
        {
            ChairRules.IsChecked = settings.chairRules;
            ChairBeeps.IsChecked = settings.chairBeeps;
            speech.ChairChanged += PresentChair;
            speech.RuleStatus += message => ChairRuleStatus.Text = message;
            CheckActButton.IsEnabled = ChairImport.IsEnabled = AdvancedChairImport.IsEnabled = ChairStrategy.IsEnabled = false;
            ApplyChair();
            ChairVoiceCount.Text = "正在檢查本地規則…";
            Loaded += async (_, __) =>
            {
                var args = Environment.GetCommandLineArgs().Skip(1).ToArray();
                bool dieMoe = args.Length > 0 && args[0] == "--diemoe";
                if (dieMoe) ActCard.BringIntoView();
                var found = await Task.Run(() => ChairFiles.Restore(settings.chairProfileHashes, ChairDirectory,
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BabyChair")));
                if (!IsLoaded) return;
                foreach (var pair in found) if (!chairProfiles.ContainsKey(pair.Key)) chairProfiles.Add(pair.Key, pair.Value);
                bool imported = false;
                if (dieMoe && args.Length is >= 2 and <= 4)
                {
                    // A local shortcut may supply the user's own archive and a second duty export.
                    var sources = args.Skip(1).Where(p => p.Length > 3 && p[1] == ':' && (p[2] == '\\' || p[2] == '/') &&
                        File.Exists(p) && (p.EndsWith(".7z", StringComparison.OrdinalIgnoreCase) ||
                            p.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))).ToArray();
                    if (sources.Length > 0) imported = await ImportChairSources(sources, true);
                    if (!IsLoaded) return;
                    if (sources.Length != args.Length - 1)
                        SpeechReceipt.Text += " 快捷方式的部分來源已移動，請核對上方載入版本或重新選擇。";
                }
                if (!imported) ApplyChair();
                chairReady = true;
                await FindChairAsync();
                if (!IsLoaded) return;
                CheckActButton.IsEnabled = ChairImport.IsEnabled = AdvancedChairImport.IsEnabled = true;
                if (dieMoe && page == 2) ActCard.BringIntoView();
            };
        }

        private Task FindChairAsync(bool force = false)
        {
            if (!chairReady || importingChair || SelectedCallout == CalloutMode.Off && ActMeter.IsChecked != true)
                return Task.CompletedTask;
            if (!chairSearch.IsCompleted) return chairSearch;
            if (!force && DateTime.UtcNow < nextChairSearch) return Task.CompletedTask;
            nextChairSearch = DateTime.UtcNow.AddSeconds(15);
            return chairSearch = DiscoverChairAsync();
        }

        private async Task DiscoverChairAsync()
        {
            var missing = new[] { "U6a", "U7a" }.Where(g => settings.chairRules && !chairProfiles.ContainsKey(g)).ToArray();
            var pinned = settings.chairProfileHashes == null ? null : new Dictionary<string, string>(settings.chairProfileHashes);
            try
            {
                var profile = ActProfile;
                var cafe = IsCafe;
                var bound = profile.actReaderRoot;
                var (found, detected) = await Task.Run(() =>
                {
                    var roots = ActInstallation.Running();
                    var matching = roots.Where(p => PracticeActSetup.Matches(p, cafe)).ToArray();
                    string detected = matching.Length == 1 ? matching[0] : null;
                    var folder = PracticeActSetup.Matches(bound, cafe) ? bound : detected;
                    var configs = folder == null ? Array.Empty<string>() : new[] { Path.Combine(ActInstallation.DataRoot(folder, cafe), "Config") };
                    return (ChairFiles.Discover(configs, ChairDirectory, pinned, missing), detected);
                });
                if (!IsLoaded || importingChair || profile != ActProfile) return;
                if (detected != null && profile.detectedActRoot != detected && profile.actReaderState == null)
                {
                    profile.detectedActRoot = detected;
                    Save();
                }
                autoHideEndpoint = found.DieMoe?.HideOverlaysWhenNotActive == true ? found.DieMoe.Endpoint : null;
                bool changed = false;
                foreach (var pair in found.Rules)
                {
                    if (!settings.chairRules || chairProfiles.ContainsKey(pair.Key) || settings.chairProfileHashes != null &&
                        settings.chairProfileHashes.TryGetValue(pair.Key, out var digest) && digest != pair.Value.Digest) continue;
                    chairProfiles.Add(pair.Key, pair.Value);
                    speech.AddProfile(pair.Value);
                    changed = true;
                }
                if (found.DieMoe?.Endpoint is string address &&
                    (VoiceEndpoint == OverlayConnection.DefaultAddress || VoiceEndpoint == profile.detectedActAddress) &&
                    address != VoiceEndpoint && OverlayConnection.TryEndpoint(address, out _))
                {
                    profile.cactbotAddress = profile.detectedActAddress = address;
                    settings.cactbotAddress = address;
                    VoiceAddress.Text = address;
                    ConfigureCallouts();
                    Save();
                }
                if (changed)
                {
                    DescribeChair();
                    if (found.CacheUnavailable) SpeechReceipt.Text = "規則已載入，本次未能儲存離線副本。";
                }
                // ACT can be restarted from another folder or with a different port.
                // With complete profiles only read the lightweight endpoint preferences.
                if ((chairProfiles.Count == 2 || !settings.chairRules) && found.DieMoe != null)
                    nextChairSearch = DateTime.UtcNow.AddSeconds(30);
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            { SpeechReceipt.Text = "未能自動讀取所選 ACT。可手動選擇規則檔案。"; }
        }

        private void ApplyChair()
        {
            speech.SetProfiles(settings.chairRules ? new Dictionary<string, ChairProfile>(chairProfiles) : null,
                settings.actChairOptions);
            DescribeChair();
        }

        private void DescribeChair()
        {
            bool enabled = SelectedCallout != CalloutMode.Off;
            ChairStrategy.IsEnabled = chairProfiles.Count > 0;
            ChairImport.Visibility = enabled && settings.chairRules && chairProfiles.Count < 2 ? Visibility.Visible : Visibility.Collapsed;
            AdvancedChairImport.Visibility = ChairImport.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            string loaded = string.Join("　", chairProfiles.Values.OrderBy(p => p.Group).Select(p =>
                $"{(p.Group == "U6a" ? "龍詩" : "伊甸")} {p.Version}（{p.Rules.Count} 條）"));
            ChairVoiceCount.Text = !enabled ? ""
                : Id(Duty) == "top" || PracticeCallouts.IsOmega(current)
                    ? "絕歐米茄按本輪練習席位和機制播報，無需在 ACT 設定小隊。"
                : !settings.chairRules ? "基礎練習播報已開啟。"
                : loaded == "" ? IsCafe ? "咖啡 ACT 使用基礎練習播報，可按需載入寶寶椅規則。" : "未找到寶寶椅規則。請打開呆萌，或手動選擇檔案。"
                : loaded + (chairProfiles.Count == 2 ? "　按練習席位自動分配" : chairProfiles.ContainsKey("U6a") ? "　缺少伊甸規則" : "　缺少龍詩規則");
        }

        private void ChairChanged(object sender, RoutedEventArgs e)
        {
            if (!initialized) return;
            settings.chairRules = ChairRules.IsChecked == true;
            settings.chairBeeps = ChairBeeps.IsChecked == true;
            if (!settings.chairBeeps) chairTone.Dispose();
            if (ReferenceEquals(sender, ChairRules)) { ApplyChair(); _ = FindChairAsync(true); }
            Save();
        }

        private void PresentChair(ChairEngine.Frame frame)
        {
            if (frame == null) chairTone.Dispose();
            else if (settings.chairBeeps && frame.Beep > 0) chairTone.Play(frame.Beep, frame.BeepLength);
        }

        private void EditChairStrategy(object sender, RoutedEventArgs e)
        {
            var window = new ChairStrategyWindow(chairProfiles.Values, settings.actChairOptions) { Owner = this };
            if (window.ShowDialog() != true) return;
            settings.actChairOptions = window.Result;
            ApplyChair();
            SpeechReceipt.Text = Save() ? "已更新攻略選項。完整判斷請從本階段開始練習。" : "攻略已更新，但未能儲存設定。";
        }
    }
}
