using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Combat.ActionCombat;

namespace AnoMech.Scenarios.ActionLab;

internal enum LabBlessing { Rabbit, Fate, Fishing, Veteran, Blood, Gale, Edge }
internal enum LabChoice { Pick, Refresh, Fate, Defer, Reveal, Keep, Replace, Continue }
internal enum LabFamily { Attack, Recovery, Guard }

internal sealed record LabRelic(ushort Status, LabFamily Family, string Name, string Effect, float Duration);
internal sealed record LabOpening(LabBlessing Blessing, string Name, string Effect, uint Action = 0);
internal sealed record LabSpawn(uint Enemy, float X, float Z, uint Health, float? First = null);
internal sealed record LabEncounter(string Title, string Hint, LabSpawn[] Enemies);

// One instance per pull. The reward screen can only commit an offer from this
// instance, and a new encounter cannot start until its free pick is resolved.
internal sealed class LabAdventure(Rng rng, byte job)
{
    internal const int RefreshPrice = 3, ExtraPrice = 20;
    private static readonly LabEncounter[] Encounters =
    [
        new("雙騎追擊", "兩名騎士先後出手。引到一側，再用範圍技一起打。", [
            new(LabOpponent.Knight, 0, 0, 225_000), new(LabOpponent.Knight, 0, -6, 225_000, 2.75f)]),
        new("遠近夾擊", "騎士會追擊，石像會在腳下落焰。保持移動，找機會處理石像。", [
            new(LabOpponent.Knight, -1, 0, 300_000), new(LabOpponent.Stone, 3, -7, 240_000)]),
        new("精英騎士", "騎士起手更快。看準直刺和扇斬的讀條，留一次閃步應對震地。", [
            new(LabOpponent.Knight, 0, 0, 550_000, .35f)]),
        new("終局圍攻", "石像會更早施法。拉開兩道攻擊的落點，集中火力逐個擊破。", [
            new(LabOpponent.Knight, -1.5f, 0, 705_000), new(LabOpponent.Stone, 2.5f, -7, 260_000, 1.85f)])
    ];
    internal static int Rounds => Encounters.Length;
    internal static LabEncounter Encounter(int round) => Encounters[round - 1];
    internal int NextRound => Rewarding ? Round + 1 : Round;
    internal LabEncounter Upcoming => Encounter(NextRound);
    internal string JobName { get; } = job switch { 22 => "龍騎士", 23 => "吟遊詩人", 32 => "暗黑騎士", _ => throw new ArgumentOutOfRangeException(nameof(job)) };
    internal readonly LabOpening[] Openings =
    [
        new(LabBlessing.Rabbit, "幸福兔祝福", "代幣收益 +10%，每次結算多得 1 枚。\n選遺物時能翻出另一件，二選一保留。\n每件限翻一次，本局共 2 次。"),
        new(LabBlessing.Fate, "命運抽卡", "首勝可放棄常規三選一，改拿兩件遺物。\n一件提前展示，另一件領取後揭曉。"),
        new(LabBlessing.Fishing, "以小釣大", "首件遺物可暫存，下一戰暫不生效。\n獲勝後取回，再得一件同類遺物。\n常規獎勵照領。"),
        new(LabBlessing.Veteran, "身經百戰", job switch
        {
            22 => "每場開始獲得 10 秒「天龍眼」。\n第 5 格可直接使用「天龍點睛」。",
            32 => "每場開始獲得 15 秒「暗技」。\n第 3 格「暗影使者」下次不消耗生命。",
            23 => "每場開始獲得 10 秒「詩心」。\n第 1 格可直接使用「完美音調」。",
            _ => throw new ArgumentOutOfRangeException(nameof(job))
        }),
        new(LabBlessing.Blood, "嗜血本能", "「文理浴血」持續 45 秒。\n按直接攻擊實際傷害的 25% 回復生命。\n復唱 60 秒。", ActionLoadout.Bloodbath),
        new(LabBlessing.Gale, "疾風突襲", "「踢擊」突進至 15 米內目標，沿途攻擊。\n命中後傷害 +10%，最多 3 層。\n持續 40 秒，復唱 30 秒。", ActionLoadout.Kick),
        new(LabBlessing.Edge, "背水一戰", $"「文理雙刃劍」每層物理傷害 +{AdventureBalance.EdgePercent}%，最多 16 層。每 3 秒按目前層數扣除生命，每層 360 點，隨後疊一層。\n持續 48 秒，復唱 90 秒。扣血可致死。", ActionLoadout.DoubleEdge)
    ];

