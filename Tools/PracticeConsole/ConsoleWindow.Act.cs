using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;

namespace Moniqi.Desktop
{
    public partial class ConsoleWindow
    {
        private PracticePanel practicePanel;
        private bool panelDismissed, panelWasPreview;

        private void PresentPanels(ActOverlays.PanelFrame frame)
        {
            bool hasClock = frame.Timeline != null, hasMeter = frame.Meter != null;
            var plugin = !ReaderEnabled || overlays.DesktopOnly ? null : actLink.Drawing(current, overlays.PreviewActive);
            var parts = new List<string>();
            if (plugin?.timeline == true && ActTimeline.IsChecked == true) parts.Add("時間軸 · ACT 練習插件");
            if (plugin?.meterStatus != null && plugin.style == settings.actStyle && ActMeter.IsChecked == true)
            {
                parts.Add(ActName + " · " + plugin.style + " · " + (plugin.meterStatus switch
                {
                    "streaming" => "臨時視窗已接收資料", "existing" => "原視窗已接收資料",
                    "delivered" => "已向原視窗傳送資料", "loading" => "等待皮膚連線",
                    "disabled" => "ACT 中已關閉練習視窗", "timeout" => "皮膚未連線，請檢查頁面或網路",
                    "combat" => "正式戰鬥中已暫停練習顯示", "waiting" => "等待第一筆結算",
                    "unavailable" => "未載入 OverlayPlugin", "source" => "本地皮膚或資料服務不可用",
                    _ => "視窗未能打開，請檢查 OverlayPlugin"
                }));
            }
            if (!hasClock && !hasMeter)
            {
                panelDismissed = false;
                practicePanel?.Hide();
                var style = ActMeter.IsChecked != true ? "時間軸" : MeterPresets.Contains(settings.actStyle) ? settings.actStyle : "自定義 DPS";
                PanelStatus.Text = parts.Count > 0 ? string.Join("　", parts) : ActMeter.IsChecked == true || ActTimeline.IsChecked == true
                    ? overlays.DesktopOnly ? "開練時由幫手顯示懸浮窗。" : ActName + " · " + style + " · 開練後同步。" : "";
                return;
            }
            if (panelWasPreview != frame.Preview) panelDismissed = false;
            panelWasPreview = frame.Preview;
            if (hasClock) parts.Add("時間軸 · " + (frame.ActTimeline ? "ACT" : "幫手"));
            if (hasMeter) parts.Add("DPS · " + (frame.LocalMeter ? "幫手" : frame.ActMeter ? ActName + " 獨立視窗" : "等待" + ActName + " 視窗"));
            if ((!hasClock || frame.ActTimeline) && (!hasMeter || !frame.LocalMeter || frame.ActMeter)) practicePanel?.Hide();
            else if (panelDismissed) parts.Add("幫手視窗已隱藏");
            else
            {
                if (practicePanel == null)
                {
                    practicePanel = new PracticePanel(settings);
                    practicePanel.Dismiss += () => { panelDismissed = true; practicePanel.Hide(); };
                    practicePanel.Closed += (_, __) => { panelDismissed = true; practicePanel = null; };
                }
                practicePanel.Present(frame);
            }
            PanelStatus.Text = (frame.Preview ? "預覽　" : "") + string.Join("　", parts);
        }

        private CalloutMode SelectedCallout
        {
            get
            {
                if (LocalCallouts.IsChecked == true) return CalloutMode.Local;
                if (CalloutsEnabled.IsChecked == true) return IsCafe ? CalloutMode.Cafe : CalloutMode.DieMoe;
                if (settings.actCalloutMode == "triggernometry") return CalloutMode.Triggernometry;
                return CalloutMode.Off;
            }
        }

