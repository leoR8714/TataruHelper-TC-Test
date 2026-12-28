using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Moniqi.Control.Protocol;

namespace Moniqi.Desktop
{
    internal enum CalloutMode { Off, Raidboss, DieMoe, Triggernometry, Local, Cafe }

    internal sealed class ActSpeech
    {
        internal const int DefaultPort = 51423;
        internal const string Profile = "Moniqi-Practice.xml";
        private static readonly HttpClient Local = new HttpClient(new HttpClientHandler
        {
            UseProxy = false, AllowAutoRedirect = false, UseCookies = false
        }) { Timeout = TimeSpan.FromSeconds(2) };

        private readonly PracticeCallouts callouts = new PracticeCallouts();
        private readonly LocalSpeech localSpeech = new LocalSpeech();
        private CalloutMode mode;
        private string address, run;
        private int port, serial;
        private CancellationTokenSource sending;
        private DateTimeOffset next;
        internal event Action<string> Status;
        internal PracticeActLink PracticeLink { get; set; }
        internal Func<string, bool> AcceptEndpoint { get; set; }
        internal Dictionary<string, string> ChairVoices { get; set; }
        internal event Action<ChairEngine.Frame> ChairChanged;
        internal event Action<string> RuleStatus;
        private readonly ChairSession chair;
        private readonly Queue<PracticeCallouts.Alert> alerts = new Queue<PracticeCallouts.Alert>();
        private IDictionary<string, ChairProfile> profiles;
        private IDictionary<string, string> options;
        private bool paused, failed, silent;
        private int previousCursor, resumeCursor;
        private float seconds, resumeTime;
        private string resumeRun;
        private string lastRuleStatus;
        private int spoken;

        internal ActSpeech()
        {
            chair = new ChairSession(Receive, () =>
            {
                failed = true;
                ClearAudio();
                ChairChanged?.Invoke(null);
                Notify("本輪寶寶椅規則讀取失敗，已停止播報。可取消勾選原版規則，切換至基礎練習播報。");
            });
        }

        private void Notify(string text)
        {
            if (lastRuleStatus == text) return;
            lastRuleStatus = text; RuleStatus?.Invoke(text);
        }

        internal void SetProfiles(IDictionary<string, ChairProfile> rules, IDictionary<string, string> strategy)
        {
            Stop();
            profiles = rules;
            options = strategy;
            callouts.ClearDelayed();
        }

        internal void AddProfile(ChairProfile profile)
        {
            if (profiles != null && !profiles.ContainsKey(profile.Group)) profiles.Add(profile.Group, profile);
        }

        internal static CalloutMode Restore(Preferences settings) => settings.actCalloutMode switch
        {
            null or "" => settings.cactbotVoice ? CalloutMode.Raidboss : CalloutMode.Off,
            "raidboss" => CalloutMode.Raidboss,
            "diemoe" => CalloutMode.DieMoe,
            "cafe" => CalloutMode.Cafe,
            "triggernometry" => CalloutMode.Triggernometry,
            "local" => CalloutMode.Local,
            _ => CalloutMode.Off
        };

        internal void Configure(CalloutMode value, string endpoint, int triggerPort)
        {
            if (value == mode && endpoint == address && triggerPort == port) return;
            Stop();
            callouts.ClearDelayed();
            mode = value;
            address = endpoint;
            port = triggerPort;
            Status?.Invoke("");
        }

        internal void Stop()
        {
            if (run != null)
            {
                resumeRun = run;
                resumeCursor = previousCursor;
                resumeTime = seconds;
            }
            ClearAudio();
            chair.Clear();
            ChairChanged?.Invoke(null);
            Notify("");
            paused = failed = silent = false;
            spoken = 0;
            run = null;
        }

        private void SuspendChair()
        {
            if (paused) return;
            paused = true;
            chair.Clear(true);
            ClearAudio();
            ChairChanged?.Invoke(null);
        }

        private void ClearAudio()
        {
            var previous = sending;
            sending = null;
            previous?.Cancel();
            localSpeech.Dispose();
            callouts.Suspend();
            next = default;
            alerts.Clear();
        }

        private void Receive(ChairEngine.Frame frame)
        {
            if (run == null || paused) return;
            spoken += frame.Speech.Length;
            Notify($"寶寶椅 · {frame.Party[frame.Self].Name} · 已讀 {frame.Events} 條事件，匹配 {frame.Matches} 次，生成 {spoken} 條語音" +
                (silent ? " · 本人倒地，暫停播報" : "") +
                (frame.Errors > 0 ? $" · 部分條件缺少數據，已跳過 {frame.Errors} 次" : ""));
            if (silent) return;
            ChairChanged?.Invoke(frame);
            foreach (var item in frame.Speech)
            {
                if (alerts.Count == 4) alerts.Dequeue();
                alerts.Enqueue(item);
            }
            PlayNext();
        }

