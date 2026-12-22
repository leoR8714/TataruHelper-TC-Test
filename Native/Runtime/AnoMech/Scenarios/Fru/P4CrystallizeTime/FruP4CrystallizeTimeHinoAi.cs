using AnoMech.Core.SimObjects;

using AnoMech.Scenarios.Fru;

namespace AnoMech.Scenarios.Fru.P4CrystallizeTime;

public sealed class FruP4CrystallizeTimeHinoAi : IFruCrystallizeAi
{
    private readonly FruP4CrystallizeTimeAi cn = new();

    public string Name => "日野 · 安置基準";
    public string Group => "日野";

    public void Run(FruP4CrystallizeTimeState state, SimWorld world) => cn.Run(state, world);

    public void Run(FruP4CrystallizeTimeState state, SimWorld world, bool encounterReturn)
        => cn.Run(state, world, encounterReturn);

    public void Tick(FruP4CrystallizeTimeState state, SimWorld world, float delta) => cn.Tick(state, world, delta);
}