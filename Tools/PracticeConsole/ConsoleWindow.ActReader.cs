using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using Moniqi.Control.Protocol;

namespace Moniqi.Desktop
{
    public partial class ConsoleWindow
    {
        private string actReaderNote;
        private DateTime nextReaderCheck;
        private bool checkingReader, missingActRoot;
        private readonly Func<string, string[]> findActRoots = remembered => ActInstallation.Find(remembered, false);
        private readonly Func<bool> readerInUse = () => ActInstallation.Busy(false);
        private readonly Func<string, string[]> findCafeRoots = remembered => ActInstallation.Find(remembered, true);
        private readonly Func<bool> cafeInUse = () => ActInstallation.Busy(true);
        private bool ReaderEnabled => ActProfile.actReaderState is "enable" or "ready";
        private bool OfferActReader => PracticeActSetup.For(IsCafe) != null && !ReaderEnabled && ActProfile.actReaderState != "remove";

        private void ShowActReaderStatus(RuntimeSnapshot snapshot)
        {
            speech.PracticeLink = ReaderEnabled ? actLink : null;
            bool pendingUpdate = ActProfile.actReaderState == "ready" && PracticeActSetup.For(IsCafe) is { } bundled &&
                ActProfile.actReaderHash != bundled;
            CheckActButton.Content = OfferActReader ? (IsCafe ? "接入咖啡並測試" : "接入呆萌並測試") :
                pendingUpdate || actLink.NeedsPartyReader ? "檢查插件更新" : "測試聯動";
            bool removing = ActProfile.actReaderState == "remove";
            RemoveActReader.Visibility = ReaderEnabled || removing ? Visibility.Visible : Visibility.Collapsed;
            RemoveActReader.Content = missingActRoot ? "忘記原位置" :
                removing ? "取消移除" : ActProfile.actReaderHash == null ? "取消接入" : "移除練習插件";
            RemoveActReader.IsEnabled = !checkingReader;
            ActNativeStatus.ToolTip = ActProfile.actReaderRoot;
            ActNativeStatus.Text = pendingUpdate ? actReaderNote ?? ReaderUpdateHint(ActName) :
                ReaderEnabled && actLink.Connected ? actLink.Describe(snapshot) :
                actReaderNote ?? (OfferActReader ? "首次接入會自動添加練習插件，可在高級設定中移除。原有懸浮窗和觸發器設定保留。" :
                removing ? "等待" + ActName + " 退出後移除練習插件。" :
                ReaderEnabled ? "等待" + ActName + " 連線。" : "");
        }

        private static string ReaderUpdateHint(string name) =>
            $"舊版練習插件可能在倒計時後提示未設定小隊。保持幫手開啟，退出{name}，等插件就緒後再啟動。";

        private void ForgetActReader(object sender, RoutedEventArgs e)
        {
            if (checkingReader) return;
            var previous = ActProfile.actReaderState;
            var root = ActProfile.actReaderRoot;
            var digest = ActProfile.actReaderHash;
            ActProfile.actReaderState = missingActRoot ? null : previous == "remove" ? "ready" : digest == null ? null : "remove";
            if (ActProfile.actReaderState == null) ActProfile.actReaderRoot = ActProfile.actReaderHash = null;
            if (!Save())
            {
                ActProfile.actReaderState = previous;
                ActProfile.actReaderRoot = root;
                ActProfile.actReaderHash = digest;
                actReaderNote = "無法儲存更改，保留原接入選擇。";
            }
            else
            {
                actReaderNote = null;
                missingActRoot = false;
                actLink.Disconnect();
                CheckActReader(true);
            }
            ObserveAct(client.View.State == "connected" ? current : null);
        }