        private void PlayNext()
        {
            var now = DateTimeOffset.UtcNow;
            while (alerts.Count > 0 && alerts.Peek().Until <= seconds) alerts.Dequeue();
            if (sending != null || now < next || alerts.Count == 0 || silent || paused) return;
            next = now.AddMilliseconds(750);
            _ = Send(alerts.Dequeue(), false);
        }

        internal void Observe(RuntimeSnapshot snapshot)
        {
            if (mode is not (CalloutMode.DieMoe or CalloutMode.Cafe or CalloutMode.Triggernometry or CalloutMode.Local)) return;
            var group = PracticeCallouts.Group(snapshot);
            bool omega = PracticeCallouts.IsOmega(snapshot);
            var self = RoomDisplay.SelfActor(snapshot);
            bool room = RoomDisplay.InRoom(snapshot);
            int seat = room ? RoomDisplay.Seat(snapshot) : self?.role ?? RoomDisplay.Seat(snapshot);
            bool live = snapshot?.state is "running" or "paused" && !snapshot.dutyComplete && snapshot.damageMeter?.finished != true &&
                (!room || snapshot.room.state is "running" or "paused") &&
                (mode != CalloutMode.Triggernometry || group != null);
            if (!live)
            {
                if (run != null || paused || !string.IsNullOrEmpty(lastRuleStatus)) { Stop(); Status?.Invoke(""); }
                callouts.ClearDelayed();
                return;
            }
            if (snapshot.state == "paused" || room && snapshot.room.state == "paused")
            {
                SuspendChair();
                return;
            }
            var feed = snapshot.raidboss;
            if (room && seat is < 0 or >= 8)
            {
                SuspendChair();
                Notify("等待房間分配本人席位。");
                return;
            }
            ChairProfile profile = null;
            if (group != null) profiles?.TryGetValue(group, out profile);
            // TOP uses its own practice cues when the selected rule set has no TOP profile.
            if (profiles != null && profile == null && mode != CalloutMode.Cafe && !omega)
            {
                if (run != null) Stop();
                Notify(group == null ? "此副本沒有原版寶寶椅，可在高級設置中切回基礎播報。" : $"本輪未播報，缺少 {(group == "U6a" ? "龍詩" : "伊甸")}規則。");
                return;
            }
            // A guest can receive the roster and log in different snapshots. Preserve the cursor.
            if (profile != null && feed?.scene == 0)
            {
                SuspendChair();
                Notify("練習插件缺少場地事件，原版播報已暫停。請重載配套插件或切換到基礎練習播報。");
                return;
            }
            if (profile != null &&
                (feed?.scene != 1 || feed.zone != (group == "U6a" ? 968u : 1238u) ||
                 string.IsNullOrEmpty(feed.run) || feed.lines == null || feed.last < feed.lines.Length ||
                 seat is < 0 or >= 8 || self == null))
            {
                SuspendChair();
                Notify(feed == null ? "等待插件發送本輪戰鬥事件。" :
                    seat is < 0 or >= 8 || self == null ? "等待練習隊伍中的本人席位，無需在 ACT 保存小隊。" :
                    "等待与當前副本匹配的場地事件。");
                return;
            }
            string current = string.Join("/", snapshot.runtimeId, group ?? snapshot.dutyId, snapshot.cues?.runId, feed?.run, seat);
            float time = snapshot.cues?.seconds ?? snapshot.elapsed;
            if (current != run || time < seconds - .01f || feed?.last < previousCursor)
            {
                if (run != null) Stop();
                Status?.Invoke("");
                run = current;
            }
            paused = false;
            seconds = time; previousCursor = feed?.last ?? 0;
            if (omega) Notify("絕歐米茄 · 使用本輪練習席位和機制提示播報");
            var now = DateTimeOffset.UtcNow;
            if (profile != null)
            {
                if (failed) return;
                bool mute = self?.alive != true;
                if (mute != silent) { silent = mute; chair.Clear(true); ClearAudio(); ChairChanged?.Invoke(null); }
                int resumeAfter = current == resumeRun && time >= resumeTime && feed.last >= resumeCursor ? resumeCursor : 0;
                resumeRun = null;
                chair.Post(current, profile, options, snapshot, seat, now, resumeAfter);
                PlayNext();
                return;
            }
            var cue = callouts.Take(snapshot, now, sending != null || now < next);
            if (cue == null) return;
            next = now.AddMilliseconds(cue.Priority <= 2 ? 850 : 1250);
            _ = Send(cue, false);
        }

