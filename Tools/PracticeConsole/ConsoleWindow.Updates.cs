using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;
using Moniqi.Control.Protocol;

namespace Moniqi.Desktop
{
    public partial class ConsoleWindow
    {
        private readonly DispatcherTimer newsTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(15) };
        private readonly GitHubReleaseNews github = new GitHubReleaseNews();
        private CancellationTokenSource newsRequest;
        private UpdateInspection inspection;
        private UpdateInbox inbox;
        private UpdateMessage news;
        private readonly string bundledNotes;
        private DateTime checkedAt;
        private string newsError;
        private bool officialSource;
        private bool automaticDialog;
        private bool newsStopped;

        private bool InPractice => current != null && (current.busy || current.practiceJob?.restorationPending == true ||
            RoomDisplay.InRoom(current) || (current.state != "offline" && current.state != "compatibility"));
        private bool InMessageCenter => NewsOverlay.Visibility == Visibility.Visible;
        private bool CheckingNews => newsRequest != null;

        private async Task StartNews(bool inspectEnvironment)
        {
            newsTimer.Tick += async (s, e) => await CheckForNews(false);
            newsTimer.Start();
            await CheckForNews(inspectEnvironment, resumeSoilUpdate: inspectEnvironment);
        }

        private void StopNews()
        {
            newsStopped = true;
            newsTimer.Stop();
            CancelNewsCheck();
            github.Dispose();
        }

        private void CancelNewsCheck()
        {
            var request = newsRequest;
            newsRequest = null;
            request?.Cancel();
        }

        private void ClearNewsOffer()
        {
            inspection = null;
            news = null;
            newsError = null;
            checkedAt = default;
            NewsUnread.Visibility = NewsBadge.Visibility = Visibility.Collapsed;
        }

        private void NewsSourceChanged(object sender, TextChangedEventArgs e)
        {
            if (!initialized || !IsLoaded) return;
            CancelNewsCheck();
            ClearNewsOffer();
            inbox = null;
            if (!installing) InstallStatus.Text = "";
        }

        private async Task RecheckAfterLogin()
        {
            ReadInstalledBuild();
            if (newsTimer.IsEnabled && IsLoaded) await CheckForNews(false);
        }

