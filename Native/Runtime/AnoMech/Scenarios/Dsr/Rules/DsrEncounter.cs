#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;

namespace AnoMech.Scenarios.Dsr.Rules
{
    public enum Phase { P1Knights, P1PureHeart, P2Thordan, P3Nidhogg, P4Eyes, P4Rescue, P5Thordan, P6Dragons, P7DragonKing }
    public enum Shape { Circle, Donut, Cone, Rect, Cross, Tower, Stack, Spread, Gaze, Knockback, Proximity }
    public static class WyrmsbreathRules
    {
        public const float PracticeTetherDistance=20;
        public static bool Stretched(Vec2 holder,Vec2 dragon)=>Vec2.Distance(holder,dragon)>=PracticeTetherDistance;
    }
    public static class BurningChainRules
    {
        public const float PracticeBreakDistance=32;
    }
    public static class SoulRules
    {
        public const float MarkAt=12.36f,GrantAt=17.49f,Radius=5,Duration=89.96f;
        public static readonly Vec2 AlphinaudPosition=new Vec2(0,10);
    }
    public static class EyeOrbRules
    {
        public const float SpawnAt = 33.7f;
        public static float ReadyAge(bool gilded) => gilded ? 5.8f : 11.8f;
        public static float BurstAge(bool gilded) => gilded ? 9.39f : 15.36f;
        public static float ContactRadius(bool gilded, float age) => Radius(gilded, age) + 1;
        public static float Radius(bool gilded, float age)
        {
            var times = gilded ? new[] { 2.7f, 4.7f, 5.8f, 7.2f } : new[] { 5.8f, 7.9f, 11.8f, 13.2f };
            return age >= times[3] ? 2 : age >= times[2] ? 1.525f : age >= times[1] ? 1.5f : age >= times[0] ? 1.025f : .5f;
        }
    }
    public struct Vec2
    {
        public float X, Y;
        public Vec2(float x, float y) { X=x; Y=y; }
        public float Length { get { return (float)Math.Sqrt(X*X+Y*Y); } }
        public Vec2 Normalized { get { return Length>0.0001f ? this/Length : new Vec2(0,1); } }
        public static Vec2 operator +(Vec2 a,Vec2 b) { return new Vec2(a.X+b.X,a.Y+b.Y); }
        public static Vec2 operator -(Vec2 a,Vec2 b) { return new Vec2(a.X-b.X,a.Y-b.Y); }
        public static Vec2 operator *(Vec2 a,float b) { return new Vec2(a.X*b,a.Y*b); }
        public static Vec2 operator /(Vec2 a,float b) { return new Vec2(a.X/b,a.Y/b); }
        public static float Distance(Vec2 a,Vec2 b) { return (a-b).Length; }
        public static float Dot(Vec2 a,Vec2 b) { return a.X*b.X+a.Y*b.Y; }
        public static Vec2 Direction(float angle) { return new Vec2((float)Math.Sin(angle),(float)Math.Cos(angle)); }
        public static float Angle(Vec2 v) { return (float)Math.Atan2(v.X,v.Y); }
        public override string ToString() { return X.ToString("0.0")+","+Y.ToString("0.0"); }
    }
    public sealed class PartyMember
    {
        public int Slot; public string Role,Status=""; public Vec2 Position,Goal; public float Facing,HP=100; public bool Alive=true;
        public int JumpOrder,JumpDirection,Pair=-1,ChainBearing=-1,FirstBreathElement; public bool Doom,HeavenlyHeelVulnerable,ObservedDamageReduction; public string EyeColor="",Element="";
        public readonly Dictionary<int,int> StatusStacks=new Dictionary<int,int>();
        public readonly Dictionary<int,float> StatusExpires=new Dictionary<int,float>();
        public float MeteorUntil; public float MitigationUntil,InvulnerableUntil,KnockbackImmuneUntil,PyreticUntil,AtonementUntil,SwapLockedUntil;
    }
    public sealed class Actor
    {
        public string Key; public uint OID; public Vec2 Position; public float Facing,HP=100; public bool Targetable=true; public int TargetSlot;
    }
    public sealed class Hazard
    {
        public uint FollowStrengthSource;
        public Shape Shape; public Vec2 Origin; public float Radius,InnerRadius,Length,HalfWidth,HalfAngle,Facing,Start,Resolve;
        public int ActionId,TargetSlot=-1,RequiredCount=1,MaxCount=8,AllowedMask=255,ExemptMask,NearestRank,NearestAllowedMask=255,BaitedSlot=-1; public string Label="",ActorKey="",FollowActorTarget="",FollowNearestActor="",RequiredEyeColor="",Evidence="observer-derived geometry; nominal scenario placement";
        public bool Resolved,FollowTarget,FollowFacing,NearestFarthest,IsWildCharge,ContactOrb,GildedOrb,NativeCastAlreadyPresented,Consumed,AllowOppositeBreath; public float KnockbackDistance=16,PersistentFrom,PersistentUntil,ReadyAt; public bool TankOnly; public int[] ResolvedHitSlots;
        public bool Contains(Vec2 p)
        {
            Vec2 d=p-Origin; float r=d.Length;
            if(Shape==Shape.Donut)return r>=InnerRadius&&r<=Radius;
            if(Shape==Shape.Rect||Shape==Shape.Cross) { Vec2 f=Vec2.Direction(Facing); float z=Vec2.Dot(d,f),x=Vec2.Dot(d,new Vec2(f.Y,-f.X)); return (Shape==Shape.Cross?Math.Abs(z)<=Length:z>=0&&z<=Length)&&Math.Abs(x)<=HalfWidth||Shape==Shape.Cross&&Math.Abs(z)<=HalfWidth&&Math.Abs(x)<=Length; }
            if(Shape==Shape.Cone)return r<=Radius&&Vec2.Dot(d.Normalized,Vec2.Direction(Facing))>=(float)Math.Cos(HalfAngle);
            return r<=Radius;
        }
    }
    public sealed class Cue
    {
        public WrathStatusGain[] WrathStatuses;
        public float At,Facing,Duration,ReleaseAt; public int CastInstanceId; public int ActionId,Sequence,TargetSlot=-1; public string ActorKey,TargetKey,Kind,Label; public Vec2 Position; public bool OriginalTimingVerified,HasFacing,NativeCastAlreadyPresented;
        // Preserve the original source even while its human appearance is absent.
        // This must never redirect a human facial clip to an eye or dragon boss.
        public uint SourceActorOID; public ushort TimelineId,ActorStatusId,ActorStatusParam; public bool MissingSourceActor; public int[] ResolvedHitSlots; public string[] ResolvedActorKeys; public Hazard AssociatedHazard;
    }
    public sealed class CastState
    {
        public string ActorKey,Name; public int ActionId,TargetSlot=-1; public float StartedAt,EndsAt; public bool Interruptible,OriginalTimingVerified;
        internal string Group;
        public float Duration { get { return Math.Max(0,EndsAt-StartedAt); } }
        public float Remaining(float now) { return Math.Max(0,EndsAt-now); }
        public float Progress(float now) { return Duration>0?Math.Max(0,Math.Min(1,(now-StartedAt)/Duration)):1; }
    }
    public sealed class MechanicEvent
    {
        public float At,Duration; public int ActionId; public string ActorKey,Name,Kind,Group,Component,Alternatives;
        internal bool Prepared,Done,WarningPrepared; internal int ChosenAction,WarningAction;
    }
    public sealed class Failure
    {
        public float At; public int Slot; public string Reason; public override string ToString() { return At.ToString("0.0")+"s "+(Slot>=0 ? "P"+(Slot+1)+" " : "")+Reason; }
    }
    // This is a deterministic training scenario, not recovered server encounter code.
    // State durations are nominal BossMod observations; branch selection/placements remain scenario assumptions.
    public sealed partial class DsrEncounter
    {
        public readonly PartyMember[] Party=new PartyMember[8];
        public readonly List<Actor> Actors=new List<Actor>();
        public readonly List<Hazard> Hazards=new List<Hazard>();
        public readonly List<Cue> Cues=new List<Cue>();
        public readonly List<CastState> Casts=new List<CastState>();
        public readonly List<MechanicEvent> Timeline=new List<MechanicEvent>();
        public readonly List<Failure> Failures=new List<Failure>();
        public readonly List<string> CoverageGaps=new List<string>();
        public Phase Phase { get; private set; }
        public float Time { get; private set; }
        public bool Paused { get; private set; }=true;
        public bool Failed { get; private set; }
        public bool Cleared { get; private set; }
        public string FailureReason { get; private set; }="";
        public Func<int,bool> ConfirmedKnockbackImmunity;
        public bool TrainingAssist=true;
        private bool protectedPractice;
        public bool ProtectedPractice { get => protectedPractice; set { protectedPractice=value; if(value&&Failed){Failed=false;FailureReason="";Paused=false;} } }
        // Only the action identities and their original resources are recovered.
        // Server attack cadence is absent from these client tables/observer states.
        public bool EnableNominalAutoAttacks=true;
        public bool EnableNominalRescueDamage=true;
        public bool EnableContactEyeOrbs;
        public float NominalAutoAttackInterval=3;
        public int Seed { get; private set; }
        public int ControlledSlot { get; private set; }
        public float HaurchefantHP { get; private set; }=100;
        public float TotalPhaseDuration { get { return Timeline.Count==0?0:Timeline[Timeline.Count-1].At; } }
        public string PhaseName { get { return PhaseNames[(int)Phase]; } }
        public static readonly string[] PhaseNames={"P1 教皇廳","P1 純潔之心","P2 騎神托爾丹","P3 尼德霍格","P4 龍眼","P4 時間回溯·救援","P5 假神托爾丹","P6 雙龍","P7 龍神托爾丹"};
        public bool IsSquare { get { return Phase==Phase.P1Knights||Phase==Phase.P1PureHeart||Phase==Phase.P3Nidhogg||Phase==Phase.P4Eyes||Phase==Phase.P6Dragons||Phase==Phase.P7DragonKing; } }
        public bool Surrendered { get; private set; }
        public bool RescueSucceeded { get; private set; }
        public int SoulMarkedSlot { get; private set; }=-1;
        public int MortalVowHolder { get; private set; }=-1;
        public int MortalVowPasses { get; private set; }
        public bool LimitBreakUsed { get; private set; }
        public int[] ObservedSanctityTowerIndices;
        private int gazeEyeIndex=4;
        public int GazeEyeIndex { get => gazeEyeIndex; set { if(value<0||value>7)throw new ArgumentOutOfRangeException(nameof(value));gazeEyeIndex=value; } }
        public Vec2 GazeEyePosition => Vec2.Direction((float)Math.PI-GazeEyeIndex*(float)Math.PI/4)*40;
        public bool UseObservedElementStatuses;
        public float ArenaRadius=21,MoveSpeed=6;
        private Rng random; private int sequence,gnashCount; private float lbUntil,interruptUntil; private bool stageEnded,pureHeartPassed,resolvingMortalVow;
        private readonly List<ActionAt> deferred=new List<ActionAt>();
        private readonly Dictionary<string,float> nextAutoAttack=new Dictionary<string,float>();
        private sealed class ActionAt { public float At; public Action Call; }
        public DsrEncounter(int seed=1,int controlledSlot=0,SanctityRouteProfile sanctityProfile=SanctityRouteProfile.LegacyPractice,WrathProfile wrathProfile=WrathProfile.LegacyPractice,SoulTetherProfile soulProfile=SoulTetherProfile.LegacyPractice,WrothFlameProfile wrothProfile=WrothFlameProfile.LegacyPractice,bool sourcePureHeart=false) { SourcePureHeart=sourcePureHeart; if(!Enum.IsDefined(wrothProfile))throw new ArgumentOutOfRangeException(nameof(wrothProfile));WrothProfile=wrothProfile; if(!Enum.IsDefined(soulProfile))throw new ArgumentOutOfRangeException(nameof(soulProfile));SoulProfile=soulProfile; if(!Enum.IsDefined(wrathProfile))throw new ArgumentOutOfRangeException(nameof(wrathProfile));WrathProfile=wrathProfile; if(!Enum.IsDefined(sanctityProfile))throw new ArgumentOutOfRangeException(nameof(sanctityProfile));SanctityProfile=sanctityProfile;Seed=seed; ControlledSlot=Math.Max(0,Math.Min(7,controlledSlot)); SelectPhase(Phase.P1Knights); }
        public void SetPaused(bool value) { Paused=value; }
        public void Retry() { SelectPhase(Phase); }
        public void SetControlledSlot(int slot) { if(slot>=0&&slot<8)ControlledSlot=slot; }
        public void SelectPhase(Phase phase)
        {
            ClearSourceThordanPresentation();ClearSourceGrinnauxPresentation();ClearSourceHyperdimensional();sourceBroadSwings.Clear();sourceSkyblind.Clear();ClearPureHeartSpear();ClearSourceWroth();ClearCounterGeirskoguls();ClearSoulTethers();ClearWrathFirstTrio();ClearSanctityRoutes();ClearStrengthBladedance();Phase=phase;ArenaRadius=(phase==Phase.P1Knights||phase==Phase.P1PureHeart)?22:21;Time=0;Paused=true;Failed=false;Cleared=false;FailureReason="";stageEnded=false;Surrendered=false;RescueSucceeded=false;
            MortalVowHolder=-1;MortalVowPasses=0;LimitBreakUsed=false;SoulMarkedSlot=-1;HaurchefantHP=100;lbUntil=interruptUntil=0;sequence=gnashCount=0;pureHeartPassed=false;jumpTowerPositions.Clear();preparedDiveTowerWaves.Clear();preparedJumpWaves.Clear();
            random=new Rng(unchecked(Seed*397+(int)phase)); Actors.Clear();Hazards.Clear();Cues.Clear();Casts.Clear();nextAutoAttack.Clear();Timeline.Clear();Failures.Clear();deferred.Clear();CoverageGaps.Clear();recentMirageTargets.Clear();
            string[] roles={"MT","ST","H1","H2","D1","D2","D3","D4"};
            for(int i=0;i<8;i++) { Vec2 p=Vec2.Direction(i*(float)Math.PI/4)*8;Party[i]=new PartyMember {Slot=i,Role=roles[i],Position=p,Goal=p,Facing=Vec2.Angle(new Vec2()-p)}; }
            BuildActors();BuildTimeline();InitializePureHeartSpear();InitializePrison();
            CoverageGaps.Add("名義狀態鍾：來自 BossMod 觀察器，非原版伺服器時序；事件實際觸發/隨機選靶和部分座標未有戰鬥日誌校準。");
            CoverageGaps.Add("普攻、精確傷害/仇恨、救援治療閾值、P5投降與P6血量閾值是顯式訓練規則，未冒充客戶端規則。");
            CoverageGaps.Add("普攻呈現使用原始AID與TMB/PAP資源，預設3秒間隔為可配置練習時鐘；未恢復伺服器攻擊間隔、普攻傷害或仇恨。P1武器C042動態音效路由待恢復。");
            CoverageGaps.Add("無自動正確隊友：夥伴僅接受顯式目標移動，流程演示記錄失敗後繼續，嚴格模式遇錯停止。");
            if(Phase==Phase.P1PureHeart&&SourcePureHeart)CoverageGaps.Add("開發集合增加原2E22七次25315衝擊波；13.56出生、15.37起1.07秒間隔是作者相對Pure4.1的練習重基，非逐發影片/伺服器時鐘。原生圓形範圍來自當前Action表，傷害基礎值/音畫尚未驗收。");
            if(Phase==Phase.P1PureHeart&&SourcePureHeart)CoverageGaps.Add("開發集合天之盲目：原光翼實際命中後獨立應用2661/5秒，exact狀態自然到期後按作者+.48秒取實際位置，再原2.5秒地面讀條與命中；42.77地圖指令重基等待末圈，舊41.6退場事件保留。狀態與入傷非原子，嚴格派生治療上下文未接，未聲稱原生AE消費或音畫同步。");
            if(Phase==Phase.P1PureHeart&&SourcePureHeart)CoverageGaps.Add("開發集合牢獄：實際313A禁錮/控制與1EB681啟閉、3130原9.7秒條和非隊伍333D目標；9m空間約束為作者未驗證訓練值，25314矩形22×10來自CN表。P1犧牲不接P4救援/HP閾值，25366原作者source為null仍缺完整body演出；來源重基時鐘/數值/音畫未校準。");
            if(Phase==Phase.P2Thordan&&SourcePureHeart)CoverageGaps.Add("開發集合寬劍：凍結原讀條朝向，按觀察器3秒條後+.8/+1.8/+2.8秒及左右±60/背後180度三扇區；40m/120度沿CN/原觀察器。保留既有源位置和隨機分支，無新增瞄準抽籤；原片讀條/揮劍可見節點僅界限檢查，逐發AE、聲音與7.x/同場FFLogs尚未驗收。");
            if(Phase==Phase.P2Thordan)CoverageGaps.Add("冰霜風暴為4名DPS或4名坦克/治療的7m兩人分攤；哪組被點名及預告快照時刻使用練習預設，未恢復伺服器分佈。");
            if(Phase==Phase.P3Nidhogg&&SoulProfile==SoulTetherProfile.PinnedSoulTether)CoverageGaps.Add("靈魂接線獨立配置含三根人頭塔後武神槍：沿用12m練習塔位，4.2秒讀條與91.24秒原動作一次釋放；原作者錨點相對重基，3.6秒地面預告仍未驗證，精確原版數值/錄影節奏/音畫未驗收。Legacy預設不變。");
            if(Phase==Phase.P4Eyes){CoverageGaps.Add("龍眼換線/球成熟參數僅有觀察器，不完整實現伺服器血量回饋。");CoverageGaps.Add("魂之友誼/奉獻按5m真實受益者呈現；直接攻擊、普攻與地面攻擊按實際攻擊者右眼2748/左眼2749增益許可經共享預發門禁結算。週期攻擊權限的快照或每跳判定尚未校準，不以漏增益即死替代。17.49s與89.96s為固定參考練習時鐘，隨機點名分佈未校準。");}
            if(Phase==Phase.P5Thordan)CoverageGaps.Add("連線斷距32m為上游TODO值，罪罰選靶/淨化錯誤規則仍需原版實測；液態天獄殘留區啟閉沿用固定參考，週期傷害量與原版服務端tick尚未校準。");
            if(Phase==Phase.P5Thordan)CoverageGaps.Add(WrathProfile==WrathProfile.LegacyPractice?
                "Legacy首輪雷目標沿用60.4秒準備至68.6秒爆發的8.2秒視窗；尚未據影片/原生日誌校正，不稱已恢復原版預告。":
                "PinnedFirstTrio為獨立來源配置：50秒首輪訊號、53.7秒雷狀態至68.6秒爆發；固定作者位置/狀態窗重基到練習鍾，真實HP傷害量、影片動畫/音效/VFX同步和完整通關節奏尚未驗收。");
            if(Phase==Phase.P6Dragons)CoverageGaps.Add("雙龍5%血差、傳毒免疫時間及光暗吐息分配為訓練預設，待原版日誌核對。");
            if(Phase==Phase.P6Dragons&&WrothProfile==WrothFlameProfile.PinnedWrothFlames)CoverageGaps.Add("邪念之炎來源配置允許兩名無標記者交換搭檔，拒絕散開者承接與雙白圈交疊；保留練習兩人上限、原時點與導航分配。原作者只明確至少兩人；精確傷害、火抗降低、擊退數值、同場FFLogs與音畫節奏尚未閉環。");
            if(Phase==Phase.P7DragonKing)CoverageGaps.Add("炎/冰劍2056參數12A/12B按原觀察器提前6.2秒預告；無原生持續期依據，僅作為owned模型狀態保留到下一參數替換或實體清理，不宣稱原版永久時長。");
            Emit(0,"Phase","",PhaseName,new Vec2(),-1);
        }
        private Actor AddActor(string key,uint oid,Vec2 p,bool targetable=true) { var a=new Actor{Key=key,OID=oid,Position=p,Targetable=targetable};Actors.Add(a);return a; }
        private void BuildActors()
        {
            switch(Phase) {
            case Phase.P1Knights:AddActor("SerAdelphel",0x3139,new Vec2(-5,0));AddActor("SerGrinnaux",0x313A,new Vec2(5,0));AddActor("SerCharibert",0x313B,new Vec2(0,19),false);break;
            case Phase.P1PureHeart:AddActor("SerCharibert",0x313B,new Vec2(-11,0));break;
            case Phase.P2Thordan:AddActor("BossP2",0x313C,new Vec2());break;
            case Phase.P3Nidhogg:AddActor("BossP3",0x313D,new Vec2(),false);break;
            case Phase.P4Eyes:AddActor("LeftEyeP4",0x3141,new Vec2(10,0),false);AddActor("RightEyeP4",0x3142,new Vec2(-10,0),false);break;
            case Phase.P4Rescue:AddActor("SerCharibert",0x313B,new Vec2(-11,0),false);AddActor("Spear",0x2E22,new Vec2(2,0),false);AddActor("Haurchefant",0x333D,new Vec2(-2,0),false);break;
            case Phase.P5Thordan:AddActor("BossP5",0x3143,new Vec2(),false);break;
            case Phase.P6Dragons:AddActor("NidhoggP6",0x3144,new Vec2(-21,0),false);AddActor("HraesvelgrP6",0x3145,new Vec2(21,0),false);break;
            case Phase.P7DragonKing:AddActor("BossP7",0x3148,new Vec2(),false);break;
            }
        }
        public Actor FindActor(string key) { if(key=="Boss")return Actors.FirstOrDefault(a=>a.Key!="Haurchefant");return Actors.FirstOrDefault(a=>a.Key==key); }
        private string ActorKey(string key) { return FindActor(key)?.Key??key; }
        public CastState CurrentCast(string actorKey) { string key=ActorKey(actorKey);return Casts.LastOrDefault(c=>c.ActorKey==key&&c.StartedAt<=Time&&Time<c.EndsAt); }
        public void MovePlayer(int slot,Vec2 delta) { if(slot<0||slot>7||Paused||Failed||Cleared)return; var p=Party[slot];if(!p.Alive||!ProtectedPractice&&(p.StatusStacks.ContainsKey(3480)||p.StatusStacks.ContainsKey(3165)))return;if(p.PyreticUntil>Time&&delta.Length>0.001f)Fail(slot,"熱病期間移動");p.Position+=delta;CheckBoundary(p); }
        public void SetPlayerPosition(int slot,Vec2 position) { if(slot>=0&&slot<8){Party[slot].Position=position;Party[slot].Goal=position;} }
        public void ObservePlayerPosition(int slot,Vec2 position,Vec2? previous=null)
        {
            if(slot<0||slot>7||float.IsNaN(position.X)||float.IsNaN(position.Y)||float.IsInfinity(position.X)||float.IsInfinity(position.Y))return;
            var p=Party[slot];p.Position=position;
            if(Paused||Failed||Cleared||!p.Alive)return;
            if(previous.HasValue&&p.PyreticUntil>Time&&Vec2.Distance(previous.Value,position)>0.001f)Fail(slot,"熱病期間移動");
            CheckBoundary(p);
        }
        public void SetFacing(int slot,float radians) { if(slot>=0&&slot<8)Party[slot].Facing=radians; }
        public void MoveTowardsGoals(float dt,int exceptSlot=-1) { for(int i=0;i<8;i++)if(i!=exceptSlot){Vec2 d=Party[i].Goal-Party[i].Position;MovePlayer(i,d.Normalized*Math.Min(d.Length,Math.Max(0,dt)*MoveSpeed));} }
        private void CheckBoundary(PartyMember p) { if(IsSquare ? Math.Abs(p.Position.X)>ArenaRadius||Math.Abs(p.Position.Y)>ArenaRadius : p.Position.Length>ArenaRadius)Fail(p.Slot,"離開場地邊界"); }
        public void Mitigate(int slot,float duration=10) { if(slot>=0&&slot<8&&Party[slot].Alive)Party[slot].MitigationUntil=Time+duration; }
        public bool Provoke(int slot,string actorKey)
        {var a=FindActor(actorKey);if(slot<0||slot>1||a==null||!a.Targetable||!Party[slot].Alive||Paused)return false;a.TargetSlot=slot;Emit(0,"Provoke",actorKey,"挑釁："+Party[slot].Role,a.Position,slot);return true;}
        public void TankLimitBreak(int slot) { if(slot<0||slot>1||Paused||Failed||!Party[slot].Alive)return;LimitBreakUsed=true;lbUntil=Time+8;Emit(0,"TankLB",Party[slot].Role,"坦克極限技（訓練8秒窗）",Party[slot].Position,slot); }
        public void HealHaurchefant(float amount) { if(Phase==Phase.P4Rescue&&amount>0&&HaurchefantHP>0)HaurchefantHP=Math.Min(100,HaurchefantHP+amount); }
        public void Interrupt(int slot) { if(slot<0||slot>7||Paused)return;var cast=CurrentCast("SerAdelphel");if(cast!=null&&cast.Interruptible){interruptUntil=Time+4;Casts.Remove(cast);Emit(cast.ActionId,"CastCancel",cast.ActorKey,"打斷至聖",FindActor(cast.ActorKey)?.Position??new Vec2(),slot);Emit(0,"Interrupt",Party[slot].Role,"打斷至聖",Party[slot].Position,slot);} }
        public void ObserveBossHealth(string key,uint health,uint maximum)
        {
            if(maximum==0||health>maximum)return;
            if(key=="Haurchefant"){HaurchefantHP=100f*health/maximum;return;}
            var actor=FindActor(key);if(actor==null)return;
            float current=100f*health/maximum;
            if(current<actor.HP)DamageBoss(key,actor.HP-current);
        }
        public void DamageBoss(string key,float amount)
        {
            if(Paused||Failed||Cleared||amount<=0||float.IsNaN(amount)||float.IsInfinity(amount))return; var a=FindActor(key);if(a==null||!a.Targetable)return;
            if(Phase==Phase.P5Thordan&&key=="BossP5"&&Surrendered){Fail(-1,"托爾丹投降後繼續攻擊：停手條件失敗");return;}
            a.HP=Math.Max(0,a.HP-amount);
            if(Phase==Phase.P5Thordan&&key=="BossP5"&&a.HP<=3){if(a.HP<=0){Fail(-1,"托爾丹被擊殺而未保留投降（練習條件）");return;}Surrendered=true;Emit(26215,"Surrender",a.Key,"投降：立即停手",a.Position,-1);Schedule(Time+6,()=>CompletePhase());return;}
            if(a.HP>0)return;a.Targetable=false;Casts.RemoveAll(c=>c.ActorKey==a.Key);Emit(0,"CastCancel",a.Key,"施法者離場",a.Position,-1);
            if(key.StartsWith("Meteor"))
            {
                if(Phase==Phase.P5Thordan && Actors.Where(x=>x.Key.StartsWith("Meteor")).All(x=>x.HP<=0)) FinishP5Meteors(false);
                return;
            }
            if(Phase==Phase.P4Rescue&&key=="Spear") {if(!LimitBreakUsed||HaurchefantHP<=0||!pureHeartPassed){Fail(-1,"救援檢查：奧爾什方未存活、未使用坦克LB或未通過未校準純潔之心閾值");if(!ProtectedPractice||HaurchefantHP<=0)return;}RescueSucceeded=true;Emit(25367,"Rescue", "Haurchefant","救援完成",new Vec2(-2,0),-1);CompletePhase();}
            else if(Phase==Phase.P7DragonKing){Cleared=true;Paused=true;Emit(0,"Clear",a.Key,"龍詩絕境戰訓練擊破",a.Position,-1);}
            else if(Phase==Phase.P1Knights){if(Actors.Where(x=>x.Key!="SerCharibert").All(x=>x.HP<=0))CompletePhase();else Schedule(Time+3,()=>{if(Phase==Phase.P1Knights&&Actors.Where(x=>x.Key!="SerCharibert").Any(x=>x.HP>0))Fail(-1,"雙騎士擊破間隔超過3秒");});}
            else if(Phase==Phase.P4Eyes||Phase==Phase.P6Dragons){if(Actors.All(x=>x.HP<=0))CompletePhase();}
            else if(Phase!=Phase.P1PureHeart&&Phase!=Phase.P4Rescue)CompletePhase();
        }
        private void CompletePhase() { if(stageEnded||Failed||Cleared)return;stageEnded=true;Emit(0,"PhaseComplete","",PhaseName+"：階段條件完成，請選擇下一階段",new Vec2(),-1);Paused=true; }
        public bool PhaseComplete { get { return stageEnded; } }
        public bool NextPhase() { if(!stageEnded||(int)Phase>=8)return false;SelectPhase((Phase)((int)Phase+1));return true; }
        public bool ContinuePhasePreservingParty()
        {
            if(!stageEnded||(int)Phase>=8)return false;
            var members=Party.ToArray();var previousTime=Time;
            SelectPhase((Phase)((int)Phase+1));
            for(int i=0;i<members.Length;i++)
            {
                var p=members[i];Party[i]=p;
                foreach(var sid in p.StatusExpires.Keys.ToArray())p.StatusExpires[sid]=Math.Max(0,p.StatusExpires[sid]-previousTime);
                p.MeteorUntil=Math.Max(0,p.MeteorUntil-previousTime);
                p.MitigationUntil=Math.Max(0,p.MitigationUntil-previousTime);
                p.InvulnerableUntil=Math.Max(0,p.InvulnerableUntil-previousTime);
                p.KnockbackImmuneUntil=Math.Max(0,p.KnockbackImmuneUntil-previousTime);
                p.PyreticUntil=Math.Max(0,p.PyreticUntil-previousTime);
                p.AtonementUntil=Math.Max(0,p.AtonementUntil-previousTime);
                p.SwapLockedUntil=Math.Max(0,p.SwapLockedUntil-previousTime);
            }
            Paused=false;return true;
        }
        public void Advance(float dt)
        {
            if(Paused||Failed||Cleared||dt<=0||float.IsNaN(dt)||float.IsInfinity(dt))return;
            float end=Time+Math.Min(dt,10);
            while(Time<end&&!Paused&&!Failed&&!Cleared) { Time=Math.Min(end,Time+0.025f);Tick(); }
        }
        private void Tick()
        {
            TickSourceThordanPresentation();TickSourceGrinnauxPresentation();PrepareSourceHyperdimensional();PrepareSoulPlan();PreparePinnedSanctityChoice();
            foreach(var p in Party)foreach(int sid in p.StatusExpires.Where(kv=>kv.Value<=Time).Select(kv=>kv.Key).ToArray())ExpireStatus(p,sid);
            foreach(var e in Timeline)if(e.Component=="P7FlamesIceOfAscalon"&&!e.WarningPrepared&&Time>=Math.Max(0,e.At-6.2f))PrepareSwordWarning(e);
            foreach(var e in Timeline)if(!e.Prepared&&Time>=Math.Max(0,e.At-PreparationLead(e))){e.Prepared=true;Prepare(e);}
            foreach(var e in Timeline)if(!e.Done&&Time>=e.At){e.Done=true;Dispatch(e);}
            if(Phase==Phase.P4Eyes)
                for(int first=0;first<Party.Length;first++)
                    for(int second=first+1;second<Party.Length;second++)
                        if(Party[first].Alive&&Party[second].Alive&&Party[first].EyeColor!=""&&Party[second].EyeColor!="")SwapEyeTether(first,second);
            Casts.RemoveAll(c=>Time>=c.EndsAt||FindActor(c.ActorKey)?.HP<=0);
            TickSoulTethers();TickCounterGeirskoguls();TickAutoAttacks();
            for(int i=0;i<deferred.Count;i++)if(Time>=deferred[i].At){var a=deferred[i];deferred.RemoveAt(i--);a.Call();}
            TickPureHeartSpear();TickSourceSkyblind();TickPrison();SnapshotSourceWroth();SnapshotSourceMercy();
            foreach(var h in Hazards.ToArray())
            {
                if(h.Resolved){if(h.Label!="淨化池"&&Time>=h.PersistentFrom&&Time<h.PersistentUntil)foreach(var p in Party.Where(p=>p.Alive&&h.Contains(p.Position)))Fail(p.Slot,h.Label+"：進入殘留危險區");continue;}
                if(wrothDeadTargets.Contains(h)||SuppressPinnedDeadTarget(h)){h.Resolved=true;continue;}
                if(h.ContactOrb){TickEyeOrb(h);continue;}
                if(!TrackStrengthSource(h))continue;
                if(h.FollowNearestActor!=""&&FindActor(h.FollowNearestActor) is { } nearestSource)
                {
                    var target=Party.Where(p=>p.Alive&&(h.NearestAllowedMask&(1<<p.Slot))!=0).OrderBy(p=>(h.NearestFarthest?-1:1)*Vec2.Distance(p.Position,nearestSource.Position)).ThenBy(p=>p.Slot).ElementAtOrDefault(h.NearestRank);
                    if(target==null){h.Resolved=true;continue;}
                    h.TargetSlot=target.Slot;h.Origin=nearestSource.Position;
                }
                if(h.FollowActorTarget!="")h.TargetSlot=FindActor(h.FollowActorTarget)?.TargetSlot??h.TargetSlot;
                if(h.FollowTarget&&h.TargetSlot>=0)h.Origin=Party[h.TargetSlot].Position;
                if(h.FollowFacing&&h.TargetSlot>=0)h.Facing=Vec2.Angle(Party[h.TargetSlot].Position-h.Origin);
                if(h.AllowOppositeBreath)
                {
                    var partner=Hazards.Where(other=>other.ActionId is 27958 or 27959&&other.ActionId!=h.ActionId&&other.Resolve==h.Resolve&&other.TargetSlot>=0&&Party[other.TargetSlot].Alive)
                        .OrderBy(other=>Vec2.Distance(Party[other.TargetSlot].Position,Party[h.TargetSlot].Position)).FirstOrDefault();
                    h.ExemptMask=partner!=null?1<<partner.TargetSlot:0;
                }
                if(Time>=h.Resolve){h.Resolved=true;ResolveHazard(h);}
            }
            BreakStretchedChains();
            Hazards.RemoveAll(h=>h.Resolved&&Time>Math.Max(h.Resolve+0.5f,h.PersistentUntil));
            if(Phase==Phase.P5Thordan)
                foreach(var pool in Hazards.Where(h=>h.Label=="淨化池"&&!h.Consumed&&Time>=h.ReadyAt).ToArray())
                {
                    var member=Party.FirstOrDefault(p=>p.Alive&&p.Doom&&pool.Contains(p.Position));
                    if(member==null)continue;
                    ObserveStatus(member.Slot,2976,0,0);member.Status="死宣已淨化";
                    pool.Consumed=true;pool.Resolved=true;pool.PersistentUntil=Time;
                }
        }
        private void Schedule(float at,Action action) { deferred.Add(new ActionAt{At=at,Call=action}); }
        private static float PreparationLead(MechanicEvent e)
            => e.Component switch
            {
                "P6WrothFlames" when e.Name.StartsWith("Cross ") => 5,
                "P6WrothFlames" when e.Name=="Line" => 5.96f,
                "P3Drachenlance" => 3.5f,
                "P6HotWingTail" => 6.5f,
                "P6HallowedWings" => 7.03f,
                "P6SpreadingEntangledFlames" => 23.09f,
                "P6Wyrmsbreath" => e.Name.EndsWith("2")?7.18f:7.19f,
                "P6SwirlingBlizzard" => 7,
                "P7ExaflaresEdge" when e.Name=="Exaflares 1" => 6.9f,
                "P7AkhMornsEdge" when e.Name=="Towers 1" => 6.7f,
                "P7GigaflaresEdge" => e.Name.EndsWith("1")?9:e.Name.EndsWith("2")?13:17,
                "P7MornAfahsEdge" when e.Name.EndsWith("1") => 10.7f,
                _ => 3,
            };
        private float CastDuration(MechanicEvent start)
        {
            if(start.Duration>0)return start.Duration;
            foreach(var e in Timeline.Where(e=>e.At>start.At&&ActorKey(e.ActorKey)==ActorKey(start.ActorKey)).OrderBy(e=>e.At))
            {
                if(e.Kind=="CastStart")break;
                if(e.Group==start.Group&&(e.Kind=="CastEnd"||start.ActionId==25296&&e.Name=="Heal"))return e.At-start.At;
            }
            return 0;
        }
        private MechanicEvent MatchingCastStart(MechanicEvent end)
        {
            var previous=Timeline.Where(e=>e.At<end.At&&ActorKey(e.ActorKey)==ActorKey(end.ActorKey)&&(e.Kind=="CastStart"||e.Kind=="CastEnd")).OrderByDescending(e=>e.At).FirstOrDefault();
            return previous!=null&&previous.Kind=="CastStart"&&previous.Group==end.Group?previous:null;
        }
        private int SelectCastAction(MechanicEvent cast)
        {
            if(cast.ChosenAction!=0)return cast.ChosenAction;
            if(cast.ActionId==27954||cast.ActionId==27956)
            {
                var dark=Timeline.FirstOrDefault(e=>e.Kind=="CastStart"&&e.Group==cast.Group&&e.ActionId==27954);
                var light=Timeline.FirstOrDefault(e=>e.Kind=="CastStart"&&e.Group==cast.Group&&e.ActionId==27956);
                if(dark!=null&&light!=null)
                {
                    if(dark.ChosenAction==0&&light.ChosenAction==0)
                    {
                        int branch=random.Next(3);
                        dark.ChosenAction=branch==2?27954:27955;light.ChosenAction=branch==1?27956:27957;
                    }
                    else if(dark.ChosenAction==0)dark.ChosenAction=light.ChosenAction==27956?27955:random.Next(2)==0?27954:27955;
                    else if(light.ChosenAction==0)light.ChosenAction=dark.ChosenAction==27954?27957:random.Next(2)==0?27956:27957;
                    return cast.ChosenAction;
                }
            }
            if(cast.Alternatives.Contains(",")){int[] choices=cast.Alternatives.Split(',').Select(int.Parse).ToArray();return cast.ChosenAction=choices[random.Next(choices.Length)];}
            return cast.ActionId;
        }
        private int MechanicCastAction(float resolvesAt,string actorKey,params int[] choices)
        {
            var cast=Timeline.Where(e=>e.Kind=="CastStart"&&e.At<resolvesAt&&ActorKey(e.ActorKey)==actorKey&&choices.Contains(e.ActionId)).OrderByDescending(e=>e.At).FirstOrDefault();
            return cast==null?0:SelectCastAction(cast);
        }
        private int AutoAttackAction(Actor actor)
        {
            switch(actor.Key){case "SerAdelphel":return Phase==Phase.P1Knights?28531:0;case "SerGrinnaux":return Phase==Phase.P1Knights?28532:0;case "BossP2":return 25531;case "BossP3":return 26416;case "LeftEyeP4":case "RightEyeP4":return 26811;case "NidhoggP6":return 27946;case "HraesvelgrP6":return 27938;default:return 0;}
        }
        private void TickAutoAttacks()
        {
            if(!EnableNominalAutoAttacks||NominalAutoAttackInterval<=0||float.IsNaN(NominalAutoAttackInterval)||float.IsInfinity(NominalAutoAttackInterval))return;
            float interval=Math.Max(.25f,NominalAutoAttackInterval);
            foreach(var actor in Actors)
            {
                int aid=AutoAttackAction(actor);if(aid==0)continue;
                if(!actor.Targetable||actor.HP<=0||Surrendered||CurrentCast(actor.Key)!=null){nextAutoAttack[actor.Key]=Time+interval;continue;}
                if(!nextAutoAttack.TryGetValue(actor.Key,out float next)){nextAutoAttack[actor.Key]=Time+interval;continue;}
                if(Time<next)continue;
                // No accumulated attack debt after downtime, pause, or casting.
                nextAutoAttack[actor.Key]=Time+interval;
                int target=actor.TargetSlot;if(target<0||target>=Party.Length||!Party[target].Alive)continue;
                actor.Facing=Vec2.Angle(Party[target].Position-actor.Position);
                var cue=Emit(aid,"AutoAttack",actor.Key,"普攻（練習間隔）",actor.Position,target);cue.Facing=actor.Facing;cue.HasFacing=true;
            }
        }
        private Cue Emit(int aid,string kind,string actor,string label,Vec2 position,int target) { var source=FindActor(actor);uint sourceOID=aid==26810?13119u:aid==26821?0x333Du:aid==26822?0x333Eu:source?.OID??0;var cue=new Cue{At=Time,ActionId=aid,Kind=kind,ActorKey=actor,Label=label,Position=position,TargetSlot=target,TargetKey=target>=0?Party[target].Role:"",Sequence=sequence++,OriginalTimingVerified=false,SourceActorOID=sourceOID,MissingSourceActor=sourceOID!=0&&source==null};Cues.Add(cue);return cue; }
        private void Fail(int slot,string reason)
        {
            if(Failures.Any(f=>f.Slot==slot&&f.Reason==reason&&Time-f.At<0.5f))return;
            Failures.Add(new Failure{At=Time,Slot=slot,Reason=reason});Emit(0,"Failure","",reason,slot>=0?Party[slot].Position:new Vec2(),slot);
            if(!TrainingAssist&&!ProtectedPractice){Failed=true;FailureReason=reason;Paused=true;if(slot>=0){Party[slot].HP=0;Party[slot].Alive=false;}}
        }
        private void ResolveHazard(Hazard h)
        {
            if(IsPinnedFirstHazard(h)&&h.ActionId==27530&&h.TargetSlot>=0)h.Length=Vec2.Distance(h.Origin,Party[h.TargetSlot].Position);
            var resolvedCue=Emit(h.ActionId,"Resolve",h.ActorKey,h.Label,h.Origin,h.TargetSlot);
            resolvedCue.AssociatedHazard=h;
            resolvedCue.NativeCastAlreadyPresented=h.NativeCastAlreadyPresented;
            // Helper emitters must retain their own resolved direction. Four
            // simultaneous baits at one origin are not the caster's one facing.
            resolvedCue.Facing=h.Facing;resolvedCue.HasFacing=h.Shape==Shape.Rect||h.Shape==Shape.Cone||h.Shape==Shape.Cross;
            var inside=wrothHits.TryGetValue(h,out var flameHits)?flameHits:IsCounterGeirskogul(h)?CounterGeirskogulHits(h):SoulState(h)!=null?SoulHits(h):Party.Where(p=>p.Alive&&(h.Shape==Shape.Knockback||IsPinnedFirstHazard(h)&&h.ActionId==27530&&p.Slot==h.TargetSlot||h.Contains(p.Position))).ToArray();
            if(h.IsWildCharge&&FindActor("NidhoggP6") is { } dark&&FindActor("HraesvelgrP6") is { } light)
                inside=inside.Where(p=>(Vec2.Distance(p.Position,dark.Position)<Vec2.Distance(p.Position,light.Position))==(h.ActionId==27966)).ToArray();
            resolvedCue.ResolvedHitSlots=inside.Where(p=>(h.AllowOppositeBreath||(h.ExemptMask&(1<<p.Slot))==0)&&(h.Shape!=Shape.Gaze||Vec2.Dot(Vec2.Direction(p.Facing),(h.Origin-p.Position).Normalized)>0)).Select(p=>p.Slot).ToArray();
            h.ResolvedHitSlots=resolvedCue.ResolvedHitSlots;
            ResolveStrengthBash(h,resolvedCue.ResolvedHitSlots);
            if(ResolveSourceWroth(h,inside))return;
            if(ResolveCounterGeirskogul(h,inside,resolvedCue))return;
            if(ResolveSoulHazard(h,inside,resolvedCue))return;
            if(ResolvePinnedWrath(h,inside,resolvedCue))return;
            if(ResolveSourceHyperdimensional(h,inside))return;
            if(h.ActionId==25369)
                foreach(var member in inside)
                {
                    if(member.Status=="光翼已承接")Fail(member.Slot,"重複承接光翼");
                    member.Status="光翼已承接";
                    if(SourcePureHeart&&Phase==Phase.P1PureHeart){MarkSourceSkyblind(h,member.Slot);continue;}
                    if(Hazards.Any(other=>other.ActionId==25370&&other.BaitedSlot==member.Slot&&Math.Abs(other.Resolve-h.Resolve-2.5f)<.001f))continue;
                    var puddle=H(Shape.Circle,25370,"天之盲目落點",member.Position,h.Resolve+2.5f,3);
                    puddle.BaitedSlot=member.Slot;
                    puddle.Evidence="Actual Brightwing hits with the retained 2.5-second rehearsal puddle delay; original Skyblind expiration remains uncalibrated.";
                }
            if(h.IsWildCharge){ResolveWildCharge(h,inside);return;}
            if(h.Label=="淨化池")return;
            if(h.Shape==Shape.Tower||h.Shape==Shape.Stack) {
                if(inside.Length<h.RequiredCount||inside.Length>h.MaxCount)Fail(-1,h.Label+"：人數錯誤（"+inside.Length+"/"+h.RequiredCount+"）");
                foreach(var p in inside) {
                    if((h.AllowedMask&(1<<p.Slot))==0||h.TankOnly&&p.Slot>1||h.RequiredEyeColor!=""&&p.EyeColor!=h.RequiredEyeColor)Fail(p.Slot,h.Label+"：角色/狀態不允許承接");
                    // Four simultaneous two-person stacks cannot reuse one soaker.
                    // Read the current target positions, including stacks not yet
                    // visited by Tick, so list order cannot hide overlapping hits.
                    if(h.ActionId==25575&&Hazards.Count(other=>other.ActionId==25575&&other.Shape==Shape.Stack&&Math.Abs(other.Resolve-h.Resolve)<.001f&&other.TargetSlot>=0&&Vec2.Distance(p.Position,Party[other.TargetSlot].Position)<=other.Radius)>1)
                        Fail(p.Slot,h.Label+"：同時承接多個分攤");
                }
                return;
            }
            if(h.Shape==Shape.Gaze){foreach(var p in Party.Where(p=>p.Alive))if(Vec2.Dot(Vec2.Direction(p.Facing),(h.Origin-p.Position).Normalized)>0)Fail(p.Slot,h.Label+"：面向凝視源");return;}
            if(h.Shape==Shape.Knockback){foreach(var p in Party.Where(p=>p.Alive)){if(ProtectedPractice||p.KnockbackImmuneUntil>Time||h.ActionId==25308&&ConfirmedKnockbackImmunity?.Invoke(p.Slot)==true)continue;p.Position+=(p.Position-h.Origin).Normalized*h.KnockbackDistance;CheckBoundary(p);}return;}
            if(h.Shape==Shape.Spread){foreach(var p in inside)if(p.Slot!=h.TargetSlot)Fail(p.Slot,h.Label+"：分散重疊");return;}
            foreach(var p in inside) {
                if((h.ExemptMask&(1<<p.Slot))!=0)continue;
                if(h.TargetSlot==p.Slot&&(h.Label.Contains("誘導")||h.Label.Contains("坦克"))){if(h.Label.Contains("坦克")&&(p.Slot>1||p.MitigationUntil<Time&&!p.ObservedDamageReduction))Fail(p.Slot,h.Label+"：非坦克或未減傷");if(h.ActionId==25541&&p.HeavenlyHeelVulnerable)Fail(p.Slot,"天踵後未換坦：原目標繼續承接阿斯卡隆之威");if(h.ActionId==25543)p.HeavenlyHeelVulnerable=true;continue;}
                Fail(p.Slot,h.Label+"：命中");
            }
        }
        private Hazard H(Shape shape,int aid,string name,Vec2 origin,float at,float radius=0,float inner=0,float facing=0,float length=0,float width=0,float angle=0,int target=-1,int required=1)
        {var h=new Hazard{Shape=shape,ActionId=aid,Label=name,Origin=origin,Start=Time,Resolve=at,Radius=radius,InnerRadius=inner,Facing=facing,Length=length,HalfWidth=width,HalfAngle=angle,TargetSlot=target,RequiredCount=required,ActorKey=SourceActorKey(aid)};Hazards.Add(h);return h;}
        private string SourceActorKey(int aid)
        {
            switch(aid)
            {
                case 25306:case 25307:case 25308:case 25302:case 25365:return "SerGrinnaux";
                case 25297:case 25294:case 25301:case 25300:case 25296:return "SerAdelphel";
                case 25309:case 25310:case 25316:return "SerCharibert";
                case 25304:case 25305:return "AetherialTear";
                case 25295:return "Brightsphere";
                case 25541:case 25543:case 25542:return Phase==Phase.P5Thordan?"BossP5":"BossP2";
                case 25556:return "SerIgnasse";
                case 25565:return "SerPaulecrain";
                case 25570:return "SerAdelphel";
                case 25571:return "SerZephirin";
                case 25577:return "HolyComet";
                case 26378:case 26382:case 26383:case 26384:case 26385:case 26391:case 26392:case 26393:case 26394:return "NidhoggDrake";
                case 26388:case 26389:case 26390:return "BossP3";
                case 26396:return "BossP3";
                case 26815:case 26816:return "AzurePrice";
                case 26817:case 26818:return "GildedPrice";
                case 26820:return "NidhoggDrake";
                case 29346:return "SerPaulecrain";
                case 27530:return "SerVellguine";
                case 27531:case 27537:return "Vedrfolnir";
                case 27533:return "Darkscale";
                case 27534:return "Vidofnir";
                case 27539:return "SerZephirin";
                case 27966:case 27972:case 27974:case 27975:return "NidhoggP6";
                case 27967:case 27970:return "HraesvelgrP6";
                case 26409:return "ScarletPrice";
                default:return "Helper";
            }
        }
        private Vec2 Ring(float a,float radius=15) { return Vec2.Direction(a)*radius; }
        private int[] Shuffle(IEnumerable<int> slots) { return slots.OrderBy(x=>random.Next(int.MaxValue)).ToArray(); }
        private void Spread(int aid,string name,float at,float radius,IEnumerable<int> slots=null) {foreach(int i in slots??Enumerable.Range(0,8)){var h=H(Shape.Spread,aid,name,Party[i].Position,at,radius,target:i);h.FollowTarget=true;}}
        private void Stack(int aid,string name,float at,float radius,int target,int count) {var h=H(Shape.Stack,aid,name,Party[target].Position,at,radius,target:target,required:count);h.FollowTarget=true;}
        private void Cone(int aid,string name,float at,Vec2 origin,int target,float radius,float degrees) {var h=H(Shape.Cone,aid,name,origin,at,radius,facing:Vec2.Angle(Party[target].Position-origin),angle:degrees*(float)Math.PI/180,target:target);h.FollowFacing=true;}
        private void Raidwide(int aid,string name,string sourceKey="Boss",bool alreadyPresented=false) {var actor=FindActor(sourceKey);var cue=Emit(aid,"Raidwide",actor?.Key??sourceKey,name,actor?.Position??new Vec2(),-1);if(sourceKey=="Helper")cue.SourceActorOID=0x233C;cue.NativeCastAlreadyPresented=alreadyPresented;if(cue.MissingSourceActor){const string gap="原始AID26810怨念來源為Estinien(OID13119/c0501)；人族外觀及面部動畫尚未恢復，保留來源事件，不以龍眼或龍神代演。";if(!CoverageGaps.Contains(gap))CoverageGaps.Add(gap);}}
        private void AddSpec(int phase,float at,float duration,int aid,string kind,string actor,string name,string group,string component,string alternatives)
        {if(phase==(int)Phase)Timeline.Add(new MechanicEvent{At=at,Duration=duration,ActionId=aid,Kind=kind,ActorKey=actor,Name=name,Group=group,Component=component,Alternatives=alternatives});}
        private void Prepare(MechanicEvent e) { PrepareMechanic(e); }
        private void Dispatch(MechanicEvent e) { DispatchMechanic(e); }
        private void PrepareMechanic(MechanicEvent e)
        {
            if(e.Kind=="CastStart")return;
            var actor=FindActor(e.ActorKey)??FindActor("Boss"); Vec2 o=actor?.Position??new Vec2();
            float t=e.At; string c=e.Component,n=e.Name;
            if(e.Kind=="CastEnd")
            {
                var precedingCast=e.ActionId==0&&(Phase==Phase.P1Knights||e.Group=="P6WrothFlames"&&e.Name=="Stack start")?MatchingCastStart(e):null;
                var castAction=precedingCast!=null?SelectCastAction(precedingCast):e.ActionId;
                switch(castAction)
                {
                    case 25306:
                        H(Shape.Donut,25306,"空維斬",o,t,70,6);
                        if(Phase==Phase.P1Knights&&e.Group=="Heavensblaze")
                        {Vec2 source=FindActor("SerAdelphel").Position;var bash=H(Shape.Rect,25297,"聖盾猛擊坦克誘導",source,t,facing:Vec2.Angle(Party[0].Position-source),length:80,width:4,target:0);bash.FollowFacing=true;for(int hit=0;hit<6;hit++)Cone(25299,"聖劍舞坦克",t+0.8f+hit*.8f,source,0,16,45);}
                        break;
                    case 25307:H(Shape.Circle,25307,"滿維斬",o,t,6);break;
                    case 25309:
                    {
                        Stack(25309,"天火分攤",t,4,2,7);
                        var bash=Cues.LastOrDefault(cue=>cue.Kind=="Resolve"&&cue.ActionId==25297&&cue.At<t);
                        if(Phase==Phase.P1Knights&&e.Group=="Heavensblaze"&&bash is {TargetSlot:>=0}&&bash.TargetSlot<Party.Length)
                            Hazards[Hazards.Count-1].AllowedMask&=~(1<<bash.TargetSlot);
                        break;
                    }
                    case 25308:H(Shape.Knockback,25308,"堅定信仰·擊退16m",o,t);break;
                    case 25543:
                    {
                        var castCue=Cues.LastOrDefault(cue=>cue.Kind=="CastStart"&&cue.ActionId==25543&&cue.ActorKey==actor?.Key&&Math.Abs(cue.ReleaseAt-t)<.01f);
                        TankBuster(25543,"天踵坦克死刑",t,castCue?.TargetSlot??actor?.TargetSlot??0,3);
                        if(castCue!=null)
                        {
                            var buster=Hazards[Hazards.Count-1];castCue.AssociatedHazard=buster;
                            buster.NativeCastAlreadyPresented=castCue.NativeCastAlreadyPresented;
                        }
                        break;
                    }
                    case 27974:
                    {
                        Stack(27974,"死亡輪迴",t,6,2,8);
                        var castCue=Cues.LastOrDefault(cue=>cue.Kind=="CastStart"&&cue.ActionId==27974&&cue.ActorKey==actor?.Key&&Math.Abs(cue.ReleaseAt-t)<.01f);
                        if(castCue!=null)
                        {
                            var stack=Hazards[Hazards.Count-1];castCue.AssociatedHazard=stack;
                            stack.NativeCastAlreadyPresented=castCue.NativeCastAlreadyPresented;
                        }
                        break;
                    }
                    case 27966:PrepareWildCharges(t);break;
                }
                if(e.ActionId==0&&e.Name=="Knockback"&&castAction!=25308)H(Shape.Knockback,25308,"堅定信仰",FindActor("SerGrinnaux")?.Position??new Vec2(),t);
                if(e.Group=="EmptyFullDimension"&&e.Name=="Donut/circle"&&castAction is not (25306 or 25307))
                { bool outside=random.Next(2)==0;H(outside?Shape.Circle:Shape.Donut,outside?25307:25306,outside?"滿維斬":"空維斬",FindActor("SerGrinnaux")?.Position??o,t,outside?6:70,outside?0:6); }
                if(Phase==Phase.P1Knights&&castAction is (25306 or 25307 or 25308 or 25309))
                {
                    var castCue=Cues.LastOrDefault(cue=>cue.Kind=="CastStart"&&cue.ActionId==castAction&&cue.ActorKey==ActorKey(e.ActorKey)&&Math.Abs(cue.ReleaseAt-t)<.01f);
                    var hazard=Hazards.LastOrDefault(h=>h.ActionId==castAction&&h.ActorKey==ActorKey(e.ActorKey)&&Math.Abs(h.Resolve-t)<.01f);
                    if(castCue!=null&&hazard!=null){castCue.AssociatedHazard=hazard;hazard.NativeCastAlreadyPresented=castCue.NativeCastAlreadyPresented;}
                }
            }
            if(c=="HyperdimensionalSlash")
            {
                o=FindActor("SerGrinnaux")?.Position??o;int[] marked=HyperdimensionalTargets(t);
                foreach(int i in marked){var h=H(Shape.Rect,25303,"超維斬誘導",o,t,facing:Vec2.Angle(Party[i].Position-o),length:70,width:4,target:i);h.FollowFacing=true;Party[i].Status="超維斬標記";}
                int rest=HyperdimensionalConeTarget(t,marked);Cone(25582,"超維斬扇形誘導",t,o,rest,40,60);
                if(SourcePureHeart){var cone=Hazards.Last();cone.RequiredCount=cone.MaxCount=4;cone.AllowedMask=Enumerable.Range(0,8).Where(slot=>!marked.Contains(slot)).Aggregate(0,(mask,slot)=>mask|(1<<slot));}
                Schedule(t,()=>{foreach(int i in marked){Vec2 tear=o+(Party[i].Position-o).Normalized*20;var h=H(Shape.Circle,25304,"以太裂隙（9m）",tear,t+0.1f,9);h.PersistentUntil=90;if(Hazards.Any(other=>other!=h&&other.ActionId==25304&&Vec2.Distance(other.Origin,tear)<9))Fail(-1,"以太裂隙相距過近（9m待驗證值）");}});
            }
            if(c=="ShiningBladeExecution")TankBuster(25301,"處決坦克死刑",t,0,5);
            // P1/P2 charge paths are generated at their starting cast, not flattened into a final marker.
            if(c=="HeavensflameAOE") { Spread(25311,"天火",t,10);Schedule(t,CheckChains); }
            if(c.Contains("Brightwing"))
            {
                for(int rank=0;rank<2;rank++)
                {
                    var wing=H(Shape.Cone,25369,"光翼誘導",o,t,18,angle:(float)Math.PI/12);
                    wing.FollowNearestActor="SerCharibert";wing.NearestRank=rank;wing.FollowFacing=true;
                }
            }
            if(c=="P2AscalonsMercyConcealed"||c=="P5WrathOfTheHeavensAscalonsMercyRevealed")foreach(var p in Party)Cone(c.StartsWith("P2")?25545:25547,"阿斯卡隆之慈悲誘導",t,o,p.Slot,50,15);
            if(c=="P2AscalonMight"||c=="P5AscalonMight") {for(int i=0;i<3;i++){Cone(25541,"阿斯卡隆之威坦克",t-2.4f+i*1.2f,o,actor?.TargetSlot??0,50,30);Hazards[Hazards.Count-1].FollowActorTarget=actor?.Key??"";}Schedule(t+.1f,()=>{foreach(var p in Party)p.HeavenlyHeelVulnerable=false;});}
            if(c.Contains("HeavyImpact"))PrepareRings(e);
            if(c=="P2StrengthOfTheWard2SpreadStack")
            {
                int[] leap=Shuffle(Enumerable.Range(2,6)).Take(3).ToArray();Spread(25565,"蒼穹之躍",t,24,leap);
                int stack=Enumerable.Range(2,6).First(i=>!leap.Contains(i));Stack(25551,"龍之怒分攤",t,8,stack,5);
                for(int i=0;i<2;i++) {Vec2 from=new Vec2(i==0?-20:20,14);var h=H(Shape.Rect,25297,"聖盾猛擊坦克誘導",from,t,facing:Vec2.Angle(Party[i].Position-from),length:50,width:4,target:i);h.FollowFacing=true;}
                for(int i=0;i<3;i++)H(Shape.Circle,25564,"空間崩壞",Ring(i*2.0944f,12),t,9);
                PrepareStrengthBladedance(t);
            }
            if(c=="P2StrengthOfTheWard2Towers")for(int i=0;i<8;i++)H(Shape.Tower,25567,"信仰塔",Ring(i*(float)Math.PI/4,15),t,3).MaxCount=1;
            if(c=="P2SanctityOfTheWard1Gaze"||c=="P5DeathOfTheHeavensGaze"&&n=="Gaze")
            {H(Shape.Gaze,25553,"龍之眼",o,t,100);H(Shape.Gaze,25554,"龍之榮光",GazeEyePosition,t,100);}
            if(c=="P2SanctityOfTheWard2HiemalStorm")
            {
                // Pinned DSW2Enums:123 identifies all four DPS or all four supports.
                // P2SanctityOfTheWard2:22 identifies a two-man stack, radius 7.
                // The seeded choice is an exercise branch, not recovered server RNG.
                bool dps=random.Next(2)==0;
                foreach(int slot in Enumerable.Range(dps?4:0,4)) {
                    var storm=H(Shape.Stack,25575,"冰霜風暴兩人分攤",Party[slot].Position,t,7,target:slot,required:2);
                    storm.MaxCount=2;storm.FollowTarget=true;
                    storm.Evidence="Pinned P2SanctityOfTheWard2:22 two-man stack; DSW2Enums:123 radius7 and four DPS or four T/H targets. Role branch and snapshot clock are scenario assumptions; no prescribed partner.";
                }
                for(int i=0;i<4;i++)H(Shape.Circle,28591,"天之樁",Ring((i+0.5f)*(float)Math.PI/2,16),t,7);
                H(Shape.Donut,28592,"天之樁環形",new Vec2(),t,30,15);
            }
            if(c=="P2SanctityOfTheWard2Towers1") {PrepareSanctityTowers(t);PrepareMeteors(t);}
            if(c=="P2SanctityOfTheWard2Knockback")H(Shape.Knockback,25308,"堅定信仰",new Vec2(),t);
            if(c=="P2SanctityOfTheWard2Towers2")for(int i=0;i<8;i++)H(Shape.Tower,28651,"隕石二塔",Ring(i*(float)Math.PI/4,15),t,3).MaxCount=1;
            if(c=="P3GnashAndLash")
            {bool circle=gnashCount++%2==0;H(circle?Shape.Circle:Shape.Donut,circle?26389:26390,circle?"牙輪":"尾輪",o,t,circle?8:40,circle?0:8);if(n.Contains("Towers"))PrepareDiveTowers(n.Contains("1")?1:3,t);}
            if(c=="P3DiveFromGrace") {if(n.Contains("Jump"))PrepareJump(n.Contains("2")?2:3,t);if(n=="Towers 2")PrepareDiveTowers(2,t);}
            if(c=="P3Geirskogul"&&n!="Dive resolve")for(int i=0;i<3;i++) {Vec2 source=Ring(i*2.0944f,14);int target=Party.OrderBy(p=>Vec2.Distance(p.Position,source)).First().Slot;var h=H(Shape.Rect,26378,"武神槍誘導",source,t+4.5f,facing:Vec2.Angle(Party[target].Position-source),length:62,width:4);}
            if(c=="P3Drachenlance")H(Shape.Cone,26380,"龍槍",o,t,13,facing:Vec2.Angle(Party[0].Position-o),angle:(float)Math.PI/4);
            if(c=="P3DarkdragonDiveCounter"&&n=="Towers") {int[] counts=Shuffle(new[]{1,2,2,3});for(int i=0;i<4;i++){var h=H(Shape.Tower,26390+counts[i],"人頭塔 "+counts[i],Ring((i+0.5f)*(float)Math.PI/2,12),t,5,required:counts[i]);h.MaxCount=counts[i];}}
            if(c=="P3SoulTether"&&SoulProfile==SoulTetherProfile.LegacyPractice)for(int i=0;i<2;i++)TankBuster(26396,"靈魂連線坦克",t,i,5);
            if(c=="P4Hatebound"&&n.StartsWith("Pop"))PrepareEyeOrbs(t,n.Contains("yellow"));
            if(c=="P4MirageDive")
            {foreach(var p in Party.Where(p=>p.EyeColor=="Red").Take(2)){Spread(26820,"幻象衝",t,4,new[]{p.Slot});int slot=p.Slot;Schedule(t,()=>RecordMirageHit(slot));}}
            if(c=="P5WrathOfTheHeavensSkywardLeap")PreparePinnedWrathPlan();
            if(c=="P5WrathOfTheHeavensSpiralPierce")
            {int[] targets=Shuffle(Enumerable.Range(0,8));if(WrathProfile==WrathProfile.PinnedFirstTrio)return;Spread(29346,"蒼穹之躍",t,24,new[]{targets[0]});for(int i=0;i<2;i++){Vec2 source=new Vec2(i==0?-20:20,18);var h=H(Shape.Rect,27530,"螺旋槍誘導",source,t,facing:Vec2.Angle(Party[targets[i+1]].Position-source),length:50,width:8,target:targets[i+1]);h.FollowFacing=true;}}
            if(c=="P5WrathOfTheHeavensTwister"&&n=="Twisters")foreach(var p in Party){var h=H(Shape.Circle,27532,"旋風",p.Position,t+0.5f,2);h.PersistentUntil=t+5;}
            if(c=="P5WrathOfTheHeavensEmptyDimension"&&n=="Trio 1 resolve")H(Shape.Donut,25306,"空維斬",new Vec2(0,-8),t,70,6);
            if(c=="P5Cauterize1"&&n=="Green marker bait")PrepareWrathBaits(t);
            if(c=="P5TwistingDive") {H(Shape.Rect,27531,"旋轉俯衝",new Vec2(0,-30),t,length:60,width:5);H(Shape.Rect,27533,"龍炎俯衝",new Vec2(-30,0),t,facing:(float)Math.PI/2,length:48,width:10);H(Shape.Rect,27539,"聖槍",new Vec2(30,10),t,facing:-(float)Math.PI/2,length:50,width:5);}
            if(c=="P5DeathOfTheHeavensLightningStorm")Spread(25549,"雷暴",t,5);
            if(c=="P5DeathOfTheHeavensHeavensflame")
            {if(n=="Knockback")H(Shape.Knockback,25308,"天火擊退",new Vec2(),t);else {Spread(25311,"天火",t,10);Schedule(t,()=>{CheckChains();foreach(var p in Party.Where(p=>p.Doom))Fail(p.Slot,"死之宣告未淨化");});}}
            if(c=="P6SwirlingBlizzard")H(Shape.Donut,27960,"旋轉暴風雪",new Vec2(),t,35,20);
            if(c=="P6Wyrmsbreath")PrepareWyrmsbreath(t,n.EndsWith("2"));
            if(c=="P6AkhAfah") {Stack(27972,"聖龍吐息分攤",t,4,2,4);Stack(27970,"邪龍吐息分攤",t,4,3,4);Schedule(t,CheckDragonHP);}
            if(c=="P6HallowedWings"||c=="P6HotWingTail"&&e.Group=="P6HallowedWingsPlume2")PrepareWings(t,e.Group.Contains("2"));
            if(c=="P6WrothFlames")
            {
                if(n=="Line")
                {
                    var line=H(Shape.Rect,27967,"聖龍俯衝",new Vec2(-30,0),t,facing:(float)Math.PI/2,length:80,width:11);
                    PlaceActor(FindActor("HraesvelgrP6"),line.Origin,line.Facing,"聖龍俯衝入口");
                }
                else foreach(var origin in WrothCrossOrigins(n))H(Shape.Cross,26409,"邪念之炎",origin,t,length:44,width:3);
            }
            if(c=="P6AkhMorn")Stack(27975,"死亡輪迴連擊",t,6,2,8);
            if(c=="P6HotWingTail"&&n=="Sides/center")PrepareHotWing(t);
            if(c=="P6SpreadingEntangledFlames") {int[] slots=Shuffle(Enumerable.Range(0,8));Spread(29739,"散開之炎",t,5,slots.Take(4));for(int i=4;i<6;i++){Stack(29740,"纏繞之炎",t,4,slots[i],2);var h=Hazards[Hazards.Count-1];h.MaxCount=2;h.AllowedMask=(1<<slots[i])|(1<<slots[i+2]);}PrepareSourceWroth(t);}
            if(c=="P6Touchdown") {H(Shape.Proximity,28903,"俯衝落地距離衰減（上游20m待驗證）",new Vec2(),t,20);H(Shape.Proximity,28903,"俯衝落地距離衰減（上游20m待驗證）",new Vec2(0,25),t,20);}
            if(c=="P7FlamesIceOfAscalon") {PrepareSwordWarning(e);bool fire=e.WarningAction==28049;H(fire?Shape.Circle:Shape.Donut,e.WarningAction,fire?"阿斯卡隆之炎":"阿斯卡隆之冰",o,t,fire?8:50,fire?0:8);}
            if(c=="P7Trinity")
            {
                TankBuster(28063,"三位一體·暗坦克",t,0,3);TankBuster(28064,"三位一體·光坦克",t,1,3);
                var nearest=H(Shape.Spread,28065,"三位一體·最近非坦克",o,t,3);
                nearest.FollowNearestActor="BossP7";nearest.NearestAllowedMask=252;nearest.FollowTarget=true;
            }
            if(c=="P7ExaflaresEdge"&&n=="Exaflares 1")PrepareExaflares(t);
            if(c=="P7AkhMornsEdge"&&n=="Towers 1")PrepareAkhMornTowers(t);
            if(c=="P7GigaflaresEdge") {int index=n.EndsWith("1")?0:n.EndsWith("2")?1:2;H(Shape.Proximity, index==0?28058:index==1?28114:28115,"十億核爆距離衰減（20m訓練閾值）",Ring(index*2.0944f,15),t,20);}
            if(c=="P7MornAfahsEdge")for(int i=0;i<3;i++){var h=H(Shape.Tower,n.EndsWith("1")?29455+i:28208,"終幕·無盡頓悟",Ring(i*2.0944f,10),t,4,required:1);h.MaxCount=8;}
        }
        private void PrepareSwordWarning(MechanicEvent e)
        {
            if(e.WarningPrepared)return;
            e.WarningPrepared=true;e.WarningAction=random.Next(2)==0?28049:28050;
            var boss=FindActor("BossP7");
            if(boss is not {HP:>0})return;
            var cue=Emit(0,"ActorStatus",boss.Key,e.WarningAction==28049?"火劍預告":"冰劍預告",boss.Position,-1);
            cue.ActorStatusId=2056;cue.ActorStatusParam=(ushort)(e.WarningAction==28049?0x12A:0x12B);
            cue.ReleaseAt=e.At;
        }
        private void DispatchMechanic(MechanicEvent e)
        {
            var a=FindActor(e.ActorKey)??FindActor("Boss");
            int aid=e.ChosenAction!=0?e.ChosenAction:e.ActionId;
            if(e.Kind=="CastStart")aid=SelectCastAction(e);
            if(Phase==Phase.P4Eyes&&e.Kind is ("CastStart" or "CastEnd")&&aid is (26813 or 26814 or 26819)&&a is not {HP:>0})return;
            // Several observer end states omit an AID, while multi-action end
            // states repeat their first alternative. Match the preceding cast
            // on this actor before recovering its original release identity.
            var castStart=e.Kind=="CastEnd"?MatchingCastStart(e):null;
            if(castStart!=null)aid=castStart.ChosenAction!=0?castStart.ChosenAction:castStart.ActionId;
            if(Phase==Phase.P6Dragons&&e.Kind=="CastStart"&&a is {HP:>0}&&
                (a.Key=="NidhoggP6"&&aid==27973||a.Key=="HraesvelgrP6"&&aid==27969))
            {
                a.Targetable=true;
                PlaceActor(a,new Vec2(a.Key=="NidhoggP6"?-21:21,0),a.Key=="NidhoggP6"?(float)Math.PI/2:-(float)Math.PI/2,"後續正常施法站位");
            }
            var eventCue=Emit(aid,e.Kind,ActorKey(e.ActorKey),e.Name,a?.Position??new Vec2(),-1);
            if(e.Kind=="CastStart")eventCue.CastInstanceId=Timeline.IndexOf(e)+1;
            else if(castStart!=null)eventCue.CastInstanceId=Timeline.IndexOf(castStart)+1;
            if((e.Kind=="Targetable"||e.Kind=="Untargetable") && e.Name!="Meteors enrage")
            {if(a!=null&&a.HP>0)a.Targetable=e.Kind=="Targetable";if(Phase==Phase.P4Eyes||Phase==Phase.P6Dragons&&(e.Group=="P6Start"||e.Group=="P6Touchdown"))foreach(var other in Actors)if(other.HP>0)other.Targetable=e.Kind=="Targetable";}
            if(Phase==Phase.P6Dragons&&e.Kind=="Targetable"&&e.Group=="P6Touchdown")
            {
                var charge=Timeline.FirstOrDefault(t=>t.Group==e.Group&&t.Kind=="CastEnd"&&t.ActionId==27966);
                if(charge!=null)PrepareWildCharges(charge.At);
            }
            if(e.Kind=="CastStart")
            {
                float duration=CastDuration(e);string key=ActorKey(e.ActorKey);Casts.RemoveAll(c=>c.ActorKey==key);
                if(duration>0){int castTarget=aid==25316||e.Group=="P6Touchdown"&&aid is (27966 or 27967)||Phase==Phase.P1Knights&&aid is (25306 or 25307 or 25308)||Phase==Phase.P4Eyes&&aid is (26813 or 26814 or 26819)?-1:aid==27974||Phase==Phase.P1Knights&&aid==25309?2:a?.TargetSlot??-1;Casts.Add(new CastState{ActorKey=key,ActionId=aid,Name=e.Name,StartedAt=e.At,EndsAt=e.At+duration,TargetSlot=castTarget,Interruptible=aid==25296,Group=e.Group,OriginalTimingVerified=false});eventCue.TargetSlot=castTarget;eventCue.TargetKey=castTarget>=0&&castTarget<Party.Length?Party[castTarget].Role:"";eventCue.Duration=duration;eventCue.ReleaseAt=e.At+duration;}
                if(aid==25316&&Phase==Phase.P4Rescue)eventCue.ResolvedActorKeys=new[]{"Haurchefant"};
                if(e.Group=="P6Touchdown"&&aid is 27966 or 27967)
                {
                    var charge=Hazards.FirstOrDefault(h=>h.IsWildCharge&&h.ActionId==aid&&h.ActorKey==key&&Math.Abs(h.Resolve-eventCue.ReleaseAt)<.01f);
                    if(charge!=null){eventCue.AssociatedHazard=charge;eventCue.Facing=charge.Facing;eventCue.HasFacing=true;}
                }
                if(aid==25310)AssignChains();
                if(aid==25308&&e.Group=="ShiningBlade")PrepareShiningBlade(e.At+5.1f);
                if(aid==25552&&e.Group=="P2SanctityOfTheWard")PrepareSanctityCharges(e.At+4);
                if(aid==26381)AssignJumps();
                if(aid==26814&&EnableContactEyeOrbs)Schedule(EyeOrbRules.SpawnAt,PrepareContactEyeOrbs);
                if(aid==26386||aid==26387) {gnashCount=aid==26386?0:1;if(e.Name.Contains("Jump 1"))PrepareJump(1,e.At+e.Duration);}
                if(aid==25536||aid==25537)PrepareBroadSwing(e,a,aid,eventCue);
                if(aid==27973)foreach(var p in Party)p.Status="邪念之炎待分配";
                if(aid==28206)Schedule(e.At+17.2f,()=>{if(!Cleared)Fail(-1,"無盡頓悟終幕：未在最終打擊前擊破");});
            }
            if(e.Kind=="CastEnd")
            {
                Casts.RemoveAll(c=>c.ActorKey==ActorKey(e.ActorKey));
                if(new[]{25300,25542,26377,26813,29156,29752}.Contains(aid))Raidwide(aid,e.Name,aid==26813?eventCue.ActorKey:"Boss",alreadyPresented:true);
                if(new[]{25539,29750,27528,27937,26971}.Contains(aid)) {if(aid==26971){if(!ProtectedPractice)HaurchefantHP=0;Fail(-1,"救援失敗：聖槍貫穿");}else Fail(-1,e.Name+"：狂暴時仍未擊破");}
                if(e.Group=="PureHeartPhase"&&e.Name=="Raidwide"||e.Group=="P4IntermissionCharibert"&&e.Name=="Raidwide")
                {pureHeartPassed=(FindActor("SerCharibert")?.HP??100)<=20;if(!pureHeartPassed)Fail(-1,"純潔之心：沙裡貝爾血量未壓低（20%訓練閾值）");Raidwide(25316,"純潔之心",alreadyPresented:true);}
                if(e.Group=="PureHeartPhase"&&e.Kind=="CastEnd")Schedule(SourcePureHeart?42.77f:e.At+2.1f,()=>{if(!Failed&&(pureHeartPassed||ProtectedPractice))CompletePhase();});
            }
            if(e.Component=="P4Haurchefant")
            {
                var ally=FindActor("Haurchefant");
                if(ally!=null)
                {
                    ally.Targetable=true;
                    Emit(0,"ActionTimeline",ally.Key,"奧爾什方出現",ally.Position,-1).TimelineId=0x11D3;
                }
                var pureHeartEnd=Timeline.FirstOrDefault(t=>t.Group==e.Group&&t.Kind=="CastEnd"&&t.Name=="Raidwide");
                if(pureHeartEnd!=null)
                    for(int i=0;Time+1.1f*i<pureHeartEnd.At;i++)
                    {
                        float at=Time+1.1f*i;
                        Schedule(at,()=>
                        {
                            if(HaurchefantHP<=0||FindActor("Haurchefant") is not {HP:>0,Targetable:true}||FindActor("Spear") is not {HP:>0})return;
                            bool mitigated=lbUntil>=Time;
                            if(EnableNominalRescueDamage&&!ProtectedPractice)HaurchefantHP-=mitigated?6:35;
                            var pulse=Emit(mitigated?25368:25315,"Resolve","Spear","衝擊波",new Vec2(2,0),-1);
                            pulse.ResolvedHitSlots=Party.Where(p=>p.Alive).Select(p=>p.Slot).ToArray();
                            pulse.ResolvedActorKeys=new[]{"Haurchefant"};
                            if(HaurchefantHP<=0){HaurchefantHP=0;Fail(-1,"救援失敗：奧爾什方死於衝擊波");}
                        });
                    }
            }
            if(e.Component=="P4Souls")
            {
                if(e.Name=="Mark souls")
                {
                    var living=Party.Where(p=>p.Alive).Select(p=>p.Slot).ToArray();
                    SoulMarkedSlot=living.Length==0?-1:living[new Rng(Seed).Fork("DSR.P4.SoulMarked").Next(living.Length)];
                }
                else if(e.Name=="Grant souls")
                {
                    if(SoulMarkedSlot>=0&&Party[SoulMarkedSlot].Alive)
                    {
                        var at=Party[SoulMarkedSlot].Position;
                        var friendship=Emit(26821,"Resolve","Haurchefant","魂之友誼",at,SoulMarkedSlot);
                        friendship.ResolvedHitSlots=Party.Where(p=>p.Alive&&Vec2.Distance(p.Position,at)<=SoulRules.Radius).Select(p=>p.Slot).ToArray();
                    }
                    var devotion=Emit(26822,"Resolve","Ysayle","魂之奉獻",SoulRules.AlphinaudPosition,-1);
                    devotion.ResolvedHitSlots=Party.Where(p=>p.Alive&&Vec2.Distance(p.Position,SoulRules.AlphinaudPosition)<=SoulRules.Radius).Select(p=>p.Slot).ToArray();
                    devotion.ResolvedActorKeys=new[]{"Alphinaud"};
                }
            }
            if(e.Component=="P4Hatebound"&&e.Name=="Colors") {int[] slots=Shuffle(Enumerable.Range(0,8));for(int i=0;i<8;i++){Party[slots[i]].EyeColor=i<4?"Red":"Blue";Party[slots[i]].Status=Party[slots[i]].EyeColor+" 龍眼連線";}}
            if(e.Component=="P6ElementTransformation")TransformDragonElements();
            if(e.Component=="P6MortalVow") {if(e.Name.Contains("apply")){MortalVowHolder=(4+random.Next(4));Party[MortalVowHolder].Status="致死誓言";Emit(27952,"Resolve","NidhoggP6",e.Name,Party[MortalVowHolder].Position,MortalVowHolder);}else ResolveMortalVow();}
            if(e.Component=="P5WrathOfTheHeavensSkywardLeap")RevealPinnedWrathSignals();
            if(e.Component=="P5WrathOfTheHeavensChainLightning")ApplyPinnedWrathLightning();
            if(e.Component=="P5DeathOfTheHeavensDooms")
            {
                foreach(int i in Shuffle(Enumerable.Range(0,8)).Take(4)){Party[i].Doom=true;Party[i].Status="死之宣告";}
                AssignChains();
                Schedule(121.8f,()=>
                {
                    foreach(var member in Party.Where(p=>p.Alive&&!p.Doom))
                    {
                        var pool=H(Shape.Circle,27542,"淨化池",member.Position,131.8f,4);
                        pool.ReadyAt=132.65f;pool.PersistentUntil=138.5f;
                        pool.Evidence="Original helper cast at non-doomed players' locations; nominal observer clock aligned with fixed-reference puddle enable delay; one cleanse consumes one pool.";
                    }
                });
            }
            if(e.Component=="P5DeathOfTheHeavensMeteorCircle")
            {
                for(int i=0;i<8;i++)AddActor("Meteor"+i,0x3660,Ring(i*(float)Math.PI/4,15));
                Schedule(Time+14.8f,()=>
                {
                    var surviving=Actors.Where(x=>x.Key.StartsWith("Meteor")&&x.HP>0&&x.Targetable).ToArray();
                    if(surviving.Length==0)return;
                    foreach(var meteor in surviving)
                    {
                        var impact=Emit(27544,"Resolve",meteor.Key,"聖隕石衝擊：狂暴",meteor.Position,-1);
                        impact.ResolvedHitSlots=Party.Where(p=>p.Alive&&Vec2.Distance(p.Position,meteor.Position)<=60).Select(p=>p.Slot).ToArray();
                        meteor.Targetable=false;
                    }
                    Fail(-1,"聖隕石未全部擊破");
                    if(ProtectedPractice)FinishP5Meteors(true);
                });
            }
            if(e.Component=="P4Resentment")Raidwide(26810,"怨念","Estinien");
            if(e.Component=="P7Shockwave")Raidwide(29156,"衝擊波","Helper");
            // P7 Trinity observer checkpoints track helper hits; the original
            // boss action supplies the omitted animation / visual / SCD cue.
            if(e.Component=="P7Trinity")Emit(28062,"Resolve","BossP7","三位一體",FindActor("BossP7")?.Position??new Vec2(),-1);
            if(e.Component=="P7AlternativeEnd")Raidwide(29752,"終結之詩","Helper");
            if(e.Component=="P2UltimateEnd")Raidwide(25534,"萬物終結","Helper");
            if(e.Component=="P4SteepInRage"||Phase==Phase.P4Eyes&&e.Name=="Enrage")Fail(-1,"龍眼狂暴：未完成擊破");
            if(e.Name=="Heal"&&e.Group=="HoliestHallowing"&&interruptUntil<Time){var target=FindActor("SerGrinnaux");if(target!=null)target.HP=Math.Min(100,target.HP+25);Fail(-1,"至聖未打斷：騎士回覆生命");}
            if(e.Name=="Adelphel/Grinnaux Enrage")Fail(-1,"雙騎士狂暴：未完成擊破");
        }
        internal static Vec2[] WrothCrossOrigins(string name)
            =>Enumerable.Range(0,3).Select(i=>new Vec2((i-1)*12,name=="Cross 2"?12:-12)).ToArray();
        private void TankBuster(int aid,string name,float at,int target,float radius)
        {var h=H(Shape.Circle,aid,name,Party[target].Position,at,radius,target:target);h.FollowTarget=true;}
        private void AssignChains()
        {
            int[] order=Shuffle(Enumerable.Range(0,8));for(int i=0;i<4;i++){Party[order[i*2]].Pair=order[i*2+1];Party[order[i*2+1]].Pair=order[i*2];Party[order[i*2]].Status=Party[order[i*2+1]].Status="天火連線 "+(i+1);}
            int bearing=0;foreach(var p in Party.Where(p=>p.Pair>p.Slot)){p.ChainBearing=Party[p.Pair].ChainBearing=bearing++;}
        }
        private void BreakStretchedChains()
        {
            if(Phase is not (Phase.P1Knights or Phase.P5Thordan))return;
            foreach(var p in Party)
                if(p.Alive&&p.Pair>p.Slot&&p.Pair<Party.Length&&Party[p.Pair].Alive&&Vec2.Distance(p.Position,Party[p.Pair].Position)>=BurningChainRules.PracticeBreakDistance)
                {
                    var partner=Party[p.Pair];
                    p.Pair=partner.Pair=-1;
                    p.Status=partner.Status="天火連線已拉斷";
                }
        }
        private void CheckChains()
        {
            BreakStretchedChains();
            var unbroken=Party.Where(p=>p.Pair>=0&&p.Slot<p.Pair&&Vec2.Distance(p.Position,Party[p.Pair].Position)<BurningChainRules.PracticeBreakDistance).ToArray();
            if(Phase==Phase.P5Thordan)
                foreach(var member in unbroken.SelectMany(p=>new[]{p,Party[p.Pair]}).Where(p=>p.Alive))
                {
                    var cue=Emit(25312,"HolyChainFailure","Helper","聖鎖：未斷鎖鏈原生失敗效果",member.Position,member.Slot);
                    cue.SourceActorOID=0x233C;cue.ResolvedHitSlots=new[]{member.Slot};
                }
            foreach(var p in unbroken)Fail(p.Slot,"天火連線未拉斷（32m上游待驗證值）");
            foreach(var p in Party)p.Pair=-1;
        }
        private void PrepareRings(MechanicEvent e)
        {
            int ring=0;
            if(e.Name.Contains("Ring 1"))ring=1;
            for(int i=2;i<=5;i++)if(e.Name=="Ring "+i)ring=i;
            if(e.Component.StartsWith("P5")) {if(Math.Abs(e.At-119.9f)<0.2f)ring=1;if(Math.Abs(e.At-127.5f)<0.2f)ring=5;}
            if(ring==0)return;
            Vec2 origin=new Vec2(0,16);
            H(ring==1?Shape.Circle:Shape.Donut,25557+ring,"重衝擊 "+ring,origin,e.At,ring*6,(ring-1)*6);
            if(ring==1&&e.Component.StartsWith("P2"))
            {for(int i=0;i<3;i++){float angle=i*2.0944f;Vec2 start=Ring(angle,24);H(Shape.Rect,25556,"螺旋刺",start,e.At,facing:angle+(float)Math.PI,length:52,width:8);}Spread(25549,"雷暴",e.At+0.2f,5);}
        }
        private void FinishP5Meteors(bool expiredPractice)
        {
            var deadline=Timeline.FirstOrDefault(e=>e.Name=="Meteors enrage");
            if(deadline==null)return;
            var deadlineAt=deadline.At;
            var remaining=Math.Max(0,deadlineAt-Time);
            if(expiredPractice)
            {
                const string gap="保護訓練：流星狂暴後退出目標並清理模型，恢復Boss；原版失敗退場事件未源證，不視為擊殺。";
                if(!CoverageGaps.Contains(gap))CoverageGaps.Add(gap);
                foreach(var meteor in Actors.Where(x=>x.Key.StartsWith("Meteor")).ToArray())
                {
                    Emit(0,"RetirePracticeActor",meteor.Key,"過期流星訓練清理（非擊殺）",meteor.Position,-1);
                    Actors.Remove(meteor);
                }
            }
            var boss=FindActor("BossP5");
            if(boss!=null&&boss.HP>0)boss.Targetable=true;
            if(remaining>0)
                foreach(var future in Timeline.Where(e=>!e.Done&&e.At>=deadlineAt))future.At-=remaining;
            deadline.Done=true;
        }