        private async void CheckActReader(bool force = false)
        {
            if (checkingReader || !IsLoaded || !force && DateTime.UtcNow < nextReaderCheck) return;
            var profile = ActProfile;
            var cafe = IsCafe;
            var provider = ActName;
            var find = cafe ? findCafeRoots : findActRoots;
            var busy = cafe ? cafeInUse : readerInUse;
            var state = profile.actReaderState;
            bool remove = state == "remove";
            if (!remove && (PracticeActSetup.For(cafe) == null || !ReaderEnabled ||
                state == "ready" && actLink.Connected && !actLink.NeedsPartyReader && ActProfile.actReaderHash == PracticeActSetup.For(cafe) && !force)) return;
            checkingReader = true;
            CalloutChoice.IsEnabled = false;
            RemoveActReader.IsEnabled = false;
            var root = profile.actReaderRoot;
            var digest = profile.actReaderHash;
            nextReaderCheck = DateTime.UtcNow.AddSeconds(2);
            try
            {
                if (string.IsNullOrEmpty(root) && !remove && digest == null)
                {
                    var remembered = profile.detectedActRoot;
                    var targets = await Task.Run(() => find(remembered));
                    if (!IsLoaded || profile != ActProfile) return;
                    if (targets.Length != 1)
                    {
                        actReaderNote = targets.Length == 0 ? "請打開" + provider + "，幫手會自動識別。" :
                            "發現多份" + provider + "，暫不更改。只保留要接入的那一份執行即可。";
                        return;
                    }
                    profile.actReaderRoot = root = targets[0];
                    if (!Save())
                    {
                        profile.actReaderRoot = null;
                        actReaderNote = "無法儲存 ACT 位置，未修改設定。";
                        return;
                    }
                }
                missingActRoot = !await Task.Run(() => PracticeActSetup.Matches(root, cafe));
                if (!IsLoaded || profile != ActProfile) return;
                if (missingActRoot)
                {
                    actReaderNote = "找不到原 ACT 目錄。更換位置後，可在高級設定中忘記原位置並重新接入。";
                    nextReaderCheck = DateTime.UtcNow.AddSeconds(15);
                    return;
                }
                if (state == "ready" && digest == PracticeActSetup.For(cafe) &&
                    await Task.Run(() => PracticeActSetup.Registered(root, digest)))
                {
                    actReaderNote = await Task.Run(busy)
                        ? "已登記，等待" + provider + " 載入練習插件。"
                        : "練習插件已就緒，等待打開" + provider + "。";
                    nextReaderCheck = DateTime.UtcNow.AddSeconds(15);
                    return;
                }
                if (await Task.Run(busy))
                {
                    actReaderNote = remove ? provider + " 正常退出後自動移除練習插件。" :
                        state == "ready" && digest != PracticeActSetup.For(cafe)
                            ? ReaderUpdateHint(provider)
                            : "已識別" + provider + "。保持幫手開啟，所選 ACT 正常退出後自動設定，下次啟動生效。";
                    return;
                }
                if (!IsLoaded || profile != ActProfile) return;
                var hash = await Task.Run(() => PracticeActSetup.Apply(root, remove, digest, busy));
                profile.actReaderHash = hash;
                profile.actReaderState = remove ? null : "ready";
                if (remove) profile.actReaderRoot = null;
                else profile.detectedActRoot = root;
                actReaderNote = remove ? null : "練習插件已就緒，等待打開" + provider + "。";
                nextReaderCheck = DateTime.UtcNow.AddSeconds(15);
                if (!Save()) actReaderNote = "ACT 設定已更新，幫手未能儲存狀態。";
            }
            catch (InvalidDataException ex)
            {
                actReaderNote = ex.Message;
                nextReaderCheck = DateTime.UtcNow.AddMinutes(1);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                actReaderNote = "暫時無法更新所選 ACT 的練習插件。幫手會重試，請檢查目錄是否可寫。";
                nextReaderCheck = DateTime.UtcNow.AddSeconds(15);
            }
            finally
            {
                checkingReader = false;
                CalloutChoice.IsEnabled = true;
                if (profile != ActProfile) { actReaderNote = null; missingActRoot = false; nextReaderCheck = default; }
                if (IsLoaded) ShowActReaderStatus(current);
            }
        }
    }
}
