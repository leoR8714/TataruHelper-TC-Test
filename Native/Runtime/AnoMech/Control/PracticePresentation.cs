using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using Dalamud.Game.Gui.NamePlate;
using AnoMech.Core.Native.Implementations;

namespace AnoMech.Control;

internal sealed class PracticePresentation : IDisposable
{
    private readonly Game game;
    private readonly PracticeOutfit local = new();
    private readonly PartyAliasDisplay partyAlias = new();
    private readonly PartyEnmityDisplay partyEnmity = new();
    private bool finished;
    private ScenarioSession? previousStay;
    private long retryAfter;
    private string alias = "冒險者";
    private string shownAlias = "";
    public string Alias => Plugin.Multiplayer is { InSession: true } room ? room.OwnRoomName :
        game.Mode == SessionMode.Local && game.Zone != null ? alias : "";
    public bool Outfit { get; private set; }
    public string Status { get; private set; } = "";

    public PracticePresentation(Game game)
    {
        this.game = game;
        game.InstanceExited += Leave;
        game.ResetRequested += Stop;
        game.RunFinished += Finish;
        game.RunStarted += Start;
        Plugin.NamePlates.OnNamePlateUpdate += Nameplates;
    }

    private void Nameplates(INamePlateUpdateContext _, IReadOnlyList<INamePlateUpdateHandler> handlers)
    {
        if (Alias.Length == 0 || Plugin.ObjectTable.LocalPlayer is not { } player) return;
        foreach (var plate in handlers)
            if (plate.GameObjectId == player.GameObjectId)
            {
                plate.Name = Alias;
                plate.RemoveFreeCompanyTag();
            }
    }

    internal static bool IsValidAlias(string name) => name.Length is > 0 and <= 31 && Encoding.UTF8.GetByteCount(name) <= 31 &&
        name.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '\'' or '·');

    internal static string NormalizeAlias(string? value)
    {
        var name = (value ?? "").Trim();
        if (name.Length == 0) name = "冒險者";
        if (!IsValidAlias(name))
            throw new ArgumentException("練習名限 31 個 UTF-8 位元組，可用漢字、字母、數字、空格和間隔符。");
        return name;
    }

    public void Configure(string? value, bool outfit)
    {
        alias = NormalizeAlias(value);
        Outfit = outfit;
        retryAfter = 0;
        Plugin.NamePlates.RequestRedraw();
        Tick();
    }

    private void Finish(bool clean) => Stop();

    private void Stop()
    {
        finished = true;
        retryAfter = 0;
        Tick();
    }

    private void Start(RunScenarioParams parameters, bool isLocal)
    {
        previousStay = null;
        finished = false;
        retryAfter = 0;
    }

    private void Leave()
    {
        previousStay = game.LastRun;
        finished = false;
        Outfit = false;
        alias = "冒險者";
        retryAfter = 0;
        Tick();
        Plugin.NamePlates.RequestRedraw();
    }

    public void Tick()
    {
        partyEnmity.Tick(game, finished);
        var current = Alias;
        if (shownAlias != current)
        {
            shownAlias = current;
            Plugin.NamePlates.RequestRedraw();
        }
        if (Environment.TickCount64 < retryAfter) return;
        try
        {
            var ended = game.LastRun is { Ended: true } last && !ReferenceEquals(last, previousStay);
            Status = local.Update(Outfit && game.Mode == SessionMode.Local && !finished && !ended && game.Zone != null && game.ZoneReady);
        }
        catch (Exception e)
        {
            retryAfter = Environment.TickCount64 + 3000;
            Status = "職業裝待處理 · " + e.Message;
        }
    }

    internal static (uint Head, uint Body, uint Hands, uint Legs, uint Feet) Gear(int job)
    {
        var preset = AllJobPartyPresets.All.FirstOrDefault(p => p.Member.ClassJob == job)?.Member
            ?? throw new InvalidOperationException("此職業沒有練習外觀。");
        var set = TataruPartyAppearance.Dress(preset, job is 19 or 20 or 21 or 22 or 23 or 24 or 25 or 28 ? (byte)50 : (byte)90);
        return (set.Head, set.Body, set.Hands, set.Legs, set.Feet);
    }

    public void Dispose()
    {
        game.InstanceExited -= Leave;
        game.ResetRequested -= Stop;
        game.RunFinished -= Finish;
        game.RunStarted -= Start;
        Plugin.NamePlates.OnNamePlateUpdate -= Nameplates;
        try { Leave(); }
        finally { partyEnmity.Dispose(); partyAlias.Dispose(); }
    }
}
