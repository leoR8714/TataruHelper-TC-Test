#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Moniqi.Control.Protocol
{
    // Both pickers project the runtime's available IDs. Full-phase openings stay in 完整流程.
    // Listed mechanic blocks are player entries under 機制練習 and start from that mechanic's cast.
    internal sealed class PracticeEntry
    {
        internal const string OpeningGroup = "完整流程";
        internal const string MechanicGroup = "機制練習";
        internal const string ResumeGroup = "繼續上次進度";
        internal string Id { get; }
        internal string Label { get; }
        internal string Group { get; }
        private string Stage { get; }

        private PracticeEntry(string id, string label, string stage = "", string group = OpeningGroup)
        {
            Id = id;
            Label = label;
            Stage = stage;
            Group = group;
        }

        private static readonly PracticeEntry[] Dragonsong =
        {
            new("DragonsongRun", "P1 雙騎士", "P1"),
            new("DragonsongP1PureOfHeartScenario", "P1.5 純潔心靈", "P1.5"),
            new("DragonsongThordanCheckpoint", "P2 騎神托爾丹", "P2"),
            new("DragonsongP3DiveFromGraceScenario", "P3 尼德霍格", "P3"),
            new("DragonsongP4EyesScenario", "P4 雙眼", "P4"),
            new("DragonsongP45RescueScenario", "P4.5 救援", "P4.5"),
            new("DragonsongP5WrathOfTheHeavensScenario", "P5 騎神再臨", "P5"),
            new("DragonsongP6WyrmsbreathScenario", "P6 雙龍", "P6"),
            new("DragonsongP7Scenario", "P7 龍神托爾丹", "P7")
        };

        private static readonly PracticeEntry[] Eden =
        {
            new("FruEncounterScenario", "P1 絕命戰士", "Fatebreaker"),
            new("FruEncounterScenario.P2", "P2 希瓦·米特隆", "Usurper"),
            new("FruEncounterScenario.Ice", "P2.5 冰晶轉場", "Ice"),
            new("FruEncounterScenario.P3", "P3 暗之巫女", "Oracle"),
            new("FruEncounterScenario.P4", "P4 雙首領", "Both"),
            new("FruEncounterScenario.P5", "P5 潘多拉", "Pandora")
        };

        private static readonly PracticeEntry[] DragonsongMechanics =
        {
            new("DragonsongP2StrengthPractice", "P2 雷槍I&II", group: MechanicGroup),
            new("DragonsongP2SanctityPractice", "P2 聖杖I&II", group: MechanicGroup),
            new("DragonsongP5WrathPractice", "P5 風槍", group: MechanicGroup),
            new("DragonsongP5DeathPractice", "P5 死刻", group: MechanicGroup),
            new("DragonsongP6FirstHalfPractice", "P6 前半", group: MechanicGroup),
            new("DragonsongP6SecondHalfPractice", "P6 後半", group: MechanicGroup),
            new("DragonsongP7AkhMornPractice", "P7 百京核爆劍", group: MechanicGroup)
        };

        private static readonly PracticeEntry[] EdenMechanics =
        {
            new("FruP2LightRampantScenario", "P2 光之失控", group: MechanicGroup),
            new("FruP3UltimateRelativityScenario", "P3 時間壓縮", group: MechanicGroup),
            new("FruP3ApocalypseScenario", "P3 啟示", group: MechanicGroup),
            new("FruP4DarklitDragonsongScenario", "P4 光與暗的龍詩", group: MechanicGroup),
            new("FruP4CrystallizeTimeScenario", "P4 時間結晶", group: MechanicGroup)
        };

        private static readonly PracticeEntry[] Top =
        {
            new("TopRun.P1.ProgramLoop", "P1 循環程序 · 單練", "P1"),
            new("TopRun.P1.StackChasesFire", "P1 從頭 · 分攤追火", "P1.Stack"),
            new("TopRun.P1.FireChasesStack", "P1 從頭 · 火追分攤", "P1.Fire"),
            new("TopRun.P1.Pantokrator.StackChasesFire", "P1 全能之主 · 分攤追火", "P1.Pantokrator.Stack"),
            new("TopRun.P1.Pantokrator.FireChasesStack", "P1 全能之主 · 火追分攤", "P1.Pantokrator.Fire"),
            new("TopRun.P2.Firewall", "P2 雙體 · 防禦程序至二運", "P2"),
            new("TopRun.P3.Intermission", "P3 轉場 · 狙擊式波動炮", "P3.Intermission"),
            new("TopRun.P3.HelloWorld", "P3 你好，世界", "P3.HelloWorld"),
            new("TopRun.P3.Monitors", "P3 探測式波動炮 · 固定小電視", "P3.Monitors"),
            new("TopRun.P4.WaveCannons", "P4 八方向波動炮", "P4"),
            new("TopRun.P5.Dynamis", "P5 德爾塔至盲信", "P5"),
            new("TopRun.P5.Delta", "P5 一運 · 德爾塔單練", "P5.Delta"),
            new("TopRun.P5.Sigma", "P5 二運 · 西格瑪單練", "P5.Sigma"),
            new("TopRun.P5.Omega", "P5 三運 · 歐米茄單練", "P5.Omega"),
            new("TopRun.P6.AlphaOmega", "P6 宇宙記憶至最終狂暴", "P6")
        };

        private static readonly PracticeEntry[] Tea =
        {
            new("Tea.P1.LivingLiquid", "P1 有生命活水 · 階段入口", "P1"),
            new("Tea.P2.BjCc", "P2 殘暴正義號 / 巡航驅逐者 · 階段入口", "P2"),
            new("Tea.P3.AlexanderPrime.NA", "P3 至尊亞歷山大 · NAUR", "P3.NA"),
            new("Tea.P3.AlexanderPrime.CN", "P3 至尊亞歷山大 · CN 魚子醬", "P3.CN"),
            new("Tea.P4.PerfectAlexander", "P4 完美亞歷山大 · 階段入口", "P4")
        };

        private static PracticeEntry[]? Catalog(string duty)
            => duty == "dragonsong" ? Dragonsong : duty == "fru" ? Eden : duty == "top" ? Top : duty == "tea" ? Tea : null;

        private static PracticeEntry[]? Mechanics(string duty)
            => duty == "dragonsong" ? DragonsongMechanics : duty == "fru" ? EdenMechanics : null;

        internal static bool IsMechanic(string? id)
            => !string.IsNullOrEmpty(id) && (DragonsongMechanics.Any(entry => entry.Id == id) || EdenMechanics.Any(entry => entry.Id == id));

        internal static PracticeEntry? ForStage(string duty, string? stage)
            => Catalog(duty)?.FirstOrDefault(entry => entry.Stage ==
                (duty == "fru" && stage?.Contains("Oracle") == true ? "Oracle" : stage));

        internal static PracticeEntry? Selected(PracticeEntry[] available, string? phaseId)
        {
            // Earlier plugins reported the first block instead of the whole run.
            if (phaseId == "DragonsongP1KnightsScenario") phaseId = Dragonsong[0].Id;
            return Array.Find(available, entry => entry.Id == phaseId);
        }

        // A custom seed needs the same opening without loading the bookmark's saved seed.
        internal static string WithCustomSeed(DutyInfo? duty, string id)
        {
            if (duty?.available != true || Catalog(duty.id) is not { } catalog ||
                id != catalog[0].Id + ".ResumePractice") return id;
            var resume = duty.phases?.FirstOrDefault(p => p.available && p.id == id);
            if (resume == null) return id;
            var concrete = resume.resumePhaseId;
            if (string.IsNullOrEmpty(concrete))
            {
                // Older plugins only published a display name. Match a complete phase token,
                // including the half-phase suffix, without guessing from an unknown label.
                var words = (resume.name ?? "").Split(new[] { ' ', '·' }, StringSplitOptions.RemoveEmptyEntries);
                concrete = catalog.Skip(1).FirstOrDefault(p => words.Contains(p.Label.Split(' ')[0]))?.Id;
            }
            return Available(duty).FirstOrDefault(e => e.Group == OpeningGroup && e.Id == concrete)?.Id ?? id;
        }

        internal static PracticeEntry[] Available(DutyInfo? duty)
        {
            if (duty?.available != true || duty.phases == null) return Array.Empty<PracticeEntry>();
            var phases = duty.phases.Where(p => p.available).ToArray();
            var catalog = Catalog(duty.id);
            if (catalog == null)
                return phases.Select(p => new PracticeEntry(p.id, p.name)).ToArray();

            var ids = new HashSet<string>(phases.Select(p => p.id), StringComparer.Ordinal);
            var entries = catalog.Where(entry => ids.Contains(entry.Id)).ToList();
            if (Mechanics(duty.id) is { } mechanics)
                entries.AddRange(mechanics.Where(entry => ids.Contains(entry.Id)));
            var resumeId = catalog[0].Id + ".ResumePractice";
            var resume = phases.FirstOrDefault(p => p.id == resumeId);
            if (resume != null)
            {
                var label = resume.name.Replace("·階段驗證", "").Replace("·階段練習", "");
                entries.Add(new PracticeEntry(resume.id, label, group: ResumeGroup));
            }
            return entries.ToArray();
        }
    }

    // Only a changed runtime selection should replace an unsubmitted choice in the desktop picker.
    internal sealed class PracticeEntrySelection
    {
        private string? runtime, duty, phase;

        internal bool Observe(RuntimeSnapshot? snapshot)
        {
            if (snapshot?.runtimeId == runtime && snapshot?.dutyId == duty && snapshot?.phaseId == phase) return false;
            runtime = snapshot?.runtimeId;
            duty = snapshot?.dutyId;
            phase = snapshot?.phaseId;
            return !string.IsNullOrEmpty(duty) && !string.IsNullOrEmpty(phase);
        }
    }
}
