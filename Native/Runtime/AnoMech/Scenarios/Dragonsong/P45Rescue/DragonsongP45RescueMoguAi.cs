using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Dragonsong.P1PureOfHeart;

namespace AnoMech.Scenarios.Dragonsong.P45Rescue;

public sealed class DragonsongP45RescueMoguAi(bool tuuf = false) : IScenarioAi<DragonsongP1PureOfHeartState>
{
    public string Name => tuuf ? "TUUF" : "國服 · 莫古力";
    public string Group => tuuf ? "TUUF" : "CN";

    public void Run(DragonsongP1PureOfHeartState state, SimWorld world)
    {
        new DragonsongP1PureOfHeartMoguAi(new Vector3(-1, 0, 0), tuuf).Run(state, world);
        world.Teaching.Explain(8f, 8f, "救援 · 戰女神之槍", "保護奧爾什方，隨後按牢獄順序引導光翼閃。",
            role => role switch
            {
                PartyRole.MainTank => "奧爾什方接近場中時開坦克三級極限技保護他。",
                PartyRole.RegenHealer or PartyRole.ShieldHealer => "直接選中奧爾什方，單體治療他，同時照顧全隊。",
                _ => "在牢獄內集合，留爆發打戰女神之槍。"
            });
        world.Teaching.Explain(40.5f, 4.5f, "救援 · 擊破長槍", "保護奧爾什方。",
            _ => "等自己的刻印落地後向場中集合，集中攻擊戰女神之槍。");
        if (DragonsongFight.Of(world) == null) return;
        for (var at = 11.2f; at <= 12.9f; at += .1f)
            world.Events.Add(at, () =>
            {
                if (world.Party.LimitBreak.FilledBars != 3 ||
                    DragonsongFight.Of(world)?.RescueRecipient is not { IsCurrent: true, Actor: SimEnemy ally }) return;
                if (!world.Party.UseLimitBreak(PartyRole.MainTank, null, ally))
                    world.Party.UseLimitBreak(PartyRole.OffTank, null, ally);
            });
    }
}
