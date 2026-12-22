using System;
using System.Linq;
using AnoMech.Core.Native.Interfaces;
using Moniqi.Control.Protocol;

namespace AnoMech.Core.Game;

internal sealed class LastRunHistory
{
    private volatile LastRunSnapshot? last;
    internal LastRunSnapshot? Capture() => last?.Copy();
    internal void Store(LastRunSnapshot snapshot) => last = snapshot.Copy();
}

internal sealed class PullStatistics(string runId, string duty, string phase)
{
    private static readonly string[] Seats = ["MT", "ST", "H1", "H2", "D1", "D2", "D3", "D4"];
    private readonly LastRunRow[] rows = Enumerable.Range(0, 8).Select(i => new LastRunRow { role = i }).ToArray();
    private readonly (float Time, string Cause)?[] deaths = new (float, string)?[8];
    private readonly string startPhase = phase;
    private string currentPhase = phase;
    private float? firstHit;

    private readonly record struct Entry(long Order, float At, int Role, uint Action, uint Target, uint Damage, string Kind, string Text);
    private readonly Entry[] recent = new Entry[64];
    private readonly Entry[] latestSeat = new Entry[8];
    private readonly Entry[] critical = new Entry[16];
    private long order;
    private int criticalIndex;

    private void Record(float time, int role, string kind, string text = "", uint action = 0, uint target = 0, uint damage = 0)
    {
        if (published || !float.IsFinite(time) || terminalAt is float stop && time > stop) return;
        var entry = new Entry(++order, time, role, action, target, damage, kind, text);
        recent[(order - 1) % recent.Length] = entry;
        if (kind == "hit") latestSeat[role] = entry;
        else if (kind is "death" or "failure") critical[criticalIndex++ % critical.Length] = entry;
    }

    private static string ShortText(string value)
    {
        if (value.Length > 48) value = value[..(char.IsHighSurrogate(value[47]) ? 47 : 48)];
        return value.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
    }

    private static string ActionLabel(uint id)
    {
        if (id == 0) return "傷害";
        try { return Natives.Data?.ActionName(id) ?? id.ToString(); }
        catch (Exception) { return id.ToString(); }
    }

    // Keep seat coverage and critical events even when a burst fills the entire recent window.
    private LastRunLog[] FreezeLogs(float seconds) => critical.Concat(latestSeat)
        .Concat(recent.OrderByDescending(e => e.Order)).Where(e => e.Order != 0)
        .DistinctBy(e => e.Order).Take(recent.Length).OrderBy(e => e.At).ThenBy(e => e.Order)
        .Select(e => new LastRunLog
        {
            time = Math.Clamp(e.At - (firstHit ?? e.At), 0, seconds), role = e.Role,
            actionId = e.Action, action = ShortText(e.Kind == "hit" ? ActionLabel(e.Action) : e.Text),
            target = e.Target != 0 ? $"#{e.Target:X8}" : e.Kind is "death" or "prevented" ? Seats[e.Role] : "",
            kind = e.Kind, damage = e.Damage
        }).ToArray();

    private string? failure;
    private string? issue;
    private float? terminalAt;
    private bool Terminal => terminalAt.HasValue;
    private bool ambiguous;
    private int? responsible;
    private bool published;
    private (int Role, float Time)? missedTower;
    private const string EmptyTower = "Morn Afah's Edge: an execution tower was empty.";

    internal void ReportMissedTower(int role, float time)
    {
        if (published || Terminal || role is < 0 or > 7) return;
        if (missedTower is { } prior && prior.Time == time && prior.Role != role) role = -1;
        missedTower = (role, time);
    }

    internal void Seat(int role, int job, bool player)
    {
        rows[role].job = job;
        rows[role].player = player;
    }

    internal void Phase(string name)
    {
        if (!Terminal && name is not ("" or "Wipe" or "Clear")) currentPhase = name;
    }

    internal void Hit(int role, int job, bool limitBreak, uint damage, float time, uint action = 0, uint target = 0)
    {
        if (published || terminalAt.HasValue && time > terminalAt.Value) return;
        firstHit ??= time;
        if (limitBreak) return;
        Record(time, role, "hit", action: action, target: target, damage: damage);
        rows[role].damage += damage;
        if (job > 0) rows[role].job = job;
    }

    internal void Death(int role, string cause, float time, bool prevented)
    {
        if (role is < 0 or > 7) return;
        Record(time, role, prevented ? "prevented" : "death", ShortText(Describe(cause)));
        if (!prevented) deaths[role] = (time, cause);
        rows[role].advice = cause switch
        {
            _ when cause.Contains("跌落") || cause.Contains("場外") => "遠離場邊",
            _ when cause.Contains("面向凝視源") => "背對凝視",
            _ when cause.Contains("分散重疊") => "拉開分散",
            _ when cause.Contains("連線未拉長") => "拉長連線",
            _ when cause.Contains("坦克未處於本側最前方") => "站本側最前",
            _ when cause.Contains("元素抗性錯誤側") => "核對元素側",
            _ when IsEnrage(cause) => "最佳化爆發",
            _ => "復盤致死技能"
        };
    }

