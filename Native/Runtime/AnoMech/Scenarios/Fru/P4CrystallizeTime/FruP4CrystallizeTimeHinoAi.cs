using System.Numerics;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Fru.P4CrystallizeTime;

using AnoMech.Scenarios.Fru;

public sealed class FruP4CrystallizeTimeHinoAi : FruP4CrystallizeTimeAi
{
    public override string Name => "日野 · 安置基準";
    public override string Group => "日野";

    protected override Vector3 AkhMornSpot(PartyRole role) => FruHinoAkhMornPositions.CrystallizeAkhMorn(role);

    protected override string AkhMornTeachingForRole(PartyRole role, bool resistFirst) =>
        role == PartyRole.OffTank
            ? resistFirst ? "ST 去場外單吃，提前安排減傷。" : "ST 去場外單吃，脫離場中七人堆。"
            : "去場正中與其餘六人重疊分攤。";
}