    // Each relic is an existing status reapplied at the start of each remaining battle.
    private static readonly LabRelic[] Pool =
    [
        new(1646, LabFamily.Attack, "文理勇氣", "本場直接攻擊傷害提高 15%。", 0),
        new(4251, LabFamily.Attack, "戰鬥之鈴", "受到敵人傷害後，直接攻擊傷害提高 5%，最多 8 層，持續 30 秒。", 0),
        new(2326, LabFamily.Attack, "背水境地", "本場直接攻擊傷害提高 35%，受到的治療減少 30%。", 0),
        new(2323, LabFamily.Recovery, "吸血鬼的藥", "本場直接攻擊傷害提高 5%，按實際傷害的 10% 回復生命。", 0),
        new(4257, LabFamily.Recovery, "休憩之鈴", "被敵人打掉生命時，回復最大生命的 4%。", 0),
        new(158, LabFamily.Recovery, "再生", "每場開始後的 30 秒內，每 3 秒回復最大生命的 4%。", 30),
        new(1191, LabFamily.Guard, "鐵壁", "每場開始後的 12 秒內，受到的敵人傷害減少 50%。", 12),
        new(3188, LabFamily.Guard, "忠義之盾", "本場受到的敵人傷害減少 15%。", 0),
        new(3031, LabFamily.Guard, "原初的血煙", "每場開始獲得最大生命 20% 的護盾，持續 30 秒。", 30)
    ];

    private readonly List<LabRelic> owned = [], offers = [], gained = [];
    internal IReadOnlyList<LabRelic> Owned => owned;
    internal IReadOnlyList<LabRelic> Offers => offers;
    internal IReadOnlyList<LabRelic> Gained => gained;
    internal LabOpening? Opening { get; private set; }
    internal LabRelic? Pending { get; private set; }
    internal LabRelic? Alternative { get; private set; }
    internal LabRelic? Deferred { get; private set; }
    internal LabRelic? Preview { get; private set; }
    internal int Round { get; private set; } = 1;
    internal int Tokens { get; private set; }
    internal int Reveals { get; private set; }
    internal int Payout => Opening?.Blessing == LabBlessing.Rabbit ? 11 : 10;
    internal bool Rewarding { get; private set; }
    internal bool Picked { get; private set; }
    internal bool CanDefer => Opening?.Blessing == LabBlessing.Fishing && Round == 1 && !Picked && Pending != null;
    internal bool CanReveal => Reveals > 0 && Pending != null && Alternative == null &&
        Pool.Any(r => !owned.Contains(r) && !offers.Contains(r) && r != Pending);
    internal bool CanRefresh => Rewarding && !Picked && Pending == null && Tokens >= RefreshPrice;
    internal bool CanBuy => Rewarding && Picked && Tokens >= ExtraPrice && offers.Count > 0 && Pending == null;
    internal bool CanContinue => Rewarding && Picked && Pending == null;

    internal bool Choose(LabBlessing blessing)
    {
        if (Opening != null || Array.Find(Openings, o => o.Blessing == blessing) is not { } opening) return false;
        Opening = opening;
        Reveals = blessing == LabBlessing.Rabbit ? 2 : 0;
        return true;
    }

    private LabRelic[] Draw(int count, Func<LabRelic, bool> filter) =>
        rng.Shuffle(Pool.Where(r => !owned.Contains(r) && filter(r))).Take(count).ToArray();

    private void Receive(LabRelic relic)
    {
        owned.Add(relic);
        gained.Add(relic);
        offers.Remove(relic);
    }

    internal bool Victory()
    {
        if (Opening == null || Rewarding || Round >= Rounds) return false;
        Rewarding = true;
        Picked = false;
        Tokens += Payout;
        gained.Clear();
        if (Deferred is { } bait)
        {
            Receive(bait);
            Receive(Draw(1, r => r.Family == bait.Family).Single());
            Deferred = null;
        }
        offers.AddRange(Draw(3, _ => true));
        if (Round == 1 && Opening.Blessing == LabBlessing.Fate)
            Preview = Draw(1, r => !offers.Contains(r)).Single();
        return true;
    }

    internal bool Decide(LabChoice choice, LabRelic? relic = null)
    {
        if (!Rewarding) return false;
        switch (choice)
        {
            case LabChoice.Refresh when CanRefresh:
                var fresh = Draw(3, r => !offers.Contains(r) && r != Preview);
                if (fresh.Length == 0) return false;
                // A late draw can have fewer than three unseen entries left.
                offers.RemoveRange(0, fresh.Length);
                offers.AddRange(fresh);
                Tokens -= RefreshPrice;
                return true;
            case LabChoice.Fate when Preview != null && !Picked && Pending == null:
                Receive(Preview);
                Receive(Draw(1, _ => true).Single());
                Preview = null;
                offers.Clear();
                Picked = true;
                return true;
            case LabChoice.Pick when Pending == null && relic != null && offers.Contains(relic) && (!Picked || CanBuy):
                if (Picked) Tokens -= ExtraPrice;
                Preview = null;
                Pending = relic;
                offers.Remove(relic);
                if (CanDefer || CanReveal) return true;
                break;
            case LabChoice.Defer when CanDefer:
                Deferred = Pending;
                Pending = null;
                Picked = true;
                return true;
            case LabChoice.Reveal when CanReveal:
                Alternative = Draw(1, r => !offers.Contains(r) && r != Pending).Single();
                Reveals--;
                return true;
            case LabChoice.Replace when Alternative != null:
                Pending = Alternative;
                break;
            case LabChoice.Keep when Pending != null:
                break;
            case LabChoice.Continue when CanContinue:
                Rewarding = false;
                offers.Clear();
                Round++;
                return true;
            default: return false;
        }
        Receive(Pending!);
        Pending = Alternative = null;
        Picked = true;
        return true;
    }
}
