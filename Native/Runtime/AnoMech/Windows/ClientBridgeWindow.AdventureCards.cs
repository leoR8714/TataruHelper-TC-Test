using System;
using System.Linq;
using System.Numerics;
using AnoMech.Scenarios.ActionLab;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Windows;

public sealed partial class ClientBridgeWindow
{
    private sealed partial class AdventureWindow
    {
        private static (string Name, Vector4 Color) Family(LabRelic relic) => relic.Family switch
        {
            LabFamily.Attack => ("進攻", Amber),
            LabFamily.Recovery => ("恢復", Good),
            _ => ("防護", Sky)
        };

        private static float CardHeight(float width, string effect) =>
            2.68f * Em + ImGui.CalcTextSize(effect, false, width - 1.6f * Em).Y;

        private bool Card(string id, string title, string tag, string effect, Vector4 accent, bool selected,
            float width, float height, PracticeIcon icon = PracticeIcon.Action, uint row = 0)
        {
            var bg = selected ? new Vector4(.105f, .29f, .285f, 1) : new Vector4(.143f, .183f, .235f, 1);
            ImGui.PushStyleColor(ImGuiCol.Button, bg);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Vector4.Lerp(bg, accent, .14f));
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, Vector4.Lerp(bg, accent, .23f));
            bool pressed = ImGui.Button("###adventure-" + id, new(width, height));
            ImGui.PopStyleColor(3);
            if (!ImGui.IsItemVisible()) return pressed;
            var min = ImGui.GetItemRectMin();
            var max = ImGui.GetItemRectMax();
            var draw = ImGui.GetWindowDrawList();
            draw.PushClipRect(min, max, true);
            var line = selected ? Good : accent;
            draw.AddRectFilled(min + new Vector2(.12f, .43f) * Em, min + new Vector2(.28f, 1.59f) * Em,
                ImGui.GetColorU32(line), .08f * Em);
            if (selected) draw.AddRect(min, max, ImGui.GetColorU32(Good), .34f * Em, .10f * Em);
            float x = min.X + .74f * Em;
            if (row != 0 && bridge.icons.Paint(icon, new(x, min.Y + .32f * Em), 1.42f * Em, row)) x += 1.68f * Em;
            var pos = new Vector2(x, min.Y + .52f * Em);
            draw.AddText(pos, ImGui.GetColorU32(selected ? Good : Gold), title);
            string label = selected ? $"已選  ·  {tag}" : tag;
            float start = pos.X + ImGui.CalcTextSize(title).X + .5f * Em;
            float right = max.X - .72f * Em;
            if (right - ImGui.CalcTextSize(label).X < start) label = selected ? "已選" : tag;
            draw.AddText(new(Math.Max(start, right - ImGui.CalcTextSize(label).X), pos.Y), ImGui.GetColorU32(line), label);
            draw.AddText(ImGui.GetFont(), Em, min + new Vector2(.76f, 2.02f) * Em,
                ImGui.GetColorU32(new Vector4(.89f, .92f, .96f, 1)), effect, width - 1.6f * Em);
            draw.PopClipRect();
            return pressed;
        }

        private void Openings(LabAdventure a)
        {
            var choices = a.Openings;
            bool columns = bridge.Width >= 36 * Em;
            float width = columns ? bridge.Half : bridge.Width;
            for (int i = 0; i < choices.Length;)
            {
                int count = columns && i + 1 < choices.Length ? 2 : 1;
                float w = count == 1 ? bridge.Width : width;
                float height = CardHeight(w, choices[i].Effect);
                if (count == 2) height = Math.Max(height, CardHeight(w, choices[i + 1].Effect));
                for (int j = 0; j < count; j++)
                {
                    if (j == 1) ImGui.SameLine();
                    var choice = choices[i++];
                    var (tag, color) = choice.Blessing switch
                    {
                        LabBlessing.Rabbit => ("代幣 · 換寶", Gold),
                        LabBlessing.Fate => ("首勝 · 抽卡", Gold),
                        LabBlessing.Fishing => ("延遲收益", Gold),
                        LabBlessing.Veteran => ("職業就緒", Sky),
                        LabBlessing.Edge => ("第 10 格 · 扣血", Amber),
                        _ => ("第 10 格 · 主動", Good)
                    };
                    if (Card($"opening-{choice.Blessing}", choice.Name, tag, choice.Effect, color, choice == blessing,
                            w, height, row: choice.Action)) blessing = choice;
                }
            }
        }

        private void Relic(LabRelic relic, LabChoice choice, string label, string? extra = null)
        {
            var (family, color) = Family(relic);
            string effect = extra == null ? relic.Effect : relic.Effect + "\n" + extra;
            float width = bridge.Width;
            if (Card($"relic-{choice}-{relic.Status}", relic.Name, $"{family}  ·  {label}", effect, color,
                decision == choice && item == relic, width, CardHeight(width, effect), PracticeIcon.Status, relic.Status))
            {
                item = relic;
                decision = choice;
            }
        }

        private void Rewards(ActionLabScenario run, LabAdventure a)
        {
            if (a.Gained.Count > 0)
            {
                ImGui.TextColored(Good, "本場獲得");
                ImGui.TextWrapped(string.Join("、", a.Gained.Select(r => r.Name)));
            }
            if (a.Pending is { } original)
            {
                ImGui.TextColored(Gold, a.CanDefer ? "現在領取，還是暫存到下場？" :
                    a.Alternative != null ? "任選一件保留，已消耗一次翻寶機會" : "保留這件遺物，或使用一次幸福兔祝福");
                if (a.Picked) ImGui.TextColored(Quiet, $"加購已支付 {LabAdventure.ExtraPrice} 枚代幣，翻寶不再扣費。");
                Relic(original, LabChoice.Keep, a.CanDefer ? "立即領取" : "保留原件");
                if (a.CanDefer)
                    Relic(original, LabChoice.Defer, "以小釣大", "下場暫不生效。下次獲勝時取回，並加送一件同類遺物。");
                else if (a.Alternative is { } other)
                    Relic(other, LabChoice.Replace, "換成這件");
                else if (a.CanReveal && ActionButton($"翻出另一件    ·    剩 {a.Reveals} 次", "reveal", bridge.Width, Enabled))
                    Commit(run, LabChoice.Reveal);
                Recap(run);
                return;
            }
            if (!a.Picked || a.CanBuy)
            {
                ImGui.TextColored(Gold, a.Picked ? "可額外購買一件，也可直接進入下一場" : "免費選擇一件遺物，後續每場生效");
                foreach (var relic in a.Offers)
                    Relic(relic, LabChoice.Pick, a.Picked ? $"加購 {LabAdventure.ExtraPrice} 枚" : "免費");
                if (!a.Picked)
                {
                    if (ActionButton($"刷新候選    ·    {LabAdventure.RefreshPrice} 枚代幣", "refresh", bridge.Width, Base, !a.CanRefresh))
                        Commit(run, LabChoice.Refresh);
                    if (a.Preview is { } preview)
                    {
                        ImGui.Separator();
                        ImGui.TextColored(Gold, "命運抽卡   ·   可放棄上方三選一");
                        Relic(preview, LabChoice.Fate, "明牌 ＋ 暗牌", "同時領取這件和另一件隨機遺物，暗牌領取後揭曉。");
                    }
                }
            }
            else
            {
                if (a.Deferred is { } bait) ImGui.TextWrapped($"「{bait.Name}」已暫存。下次獲勝時取回並額外獲得一件同類遺物。");
                foreach (var gained in a.Gained)
                {
                    var (family, color) = Family(gained);
                    ImGui.TextColored(color, $"{family}   ·   {gained.Name}");
                    ImGui.TextWrapped(gained.Effect);
                }
                if (a.Round == LabAdventure.Rounds - 1)
                    ImGui.TextWrapped("這是最後一次獎勵。剩餘代幣將在本局結束時清空。");
                else if (a.Offers.Count > 0)
                    ImGui.TextWrapped($"加購需 {LabAdventure.ExtraPrice} 枚代幣，還差 {LabAdventure.ExtraPrice - a.Tokens} 枚。未使用的代幣可留到下一場。");
            }
            if (a.CanContinue)
            {
                ImGui.Separator();
                ImGui.TextColored(Sky, "下一場準備");
                ImGui.TextWrapped("目前生命、復唱、充能和已開啟的祝福效果將保留。遺物在進入下一場時生效。");
            }
            Recap(run);
        }

        private static void Recap(ActionLabScenario run)
        {
            ImGui.Separator();
            ImGui.TextColored(Sky, $"本場用時 {run.Duration:F1} 秒   ·   本局累計");
            ImGui.TextWrapped($"傷害 {run.ActionDamage:N0}    治療 {run.Healing:N0}    精準閃避 {run.Evades} 次    反擊 {run.Counters} 次    中招 {run.Caught} 次");
            if (run.UsedInvincibility) ImGui.TextColored(Amber, "本局使用過無敵練習");
        }

        private static bool ActionButton(string label, string id, float width, Vector4 color, bool disabled = false)
        {
            ImGui.BeginDisabled(disabled);
            ImGui.PushStyleColor(ImGuiCol.Button, color);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Vector4.Lerp(color, Vector4.One, .12f));
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, Vector4.Lerp(color, Vector4.UnitW, .2f));
            var pressed = ImGui.Button($"{label}###adventure-{id}", new(width, Em * 2.12f));
            ImGui.PopStyleColor(3);
            ImGui.EndDisabled();
            return pressed;
        }

        private void Footer(ActionLabScenario run, LabAdventure a, bool busy, bool disabled)
        {
            float small = bridge.Width >= 37 * Em ? 6.2f * Em : 5.1f * Em;
            if (ActionButton("換模式", "modes", small, Base, busy)) bridge.confirm = "reset";
            ImGui.SameLine();
            if (ActionButton("返回旅館", "leave", small, Base, busy)) bridge.confirm = "leave";
            ImGui.SameLine();
            if (!a.Rewarding)
            {
                var selected = blessing;
                if (ActionButton(selected == null ? "請選擇開局祝福" : $"開始冒險   ·   {selected.Name}", "start",
                        bridge.Width, Primary, disabled || selected == null) && selected != null)
                    bridge.Decide(run, () => run.ChooseOpening(selected.Blessing));
                return;
            }

            bool canSkip = a.CanContinue;
            if (!canSkip || a.CanBuy)
            {
                var label = decision switch
                {
                    LabChoice.Fate => "確認抽取兩件",
                    LabChoice.Keep => a.CanDefer ? "確認領取" : "保留原件",
                    LabChoice.Replace => "確認更換",
                    LabChoice.Defer => "確認暫存",
                    LabChoice.Pick when a.Picked => $"加購 · {LabAdventure.ExtraPrice} 枚",
                    LabChoice.Pick => $"選定   ·   {item?.Name}",
                    _ => canSkip ? "可選加購" : "請先選擇"
                };
                if (ActionButton(label, "claim", canSkip ? bridge.Half : bridge.Width,
                    Primary, disabled || decision == null) && decision is { } selected)
                    Commit(run, selected, item);
                if (canSkip) ImGui.SameLine();
            }
            if (canSkip && ActionButton($"進入第 {a.Round + 1} 場", "continue", bridge.Width,
                    decision.HasValue ? Base : Primary, disabled))
                Commit(run, LabChoice.Continue);
        }
    }
}
