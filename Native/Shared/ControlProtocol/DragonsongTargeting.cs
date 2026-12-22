#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Moniqi.Control.Protocol
{
    // A command carries only the cells the host pinned. The desktop and the run validate
    // the same legal assignments. A missing group never replaces the scenario's own roll.
    public sealed class DragonsongTargetPlan
    {
        private readonly Dictionary<string, string[]> rows = new Dictionary<string, string[]>();
        private readonly Dictionary<string, int> pinned = new Dictionary<string, int>();
        internal void Pin(string id, int seat) => pinned[id] = (pinned.TryGetValue(id, out var mask) ? mask : 0) | (1 << seat);
        public bool IsPinned(string id, int seat) => pinned.TryGetValue(id, out var mask) && (mask & (1 << seat)) != 0;
        internal void Add(string id, string[] seats) => rows.Add(id, seats);
        public bool Has(string id) => rows.ContainsKey(id);
        public string Choice(string id, int seat) => rows.TryGetValue(id, out var row) ? row[seat] : null;
        public IEnumerable<int> Seats(string id, string choice) =>
            Enumerable.Range(0, 8).Where(seat => Choice(id, seat) == choice);
    }

    public static class DragonsongTargeting
    {
        public sealed class Row
        {
            public string Phase { get; }
            public string Id { get; }
            public string Title { get; }
            public string Hint { get; }
            public IReadOnlyDictionary<string, string> Choices { get; }
            private readonly int mask;
            internal Row(string phase, string id, string title, string hint, int seats, params string[] choices)
            {
                Phase = phase;
                Id = id;
                Title = title;
                Hint = hint;
                mask = seats;
                Choices = choices.Select(c => c.Split('=')).ToDictionary(c => c[0], c => c[1]);
            }
            public bool Allows(int seat) => seat >= 0 && seat < 8 && (mask & (1 << seat)) != 0;
            public bool Allows(int seat, string choice)
            {
                if (!Allows(seat) || string.IsNullOrEmpty(choice) || !Choices.ContainsKey(choice)) return false;
                if (Id != "p1.shape") return true;
                return seat < 2 ? choice == "cross" || choice == "square" :
                    seat < 4 ? choice == "cross" || choice == "triangle" : choice != "cross";
            }
        }

        private const int All = 255, Support = 15, NonTank = 252, Damage = 240;
        private static readonly int[] KnightPairs = { 3, 12, 3, Damage, 12, Damage, Damage, Damage };
        private static readonly string[] Mark = { "yes=點名", "no=不點" };
        private static readonly string[] Shapes = { "circle=圓", "cross=叉", "square=方", "triangle=三角" };
        private static readonly string[] Waves = { "1=第 1 輪", "2=第 2 輪", "3=第 3 輪", "4=第 4 輪" };
        private static readonly string[] Breath = { "fire=火線", "ice=冰線" };
        private static readonly string[] Afah = { "dark=黑龍", "light=白龍" };
        private static readonly string[] Towers = { "left=左前", "right=右前" };
        private static readonly string[] Dives = { "p4.dive1", "p4.dive2", "p4.dive3", "p4.dive4" };
        public static readonly IReadOnlyList<Row> Rows = Array.AsReadOnly(new[]
        {
            new Row("P1", "p1.shield", "盾連", "非坦 1 人，坦克仍需截線", NonTank, Mark),
            new Row("P1", "p1.blaze", "蒼穹之火", "非坦 1 人分攤", NonTank, Mark),
            new Row("P1", "p1.slash", "多維斬", "兩輪各 4 人", All, "1=第一輪", "2=第二輪"),
            new Row("P1", "p1.cone", "多維斬扇形", "各輪從當輪未中斬的 4 人中選 1 人", All, "1=第一輪", "2=第二輪", "no=不點"),
            new Row("P1", "p1.shape", "聖鎖圖形", "叉為坦奶，方為坦 D，三角為奶 D，圓為雙 D", All, Shapes),
            new Row("P1.5", "p15.wing", "光翼誘導", "每輪 2 人，實際命中最近的兩人", All, Waves),
            new Row("P2", "p2.strength", "一運", "非坦 3 跳躍、1 分攤、2 無標", NonTank, "leap=跳躍", "stack=分攤", "no=無標"),
            new Row("P2", "p2.bash", "一運衝鋒初始線", "從無跳躍的 3 名非坦中選 2 人，雙坦需實際截線", NonTank, "left=左騎士", "right=右騎士", "no=無線"),
            new Row("P2", "p2.sever", "二運雙斬", "一斬、二斬各 1 人", All, "1=一斬", "2=二斬", "no=無標"),
            new Row("P2", "p2.meteor", "隕石", "同為坦奶或同為 D 的 2 人", All, Mark),
            new Row("P2", "p2.swing1", "大回旋 1", "面向 1 人", All, Mark),
            new Row("P2", "p2.swing2", "大回旋 2", "完整階段的第二次面向", All, Mark),
            new Row("P3", "p3.order", "墜天編號", "一、二、三組各 3、2、3 人", All, "1=一組", "2=二組", "3=三組"),
            new Row("P3", "p3.arrow", "墜天方向", "1 或 2 組有箭頭，每組各 1 前、1 後", All, "high=原地", "forward=前跳", "backward=後跳"),
            new Row("P3", "p3.tether", "靈魂連線", "非坦各 1 人接大龍、小龍初始線", NonTank, "boss=大龍", "drake=小龍", "no=無標"),
            new Row("P4", "p4.color", "初始連線", "紅、藍各 4 人", All, "red=紅線", "blue=藍線"),
            new Row("P4", Dives[0], "幻象衝 1", "按換線後坦奶持紅線推算，點 2 人", Support, Mark),
            new Row("P4", Dives[1], "幻象衝 2", "首輪換入 D1 和 D2，點當前紅線 2 人", 63, Mark),
            new Row("P4", Dives[2], "幻象衝 3", "第二輪換入 D3 和 D4，點當前紅線 2 人", All, Mark),
            new Row("P4", Dives[3], "幻象衝 4", "第三輪換回首輪兩人，實際按紅線結算", All, Mark),
            new Row("P4.5", "p45.wing", "光翼誘導", "每輪 2 人，實際命中最近的兩人", All, Waves),
            new Row("P5", "p5.wrath", "一運點名", "跳躍、兩條衝鋒線、綠點和蒼天火液各 1 人，互不重複", All,
                "leap=跳躍", "line1=線 1", "line2=線 2", "green=綠點", "liquid=蒼天火液", "no=無標"),
            new Row("P5", "p5.altar", "一運聖壇核爆", "跳躍、衝鋒連線或綠點中 1 人，排除雷翼", All, Mark),
            new Row("P5", "p5.thunder", "一運雷翼", "全隊 2 人，可與綠點重疊，不與聖壇核爆或蒼天火液重疊", All, Mark),
            new Row("P5", "p5.doom", "二運死宣", "子言橫排，死宣和無死宣各 4 人", All, "yes=死宣", "no=無死宣"),
            new Row("P5", "p5.shape", "二運聖鎖", "預設最遠兩名死宣誘導圓。指定圖形優先，無死宣為叉叉方三角", All, Shapes),
            new Row("P6", "p6.breath1", "第一次冰火線", "非坦各 3 人", NonTank, Breath),
            new Row("P6", "p6.vow", "首毒", "首毒 D → MT → ST → D1 / D2 → 另一近戰，首毒 D1 時 D2 先接", Damage, Mark),
            new Row("P6", "p6.afah1", "第一次雙龍分攤", "兩名治療各被一條龍點名，H1 組北、H2 組南", 12, Afah),
            new Row("P6", "p6.akh", "死亡輪迴", "十字火期間 1 人帶分攤", All, Mark),
            new Row("P6", "p6.flames", "十字火標記", "4 分散、2 分攤、2 無標", All, "spread=分散", "stack=分攤", "no=無標"),
            new Row("P6", "p6.afah2", "第二次雙龍分攤", "兩名治療各被一條龍點名，與第一次獨立", 12, Afah),
            new Row("P6", "p6.breath2", "第二次冰火線", "非坦各 3 人", NonTank, Breath),
            new Row("P7", "p7.trinity", "三位一體誘導", "非坦 6 人輪換，實際按距離和仇恨結算", NonTank,
                "1=第 1 位", "2=第 2 位", "3=第 3 位", "4=第 4 位", "5=第 5 位", "6=第 6 位"),
            new Row("P7", "p7.tower1", "死亡輪迴 1", "以龍王為準，左右前各 3 人，雙坦正後", NonTank, Towers),
            new Row("P7", "p7.tower2", "死亡輪迴 2", "以龍王為準，左右前各 3 人，雙坦正後", NonTank, Towers),
            new Row("P7", "p7.tower3", "死亡輪迴 3", "以龍王為準，左右前各 3 人，雙坦正後", NonTank, Towers),
            new Row("P7", "p7.swords", "終局處刑塔", "按左前、右前、正後分配。預設首輪 H1、H2、ST，次輪 D3、D4、MT，D1 和 D2 留場", All,
                "1=首輪左前", "2=首輪右前", "3=首輪正後", "4=次輪左前", "5=次輪右前", "6=次輪正後", "7=留場"),
        });

        private static readonly Dictionary<string, Row> ById = Rows.ToDictionary(r => r.Id);

        // Each template lists the legal outcomes for one seat per column. Coupled rows
        // share columns, so a partial choice can constrain a different row in the group.
        private sealed class Group
        {
            public readonly string[] Ids;
            public readonly string[][][] Templates;
            public Group(string ids, params string[][][] templates)
            {
                Ids = ids.Split(' ');
                Templates = templates;
            }
        }

        private static string[] Slots(string values) => values.Split(' ');
        private static Group Single(string id, string slots) => new Group(id, new[] { Slots(slots) });
        private static Group Marked(string id, int count, int size = 8) => new Group(id,
            new[] { Enumerable.Range(0, size).Select(i => i < count ? "yes" : "no").ToArray() });

        // Wrath has two independent spreads and two mutually exclusive fire baits.
        // The green dive bait is eligible for Altar Flare even after taking the marker.
        private static IEnumerable<string[][]> WrathTemplates()
        {
            var marks = Slots("leap line1 line2 green liquid no no no");
            var columns = Enumerable.Range(0, 8).ToArray();
            foreach (var altar in columns.Take(4))
            foreach (var first in columns.Where(i => i != altar && marks[i] != "liquid"))
            foreach (var second in columns.Where(i => i > first && i != altar && marks[i] != "liquid"))
                yield return new[]
                {
                    marks,
                    columns.Select(i => i == altar ? "yes" : "no").ToArray(),
                    columns.Select(i => i == first || i == second ? "yes" : "no").ToArray()
                };
        }

        private static readonly Group[] Groups =
        {
            Marked("p1.shield", 1, 6), Marked("p1.blaze", 1, 6),
            new Group("p1.slash p1.cone", new[] { Slots("1 1 1 1 2 2 2 2"), Slots("2 no no no 1 no no no") }),
            Single("p1.shape", "cross cross square square triangle triangle circle circle"),
            Single("p15.wing", "1 1 2 2 3 3 4 4"),
            new Group("p2.strength p2.bash", new[] { "left right no", "right no left", "no left right" }
                .Select(tethers => new[] { Slots("leap leap leap stack no no"), Slots("no no no " + tethers) }).ToArray()),
            Single("p2.sever", "1 2 no no no no no no"),
            Marked("p2.meteor", 2), Marked("p2.swing1", 1), Marked("p2.swing2", 1),
            new Group("p3.order p3.arrow", Enumerable.Range(1, 6).Select(mask => new[]
            {
                Slots("1 1 1 2 2 3 3 3"),
                Enumerable.Range(0, 3).SelectMany(i => (mask & (1 << i)) == 0
                    ? Enumerable.Repeat("high", i == 1 ? 2 : 3)
                    : Slots(i == 1 ? "forward backward" : "high forward backward")).ToArray()
            }).ToArray()),
            Single("p3.tether", "boss drake no no no no"),
            Single("p4.color", "red red red red blue blue blue blue"),
            Single("p45.wing", "1 1 2 2 3 3 4 4"),
            new Group("p5.wrath p5.altar p5.thunder", WrathTemplates().ToArray()),
            new Group("p5.doom p5.shape", new[] { Slots("yes yes yes yes no no no no"), Slots("circle circle square triangle cross cross square triangle") }),
            Single("p6.breath1", "fire fire fire ice ice ice"), Marked("p6.vow", 1, 4), Marked("p6.akh", 1),
            Single("p6.afah1", "dark light"), Single("p6.afah2", "dark light"),
            Single("p6.flames", "spread spread spread spread stack stack no no"),
            Single("p6.breath2", "fire fire fire ice ice ice"),
            Single("p7.trinity", "1 2 3 4 5 6"),
            Single("p7.tower1", "left left left right right right"),
            Single("p7.tower2", "left left left right right right"),
            Single("p7.tower3", "left left left right right right"),
            Single("p7.swords", "1 2 3 4 5 6 7 7")
        };

        public static bool TryCreate(DragonsongTarget[] pins, out DragonsongTargetPlan plan, out string error,
            Func<string, Func<int, int>> random = null)
        {
            plan = null;
            error = null;
            if (pins == null || pins.Length == 0) return true;
            var fixedRows = new Dictionary<string, string[]>();
            foreach (var pin in pins)
            {
                if (pin == null || pin.mechanic == null || !ById.TryGetValue(pin.mechanic, out var row))
                {
                    error = "龍詩點名包含未知機制，請重置後重新選擇。";
                    return false;
                }
                if (!fixedRows.TryGetValue(row.Id, out var cells)) fixedRows.Add(row.Id, cells = new string[8]);
                if (!row.Allows(pin.seat, pin.choice) || cells[pin.seat] != null)
                {
                    error = $"{row.Phase} {row.Title} 的席位或選項無效，或重複指定了同一人。";
                    return false;
                }
                cells[pin.seat] = pin.choice;
            }
            var result = new DragonsongTargetPlan();
            foreach (var pin in pins) result.Pin(pin.mechanic, pin.seat);
            foreach (var group in Groups)
            {
                if (!group.Ids.Any(fixedRows.ContainsKey)) continue;
                var id = group.Ids[0];
                if (Assign(group, fixedRows, random?.Invoke(id), result)) continue;
                error = ById[id].Phase + " " + string.Join("、", group.Ids.Select(key => ById[key].Title)) +
                    " 的指定衝突。請檢查人數和分組，或把部分席位改回隨機。";
                return false;
            }
            if (Dives.Any(fixedRows.ContainsKey) && !AssignDives(fixedRows, random?.Invoke(Dives[0]), result))
            {
                error = "P4 幻象衝點名衝突。每輪需有 2 名當前紅線，依次換入 D1/D2、D3/D4、首輪兩人。";
                return false;
            }
            plan = result;
            return true;
        }

        private static T[] Shuffled<T>(IEnumerable<T> items, Func<int, int> next)
        {
            var values = items.ToArray();
            if (next == null) return values;
            for (var i = values.Length - 1; i > 0; i--)
            {
                var j = next(i + 1);
                (values[i], values[j]) = (values[j], values[i]);
            }
            return values;
        }

        private static bool Assign(Group group, Dictionary<string, string[]> pins, Func<int, int> next, DragonsongTargetPlan plan)
        {
            var rows = group.Ids.Select(id => ById[id]).ToArray();
            var seats = Shuffled(Enumerable.Range(0, 8).Where(rows[0].Allows), next);
            var types = rows[0].Id == "p2.meteor" ? Shuffled(new[] { Support, Damage }, next) : new[] { All };
            foreach (var template in Shuffled(group.Templates, next))
            foreach (var type in types)
            {
                var options = new int[8][];
                foreach (var seat in seats)
                    options[seat] = Shuffled(Enumerable.Range(0, seats.Length).Where(col =>
                    {
                        if (template[0][col] == "yes" && (type & (1 << seat)) == 0) return false;
                        if (rows[0].Id == "p1.shape" && (KnightPairs[col] & (1 << seat)) == 0) return false;
                        for (var i = 0; i < rows.Length; i++)
                        {
                            var choice = template[i][col];
                            if (!rows[i].Allows(seat, choice)) return false;
                            if (pins.TryGetValue(rows[i].Id, out var fixedRow) && fixedRow[seat] != null && fixedRow[seat] != choice) return false;
                        }
                        return true;
                    }), next);
                var owner = Enumerable.Repeat(-1, seats.Length).ToArray();
                bool Place(int seat, bool[] seen)
                {
                    foreach (var col in options[seat])
                    {
                        if (seen[col]) continue;
                        seen[col] = true;
                        if (owner[col] >= 0 && !Place(owner[col], seen)) continue;
                        owner[col] = seat;
                        return true;
                    }
                    return false;
                }
                if (!seats.All(seat => Place(seat, new bool[seats.Length]))) continue;
                for (var i = 0; i < rows.Length; i++)
                {
                    var cells = new string[8];
                    for (var col = 0; col < owner.Length; col++) cells[owner[col]] = template[i][col];
                    plan.Add(rows[i].Id, cells);
                }
                return true;
            }
            return false;
        }

        private static bool AssignDives(Dictionary<string, string[]> pins, Func<int, int> next, DragonsongTargetPlan plan)
        {
            var waves = new int[4];
            bool Pick(int wave, int red)
            {
                if (wave == 4) return true;
                pins.TryGetValue(Dives[wave], out var row);
                var pairs = from a in Enumerable.Range(0, 8) where (red & (1 << a)) != 0
                            from b in Enumerable.Range(a + 1, 7 - a) where (red & (1 << b)) != 0
                            select (1 << a) | (1 << b);
                foreach (var pair in Shuffled(pairs, next))
                {
                    if (row != null && Enumerable.Range(0, 8).Any(s => row[s] != null && (row[s] == "yes") != ((pair & (1 << s)) != 0))) continue;
                    waves[wave] = pair;
                    var incoming = wave == 0 ? 48 : wave == 1 ? 192 : waves[0];
                    if (Pick(wave + 1, (red ^ pair) | incoming)) return true;
                }
                return false;
            }
            if (!Pick(0, Support)) return false;
            for (var i = 0; i < waves.Length; i++)
                plan.Add(Dives[i], Enumerable.Range(0, 8).Select(s => (waves[i] & (1 << s)) != 0 ? "yes" : "no").ToArray());
            return true;
        }
    }
}