    internal void Failed(string reason, bool freeze, float time)
    {
        Record(time, -1, freeze ? "failure" : "issue", ShortText(Describe(reason)));
        if (!freeze) { issue = Describe(reason); return; }
        if (!Terminal && reason == EmptyTower && missedTower is { Role: >= 0 } evidence && evidence.Time == time)
            responsible = evidence.Role;
        reason = Describe(reason);
        if (Terminal && failure != reason) ambiguous = true;
        if (!Terminal) failure = reason;
        terminalAt ??= time;
        // Only a seat-specific rule violation echoed by the encounter at the same instant is evidence.
        if (!(reason.EndsWith("：面向凝視源", StringComparison.Ordinal) ||
            reason.EndsWith("：元素抗性錯誤側", StringComparison.Ordinal) || reason.EndsWith("：坦克未處於本側最前方", StringComparison.Ordinal) ||
            reason == "龍眼球未成熟即接觸")) return;
        for (var i = 0; i < deaths.Length; i++)
        {
            if (deaths[i] is not { } death || death.Time != time || death.Cause != reason) continue;
            if (responsible.HasValue && responsible != i) ambiguous = true;
            responsible = i;
        }
    }

    internal void Resume()
    {
        if (published) return;
        terminalAt = null;
        missedTower = null;
        failure = null;
        responsible = null;
        ambiguous = false;
    }

    private static string Describe(string cause) => cause switch
    {
        EmptyTower => "龍王劍塔無人承接",
        "Morn Afah's Edge: all party members fell to the swords." => "龍王劍塔後無人存活",
        "Meteor Impact: a Holy Meteor survived its detonation." => "聖隕石爆炸前未被擊破",
        "Haurchefant was defeated before the spear was destroyed." => "長槍擊破前奧爾什方已倒下",
        "Pierce: the spear was not defeated before Haurchefant was pierced." => "長槍未及時擊破，奧爾什方被貫穿",
        "首領狂暴（40263）。" => "保護目標失敗（碎片或暗水晶被擊破）",
        "P1: party preparation did not finish; the encounter was not pulled." or
        "P2: party preparation timed out before pull." => "開戰前小隊準備超時",
        _ when cause.EndsWith("the opening caster did not start a spell within ten seconds.", StringComparison.Ordinal) => "開場十秒內未開始讀條",
        _ when cause.Contains("an execution tower was empty", StringComparison.Ordinal) => "龍王劍塔無人承接",
        _ => cause
    };

    private static bool IsEnrage(string text) => text.Contains("狂暴") || text.Contains("enrage", StringComparison.OrdinalIgnoreCase);

    internal LastRunSnapshot? Finish(bool cleared, bool failed, bool wiped, bool exited, bool mistakes, float endTime)
    {
        if (published) return null;
        published = true;
        var (outcome, summary) = Result(cleared, failed, wiped, exited, mistakes, endTime);
        var end = terminalAt ?? endTime;
        var seconds = firstHit.HasValue ? Math.Max(0, end - firstHit.Value) : 0;
        if (!ambiguous && responsible is int seat && failure == Describe(EmptyTower)) rows[seat].advice = "按順序進塔";
        foreach (var row in rows)
            if (string.IsNullOrEmpty(row.advice)) row.advice = row.job == 0 ? "" : outcome == "enrage" ? "對齊爆發" :
                row.damage == 0 && seconds >= 10 ? "檢查目標" : "保持節奏";
        return new LastRunSnapshot { runId = runId, duty = duty, startPhase = this.startPhase, phase = currentPhase,
            outcome = outcome, summary = summary, seconds = seconds, logs = FreezeLogs(seconds),
            logsTruncated = order > recent.Length,
            rows = rows.Select(r => r.Copy()).ToArray() };
    }

    private (string, string) Result(bool cleared, bool failed, bool wiped, bool exited, bool mistakes, float endTime)
    {
        if (cleared) return ("clear", mistakes ? "練習完成，有失誤記錄" : "練習完成");
        if (failure != null && IsEnrage(failure)) return ("enrage", "首領狂暴，團隊未及時擊破");
        if (Terminal || failed || wiped)
        {
            if (failure is { Length: > 0 } reason && reason != "小隊全滅。")
                return (wiped ? "wipe" : "failed", !ambiguous && responsible is int seat ? $"{reason}（{Seats[seat]}）" : $"{reason}（責任未明）");
            if (wiped || failure == "小隊全滅。")
            {
                var causes = deaths.Where(d => d.HasValue && d.Value.Time == (terminalAt ?? endTime)).Select(d => d!.Value.Cause).ToArray();
                if (causes.Length >= 2 && causes.Length == deaths.Count(d => d.HasValue) && causes.All(c => c == causes[0]) && causes[0].Length > 0)
                    return ("wipe", $"小隊全滅，共同死因：{Describe(causes[0])}（責任未明）");
                return ("wipe", "小隊全滅，原因及責任未明");
            }
            if (issue is { Length: > 0 }) return ("unknown", $"練習失敗，責任未明。曾記錄：{issue}");
            return ("unknown", "練習失敗，原因及責任未明");
        }
        return exited ? ("exited", "場景已退出") : ("stopped", "主動結束練習");
    }
}