        private void ConfigureCallouts()
        {
            var mode = SelectedCallout;
            requestRaidboss = SpeakLive.IsChecked == true || mode != CalloutMode.Off;
            ShowActReaderStatus(current);
            DescribeChair();
            TestSpeechButton.IsEnabled = mode != CalloutMode.Off;
            TriggerOptions.Visibility = mode != CalloutMode.Off ? Visibility.Visible : Visibility.Collapsed;
            CalloutHint.Text = mode == CalloutMode.Local ? "由 Windows 中文桌面語音播報，不經過 ACT。" :
                mode == CalloutMode.Triggernometry ? "由 Triggernometry 本機端點播報。" :
                mode == CalloutMode.Off ? "" :
                "由" + ActName + " 目前的 TTS 引擎播報。切換 ACT 會同時切換 DPS 和語音。";
            speech.Configure(mode, VoiceEndpoint, settings.actTriggerPort > 0 ? settings.actTriggerPort : ActSpeech.DefaultPort);
        }

        private async void CheckAct(object sender, RoutedEventArgs e)
        {
            CheckActButton.IsEnabled = false;
            try
            {
                if (OfferActReader)
                {
                    ActProfile.actReaderState = "enable";
                    actReaderNote = null;
                    if (!Save())
                    {
                        ActProfile.actReaderState = null;
                        actReaderNote = "無法儲存接入選擇，未修改 ACT。";
                    }
                    else CheckActReader(true);
                }
                else if (ReaderEnabled && (actLink.NeedsPartyReader || ActProfile.actReaderHash != PracticeActSetup.For(IsCafe)))
                {
                    CheckActReader(true);
                    return;
                }
                else if (ReaderEnabled && !actLink.Connected) CheckActReader(true);
                var selectedProfile = ActProfile;
                await FindChairAsync(true);
                if (!IsLoaded || selectedProfile != ActProfile) return;
                panelDismissed = false;
                if (ActOverlays.InPull(current))
                {
                    SpeechReceipt.Text = "練習中已重新整理檢測，保留本輪播報和即時資料。";
                    return;
                }
                overlays.CheckPanels();
                ObserveAct(client.View.State == "connected" ? current : null);
                var route = SelectedCallout;
                if (route == CalloutMode.Off) return;
                if (!settings.chairRules || Id(Duty) == "top" || PracticeCallouts.IsOmega(current))
                {
                    await speech.Test();
                    return;
                }
                var group = Id(Duty) switch { "fru" => "U7a", "dragonsong" => "U6a", _ => PracticeCallouts.Group(current) };
                var profile = group == null ? chairProfiles.Values.OrderBy(p => p.Group).FirstOrDefault() :
                    chairProfiles.TryGetValue(group, out var chosen) ? chosen : null;
                if (profile == null)
                {
                    var dutyName = group == "U6a" ? "龍詩" : group == "U7a" ? "伊甸" : "寶寶椅";
                    await speech.Test();
                    if (IsLoaded && !ActOverlays.InPull(current) && route == SelectedCallout)
                        SpeechReceipt.Text += $"　未載入{dutyName}規則，本次僅測試基礎語音。";
                    return;
                }
                var strategy = settings.actChairOptions;
                var frame = await Task.Run(() => ChairRuleSample.Evaluate(profile, strategy));
                if (!IsLoaded || ActOverlays.InPull(current) || route != SelectedCallout || !settings.chairRules ||
                    !chairProfiles.TryGetValue(profile.Group, out var selected) || selected != profile) return;
                if (frame.Speech.Length == 0) { SpeechReceipt.Text = "測試事件未生成語音，請檢查寶寶椅規則和攻略設定。"; return; }
                await speech.TestRule(frame.Speech[0]);
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            { SpeechReceipt.Text = "聯動測試未完成，請檢查已載入的副本和語音設定。"; }
            finally { CheckActButton.IsEnabled = true; }
        }

        private async void TestSpeech(object sender, RoutedEventArgs e)
        {
            TestSpeechButton.IsEnabled = false;
            try { await speech.Test(); }
            finally { TestSpeechButton.IsEnabled = true; }
        }

        private async void ImportChairVoices(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog { Title = "選擇呆萌 ACT 壓縮包、ACT 主程式或寶寶椅原版 XML（僅讀取）", Multiselect = true,
                Filter = "支援的檔案|*.7z;*.xml;Advanced Combat Tracker.exe;點我啟動ACT.exe;RainbowMage.OverlayPlugin.config.json|呆萌 ACT 壓縮包|*.7z|寶寶椅原版 XML|*.xml|ACT 主程式（只定位目錄）|*.exe" };
            if (dialog.ShowDialog(this) != true) return;
            await ImportChairSources(dialog.FileNames);
        }

        private async Task<bool> ImportChairSources(string[] files, bool shortcut = false)
        {
            if (importingChair) return false;
            importingChair = true;
            ChairImport.IsEnabled = AdvancedChairImport.IsEnabled = false;
            SpeechReceipt.Text = "正在只讀檢查寶寶椅原版和 ACT 語音設定…";
            try
            {
                var imported = await Task.Run(() => ChairFiles.Import(files, ChairDirectory));
                if (!IsLoaded) return false;
                if (!shortcut && !IsCafe && ActProfile.actReaderState == null)
                {
                    var selected = files.Where(ActInstallation.IsActExecutable).Select(Path.GetDirectoryName)
                        .Distinct(StringComparer.OrdinalIgnoreCase).Where(PracticeActSetup.IsDieMoe).ToArray();
                    if (selected.Length == 1) { settings.detectedActRoot = selected[0]; Save(); }
                }
                if (imported.Rules.Count == 0)
                {
                    SpeechReceipt.Text = "沒有匹配的 U6a 或 U7a 原版檔案，未更改設定。請檢查匯出版本。";
                    return false;
                }
                bool sameSource = settings.chairProfileHashes != null && imported.Rules.Values.All(p =>
                    settings.chairProfileHashes.TryGetValue(p.Group, out var digest) && digest == p.Digest);
                settings.chairProfileHashes ??= new Dictionary<string, string>();
                foreach (var entry in imported.Rules)
                {
                    chairProfiles[entry.Key] = entry.Value;
                    settings.chairProfileHashes[entry.Key] = entry.Value.Digest;
                }
                ChairRules.IsChecked = settings.chairRules = true;
                if (!IsCafe && imported.DieMoe?.Endpoint is string address && OverlayConnection.TryEndpoint(address, out _))
                {
                    settings.cactbotAddress = settings.detectedActAddress = address;
                    VoiceAddress.Text = address;
                }
                LocalCallouts.IsChecked = false;
                CalloutsEnabled.IsChecked = true;
                ConfigureCallouts();
                ApplyChair();
                var result = "已只讀載入 " + string.Join("、", imported.Rules.Values.Select(p => p.Group + " " + p.Version)) + "。";
                if (!chairProfiles.ContainsKey("U6a")) result += "龍詩需另選 U6a XML。";
                if (!chairProfiles.ContainsKey("U7a")) result += "伊甸需另選 U7a XML。";
                SpeechReceipt.Text = Save() ? result : result + "設定儲存失敗。";
                return true;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException &&
                (ex.HResult == unchecked((int)0x800700E1) || ex.HResult == unchecked((int)0x800700E2)))
            {
                SpeechReceipt.Text = "系統阻止了檔案讀取。請保留安全防護，改選可讀取的原版 XML，無需啟動安裝程式。";
                return false;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                SpeechReceipt.Text = "讀取失敗。請選擇完整、未加密的呆萌包或對應 XML，每個副本只選一個版本。";
                return false;
            }
            finally { importingChair = false; ChairImport.IsEnabled = AdvancedChairImport.IsEnabled = true; }
        }

        private void ResetChairVoices(object sender, RoutedEventArgs e)
        {
            speech.ChairVoices = settings.actChairVoices = null;
            ChairRules.IsChecked = settings.chairRules = false;
            ApplyChair();
            SpeechReceipt.Text = Save() ? "已恢復預設練習播報。" : "已恢復預設練習播報，但未能儲存設定。";
        }
    }
}