        private async Task<GitHubReleaseNews.Publication> ReadPublication(CancellationToken token)
        {
            try { return await github.Read(token).ConfigureAwait(false); }
            catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException ||
                ex is ArgumentException || ex is InvalidOperationException || ex is IOException ||
                ex is FormatException || ex is OverflowException)
            {
                // A slow or unavailable notes API must not suppress an otherwise usable update.
                return null;
            }
        }

        private Task CheckForNews(bool inspectEnvironment, bool resumeSoilUpdate = false)
        {
            // This TC console does not run the CN framework update check that reports MQ-U101.
            return Task.CompletedTask;
        }

        private void UpdateNewsAvailability()
        {
            if (newsStopped) return;
            var due = news?.Due(DateTime.UtcNow.Ticks) == true;
            NewsBadge.Visibility = news != null ? Visibility.Visible : Visibility.Collapsed;
            NewsBadgeLabel.Text = inspection?.Offer == null ? "新版本" : "有更新";
            NewsUnread.Visibility = due ? Visibility.Visible : Visibility.Collapsed;
            if (InMessageCenter)
            {
                if (automaticDialog && InPractice) HideNews();
                else SetNewsActions();
                return;
            }
            if (!due || installing || CheckingNews || InPractice || !IsActive || ErrorOverlay.IsVisible || WindowState == WindowState.Minimized ||
                Keyboard.FocusedElement is TextBox || DateTime.UtcNow < retryPopupAfter) return;
            // Do not contend for the same alert on every game status tick.
            retryPopupAfter = DateTime.UtcNow.AddSeconds(10);
            if (inbox.Acknowledge(news, true, DateTime.UtcNow.Ticks)) ShowNews(true);
        }

        private DateTime retryPopupAfter;

        private void MarkNewsRead(long remindAt = 0)
        {
            if (news != null && (news.Due(DateTime.UtcNow.Ticks) || remindAt != 0))
                inbox.Acknowledge(news, false, DateTime.UtcNow.Ticks, remindAt);
        }

        private async void OpenNews(object sender, RoutedEventArgs e)
        {
            MarkNewsRead();
            ShowNews(false);
            if (DateTime.Now - checkedAt >= TimeSpan.FromMinutes(5) || newsError != null) await CheckForNews(false);
        }

        private void ShowNews(bool automatic)
        {
            automaticDialog = automatic;
            NewsOverlay.Visibility = Visibility.Visible;
            NewsUnread.Visibility = Visibility.Collapsed;
            NewsArchive.IsExpanded = false;
            NewsScroll.ScrollToTop();
            RenderNews();
            CloseNewsButton.Focus();
        }

        private void HideNews()
        {
            NewsOverlay.Visibility = Visibility.Collapsed;
            automaticDialog = false;
            NewsButton.Focus();
        }

        private void NewsKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            HideNews();
        }

        private void CloseNews(object sender, RoutedEventArgs e) => HideNews();
        private async void RefreshNews(object sender, RoutedEventArgs e) => await CheckForNews(true);

        private void SnoozeNews(object sender, RoutedEventArgs e)
        {
            MarkNewsRead(DateTime.UtcNow.AddDays(1).Ticks);
            HideNews();
        }

        private void OpenReleaseNotes(object sender, RoutedEventArgs e)
        {
            var pageUrl = GitHubReleaseNews.ReleasePage(sender is Hyperlink link ? link.Tag as string : NewsReleaseButton.Tag as string);
            if (!officialSource || pageUrl == null) return;
            try { using (Process.Start(new ProcessStartInfo(pageUrl) { UseShellExecute = true })) { } }
            catch (Exception) { NewsActivity.Text = "無法打開瀏覽器，請在 GitHub 倉庫的 Releases 頁面檢視。"; }
        }

        private void ShowFullDownload(FullDownloadRequiredException exception)
        {
            inspection = UpdateInspection.Download(exception.Release);
            officialSource = GitHubReleaseNews.IsOfficial(UpdateSource.Text, ReleaseInfo.Read());
            newsError = null;
            news = UpdateMessage.From(inspection, null, typeof(ConsoleWindow).Assembly.GetName().Version.ToString(), installedPluginVersion);
            InstallStatus.Text = inspection.Status;
            ShowNews(false);
        }

        private void DownloadLatestWindows()
        {
            // Only this built-in publisher URL can be opened. Never trust a link in feed text or history.
            try { using (Process.Start(new ProcessStartInfo(GitHubReleaseNews.LatestWindows) { UseShellExecute = true })) { } }
            catch (Exception) { NewsDetail.Text = "無法打開瀏覽器，請手動存取 " + GitHubReleaseNews.LatestWindows; }
        }

        private void RenderNews()
        {
            var desktopVersion = typeof(ConsoleWindow).Assembly.GetName().Version.ToString();
            var offered = inspection?.Offer != null;
            NewsVersions.Text = "控制臺 v" + UpdateInspection.Display(desktopVersion) + "    ·    " + ChannelName(SelectedChannel) + "外掛 " +
                (installedPluginVersion == null ? "未安裝" : "v" + UpdateInspection.Display(installedPluginVersion));
            NewsTitle.Text = news != null ? "塔塔露幫手 v" + UpdateInspection.Display(news.Version)
                : CheckingNews ? "正在檢查版本…" : newsError != null ? "暫時無法檢查更新"
                : inspection?.NeedsSetup == true ? "檢查練習環境" : "暫無新版本";
            NewsDetail.Text = inspection?.ManualDownload != null ? inspection.Status
                : newsError != null ? (news == null ? newsError : "GitHub 已發布新版本。" + newsError) : offered
                ? (inspection.Console && inspection.Plugin ? "控制臺和外掛都可以更新。" :
                    inspection.Console ? "有新版控制臺可用。" : "有新版練習外掛可用。")
                : inspection?.NeedsSetup == true ? inspection.Status
                : news != null ? "GitHub 已發布新版本，當前遊戲版本的安裝包尚未同步。稍後會自動再檢查。"
                : CheckingNews ? "正在核對適配當前遊戲版本的安裝包。"
                : "保持控制臺打開，有新版本時會在這裡提醒你。";
            // Installed notes are display-only. They must never create an offer, a badge or a reminder.
            var notesVersion = news?.Version ?? desktopVersion;
            var notes = news == null ? bundledNotes : news.Notes;
            NewsNotesTitle.Text = (news == null ? "當前控制臺 " : "") + "v" + UpdateInspection.Display(notesVersion) + " 更新筆記";
            NewsNotes.Text = string.IsNullOrWhiteSpace(notes) ? "" :
                string.Join("\n", notes.Split('\n').Select(line => "•  " + line));
            NewsNotesTitle.Visibility = NewsNotes.Visibility = string.IsNullOrWhiteSpace(notes) ? Visibility.Collapsed : Visibility.Visible;
            var tag = news == null && !string.IsNullOrWhiteSpace(notes) ? "v" + desktopVersion : news?.Tag;
            NewsReleaseButton.Tag = tag;
            NewsReleaseButton.Visibility = officialSource && GitHubReleaseNews.ReleasePage(tag) != null
                ? Visibility.Visible : Visibility.Collapsed;
            NewsActivity.Text = (officialSource ? "GitHub 正式版" : "自定義更新源") +
                (CheckingNews ? "   ·   正在檢查…" : checkedAt == default ? "" : "   ·   " + checkedAt.ToString("MM-dd HH:mm") + " 檢查") +
                "   ·   每 15 分鐘自動檢查";
            NewsRows.Children.Clear();
            if (inbox != null)
            {
                foreach (var item in inbox.History.Where(m => m.Version != notesVersion || (news == null && string.IsNullOrWhiteSpace(notes))))
                {
                    var row = new TextBlock
                    {
                        Margin = new Thickness(0, 6, 6, 4), TextWrapping = TextWrapping.Wrap, LineHeight = 20
                    };
                    row.SetResourceReference(ForegroundProperty, "InkSecondary");
                    row.Inlines.Add(new DateTime(item.FirstSeen, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd") + "     ");
                    var title = "塔塔露幫手 v" + UpdateInspection.Display(item.Version);
                    if (officialSource && GitHubReleaseNews.ReleasePage(item.Tag) != null)
                    {
                        var link = new Hyperlink(new Run(title + " ↗")) { Tag = item.Tag };
                        link.SetResourceReference(ForegroundProperty, "Gold");
                        link.Click += OpenReleaseNotes;
                        row.Inlines.Add(link);
                    }
                    else row.Inlines.Add(title);
                    if (!string.IsNullOrWhiteSpace(item.Notes)) row.Inlines.Add("\n" + item.Notes);
                    NewsRows.Children.Add(row);
                }
            }
            NewsArchive.Visibility = NewsRows.Children.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            SetNewsActions();
        }

        private void SetNewsActions()
        {
            bool canInstall = inspection?.Offer != null;
            bool manual = inspection?.ManualDownload != null;
            RefreshNewsButton.IsEnabled = !CheckingNews && !installing;
            NewsAction.Content = manual ? "下載最新版 ↗" : canInstall ? "立即更新" : inspection?.NeedsSetup == true ? "前往設定" : "知道了";
            NewsAction.ToolTip = manual ? GitHubReleaseNews.LatestWindows : null;
            NewsAction.IsEnabled = !installing && !CheckingNews && (!canInstall || !InPractice);
            SnoozeNewsButton.Visibility = news == null ? Visibility.Collapsed : Visibility.Visible;
            SnoozeNewsButton.IsEnabled = !CheckingNews;
            NewsHint.Text = installing ? "正在處理練習元件" : manual ? "從 GitHub 下載完整包" : !canInstall ? "" : InPractice ? "退出練習和房間後可更新"
                : inspection.Console && inspection.Plugin ? "控制臺將重啟，請另行重啟練習客戶端"
                : inspection.Console ? "更新後將重啟控制臺" : "更新後請重啟練習客戶端";
        }

        private async void NewsActionClicked(object sender, RoutedEventArgs e)
        {
            if (installing || CheckingNews) return;
            if (inspection?.ManualDownload != null) { DownloadLatestWindows(); return; }
            var expected = inspection?.Offer;
            if (expected != null && InPractice) return;
            HideNews();
            if (expected == null && inspection?.NeedsSetup != true) return;
            SelectPage(2);
            PageScroll.ScrollToTop();
            if (expected != null) await RunInstallation(expected);
            else GamePath.Focus();
        }
    }
}
