#nullable enable
using System;

namespace AnoMech.Control;

// Prepare a real inn pet once. A successful action request precedes Buddy registration.
internal sealed class SummonerEntryPreparation(DateTime started)
{
    private bool requested;
    private bool entered;

    internal bool Advance(DateTime now, bool samePlayerInInn, Func<bool> registered, Func<bool> entryReady,
        Action summon, Action enter)
    {
        if (entered) return true;
        if (!samePlayerInInn) throw new InvalidOperationException("角色、職業或場地已改變，請重新進入練習。");
        if (now - started >= TimeSpan.FromSeconds(10))
            throw new InvalidOperationException("寶石獸或進場條件尚未就緒。請在旅館確認寵物欄出現寶石獸，再點選進入場地。");
        if (!entryReady()) return false;
        if (registered()) { entered = true; enter(); return true; }
        if (!requested) { requested = true; summon(); }
        return false;
    }
}