        internal Task Test()
        {
            if (mode is not (CalloutMode.DieMoe or CalloutMode.Cafe or CalloutMode.Triggernometry or CalloutMode.Local)) return Task.CompletedTask;
            if (sending != null)
            {
                Status?.Invoke("正在發送練習語音，請稍後再測試。");
                return Task.CompletedTask;
            }
            string text = mode switch
            {
                CalloutMode.Local => "本機語音測試，準備分攤",
                CalloutMode.DieMoe => "呆萌語音測試，準備分攤",
                CalloutMode.Cafe => "咖啡語音測試，準備分攤",
                _ => "寶寶椅練習測試，準備分攤"
            };
            return Send(new PracticeCallouts.Alert { Group = "Test", Speech = text, Caption = text }, true);
        }

        internal Task TestRule(PracticeCallouts.Alert alert)
        {
            if (run != null || sending != null || mode is not (CalloutMode.DieMoe or CalloutMode.Cafe or CalloutMode.Triggernometry or CalloutMode.Local))
                return Task.CompletedTask;
            return Send(new PracticeCallouts.Alert { Group = "Test", Speech = "測試，" + alert.Speech,
                Caption = (alert.Group == "U6a" ? "龍詩" : "伊甸") + " H1 測試 · " + alert.Caption }, true);
        }

        private async Task Send(PracticeCallouts.Alert cue, bool test)
        {
            using var attempt = new CancellationTokenSource();
            sending = attempt;
            bool direct = mode is CalloutMode.DieMoe or CalloutMode.Cafe;
            string provider = mode == CalloutMode.Cafe ? "咖啡 ACT" : "呆萌 ACT";
            bool native = direct && PracticeLink?.CanSpeak == true;
            bool local = mode == CalloutMode.Local;
            if (test) Status?.Invoke("正在發送語音測試…");
            try
            {
                if (local)
                {
                    var voice = await localSpeech.Speak(cue.Speech);
                    if (sending == attempt) Status?.Invoke($"本機語音已完成（{voice}） · " + cue.Caption);
                    return;
                }
                if (native)
                {
                    // Do not repeat via WebSocket if ACT spoke but its acknowledgement was lost.
                    await PracticeLink.Speak(cue.Speech, attempt.Token);
                }
                else if (direct)
                {
                    if (PracticeLink?.Connected == true || AcceptEndpoint?.Invoke(address) == false)
                    {
                        Status?.Invoke(provider + " 未連接，未向其他 ACT 發送語音。");
                        return;
                    }
                    int id = ++serial;
                    await OverlayConnection.Call(address, new { call = "say", text = cue.Speech, rseq = id }, id, attempt.Token);
                }
                else
                {
                    if (port < 1 || port > 65535) throw new ArgumentException("請填寫有效的觸發器端口。");
                    var spoken = cue.Speech;
                    if (cue.ActionId != null && ChairVoices != null && ChairVoices.TryGetValue(cue.ActionId, out var custom)
                        && !string.IsNullOrEmpty(custom) && PracticeCallouts.Clean(custom) == custom) spoken = custom;
                    var body = $"Moniqi.Practice.v1|{cue.Group}|{spoken}|{cue.Caption}";
                    using var content = new StringContent(body, Encoding.UTF8, "text/plain");
                    using var request = new HttpRequestMessage(HttpMethod.Post, new UriBuilder("http", "localhost", port, "/").Uri) { Content = content };
                    using var result = await Local.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, attempt.Token);
                    if (result.StatusCode != HttpStatusCode.OK) throw new HttpRequestException();
                }
                if (sending != attempt) return;
                var receipt = native ? provider + " 已調用 TTS" :
                    direct ? provider + " 已接收語音請求" : "本機端點已接收，未確認觸發器執行";
                Status?.Invoke(receipt + " · " + cue.Caption);
            }
            catch (Exception e)
            {
                if (sending != attempt) return;
                var error = local ? e is LocalSpeech.MissingVoiceException
                    ? "未找到 Windows 中文桌面語音。請在 Windows 語言設置中添加中文語音。"
                    : "本機語音播放失敗，請檢查 Windows 中文語音和默認輸出設備。"
                    : native ? "未收到" + provider + " 的語音回執。為避免重複，本條不再播報。"
                    : direct && PracticeLink != null ? "等待" + provider + " 連接，未收到語音回執。"
                    : e is ArgumentException ? e.Message : direct
                    ? "未收到" + provider + " 回執，請檢查所選 ACT 是否正在運行。"
                    : $"未收到觸發器回執，請檢查 Triggernometry 的本機 HTTP 端點和端口 {port}。";
                Status?.Invoke(error);
                next = DateTimeOffset.UtcNow.AddSeconds(2);
            }
            finally
            {
                if (sending == attempt) sending = null;
            }
        }
    }
}