        private void PrepareMeteors(float at)
        {
            int[] slots=Shuffle(Enumerable.Range(0,8)).Take(2).ToArray();
            foreach(int slot in slots)
            {
                Party[slot].Status="隕石點名";Party[slot].MeteorUntil=at+9.1f;Vec2? previous=null;
                for(int j=0;j<8;j++){float drop=at+0.5f+j*1.2f;Schedule(drop,()=>{Vec2 current=Party[slot].Position;if(previous.HasValue&&Vec2.Distance(previous.Value,current)<5)Fail(slot,"隕石落點間距不足5m（上游近似值）");previous=current;var h=H(Shape.Spread,25577,"隕石落點",current,Time+0.1f,20,target:slot);});}
            }
        }
        private void AssignJumps()
        {
            int[] slots=Shuffle(Enumerable.Range(0,8));int[] order={1,1,1,2,2,3,3,3};
            for(int i=0;i<8;i++){var p=Party[slots[i]];p.JumpOrder=order[i];p.JumpDirection=0;}
            foreach(int wave in new[]{1,3})
            {var group=Party.Where(p=>p.JumpOrder==wave).ToArray();if(random.Next(2)==0){group[0].JumpDirection=-1;group[1].JumpDirection=1;}}
            foreach(var p in Party)p.Status="第"+p.JumpOrder+"跳 "+(p.JumpDirection<0?"後跳":p.JumpDirection>0?"前跳":"原地");
        }
        private readonly Dictionary<int,List<Vec2>> jumpTowerPositions=new Dictionary<int,List<Vec2>>();
        private readonly HashSet<int> preparedDiveTowerWaves=new HashSet<int>();
        private readonly HashSet<int> preparedJumpWaves=new HashSet<int>();
        private void PrepareJump(int wave,float at)
        {
            if(!preparedJumpWaves.Add(wave))return;
            int[] slots=Party.Where(p=>p.JumpOrder==wave).Select(p=>p.Slot).ToArray();
            var jumps=new Dictionary<int,Hazard>();
            foreach(int slot in slots)
            {
                var p=Party[slot];int aid=p.JumpDirection<0?26384:p.JumpDirection>0?26383:26382;
                var jump=H(Shape.Spread,aid,"龍眼跳躍 "+wave,p.Position,at,5,target:slot);
                jump.FollowTarget=true;jump.NativeCastAlreadyPresented=true;jumps.Add(slot,jump);
            }
            Stack(26388,"暴君之眼分攤",at,6,Party.First(p=>p.JumpOrder!=wave).Slot,8-slots.Length);
            Hazards[Hazards.Count-1].AllowedMask=Party.Where(p=>p.JumpOrder!=wave).Aggregate(0,(mask,p)=>mask|(1<<p.Slot));
            Schedule(at,()=>{var points=new List<Vec2>();foreach(int slot in slots){var p=Party[slot];Vec2 point=p.Position+Vec2.Direction(p.Facing)*(p.JumpDirection*14);points.Add(point);var jump=jumps[slot];jump.Origin=p.Position;jump.ActionId=p.JumpDirection<0?26384:p.JumpDirection>0?26383:26382;var cue=Emit(jump.ActionId,"Resolve","NidhoggDrake","第"+wave+"跳",jump.Origin,slot);cue.AssociatedHazard=jump;cue.Facing=p.Facing+(p.JumpDirection<0?(float)Math.PI:0);cue.HasFacing=true;}jumpTowerPositions[wave]=points;var tower=Timeline.FirstOrDefault(e=>e.Group=="P3Dives"&&e.Name.StartsWith("Towers "+wave));if(tower!=null)PrepareDiveTowers(wave,tower.At);});
        }
        private void PrepareDiveTowers(int wave,float at)
        {
            if(!preparedDiveTowerWaves.Add(wave))return;
            if(wave<3){var next=Timeline.FirstOrDefault(e=>e.Component=="P3DiveFromGrace"&&e.Name.Contains("Jump "+(wave+1)));if(next!=null)Schedule(at+.01f,()=>PrepareJump(wave+1,next.At));}
            List<Vec2> points;
            if(!jumpTowerPositions.TryGetValue(wave,out points))points=Party.Where(p=>p.JumpOrder==wave).Select(p=>p.Position+Vec2.Direction(p.Facing)*(p.JumpDirection*14)).ToList();
            foreach(var point in points){int order=wave==1?3:wave==2?1:point.Y>Math.Abs(point.X)?1:2;int allowed=0;foreach(var member in Party)if(member.JumpOrder==order)allowed|=1<<member.Slot;var h=H(Shape.Tower,26385,"第"+wave+"輪龍塔",point,at,5);h.MaxCount=1;h.AllowedMask=allowed;}
        }
        private void PrepareEyeOrbs(float at,bool yellow)
        {
            if(EnableContactEyeOrbs)return;
            for(int i=0;i<(yellow?2:4);i++)
            {Vec2 p=Ring(i*(yellow?(float)Math.PI:(float)Math.PI/2)+0.7854f,12);var h=H(Shape.Tower,yellow?26817:26815,yellow?"金球接觸（紅線）":"藍球接觸（紅線）",p,at,6,required:yellow?2:1);h.MaxCount=yellow?2:1;h.RequiredEyeColor="Red";}
        }
        private void PrepareContactEyeOrbs()
        {
            if(Hazards.Any(h=>h.ContactOrb))return;
            foreach(bool gilded in new[]{true,false})
            {
                var positions=gilded?new[]{new Vec2(-17,0),new Vec2(17,0)}:new[]{new Vec2(-10,-7),new Vec2(10,-7),new Vec2(-10,7),new Vec2(10,7)};
                foreach(var position in positions)
                {
                    var h=H(Shape.Tower,gilded?26817:26815,gilded?"成熟金球接觸（紅線）":"成熟藍球接觸（紅線）",position,EyeOrbRules.SpawnAt+EyeOrbRules.BurstAge(gilded),6,required:gilded?2:1);
                    h.ContactOrb=true;h.GildedOrb=gilded;h.Start=EyeOrbRules.SpawnAt;h.ReadyAt=h.Start+EyeOrbRules.ReadyAge(gilded);h.MaxCount=h.RequiredCount;h.RequiredEyeColor="Red";
                    h.Evidence="Reference growth/contact profile; initial radius0.5 and touch margin1 are explicitly unverified; no original incoming HP amount is asserted.";
                }
            }
        }
        private void TickEyeOrb(Hazard h)
        {
            var touchRadius=EyeOrbRules.ContactRadius(h.GildedOrb,Time-h.Start);
            var touchers=Party.Where(p=>p.Alive&&Vec2.Distance(p.Position,h.Origin)<=touchRadius).ToArray();
            if(touchers.Length==0&&Time<h.Resolve)return;
            h.Resolved=true;
            if(touchers.Length==0)
            {
                h.ActionId=h.GildedOrb?26818:26816;h.Shape=Shape.Circle;h.Radius=65;
                Fail(-1,(h.GildedOrb?"金球":"藍球")+"超時未承接");
            }
            else if(Time<h.ReadyAt)foreach(var p in touchers)Fail(p.Slot,"龍眼球未成熟即接觸");
            h.Resolve=Time;
            ResolveHazard(h);
        }
        public bool SwapEyeTether(int slot,int partner)
        {
            if(Phase!=Phase.P4Eyes||slot<0||slot>7||partner<0||partner>7||slot==partner)return false;
            var a=Party[slot];var b=Party[partner];if(a.EyeColor==b.EyeColor||a.SwapLockedUntil>Time||b.SwapLockedUntil>Time||Vec2.Distance(a.Position,b.Position)>3)return false;
            string color=a.EyeColor;a.EyeColor=b.EyeColor;b.EyeColor=color;a.SwapLockedUntil=b.SwapLockedUntil=Time+3;a.Status=a.EyeColor+" 龍眼連線";b.Status=b.EyeColor+" 龍眼連線";return true;
        }
        private void PrepareWrathBaits(float at)
        {
            int target=random.Next(8);Vec2 source=new Vec2(0,-28);Vec2 point=Party[target].Position;
            if(PrepareSourceWrathBaits(at,target)){Shuffle(Enumerable.Range(0,8));return;}
            H(Shape.Rect,27533,"龍炎俯衝誘導",source,at+6,facing:Vec2.Angle(point-source),length:48,width:10,target:target);
            H(Shape.Rect,27534,"龍炎俯衝固定",new Vec2(-28,10),at+6,facing:(float)Math.PI/2,length:48,width:10);
            var legacyLightning=Shuffle(Enumerable.Range(0,8)).Take(2).ToArray();
            Spread(27536,"連環閃電",at+5.2f,5,WrathProfile==WrathProfile.PinnedFirstTrio?wrathLightningApplied.Where(slot=>Party[slot].Alive):legacyLightning);
            for(int i=0;i<5;i++) {float time=at+i*1.1f;Schedule(time,()=>{var h=H(Shape.Circle,27537,"液態天獄",Party[target].Position,Time+1.1f,6);h.PersistentFrom=h.Resolve+1.5f;h.PersistentUntil=h.Resolve+10.8f;h.Evidence="Fixed-reference puddle enable/disable window; original periodic HP amount and server tick phase remain uncalibrated.";});}
            for(int i=0;i<4;i++){int slot=i*2;float time=at+i;Schedule(time,()=>H(Shape.Circle,25573,"祭壇火焰",Party[slot].Position,Time+4,8));}
        }
        private void PrepareWyrmsbreath(float at,bool second)
        {
            bool darkGlows=MechanicCastAction(at,"NidhoggP6",27954)==27955;
            bool lightGlows=MechanicCastAction(at,"HraesvelgrP6",27956)==27957;
            int branch=darkGlows&&lightGlows?0:darkGlows?1:2;
            int[] slots=Shuffle(Enumerable.Range(2,6));
            var breaths=new List<Hazard>();
            for(int j=0;j<6;j++)
            {
                int slot=slots[j];Vec2 origin=new Vec2(j<3?-21:21,0);var h=H(Shape.Cone,j<3?27958:27959,"龍息誘導",origin,at,100,facing:Vec2.Angle(Party[slot].Position-origin),angle:10*(float)Math.PI/180,target:slot);h.FollowFacing=true;
                h.AllowOppositeBreath=!second;
                breaths.Add(h);
                Party[slot].Status=j<3?"炎息連線":"冰息連線";
                Schedule(at,()=>{if(!WyrmsbreathRules.Stretched(Party[slot].Position,origin))Fail(slot,"龍息連線未拉長（20m訓練值）");});
            }
            Schedule(at+.025f,()=>ApplyBreathElements(breaths,second));
            if(branch==0)for(int tank=0;tank<2;tank++){var h=H(Shape.Stack,27961+tank,"雙發光·坦克分攤",Party[tank].Position,at,6,target:tank,required:2);h.TankOnly=true;h.MaxCount=2;h.FollowTarget=true;}
            else {int solo=branch==1?1:0;TankBuster(27965,"龍息坦克死刑",at,solo,15);int other=1-solo;H(Shape.Cone,other==0?27963:27964,"發光龍息固定扇形",new Vec2(other==0?-21:21,0),at,50,facing:other==0?(float)Math.PI/2:-(float)Math.PI/2,angle:(float)Math.PI/12);}
        }
        private void CheckDragonHP()
        {var n=FindActor("NidhoggP6");var h=FindActor("HraesvelgrP6");if(n!=null&&h!=null&&Math.Abs(n.HP-h.HP)>5)Fail(-1,"雙龍血量差超過5%（訓練閾值）");}
        private void PrepareWings(float at,bool second)
        {
            int action=MechanicCastAction(at,"HraesvelgrP6",27939,27940,27942,27943);
            bool left=action==27939||action==27940,far=action==27940||action==27943;
            H(Shape.Rect,left?27941:27944,left?"聖翼·左":"聖翼·右",new Vec2(22,left?11:-11),at,facing:-(float)Math.PI/2,length:50,width:11);
            for(int rank=0;rank<2;rank++)
            {
                var plume=H(Shape.Circle,27945,far?"聖羽最遠坦克":"聖羽最近坦克",new Vec2(),at,10);
                plume.FollowNearestActor="HraesvelgrP6";plume.NearestRank=rank;plume.NearestFarthest=far;plume.FollowTarget=true;
            }
            if(second)PrepareHotWing(at);
            else
            {
                var dive=H(Shape.Rect,27966,"邪龍俯衝",new Vec2(random.Next(2)==0?-11:11,-34),at,length:80,width:11);
                PlaceActor(FindActor("NidhoggP6"),dive.Origin,dive.Facing,"邪龍俯衝入口");
            }
        }
        private void PlaceActor(Actor actor,Vec2 position,float facing,string label)
        {
            actor.Position=position;actor.Facing=facing;
            var placement=Emit(0,"ActorPlacement",actor.Key,label,position,-1);placement.Facing=facing;placement.HasFacing=true;
        }
        private void PrepareHotWing(float at)
        {
            bool wing=MechanicCastAction(at,"NidhoggP6",27947,27949)==27947;
            if(wing){H(Shape.Rect,27948,"燃燒之翼·左",new Vec2(-20,-25),at,length:50,width:10.5f);H(Shape.Rect,27948,"燃燒之翼·右",new Vec2(20,-25),at,length:50,width:10.5f);}
            else H(Shape.Rect,27950,"燃燒之尾",new Vec2(0,-25),at,length:50,width:8);
        }
        public bool CanPassMortalVow(int recipient)
        {
            if(MortalVowHolder<0||recipient<0||recipient>7||recipient==MortalVowHolder)return false;
            var source=Party[MortalVowHolder];var target=Party[recipient];
            if(target.AtonementUntil>Time||!target.Alive||Vec2.Distance(source.Position,target.Position)>5)return false;
            int[] nearby=Party.Where(p=>p.Alive&&Vec2.Distance(p.Position,source.Position)<=5).Select(p=>p.Slot).ToArray();
            return nearby.Length==2;
        }
        public bool PassMortalVow(int recipient)
        {
            // The original mechanic transfers on expiration. A manual call is not a button to bypass four deadlines.
            if(!resolvingMortalVow||!CanPassMortalVow(recipient))return false;
            var source=Party[MortalVowHolder];var target=Party[recipient];
            source.AtonementUntil=Time+60;source.Status="誓言贖罪";MortalVowHolder=recipient;target.Status="致死誓言";MortalVowPasses++;return true;
        }
        private void ResolveMortalVow()
        {
            if(MortalVowHolder<0){Fail(-1,"致死誓言不存在");return;}
            var source=Party[MortalVowHolder];int[] targets=Party.Where(p=>p.Slot!=MortalVowHolder&&p.Alive&&Vec2.Distance(p.Position,source.Position)<=5).Select(p=>p.Slot).ToArray();
            Emit(27953,"Resolve","Helper","致死誓言傳遞",source.Position,targets.Length==1?targets[0]:-1).ResolvedHitSlots=targets;
            resolvingMortalVow=true;
            if(targets.Length!=1||!PassMortalVow(targets[0]))Fail(MortalVowHolder,"致死誓言：需唯一且無贖罪狀態的接毒者");
            resolvingMortalVow=false;
        }
        private void PrepareExaflares(float at)
        {
            float rotation=random.Next(8)*(float)Math.PI/4;
            for(int i=0;i<3;i++)
            {
                Vec2 start=Ring(rotation+i*2.0944f,10);float forward=rotation+i*2.0944f+(float)Math.PI;
                // First explosion is shared by the three rays. Remaining five explosions advance 7m every 1.9s.
                H(Shape.Circle,28060,"百京核爆·起點",start,at,6,facing:forward);
                foreach(float offset in new[]{0f,(float)Math.PI/2,-(float)Math.PI/2})for(int j=1;j<6;j++)H(Shape.Circle,28061,"百京核爆·行進",start+Vec2.Direction(forward+offset)*(7*j),at+1.9f*j,6);
            }
        }
        private void PrepareAkhMornTowers(float at)
        {
            int count=at<100?5:at<200?6:7;
            for(int hit=0;hit<count;hit++)for(int i=0;i<3;i++)
            {
                float time=at+(hit==0?0:2.2f+(hit-1)*1.1f);var h=H(Shape.Tower,hit==0?29452+i:i==2?28055:28054,"死亡輪迴塔 "+(hit+1)+"/"+count,Ring(i*2.0944f,10),time,4,required:i==2?2:3);h.MaxCount=h.RequiredCount;h.TankOnly=i==2;h.AllowedMask=i==2?3:252;
            }
        }
        private void PrepareShiningBlade(float at)
        {
            float angle=random.Next(4)*(float)Math.PI/2;Vec2 a=Ring(angle,22),b=Ring(angle+(random.Next(2)==0?1:-1)*(float)Math.PI/2,22);
            Vec2[] points={a,(a+b)/2,b,b*(7.5f/22),b*(-7.5f/22),b*-1,(b*-1-a)/2,a*-1,a*(-7.5f/22),a*(7.5f/22),a};
            for(int i=0;i<points.Length;i++)H(Shape.Circle,25295,"光球爆炸 "+(i+1),points[i],at+.5f+i*.8f,9);
            Vec2[] charge={a,b,b*-1,a*-1,a};for(int i=0;i<4;i++){Vec2 d=charge[i+1]-charge[i];H(Shape.Rect,25294,"光刃衝鋒 "+(i+1),charge[i],at+i*2.1f,facing:Vec2.Angle(d),length:d.Length,width:3);}
        }
        private void PrepareSanctityCharges(float at)
        {
            if(SanctityProfile==SanctityRouteProfile.PinnedAsuRoutes)PreparePinnedSanctityHazards(at);
            else
            {
            bool clockwise=random.Next(2)==0;float step=(clockwise?-1:1)*112.5f*(float)Math.PI/180;
            for(int side=0;side<2;side++)
            {
                Vec2 p0=new Vec2(side==0?-5:5,0);float angle=(side==0?0:(float)Math.PI)+(clockwise?0:(float)Math.PI);
                Vec2 p1=Ring(angle,21),p2=Ring(angle+step,21),p3=Ring(angle+step*2,21);
                Vec2[] route={p0,p1,p2,p3};for(int i=0;i<3;i++){Vec2 d=route[i+1]-route[i];H(Shape.Rect,25570,"聖杖光刃衝鋒",route[i],at+i*2.1f,facing:Vec2.Angle(d),length:d.Length,width:3);}
                Vec2[] orbs={p0,(p0+p1)/2,p1,p1+(p2-p1)/3,p1+(p2-p1)*(2f/3),p2,p2+(p3-p2)/3,p2+(p3-p2)*(2f/3),p3};
                for(int i=0;i<orbs.Length;i++)H(Shape.Circle,25295,"聖杖光球",orbs[i],at+.8f+i*.8f,9);
            }
            }
            int[] targets=Shuffle(Enumerable.Range(0,8)).Take(2).ToArray();
            for(int hit=0;hit<4;hit++) {int slot=targets[hit%2];Stack(25571,"神聖斬破 "+(hit%2+1),at+.3f+hit*1.8f,6,slot,4);Party[slot].Status="神聖斬破點名 "+(hit%2+1);}
        }
        // Observer source only supplies incoming active tower coordinates, not the server RNG distribution.
        // Exact eight-index observations can be injected; the default is an explicitly seeded exercise on the real sixteen-position lattice.
        public static Vec2 SanctityTowerPosition(int index)
        {if(index<0||index>15)throw new ArgumentOutOfRangeException("index");return index<12?Vec2.Direction((7-index)*(float)Math.PI/6)*18:Vec2.Direction((3-2*(index-12))*(float)Math.PI/4)*6;}
        private void PrepareSanctityTowers(float at)
        {
            int[] active=ObservedSanctityTowerIndices;
            if(active==null)
            {
                var selected=new List<int>();for(int q=0;q<4;q++)selected.Add(q*3+random.Next(3));
                // One real outer candidate per quadrant; remaining four are a seeded exercise, not a claimed legal server pattern distribution.
                selected.AddRange(Shuffle(Enumerable.Range(0,16).Where(i=>!selected.Contains(i))).Take(4));active=selected.ToArray();
            }
            if(active.Length!=8||active.Distinct().Count()!=8||active.Any(i=>i<0||i>15)){Fail(-1,"觀測聖杖塔陣資料無效：應為0..15中8個互異索引");return;}
            foreach(int index in active){var h=H(Shape.Tower,29564,"隕石一塔 #"+index,SanctityTowerPosition(index),at,3);h.MaxCount=1;h.Evidence=ObservedSanctityTowerIndices==null?"source-derived candidate lattice; seeded practice subset, server distribution unknown":"injected observed active tower index; source-derived candidate geometry";}
        }
        private readonly Queue<int> recentMirageTargets=new Queue<int>();
        public IReadOnlyCollection<int> RecentMirageTargets => recentMirageTargets.ToArray();
        public bool RecordMirageHit(int slot)
        {
            if(slot<0||slot>7)return false;bool valid=!recentMirageTargets.Contains(slot);
            if(!valid)Fail(slot,"幻象衝重複承傷：最近4次目標仍在禁止列表，需要換線");
            recentMirageTargets.Enqueue(slot);while(recentMirageTargets.Count>4)recentMirageTargets.Dequeue();return valid;
        }
        public void ObserveStatus(int slot,int statusId,int stacks,float duration)
        {
            if(slot<0||slot>7)return;var p=Party[slot];
            if(stacks<=0)
            {
                p.StatusStacks.Remove(statusId);p.StatusExpires.Remove(statusId);
                if(p.FirstBreathElement==statusId)p.FirstBreathElement=0;
                if(statusId is 2898 or 2899 or 960 or 3480)RefreshElement(p);
                if(statusId==960)p.PyreticUntil=0;if(statusId==2976)p.Doom=false;if(statusId==2775||statusId==2776)p.EyeColor="";return;
            }
            p.StatusStacks[statusId]=stacks;p.StatusExpires[statusId]=Time+Math.Max(0,duration);
            if(statusId is 2898 or 2899 or 960 or 3480)RefreshElement(p);
            if(statusId==960)p.PyreticUntil=Time+duration;
            if(statusId==2775)p.EyeColor="Red";if(statusId==2776)p.EyeColor="Blue";
            if(statusId==2976)p.Doom=true;
        }
        private void RefreshElement(PartyMember p)
        {
            p.Element=p.StatusStacks.ContainsKey(960)?"Pyretic":p.StatusStacks.ContainsKey(3480)?"DeepFreeze":p.StatusStacks.ContainsKey(2898)?"Boiling":p.StatusStacks.ContainsKey(2899)?"Freezing":"";
            var status=p.Element switch {"Pyretic"=>"熱病：禁止暗龍側","DeepFreeze"=>"深度凍結：禁止聖龍側","Boiling"=>"沸騰：禁止暗龍側","Freezing"=>"凍結：禁止聖龍側",_=>""};
            if(status!=""||p.Status is "熱病：禁止暗龍側" or "深度凍結：禁止聖龍側" or "沸騰：禁止暗龍側" or "凍結：禁止聖龍側")p.Status=status;
        }
        private void ExpireStatus(PartyMember p,int statusId)
        {
            bool unbalanced=p.FirstBreathElement==statusId&&statusId is 2898 or 2899;
            ObserveStatus(p.Slot,statusId,0,0);
            if(!unbalanced)return;
            ObserveStatus(p.Slot,statusId==2898?960:3480,1,30);
            Fail(p.Slot,"首輪龍息元素失衡到期："+(statusId==2898?"沸騰轉為熱病":"凍結轉為深度凍結"));
        }
        private void ApplyBreathElements(List<Hazard> breaths,bool second)
        {
            if(UseObservedElementStatuses)return;
            foreach(var p in Party.Where(p=>p.Alive))
            {
                int fire=breaths.Count(h=>h.ActionId==27958&&h.ResolvedHitSlots?.Contains(p.Slot)==true);
                int ice=breaths.Count(h=>h.ActionId==27959&&h.ResolvedHitSlots?.Contains(p.Slot)==true);
                if(fire>1||ice>1||fire==ice)continue;
                int status=fire>ice?2898:2899;
                ObserveStatus(p.Slot,status,1,11);
                if(!second)p.FirstBreathElement=status;
            }
        }
        private void TransformDragonElements()
        {
            foreach(var p in Party.Where(p=>p.Alive))
            {
                if(p.StatusStacks.ContainsKey(2898)){ObserveStatus(p.Slot,2898,0,0);ObserveStatus(p.Slot,960,1,30);}
                if(p.StatusStacks.ContainsKey(2899)){ObserveStatus(p.Slot,2899,0,0);ObserveStatus(p.Slot,3480,1,30);}
            }
        }
        private void PrepareWildCharges(float at)
        {
            if(Hazards.Any(h=>h.IsWildCharge&&Math.Abs(h.Resolve-at)<.01f))return;
            bool nLeft=random.Next(2)==0;
            var n=FindActor("NidhoggP6");var h=FindActor("HraesvelgrP6");
            PlaceActor(n,new Vec2(nLeft?-11:11,-34),0,"暗龍擋線俯衝入口");
            PlaceActor(h,new Vec2(nLeft?11:-11,-34),0,"聖龍擋線俯衝入口");
            var dark=H(Shape.Rect,27966,"暗龍擋線俯衝",n.Position,at,length:80,width:11);dark.IsWildCharge=true;dark.ActorKey=n.Key;
            var light=H(Shape.Rect,27967,"聖龍擋線俯衝",h.Position,at,length:80,width:11);light.IsWildCharge=true;light.ActorKey=h.Key;
        }
        private void ResolveWildCharge(Hazard h,PartyMember[] inside)
        {
            if(inside.Length==0){Fail(-1,h.Label+"：無坦克擋線");return;}
            var nearest=inside.OrderBy(p=>Vec2.Dot(p.Position-h.Origin,Vec2.Direction(h.Facing))).First();
            if(nearest.Slot>1)Fail(nearest.Slot,h.Label+"：最靠近龍的玩家必須為坦克");
            foreach(var p in inside)
            {
                if(p.Slot<2&&p.Slot!=nearest.Slot)Fail(p.Slot,h.Label+"：坦克未處於本側最前方");
                if(h.ActionId==27966&&p.Element is "Boiling" or "Pyretic"||h.ActionId==27967&&p.Element is "Freezing" or "DeepFreeze"){Fail(p.Slot,h.Label+"：元素抗性錯誤側");continue;}
                if(h.ActionId==27967){ObserveStatus(p.Slot,960,0,0);ObserveStatus(p.Slot,2898,0,0);}
                else {ObserveStatus(p.Slot,3480,0,0);ObserveStatus(p.Slot,2899,0,0);}
            }
        }
        private void BuildTimeline()
        {
            AddSpec(0, 5.2f, 4.0f, 25300, "CastStart", "SerAdelphel", "HoliestOfHoly", "HoliestOfHoly", "", "25300");
            AddSpec(0, 9.2f, 0f, 25300, "CastEnd", "SerAdelphel", "HoliestOfHoly", "HoliestOfHoly", "", "25300");
            AddSpec(0, 17.4f, 5.0f, 25306, "CastStart", "SerGrinnaux", "EmptyDimension", "Heavensblaze", "", "25306");
            AddSpec(0, 22.4f, 0f, 25306, "CastEnd", "SerGrinnaux", "EmptyDimension", "Heavensblaze", "", "25306");
            AddSpec(0, 22.5f, 5.0f, 25309, "CastStart", "SerCharibert", "Heavensblaze", "Heavensblaze", "", "25309");
            AddSpec(0, 27.5f, 0f, 25309, "CastEnd", "SerCharibert", "Heavensblaze", "Heavensblaze", "", "25309");
            AddSpec(0, 37.9f, 0f, 25302, "CastStart", "SerGrinnaux", "HyperdimensionalSlash", "HyperdimensionalSlash", "", "25302");
            AddSpec(0, 42.9f, 0f, 0, "CastEnd", "SerGrinnaux", "HyperdimensionalSlash", "HyperdimensionalSlash", "", "");
            AddSpec(0, 44.0f, 0f, 0, "Mechanic", "Boss", "Slash 1", "HyperdimensionalSlash", "HyperdimensionalSlash", "");
            AddSpec(0, 51.1f, 0f, 0, "Mechanic", "Boss", "Slash 2", "HyperdimensionalSlash", "HyperdimensionalSlash", "");
            AddSpec(0, 55.0f, 0f, 25308, "CastStart", "SerGrinnaux", "FaithUnmoving", "ShiningBlade", "", "25308");
            AddSpec(0, 59.0f, 0f, 0, "CastEnd", "SerGrinnaux", "Knockback", "ShiningBlade", "", "");
            AddSpec(0, 60.1f, 0f, 0, "CastEnd", "SerAdelphel", "Raidwide", "ShiningBlade", "", "");
            AddSpec(0, 68.0f, 0f, 0, "Mechanic", "Boss", "Execution", "ShiningBlade", "ShiningBladeExecution", "");
            AddSpec(0, 68.6f, 0f, 0, "Mechanic", "Boss", "Charges", "ShiningBlade", "ShiningBladeFlares", "");
            AddSpec(0, 71.3f, 0f, 25296, "CastStart", "SerAdelphel", "HoliestHallowing", "HoliestHallowing", "", "25296");
            AddSpec(0, 75.3f, 0f, 0, "Mechanic", "Boss", "Heal", "HoliestHallowing", "", "");
            AddSpec(0, 80.2f, 0f, 25310, "CastStart", "SerCharibert", "Heavensflame", "Heavensflame", "", "25310");
            AddSpec(0, 81.3f, 4.0f, 25308, "CastStart", "SerGrinnaux", "FaithUnmoving", "Heavensflame", "", "25308");
            AddSpec(0, 85.3f, 0f, 25308, "CastEnd", "SerGrinnaux", "FaithUnmoving", "Heavensflame", "", "25308");
            AddSpec(0, 87.2f, 0f, 0, "CastEnd", "SerCharibert", "Heavensflame", "Heavensflame", "", "");
            AddSpec(0, 87.8f, 0f, 0, "Mechanic", "Boss", "Heavensflame", "Heavensflame", "HeavensflameAOE", "");
            AddSpec(0, 89.4f, 0f, 25296, "CastStart", "SerAdelphel", "HoliestHallowing", "HoliestHallowing", "", "25296");
            AddSpec(0, 93.4f, 0f, 0, "Mechanic", "Boss", "Heal", "HoliestHallowing", "", "");
            AddSpec(0, 97.5f, 4.0f, 25300, "CastStart", "SerAdelphel", "HoliestOfHoly", "HoliestOfHoly", "", "25300");
            AddSpec(0, 98.5f, 5.0f, 25306, "CastStart", "SerGrinnaux", "EmptyDimension/FullDimension", "EmptyFullDimension", "", "25307,25306");
            AddSpec(0, 101.5f, 0f, 25300, "CastEnd", "SerAdelphel", "HoliestOfHoly", "HoliestOfHoly", "", "25300");
            AddSpec(0, 103.5f, 0f, 0, "CastEnd", "SerGrinnaux", "Donut/circle", "EmptyFullDimension", "", "");
            AddSpec(0, 108.6f, 0f, 25296, "CastStart", "SerAdelphel", "HoliestHallowing", "HoliestHallowing", "", "25296");
            AddSpec(0, 112.6f, 0f, 0, "Mechanic", "Boss", "Heal", "HoliestHallowing", "", "");
            AddSpec(0, 117.6f, 4.0f, 25300, "CastStart", "SerAdelphel", "HoliestOfHoly", "HoliestOfHoly", "", "25300");
            AddSpec(0, 121.6f, 0f, 25300, "CastEnd", "SerAdelphel", "HoliestOfHoly", "HoliestOfHoly", "", "25300");
            AddSpec(0, 123.8f, 0f, 0, "Mechanic", "Boss", "", "AdelphelGrinnauxEnrage", "", "");
            AddSpec(0, 126.8f, 0f, 0, "Mechanic", "Boss", "Adelphel/Grinnaux Enrage", "AdelphelGrinnauxEnrage", "", "");
            AddSpec(1, 0.0f, 0f, 0, "Untargetable", "SerCharibert", "PureHeartPhase", "PureHeartPhase", "", "");
            AddSpec(1, 4.0f, 0f, 0, "Targetable", "SerCharibert", "Appear", "PureHeartPhase", "", "");
            AddSpec(1, 4.1f, 0f, 25316, "CastStart", "SerCharibert", "PureOfHeart", "PureHeartPhase", "", "25316");
            AddSpec(1, 19.5f, 0f, 0, "Mechanic", "Boss", "Cone 1", "PureHeartPhase", "PureOfHeartBrightwing", "");
            AddSpec(1, 24.5f, 0f, 0, "Mechanic", "Boss", "Cone 2", "PureHeartPhase", "PureOfHeartBrightwing", "");
            AddSpec(1, 29.5f, 0f, 0, "Mechanic", "Boss", "Cone 3", "PureHeartPhase", "PureOfHeartBrightwing", "");
            AddSpec(1, 34.5f, 0f, 0, "Mechanic", "Boss", "Cone 4", "PureHeartPhase", "PureOfHeartBrightwing", "");
            AddSpec(1, 39.5f, 0f, 0, "CastEnd", "SerCharibert", "Raidwide", "PureHeartPhase", "", "");
            AddSpec(1, 41.6f, 0f, 0, "Untargetable", "SerCharibert", "Disappear", "PureHeartPhase", "", "");
            AddSpec(2, 8.4f, 3.0f, 25544, "CastStart", "Boss", "AscalonsMercyConcealed", "P2AscalonsMercyConcealedMight", "", "25544");
            AddSpec(2, 11.4f, 0f, 25544, "CastEnd", "Boss", "AscalonsMercyConcealed", "P2AscalonsMercyConcealedMight", "", "25544");
            AddSpec(2, 13.0f, 0f, 0, "Mechanic", "Boss", "Baited cones", "P2AscalonsMercyConcealedMight", "P2AscalonsMercyConcealed", "");
            AddSpec(2, 17.9f, 0f, 0, "Mechanic", "Boss", "3x tankbuster cones", "P2AscalonsMercyConcealedMight", "P2AscalonMight", "");
            AddSpec(2, 25.0f, 4.0f, 25555, "CastStart", "Boss", "StrengthOfTheWard", "P2StrengthOfTheWard", "", "25555");
            AddSpec(2, 29.0f, 0f, 25555, "CastEnd", "Boss", "StrengthOfTheWard", "P2StrengthOfTheWard", "", "25555");
            AddSpec(2, 32.1f, 0f, 0, "Untargetable", "Boss", "Trio 1", "P2StrengthOfTheWard", "", "");
            AddSpec(2, 35.7f, 0f, 25548, "CastStart", "Boss", "LightningStorm", "P2StrengthOfTheWard", "", "25548");
            AddSpec(2, 41.4f, 0f, 0, "CastEnd", "Boss", "P2StrengthOfTheWard", "P2StrengthOfTheWard", "", "");
            AddSpec(2, 41.7f, 0f, 0, "Mechanic", "Boss", "Charges + Ring 1", "P2StrengthOfTheWard", "P2StrengthOfTheWard1HeavyImpact", "");
            AddSpec(2, 43.6f, 0f, 0, "Mechanic", "Boss", "Ring 2", "P2StrengthOfTheWard", "P2StrengthOfTheWard1HeavyImpact", "");
            AddSpec(2, 45.5f, 0f, 0, "Mechanic", "Boss", "Ring 3", "P2StrengthOfTheWard", "P2StrengthOfTheWard1HeavyImpact", "");
            AddSpec(2, 47.4f, 0f, 0, "Mechanic", "Boss", "Ring 4", "P2StrengthOfTheWard", "P2StrengthOfTheWard1HeavyImpact", "");
            AddSpec(2, 48.4f, 0f, 0, "Mechanic", "Boss", "Baited cones", "P2StrengthOfTheWard", "P2AscalonsMercyConcealed", "");
            AddSpec(2, 49.3f, 0f, 0, "Mechanic", "Boss", "Ring 5", "P2StrengthOfTheWard", "P2StrengthOfTheWard1HeavyImpact", "");
            AddSpec(2, 58.3f, 0f, 0, "Mechanic", "Boss", "Void zones + Leaps + Charges + Stacks", "P2StrengthOfTheWard", "P2StrengthOfTheWard2SpreadStack", "");
            AddSpec(2, 61.6f, 0f, 0, "Mechanic", "Boss", "Towers", "P2StrengthOfTheWard", "P2StrengthOfTheWard2Towers", "");
            AddSpec(2, 63.3f, 0f, 0, "Targetable", "Boss", "Reappear", "P2StrengthOfTheWard", "", "");
            AddSpec(2, 63.4f, 6.0f, 25542, "CastStart", "Boss", "AncientQuaga", "P2AncientQuaga", "", "25542");
            AddSpec(2, 69.4f, 0f, 25542, "CastEnd", "Boss", "AncientQuaga", "P2AncientQuaga", "", "25542");
            AddSpec(2, 75.6f, 4.0f, 25543, "CastStart", "Boss", "HeavenlyHeel", "P2HeavenlyHeelAscalonMight", "", "25543");
            AddSpec(2, 79.6f, 0f, 25543, "CastEnd", "Boss", "HeavenlyHeel", "P2HeavenlyHeelAscalonMight", "", "25543");
            AddSpec(2, 86.1f, 0f, 0, "Mechanic", "Boss", "3x tankbuster cones", "P2HeavenlyHeelAscalonMight", "P2AscalonMight", "");
            AddSpec(2, 93.2f, 4.0f, 25569, "CastStart", "Boss", "SanctityofTheWard", "P2SanctityOfTheWard", "", "25569");
            AddSpec(2, 97.2f, 0f, 25569, "CastEnd", "Boss", "SanctityofTheWard", "P2SanctityOfTheWard", "", "25569");
            AddSpec(2, 100.3f, 0f, 0, "Untargetable", "Boss", "Trio 2", "P2SanctityOfTheWard", "", "");
            AddSpec(2, 105.9f, 0f, 25552, "CastStart", "Boss", "DragonsGaze", "P2SanctityOfTheWard", "", "25552");
            AddSpec(2, 109.9f, 0f, 0, "CastEnd", "Boss", "P2SanctityOfTheWard", "P2SanctityOfTheWard", "", "");
            AddSpec(2, 111.1f, 0f, 0, "Mechanic", "Boss", "Gazes", "P2SanctityOfTheWard", "P2SanctityOfTheWard1Gaze", "");
            AddSpec(2, 117.2f, 0f, 0, "Mechanic", "Boss", "Charges", "P2SanctityOfTheWard", "P2SanctityOfTheWard1Flares", "");
            AddSpec(2, 129.1f, 0f, 0, "Mechanic", "Boss", "Storms", "P2SanctityOfTheWard", "P2SanctityOfTheWard2HiemalStorm", "");
            AddSpec(2, 133.3f, 0f, 0, "Mechanic", "Boss", "Towers 1", "P2SanctityOfTheWard", "P2SanctityOfTheWard2Towers1", "");
            AddSpec(2, 143.7f, 0f, 0, "Mechanic", "Boss", "Knockback", "P2SanctityOfTheWard", "P2SanctityOfTheWard2Knockback", "");
            AddSpec(2, 146.7f, 0f, 0, "Mechanic", "Boss", "Towers 2", "P2SanctityOfTheWard", "P2SanctityOfTheWard2Towers2", "");
            AddSpec(2, 151.2f, 0f, 0, "Targetable", "Boss", "Reappear", "P2SanctityOfTheWard", "", "");
            AddSpec(2, 164.7f, 0f, 0, "Mechanic", "Boss", "Raidwide", "P2UltimateEnd", "P2UltimateEnd", "");
            AddSpec(2, 168.2f, 0f, 0, "Mechanic", "Boss", "Vulnerable", "P2UltimateEnd", "P2Discomposed", "");
            AddSpec(2, 174.2f, 3.0f, 25537, "CastStart", "Boss", "BroadSwingLR/BroadSwingRL", "P2BroadSwing", "", "25537,25536");
            AddSpec(2, 177.2f, 0f, 25537, "CastEnd", "Boss", "BroadSwingLR/BroadSwingRL", "P2BroadSwing", "", "25537,25536");
            AddSpec(2, 180.0f, 0f, 0, "Mechanic", "Boss", "Swings", "P2BroadSwing", "P2BroadSwing", "");
            AddSpec(2, 182.8f, 3.0f, 25537, "CastStart", "Boss", "BroadSwingLR/BroadSwingRL", "P2BroadSwing", "", "25537,25536");
            AddSpec(2, 185.8f, 0f, 25537, "CastEnd", "Boss", "BroadSwingLR/BroadSwingRL", "P2BroadSwing", "", "25537,25536");
            AddSpec(2, 188.6f, 0f, 0, "Mechanic", "Boss", "Swings", "P2BroadSwing", "P2BroadSwing", "");
            AddSpec(2, 191.0f, 6.0f, 25539, "CastStart", "Boss", "AethericBurstP2", "Phase2Thordan", "", "25539");
            AddSpec(2, 197.0f, 0f, 25539, "CastEnd", "Boss", "AethericBurstP2", "Phase2Thordan", "", "25539");
            AddSpec(3, 0.0f, 0f, 0, "Mechanic", "Boss", "P3FinalChorus", "P3FinalChorus", "", "");
            AddSpec(3, 9.2f, 0f, 0, "Targetable", "BossP3", "Raidwide + Reappear", "P3FinalChorus", "", "");
            AddSpec(3, 22.4f, 5.0f, 26381, "CastStart", "BossP3", "DiveFromGrace", "P3Dives", "", "26381");
            AddSpec(3, 27.4f, 0f, 26381, "CastEnd", "BossP3", "DiveFromGrace", "P3Dives", "", "26381");
            AddSpec(3, 29.5f, 7.6f, 26386, "CastStart", "BossP3", "Stack + Jump 1", "P3Dives", "", "26386,26387");
            AddSpec(3, 37.1f, 0f, 26386, "CastEnd", "BossP3", "GnashAndLash/LashAndGnash", "P3Dives", "", "26386,26387");
            AddSpec(3, 40.8f, 0f, 0, "Mechanic", "Boss", "In/out 1", "P3Dives", "P3GnashAndLash", "");
            AddSpec(3, 43.9f, 0f, 0, "Mechanic", "Boss", "Towers 1 + In/out 2", "P3Dives", "P3GnashAndLash", "");
            AddSpec(3, 46.4f, 0f, 0, "Mechanic", "Boss", "P3Geirskogul", "P3Dives", "P3Geirskogul", "");
            AddSpec(3, 47.2f, 0f, 0, "Mechanic", "Boss", "Jump 2", "P3Dives", "P3DiveFromGrace", "");
            AddSpec(3, 51.0f, 0f, 26386, "CastStart", "BossP3", "GnashAndLash/LashAndGnash", "P3Dives", "", "26386,26387");
            AddSpec(3, 53.8f, 0f, 0, "Mechanic", "Boss", "Towers 2", "P3Dives", "P3DiveFromGrace", "");
            AddSpec(3, 56.4f, 0f, 0, "Mechanic", "Boss", "P3Geirskogul", "P3Dives", "P3Geirskogul", "");
            AddSpec(3, 58.2f, 0f, 0, "Mechanic", "Boss", "Stack + Jump 3", "P3Dives", "P3DiveFromGrace", "");
            AddSpec(3, 58.6f, 0f, 0, "CastEnd", "BossP3", "P3Dives", "P3Dives", "", "");
            AddSpec(3, 62.3f, 0f, 0, "Mechanic", "Boss", "In/out 3", "P3Dives", "P3GnashAndLash", "");
            AddSpec(3, 65.4f, 0f, 0, "Mechanic", "Boss", "Towers 3 + In/out 4", "P3Dives", "P3GnashAndLash", "");
            AddSpec(3, 67.4f, 0f, 0, "Mechanic", "Boss", "P3Geirskogul", "P3Dives", "P3Geirskogul", "");
            AddSpec(3, 71.9f, 0f, 0, "Mechanic", "Boss", "Dive resolve", "P3Dives", "P3Geirskogul", "");
            AddSpec(3, 74.0f, 2.9f, 26379, "CastStart", "BossP3", "Drachenlance", "P3Drachenlance", "", "26379");
            AddSpec(3, 76.9f, 0f, 26379, "CastEnd", "BossP3", "Drachenlance", "P3Drachenlance", "", "26379");
            AddSpec(3, 77.6f, 0f, 0, "Mechanic", "Boss", "Cleave", "P3Drachenlance", "P3Drachenlance", "");
            AddSpec(3, 79.1f, 0f, 0, "Mechanic", "Boss", "P3DarkdragonDiveCounter", "P3SoulTether", "P3DarkdragonDiveCounter", "");
            AddSpec(3, 84.1f, 0f, 0, "Mechanic", "Boss", "Towers", "P3SoulTether", "P3DarkdragonDiveCounter", "");
            AddSpec(3, 91.2f, 0f, 0, "Mechanic", "Boss", "Tethers", "P3SoulTether", "P3SoulTether", "");
            AddSpec(3, 112.3f, 2.9f, 26379, "CastStart", "BossP3", "Drachenlance", "P3Drachenlance", "", "26379");
            AddSpec(3, 115.2f, 0f, 26379, "CastEnd", "BossP3", "Drachenlance", "P3Drachenlance", "", "26379");
            AddSpec(3, 115.9f, 0f, 0, "Mechanic", "Boss", "Cleave", "P3Drachenlance", "P3Drachenlance", "");
            AddSpec(3, 117.4f, 11.0f, 29750, "CastStart", "BossP3", "RevengeOfTheHordeP3", "Phase3Nidhogg", "", "29750");
            AddSpec(3, 128.4f, 0f, 29750, "CastEnd", "BossP3", "RevengeOfTheHordeP3", "Phase3Nidhogg", "", "29750");
            AddSpec(4, 0.0f, 0f, 0, "Mechanic", "Boss", "P4SoulOfFriendshipDevotion", "P4SoulOfFriendshipDevotion", "", "");
            AddSpec(4, SoulRules.MarkAt, 0f, 0, "Mechanic", "Boss", "Mark souls", "P4SoulOfFriendshipDevotion", "P4Souls", "");
            AddSpec(4, 17.3f, 0f, 0, "Targetable", "LeftEyeP4", "Buffs + eyes appear", "P4SoulOfFriendshipDevotion", "", "");
            AddSpec(4, SoulRules.GrantAt, 0f, 0, "Mechanic", "Boss", "Grant souls", "P4SoulOfFriendshipDevotion", "P4Souls", "");
            AddSpec(4, 24.6f, 0f, 0, "Mechanic", "Boss", "Raidwide", "P4SoulOfFriendshipDevotion", "P4Resentment", "");
            AddSpec(4, 30.0f, 3.0f, 26814, "CastStart", "LeftEyeP4", "Hatebound", "P4Hatebound", "", "26814");
            AddSpec(4, 30.0f, 3.0f, 26814, "CastStart", "RightEyeP4", "Hatebound", "P4Hatebound", "", "26814");
            AddSpec(4, 33.0f, 0f, 26814, "CastEnd", "LeftEyeP4", "Hatebound", "P4Hatebound", "", "26814");
            AddSpec(4, 33.0f, 0f, 26814, "CastEnd", "RightEyeP4", "Hatebound", "P4Hatebound", "", "26814");
            AddSpec(4, 33.8f, 0f, 0, "Mechanic", "Boss", "Colors", "P4Hatebound", "P4Hatebound", "");
            AddSpec(4, 39.9f, 0f, 0, "Mechanic", "Boss", "Pop yellow orbs", "P4Hatebound", "P4Hatebound", "");
            AddSpec(4, 45.9f, 0f, 0, "Mechanic", "Boss", "Pop blue orbs", "P4Hatebound", "P4Hatebound", "");
            AddSpec(4, 56.2f, 3.0f, 26819, "CastStart", "LeftEyeP4", "MirageDive", "P4Hatebound", "", "26819");
            AddSpec(4, 56.2f, 3.0f, 26819, "CastStart", "RightEyeP4", "MirageDive", "P4Hatebound", "", "26819");
            AddSpec(4, 59.2f, 0f, 26819, "CastEnd", "LeftEyeP4", "MirageDive", "P4Hatebound", "", "26819");
            AddSpec(4, 59.2f, 0f, 26819, "CastEnd", "RightEyeP4", "MirageDive", "P4Hatebound", "", "26819");
            AddSpec(4, 60.0f, 0f, 0, "Mechanic", "Boss", "Dive 1", "P4Hatebound", "P4MirageDive", "");
            AddSpec(4, 65.1f, 0f, 0, "Mechanic", "Boss", "Dive 2", "P4Hatebound", "P4MirageDive", "");
            AddSpec(4, 70.2f, 0f, 0, "Mechanic", "Boss", "Dive 3", "P4Hatebound", "P4MirageDive", "");
            AddSpec(4, 75.3f, 0f, 0, "Mechanic", "Boss", "Dive 4", "P4Hatebound", "P4MirageDive", "");
            AddSpec(4, 79.1f, 0f, 0, "Mechanic", "Boss", "P4SteepInRage", "P4SteepInRage", "", "");
            AddSpec(4, 79.1f, 6.0f, 26813, "CastStart", "LeftEyeP4", "SteepInRage", "P4SteepInRage", "", "26813");
            AddSpec(4, 79.1f, 6.0f, 26813, "CastStart", "RightEyeP4", "SteepInRage", "P4SteepInRage", "", "26813");
            AddSpec(4, 85.1f, 0f, 0, "Mechanic", "Boss", "Raidwide", "P4SteepInRage", "", "");
            AddSpec(4, 85.1f, 0f, 26813, "CastEnd", "LeftEyeP4", "SteepInRage", "P4SteepInRage", "", "26813");
            AddSpec(4, 85.1f, 0f, 26813, "CastEnd", "RightEyeP4", "SteepInRage", "P4SteepInRage", "", "26813");
            AddSpec(4, 92.3f, 0f, 0, "Mechanic", "Boss", "Enrage", "P4SteepInRage", "", "");
            AddSpec(5, 0.0f, 0f, 0, "Mechanic", "Boss", "P4IntermissionCharibert", "P4IntermissionCharibert", "", "");
            AddSpec(5, 19.9f, 0f, 0, "Targetable", "SerCharibert", "Boss appears", "P4IntermissionCharibert", "", "");
            AddSpec(5, 20.0f, 0f, 25316, "CastStart", "SerCharibert", "PureOfHeart", "P4IntermissionCharibert", "", "25316");
            AddSpec(5, 26.6f, 0f, 0, "Mechanic", "Boss", "Tank LB3", "P4IntermissionCharibert", "P4Haurchefant", "");
            AddSpec(5, 35.3f, 0f, 0, "Mechanic", "Boss", "Cone 1", "P4IntermissionCharibert", "P4IntermissionBrightwing", "");
            AddSpec(5, 40.3f, 0f, 0, "Mechanic", "Boss", "Cone 2", "P4IntermissionCharibert", "P4IntermissionBrightwing", "");
            AddSpec(5, 45.3f, 0f, 0, "Mechanic", "Boss", "Cone 3", "P4IntermissionCharibert", "P4IntermissionBrightwing", "");
            AddSpec(5, 50.3f, 0f, 0, "Mechanic", "Boss", "Cone 4", "P4IntermissionCharibert", "P4IntermissionBrightwing", "");
            AddSpec(5, 55.3f, 0f, 0, "CastEnd", "SerCharibert", "Raidwide", "P4IntermissionCharibert", "", "");
            AddSpec(5, 57.3f, 0f, 0, "Targetable", "Spear", "Spear appears", "P4IntermissionCharibert", "", "");
            AddSpec(5, 60.0f, 11.0f, 26971, "CastStart", "Spear", "Pierce", "Phase4Intermission", "", "26971");
            AddSpec(5, 71.0f, 0f, 26971, "CastEnd", "Spear", "Pierce", "Phase4Intermission", "", "26971");
            AddSpec(6, 0.0f, 0f, 0, "Mechanic", "Boss", "P5Start", "P5Start", "", "");
            AddSpec(6, 15.2f, 0f, 0, "Targetable", "BossP5", "Boss appears", "P5Start", "", "");
            AddSpec(6, 15.3f, 4.0f, 27526, "CastStart", "BossP5", "Incarnation", "P5WrathOfHeavens", "", "27526");
            AddSpec(6, 19.3f, 0f, 27526, "CastEnd", "BossP5", "Incarnation", "P5WrathOfHeavens", "", "27526");
            AddSpec(6, 22.5f, 3.0f, 27527, "CastStart", "BossP5", "DragonsEye", "P5WrathOfHeavens", "", "27527");
            AddSpec(6, 25.5f, 0f, 27527, "CastEnd", "BossP5", "DragonsEye", "P5WrathOfHeavens", "", "27527");
            AddSpec(6, 40.2f, 4.0f, 27529, "CastStart", "BossP5", "WrathOfTheHeavens", "P5WrathOfHeavens", "", "27529");
            AddSpec(6, 44.2f, 0f, 27529, "CastEnd", "BossP5", "WrathOfTheHeavens", "P5WrathOfHeavens", "", "27529");
            AddSpec(6, 47.3f, 0f, 0, "Untargetable", "BossP5", "Trio 1", "P5WrathOfHeavens", "", "");
            AddSpec(6, 50.0f, 0f, 0, "Mechanic", "Boss", "P5WrathOfTheHeavensSkywardLeap", "P5WrathOfHeavens", "P5WrathOfTheHeavensSkywardLeap", "");
            AddSpec(6, 53.7f, 0f, 0, "Mechanic", "Boss", "P5WrathOfTheHeavensChainLightning", "P5WrathOfHeavens", "P5WrathOfTheHeavensChainLightning", "");
            AddSpec(6, 55.2f, 0f, 0, "Mechanic", "Boss", "P5WrathOfTheHeavensEmptyDimension", "P5WrathOfHeavens", "P5WrathOfTheHeavensEmptyDimension", "");
            AddSpec(6, 56.2f, 0f, 0, "Mechanic", "Boss", "Charges + blue marker", "P5WrathOfHeavens", "P5WrathOfTheHeavensSpiralPierce", "");
            AddSpec(6, 57.4f, 0f, 0, "Mechanic", "Boss", "Twisters", "P5WrathOfHeavens", "P5WrathOfTheHeavensTwister", "");
            AddSpec(6, 58.4f, 3.3f, 25546, "CastStart", "BossP5", "AscalonsMercyRevealed", "P5WrathOfHeavens", "", "25546");
            AddSpec(6, 61.7f, 0f, 25546, "CastEnd", "BossP5", "AscalonsMercyRevealed", "P5WrathOfHeavens", "", "25546");
            AddSpec(6, 62.5f, 0f, 0, "Mechanic", "Boss", "Proteans", "P5WrathOfHeavens", "P5WrathOfTheHeavensAscalonsMercyRevealed", "");
            AddSpec(6, 63.4f, 0f, 0, "Mechanic", "Boss", "Green marker bait", "P5WrathOfHeavens", "P5Cauterize1", "");
            AddSpec(6, 64.6f, 0f, 0, "Mechanic", "Boss", "P5WrathOfTheHeavensEmptyDimension", "P5WrathOfHeavens", "P5WrathOfTheHeavensEmptyDimension", "");
            AddSpec(6, 69.6f, 0f, 0, "Mechanic", "Boss", "Trio 1 resolve", "P5WrathOfHeavens", "P5WrathOfTheHeavensEmptyDimension", "");
            AddSpec(6, 70.6f, 0f, 0, "Targetable", "BossP5", "Boss reappears", "P5WrathOfHeavens", "", "");
            AddSpec(6, 70.7f, 6.0f, 25542, "CastStart", "BossP5", "AncientQuaga", "P5AncientQuaga", "", "25542");
            AddSpec(6, 76.7f, 0f, 25542, "CastEnd", "BossP5", "AncientQuaga", "P5AncientQuaga", "", "25542");
            AddSpec(6, 83.1f, 4.0f, 25543, "CastStart", "BossP5", "HeavenlyHeel", "P5HeavenlyHeelAscalonMight", "", "25543");
            AddSpec(6, 87.1f, 0f, 25543, "CastEnd", "BossP5", "HeavenlyHeel", "P5HeavenlyHeelAscalonMight", "", "25543");
            AddSpec(6, 93.6f, 0f, 0, "Mechanic", "Boss", "3x tankbuster cones", "P5HeavenlyHeelAscalonMight", "P5AscalonMight", "");
            AddSpec(6, 100.7f, 4.0f, 27538, "CastStart", "BossP5", "DeathOfTheHeavens", "P5DeathOfTheHeavens", "", "27538");
            AddSpec(6, 104.7f, 0f, 27538, "CastEnd", "BossP5", "DeathOfTheHeavens", "P5DeathOfTheHeavens", "", "27538");
            AddSpec(6, 107.8f, 0f, 0, "Untargetable", "BossP5", "Trio 2", "P5DeathOfTheHeavens", "", "");
            AddSpec(6, 109.4f, 0f, 0, "Mechanic", "Boss", "P5DeathOfTheHeavensHeavyImpact", "P5DeathOfTheHeavens", "P5DeathOfTheHeavensHeavyImpact", "");
            AddSpec(6, 111.6f, 0f, 0, "Mechanic", "Boss", "P5DeathOfTheHeavensGaze", "P5DeathOfTheHeavens", "P5DeathOfTheHeavensGaze", "");
            AddSpec(6, 111.7f, 0f, 0, "Mechanic", "Boss", "P5DeathOfTheHeavensDooms", "P5DeathOfTheHeavens", "P5DeathOfTheHeavensDooms", "");
            AddSpec(6, 115.8f, 0f, 25548, "CastStart", "BossP5", "LightningStorm", "P5DeathOfTheHeavens", "", "25548");
            AddSpec(6, 119.9f, 0f, 0, "Mechanic", "Boss", "P5DeathOfTheHeavensHeavyImpact", "P5DeathOfTheHeavens", "P5DeathOfTheHeavensHeavyImpact", "");
            AddSpec(6, 121.5f, 0f, 0, "CastEnd", "BossP5", "P5DeathOfTheHeavens", "P5DeathOfTheHeavens", "", "");
            AddSpec(6, 121.8f, 0f, 0, "Mechanic", "Boss", "Charges", "P5DeathOfTheHeavens", "P5TwistingDive", "");
            AddSpec(6, 121.9f, 0f, 0, "Mechanic", "Boss", "Ring 2", "P5DeathOfTheHeavens", "P5DeathOfTheHeavensHeavyImpact", "");
            AddSpec(6, 122.0f, 0f, 0, "Mechanic", "Boss", "Spreads", "P5DeathOfTheHeavens", "P5DeathOfTheHeavensLightningStorm", "");
            AddSpec(6, 123.1f, 0f, 0, "Mechanic", "Boss", "Twisters", "P5DeathOfTheHeavens", "P5WrathOfTheHeavensTwister", "");
            AddSpec(6, 123.7f, 0f, 0, "Mechanic", "Boss", "Ring 3", "P5DeathOfTheHeavens", "P5DeathOfTheHeavensHeavyImpact", "");
            AddSpec(6, 125.6f, 0f, 0, "Mechanic", "Boss", "Ring 4", "P5DeathOfTheHeavens", "P5DeathOfTheHeavensHeavyImpact", "");
            AddSpec(6, 127.5f, 0f, 0, "Mechanic", "Boss", "P5DeathOfTheHeavensHeavyImpact", "P5DeathOfTheHeavens", "P5DeathOfTheHeavensHeavyImpact", "");
            AddSpec(6, 128.1f, 0f, 0, "Mechanic", "Boss", "P5WrathOfTheHeavensTwister", "P5DeathOfTheHeavens", "P5WrathOfTheHeavensTwister", "");
            AddSpec(6, 130.0f, 0f, 25552, "CastStart", "BossP5", "DragonsGaze", "P5DeathOfTheHeavens", "", "25552");
            AddSpec(6, 134.0f, 0f, 0, "CastEnd", "BossP5", "P5DeathOfTheHeavens", "P5DeathOfTheHeavens", "", "");
            AddSpec(6, 135.1f, 0f, 0, "Mechanic", "Boss", "Knockback", "P5DeathOfTheHeavens", "P5DeathOfTheHeavensHeavensflame", "");
            AddSpec(6, 135.2f, 0f, 0, "Mechanic", "Boss", "Gaze", "P5DeathOfTheHeavens", "P5DeathOfTheHeavensGaze", "");
            AddSpec(6, 137.7f, 0f, 0, "Mechanic", "Boss", "Playstation resolve", "P5DeathOfTheHeavens", "P5DeathOfTheHeavensHeavensflame", "");
            AddSpec(6, 140.1f, 0f, 0, "Mechanic", "Boss", "Meteors spawn", "P5DeathOfTheHeavens", "P5DeathOfTheHeavensMeteorCircle", "");
            AddSpec(6, 154.9f, 0f, 0, "Targetable", "BossP5", "Meteors enrage", "P5DeathOfTheHeavens", "", "");
            AddSpec(6, 157.0f, 6.0f, 25542, "CastStart", "BossP5", "AncientQuaga", "P5AncientQuaga", "", "25542");
            AddSpec(6, 163.0f, 0f, 25542, "CastEnd", "BossP5", "AncientQuaga", "P5AncientQuaga", "", "25542");
            AddSpec(6, 169.2f, 4.0f, 25543, "CastStart", "BossP5", "HeavenlyHeel", "P5HeavenlyHeelAscalonMight", "", "25543");
            AddSpec(6, 173.2f, 0f, 25543, "CastEnd", "BossP5", "HeavenlyHeel", "P5HeavenlyHeelAscalonMight", "", "25543");
            AddSpec(6, 179.7f, 0f, 0, "Mechanic", "Boss", "3x tankbuster cones", "P5HeavenlyHeelAscalonMight", "P5AscalonMight", "");
            AddSpec(6, 184.5f, 6.0f, 27528, "CastStart", "BossP5", "AethericBurstP5", "Phase5KingThordan", "", "27528");
            AddSpec(6, 190.5f, 0f, 27528, "CastEnd", "BossP5", "AethericBurstP5", "Phase5KingThordan", "", "27528");
            AddSpec(7, 0.0f, 0f, 0, "Mechanic", "Boss", "P6Start", "P6Start", "", "");
            AddSpec(7, 6.6f, 0f, 0, "Untargetable", "BossP5", "Boss disappears", "P6Start", "", "");
            AddSpec(7, 17.0f, 0f, 0, "Targetable", "NidhoggP6", "Dragons appear", "P6Start", "", "");
            AddSpec(7, 28.4f, 6.3f, 27954, "CastStart", "NidhoggP6", "DreadWyrmsbreathNormal/DreadWyrmsbreathGlow", "P6Wyrmsbreath1", "", "27954,27955");
            AddSpec(7, 28.4f, 6.3f, 27956, "CastStart", "HraesvelgrP6", "GreatWyrmsbreathNormal/GreatWyrmsbreathGlow", "P6Wyrmsbreath1", "", "27956,27957");
            AddSpec(7, 34.7f, 0f, 27954, "CastEnd", "NidhoggP6", "DreadWyrmsbreathNormal/DreadWyrmsbreathGlow", "P6Wyrmsbreath1", "", "27954,27955");
            AddSpec(7, 34.7f, 0f, 27956, "CastEnd", "HraesvelgrP6", "GreatWyrmsbreathNormal/GreatWyrmsbreathGlow", "P6Wyrmsbreath1", "", "27956,27957");
            AddSpec(7, 35.4f, 0f, 0, "Mechanic", "Boss", "P6SwirlingBlizzard", "P6Wyrmsbreath1", "P6SwirlingBlizzard", "");
            AddSpec(7, 35.5f, 0f, 0, "Mechanic", "Boss", "Wyrmsbreath 1", "P6Wyrmsbreath1", "P6Wyrmsbreath", "");
            AddSpec(7, 42.7f, 0f, 0, "Mechanic", "Boss", "Mortal vow apply", "P6MortalVow", "P6MortalVow", "");
            AddSpec(7, 45.8f, 8.0f, 27971, "CastStart", "NidhoggP6", "AkhAfahN", "P6AkhAfah", "", "27971");
            AddSpec(7, 45.8f, 8.0f, 27969, "CastStart", "HraesvelgrP6", "AkhAfahH", "P6AkhAfah", "", "27969");
            AddSpec(7, 53.8f, 0f, 27971, "CastEnd", "NidhoggP6", "AkhAfahN", "P6AkhAfah", "", "27971");
            AddSpec(7, 53.8f, 0f, 27969, "CastEnd", "HraesvelgrP6", "AkhAfahH", "P6AkhAfah", "", "27969");
            AddSpec(7, 54.0f, 0f, 0, "Mechanic", "Boss", "Party stacks + HP check", "P6AkhAfah", "P6AkhAfah", "");
            AddSpec(7, 57.8f, 0f, 0, "Untargetable", "NidhoggP6", "Nidhogg disappears", "P6HallowedWingsPlume1", "", "");
            AddSpec(7, 59.6f, 7.5f, 27939, "CastStart", "HraesvelgrP6", "HallowedWingsLN/HallowedWingsLF/HallowedWingsRN/HallowedWingsRF", "P6HallowedWingsPlume1", "", "27939,27940,27942,27943");
            AddSpec(7, 67.1f, 0f, 27939, "CastEnd", "HraesvelgrP6", "HallowedWingsLN/HallowedWingsLF/HallowedWingsRN/HallowedWingsRF", "P6HallowedWingsPlume1", "", "27939,27940,27942,27943");
            AddSpec(7, 68.1f, 0f, 0, "Mechanic", "Boss", "Safe quarter + near/far tankbusters", "P6HallowedWingsPlume1", "P6HallowedWings", "");
            AddSpec(7, 76.8f, 0f, 0, "Mechanic", "Boss", "Mortal vow pass 1", "P6HallowedWingsPlume1", "P6MortalVow", "");
            AddSpec(7, 79.8f, 2.5f, 27973, "CastStart", "NidhoggP6", "WrothFlames", "P6WrothFlames", "", "27973");
            AddSpec(7, 82.3f, 0f, 27973, "CastEnd", "NidhoggP6", "WrothFlames", "P6WrothFlames", "", "27973");
            AddSpec(7, 82.8f, 0f, 0, "Untargetable", "HraesvelgrP6", "Hraesvelgr disappears", "P6WrothFlames", "", "");
            AddSpec(7, 84.1f, 0f, 0, "Targetable", "HraesvelgrP6", "P6WrothFlames", "P6WrothFlames", "", "");
            AddSpec(7, 85.1f, 0f, 27974, "CastStart", "NidhoggP6", "AkhMornFirst", "P6WrothFlames", "", "27974");
            AddSpec(7, 93.1f, 0f, 0, "CastEnd", "NidhoggP6", "Stack start", "P6WrothFlames", "", "");
            AddSpec(7, 93.2f, 0f, 0, "Mechanic", "Boss", "Line", "P6WrothFlames", "P6WrothFlames", "");
            AddSpec(7, 94.8f, 0f, 0, "Mechanic", "Boss", "P6AkhMorn", "P6WrothFlames", "P6AkhMorn", "");
            AddSpec(7, 96.3f, 0f, 0, "Mechanic", "Boss", "P6AkhMorn", "P6WrothFlames", "P6AkhMorn", "");
            AddSpec(7, 96.4f, 0f, 0, "Mechanic", "Boss", "Cross 1", "P6WrothFlames", "P6WrothFlames", "");
            AddSpec(7, 97.9f, 0f, 0, "Mechanic", "Boss", "P6AkhMorn", "P6WrothFlames", "P6AkhMorn", "");
            AddSpec(7, 98.4f, 0f, 0, "Mechanic", "Boss", "Cross 2", "P6WrothFlames", "P6WrothFlames", "");
            AddSpec(7, 99.5f, 0f, 27947, "CastStart", "NidhoggP6", "HotWing/HotTail", "P6WrothFlames", "", "27947,27949");
            AddSpec(7, 101.4f, 0f, 0, "Mechanic", "Boss", "Cross 3", "P6WrothFlames", "P6WrothFlames", "");
            AddSpec(7, 105.0f, 0f, 0, "CastEnd", "NidhoggP6", "P6WrothFlames", "P6WrothFlames", "", "");
            AddSpec(7, 106.0f, 0f, 0, "Mechanic", "Boss", "Sides/center", "P6WrothFlames", "P6HotWingTail", "");
            AddSpec(7, 106.9f, 0f, 0, "Mechanic", "Boss", "Stack/spread", "P6WrothFlames", "P6SpreadingEntangledFlames", "");
            AddSpec(7, 110.9f, 0f, 0, "Mechanic", "Boss", "Mortal vow pass 2", "P6WrothFlames", "P6MortalVow", "");
            AddSpec(7, 115.1f, 8.0f, 27971, "CastStart", "NidhoggP6", "AkhAfahN", "P6AkhAfah", "", "27971");
            AddSpec(7, 115.1f, 8.0f, 27969, "CastStart", "HraesvelgrP6", "AkhAfahH", "P6AkhAfah", "", "27969");
            AddSpec(7, 123.1f, 0f, 27971, "CastEnd", "NidhoggP6", "AkhAfahN", "P6AkhAfah", "", "27971");
            AddSpec(7, 123.1f, 0f, 27969, "CastEnd", "HraesvelgrP6", "AkhAfahH", "P6AkhAfah", "", "27969");
            AddSpec(7, 123.3f, 0f, 0, "Mechanic", "Boss", "Party stacks + HP check", "P6AkhAfah", "P6AkhAfah", "");
            AddSpec(7, 127.8f, 7.5f, 27939, "CastStart", "HraesvelgrP6", "HallowedWingsLN/HallowedWingsLF/HallowedWingsRN/HallowedWingsRF", "P6HallowedWingsPlume2", "", "27939,27940,27942,27943");
            AddSpec(7, 129.8f, 5.5f, 27947, "CastStart", "NidhoggP6", "HotWing/HotTail", "P6HallowedWingsPlume2", "", "27947,27949");
            AddSpec(7, 135.3f, 0f, 27939, "CastEnd", "HraesvelgrP6", "HallowedWingsLN/HallowedWingsLF/HallowedWingsRN/HallowedWingsRF", "P6HallowedWingsPlume2", "", "27939,27940,27942,27943");
            AddSpec(7, 135.3f, 0f, 27947, "CastEnd", "NidhoggP6", "HotWing/HotTail", "P6HallowedWingsPlume2", "", "27947,27949");
            AddSpec(7, 136.3f, 0f, 0, "Mechanic", "Boss", "Safe line + near/far tankbusters", "P6HallowedWingsPlume2", "P6HotWingTail", "");
            AddSpec(7, 145.0f, 0f, 0, "Mechanic", "Boss", "Mortal vow pass 3", "P6HallowedWingsPlume2", "P6MortalVow", "");
            AddSpec(7, 148.9f, 6.3f, 27954, "CastStart", "NidhoggP6", "DreadWyrmsbreathNormal/DreadWyrmsbreathGlow", "P6Wyrmsbreath2", "", "27954,27955");
            AddSpec(7, 148.9f, 6.3f, 27956, "CastStart", "HraesvelgrP6", "GreatWyrmsbreathNormal/GreatWyrmsbreathGlow", "P6Wyrmsbreath2", "", "27956,27957");
            AddSpec(7, 155.2f, 0f, 27954, "CastEnd", "NidhoggP6", "DreadWyrmsbreathNormal/DreadWyrmsbreathGlow", "P6Wyrmsbreath2", "", "27954,27955");
            AddSpec(7, 155.2f, 0f, 27956, "CastEnd", "HraesvelgrP6", "GreatWyrmsbreathNormal/GreatWyrmsbreathGlow", "P6Wyrmsbreath2", "", "27956,27957");
            AddSpec(7, 155.9f, 0f, 0, "Mechanic", "Boss", "P6SwirlingBlizzard", "P6Wyrmsbreath2", "P6SwirlingBlizzard", "");
            AddSpec(7, 156.0f, 0f, 0, "Mechanic", "Boss", "Wyrmsbreath 2", "P6Wyrmsbreath2", "P6Wyrmsbreath", "");
            AddSpec(7, 161.0f, 0f, 0, "Untargetable", "NidhoggP6", "Bosses disappear", "P6Touchdown", "", "");
            AddSpec(7, 162.3f, 0f, 0, "Targetable", "NidhoggP6", "P6Touchdown", "P6Touchdown", "", "");
            AddSpec(7, 163.5f, 5.0f, 27966, "CastStart", "NidhoggP6", "CauterizeN", "P6Touchdown", "", "27966");
            AddSpec(7, 163.5f, 5.0f, 27967, "CastStart", "HraesvelgrP6", "CauterizeH", "P6Touchdown", "", "27967");
            AddSpec(7, 166.93f, 0f, 0, "Mechanic", "Helper", "Boiling/freezing transformation", "P6Touchdown", "P6ElementTransformation", "");
            AddSpec(7, 168.5f, 0f, 27966, "CastEnd", "NidhoggP6", "CauterizeN", "P6Touchdown", "", "27966");
            AddSpec(7, 168.5f, 0f, 27967, "CastEnd", "HraesvelgrP6", "CauterizeH", "P6Touchdown", "", "27967");
            AddSpec(7, 175.5f, 0f, 0, "Mechanic", "Boss", "Proximity", "P6Touchdown", "P6Touchdown", "");
            AddSpec(7, 176.7f, 0f, 27937, "CastStart", "NidhoggP6", "RevengeOfTheHordeP6", "P6Touchdown", "", "27937");
            AddSpec(7, 179.0f, 0f, 0, "Mechanic", "Boss", "Mortal vow pass 4", "P6Touchdown", "P6MortalVow", "");
            AddSpec(7, 201.7f, 0f, 0, "CastEnd", "NidhoggP6", "Enrage", "P6Touchdown", "", "");
            AddSpec(8, 0.0f, 0f, 0, "Mechanic", "Boss", "P7Start", "P7Start", "", "");
            AddSpec(8, 10.3f, 0f, 0, "Mechanic", "Boss", "Raidwide", "P7Start", "P4Resentment", "");
            AddSpec(8, 27.3f, 0f, 0, "Mechanic", "Boss", "Raidwide", "P7Start", "P7Shockwave", "");
            AddSpec(8, 43.0f, 0f, 0, "Mechanic", "Boss", "Raidwide", "P7Start", "P7AlternativeEnd", "");
            AddSpec(8, 52.1f, 0f, 0, "Targetable", "BossP7", "Boss appears", "P7Start", "", "");
            AddSpec(8, 56.3f, 6.0f, 28059, "CastStart", "BossP7", "ExaflaresEdge", "P7ExaflareEdge", "", "28059");
            AddSpec(8, 62.3f, 0f, 28059, "CastEnd", "BossP7", "ExaflaresEdge", "P7ExaflareEdge", "", "28059");
            AddSpec(8, 63.2f, 0f, 0, "Mechanic", "Boss", "Exaflares 1", "P7ExaflareEdge", "P7ExaflaresEdge", "");
            AddSpec(8, 63.5f, 0f, 0, "Mechanic", "Boss", "In/out", "P7ExaflareEdge", "P7FlamesIceOfAscalon", "");
            AddSpec(8, 65.1f, 0f, 0, "Mechanic", "Boss", "Exaflares 2", "P7ExaflareEdge", "P7ExaflaresEdge", "");
            AddSpec(8, 67.0f, 0f, 0, "Mechanic", "Boss", "Exaflares 3", "P7ExaflareEdge", "P7ExaflaresEdge", "");
            AddSpec(8, 71.5f, 0f, 0, "Mechanic", "Boss", "Trinity 1", "P7Trinity", "P7Trinity", "");
            AddSpec(8, 75.5f, 0f, 0, "Mechanic", "Boss", "Trinity 2", "P7Trinity", "P7Trinity", "");
            AddSpec(8, 77.5f, 6.0f, 28051, "CastStart", "BossP7", "AkhMornsEdge", "P7AkhMornsEdge", "", "28051");
            AddSpec(8, 83.5f, 0f, 28051, "CastEnd", "BossP7", "AkhMornsEdge", "P7AkhMornsEdge", "", "28051");
            AddSpec(8, 84.2f, 0f, 0, "Mechanic", "Boss", "Towers 1", "P7AkhMornsEdge", "P7AkhMornsEdge", "");
            AddSpec(8, 84.3f, 0f, 0, "Mechanic", "Boss", "In/out", "P7AkhMornsEdge", "P7FlamesIceOfAscalon", "");
            AddSpec(8, 86.4f, 0f, 0, "Mechanic", "Boss", "P7AkhMornsEdge", "P7AkhMornsEdge", "P7AkhMornsEdge", "");
            AddSpec(8, 89.6f, 0f, 0, "Mechanic", "Boss", "P7AkhMornsEdge", "P7AkhMornsEdge", "P7AkhMornsEdge", "");
            AddSpec(8, 96.0f, 0f, 0, "Mechanic", "Boss", "Trinity 1", "P7Trinity", "P7Trinity", "");
            AddSpec(8, 100.0f, 0f, 0, "Mechanic", "Boss", "Trinity 2", "P7Trinity", "P7Trinity", "");
            AddSpec(8, 101.9f, 8.0f, 28057, "CastStart", "BossP7", "GigaflaresEdge", "P7GigaflaresEdge", "", "28057");
            AddSpec(8, 109.9f, 0f, 28057, "CastEnd", "BossP7", "GigaflaresEdge", "P7GigaflaresEdge", "", "28057");
            AddSpec(8, 110.9f, 0f, 0, "Mechanic", "Boss", "Gigaflare 1", "P7GigaflaresEdge", "P7GigaflaresEdge", "");
            AddSpec(8, 111.1f, 0f, 0, "Mechanic", "Boss", "In/out", "P7GigaflaresEdge", "P7FlamesIceOfAscalon", "");
            AddSpec(8, 114.9f, 0f, 0, "Mechanic", "Boss", "Gigaflare 2", "P7GigaflaresEdge", "P7GigaflaresEdge", "");
            AddSpec(8, 118.9f, 0f, 0, "Mechanic", "Boss", "Gigaflare 3", "P7GigaflaresEdge", "P7GigaflaresEdge", "");
            AddSpec(8, 129.1f, 0f, 0, "Mechanic", "Boss", "Trinity 1", "P7Trinity", "P7Trinity", "");
            AddSpec(8, 133.1f, 0f, 0, "Mechanic", "Boss", "Trinity 2", "P7Trinity", "P7Trinity", "");
            AddSpec(8, 135.1f, 6.0f, 28059, "CastStart", "BossP7", "ExaflaresEdge", "P7ExaflareEdge", "", "28059");
            AddSpec(8, 141.1f, 0f, 28059, "CastEnd", "BossP7", "ExaflaresEdge", "P7ExaflareEdge", "", "28059");
            AddSpec(8, 142.0f, 0f, 0, "Mechanic", "Boss", "Exaflares 1", "P7ExaflareEdge", "P7ExaflaresEdge", "");
            AddSpec(8, 142.3f, 0f, 0, "Mechanic", "Boss", "In/out", "P7ExaflareEdge", "P7FlamesIceOfAscalon", "");
            AddSpec(8, 143.9f, 0f, 0, "Mechanic", "Boss", "Exaflares 2", "P7ExaflareEdge", "P7ExaflaresEdge", "");
            AddSpec(8, 145.8f, 0f, 0, "Mechanic", "Boss", "Exaflares 3", "P7ExaflareEdge", "P7ExaflaresEdge", "");
            AddSpec(8, 150.3f, 0f, 0, "Mechanic", "Boss", "Trinity 1", "P7Trinity", "P7Trinity", "");
            AddSpec(8, 154.3f, 0f, 0, "Mechanic", "Boss", "Trinity 2", "P7Trinity", "P7Trinity", "");
            AddSpec(8, 156.3f, 6.0f, 28051, "CastStart", "BossP7", "AkhMornsEdge", "P7AkhMornsEdge", "", "28051");
            AddSpec(8, 162.3f, 0f, 28051, "CastEnd", "BossP7", "AkhMornsEdge", "P7AkhMornsEdge", "", "28051");
            AddSpec(8, 163.0f, 0f, 0, "Mechanic", "Boss", "Towers 1", "P7AkhMornsEdge", "P7AkhMornsEdge", "");
            AddSpec(8, 163.1f, 0f, 0, "Mechanic", "Boss", "In/out", "P7AkhMornsEdge", "P7FlamesIceOfAscalon", "");
            AddSpec(8, 165.2f, 0f, 0, "Mechanic", "Boss", "P7AkhMornsEdge", "P7AkhMornsEdge", "P7AkhMornsEdge", "");
            AddSpec(8, 169.5f, 0f, 0, "Mechanic", "Boss", "P7AkhMornsEdge", "P7AkhMornsEdge", "P7AkhMornsEdge", "");
            AddSpec(8, 175.9f, 0f, 0, "Mechanic", "Boss", "Trinity 1", "P7Trinity", "P7Trinity", "");
            AddSpec(8, 179.9f, 0f, 0, "Mechanic", "Boss", "Trinity 2", "P7Trinity", "P7Trinity", "");
            AddSpec(8, 181.8f, 8.0f, 28057, "CastStart", "BossP7", "GigaflaresEdge", "P7GigaflaresEdge", "", "28057");
            AddSpec(8, 189.8f, 0f, 28057, "CastEnd", "BossP7", "GigaflaresEdge", "P7GigaflaresEdge", "", "28057");
            AddSpec(8, 190.8f, 0f, 0, "Mechanic", "Boss", "Gigaflare 1", "P7GigaflaresEdge", "P7GigaflaresEdge", "");
            AddSpec(8, 191.0f, 0f, 0, "Mechanic", "Boss", "In/out", "P7GigaflaresEdge", "P7FlamesIceOfAscalon", "");
            AddSpec(8, 194.8f, 0f, 0, "Mechanic", "Boss", "Gigaflare 2", "P7GigaflaresEdge", "P7GigaflaresEdge", "");
            AddSpec(8, 198.8f, 0f, 0, "Mechanic", "Boss", "Gigaflare 3", "P7GigaflaresEdge", "P7GigaflaresEdge", "");
            AddSpec(8, 209.0f, 0f, 0, "Mechanic", "Boss", "Trinity 1", "P7Trinity", "P7Trinity", "");
            AddSpec(8, 213.0f, 0f, 0, "Mechanic", "Boss", "Trinity 2", "P7Trinity", "P7Trinity", "");
            AddSpec(8, 215.0f, 6.0f, 28059, "CastStart", "BossP7", "ExaflaresEdge", "P7ExaflareEdge", "", "28059");
            AddSpec(8, 221.0f, 0f, 28059, "CastEnd", "BossP7", "ExaflaresEdge", "P7ExaflareEdge", "", "28059");
            AddSpec(8, 221.9f, 0f, 0, "Mechanic", "Boss", "Exaflares 1", "P7ExaflareEdge", "P7ExaflaresEdge", "");
            AddSpec(8, 222.2f, 0f, 0, "Mechanic", "Boss", "In/out", "P7ExaflareEdge", "P7FlamesIceOfAscalon", "");
            AddSpec(8, 223.8f, 0f, 0, "Mechanic", "Boss", "Exaflares 2", "P7ExaflareEdge", "P7ExaflaresEdge", "");
            AddSpec(8, 225.7f, 0f, 0, "Mechanic", "Boss", "Exaflares 3", "P7ExaflareEdge", "P7ExaflaresEdge", "");
            AddSpec(8, 230.2f, 0f, 0, "Mechanic", "Boss", "Trinity 1", "P7Trinity", "P7Trinity", "");
            AddSpec(8, 234.2f, 0f, 0, "Mechanic", "Boss", "Trinity 2", "P7Trinity", "P7Trinity", "");
            AddSpec(8, 236.2f, 6.0f, 28051, "CastStart", "BossP7", "AkhMornsEdge", "P7AkhMornsEdge", "", "28051");
            AddSpec(8, 242.2f, 0f, 28051, "CastEnd", "BossP7", "AkhMornsEdge", "P7AkhMornsEdge", "", "28051");
            AddSpec(8, 242.9f, 0f, 0, "Mechanic", "Boss", "Towers 1", "P7AkhMornsEdge", "P7AkhMornsEdge", "");
            AddSpec(8, 243.0f, 0f, 0, "Mechanic", "Boss", "In/out", "P7AkhMornsEdge", "P7FlamesIceOfAscalon", "");
            AddSpec(8, 245.1f, 0f, 0, "Mechanic", "Boss", "P7AkhMornsEdge", "P7AkhMornsEdge", "P7AkhMornsEdge", "");
            AddSpec(8, 250.5f, 0f, 0, "Mechanic", "Boss", "P7AkhMornsEdge", "P7AkhMornsEdge", "P7AkhMornsEdge", "");
            AddSpec(8, 256.9f, 0f, 0, "Mechanic", "Boss", "Trinity 1", "P7Trinity", "P7Trinity", "");
            AddSpec(8, 260.9f, 0f, 0, "Mechanic", "Boss", "Trinity 2", "P7Trinity", "P7Trinity", "");
            AddSpec(8, 262.8f, 10.0f, 28206, "CastStart", "BossP7", "MornAfahsEdge", "P7MornAfahsEdge", "", "28206");
            AddSpec(8, 272.8f, 0f, 28206, "CastEnd", "BossP7", "MornAfahsEdge", "P7MornAfahsEdge", "", "28206");
            AddSpec(8, 273.5f, 0f, 0, "Mechanic", "Boss", "Enrage 1", "P7MornAfahsEdge", "P7MornAfahsEdge", "");
            AddSpec(8, 276.7f, 0f, 0, "Mechanic", "Boss", "Enrage 2", "P7MornAfahsEdge", "P7MornAfahsEdge", "");
            AddSpec(8, 279.9f, 0f, 0, "Mechanic", "Boss", "Enrage 3", "P7MornAfahsEdge", "P7MornAfahsEdge", "");
        }
    }
}










