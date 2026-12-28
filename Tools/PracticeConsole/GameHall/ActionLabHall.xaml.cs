using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Moniqi.Control.Transport;

namespace Moniqi.Desktop
{
    public partial class ActionLabHall : UserControl
    {
        private readonly ActionLabLaunch launch=new ActionLabLaunch();
        private ControlClient owner;
        private ControlClientView shown;
        private string block;
        private string mode="drill";
        private bool followingMode;
        internal bool Pending=>launch.Pending;
        internal Func<string> CheckTarget;

        public ActionLabHall()
        {
            InitializeComponent();
            IsVisibleChanged+=(s,e)=>{if(!IsVisible)Detach();};
            Paint();
        }

        private void ModeChanged(object sender,RoutedEventArgs e)
        {
            if(followingMode || Pending || !(sender is RadioButton radio))return;
            mode=(string)radio.Tag;
            launch.Cancel();
            if(Goal!=null)Paint();
        }
        private void StartLab(object sender,RoutedEventArgs e)
        {
            if(Pending || owner==null || !Launch.IsEnabled)return;
            block=CheckTarget?.Invoke();
            if(string.IsNullOrEmpty(block))launch.Begin(owner,shown,mode,DateTime.UtcNow);
            Paint();
        }

        internal void Detach()
        {
            owner=null;
            shown=null;
            block=null;
            launch.Cancel();
            Paint();
        }
        internal void Refresh(ControlClient client,string problem)
        {
            if(!ReferenceEquals(owner,client))Detach();
            owner=client;
            shown=client?.View;
            block=problem;
            if(!string.IsNullOrEmpty(block))
            {
                if(Pending)launch.Cancel("連線或牌室狀態已變化，請確認遊戲內狀態。");
            }
            else launch.Observe(client,shown,DateTime.UtcNow);
            Paint();
        }
        private void Paint()
        {
            var view=shown;
            var s=view?.Snapshot;
            var reason=string.IsNullOrEmpty(block)?ActionLabLaunch.Block(view,mode):block;
            bool running=s?.dutyId=="actionlab" && (s.state=="running" || s.state=="paused");
            if(running && !Pending && mode!=s.phaseId && (s.phaseId=="drill" || s.phaseId=="duel" || s.phaseId=="crossfire" || s.phaseId=="rogue"))
            {
                mode=s.phaseId;
                followingMode=true;
                try { (mode=="duel"?Duel:mode=="crossfire"?Crossfire:mode=="rogue"?Rogue:Drill).IsChecked=true; }
                finally { followingMode=false; }
            }
            Launch.Content=Pending?"正在準備…":running?s.dutyComplete?"本輪完成":"已在場內":s?.state=="ready" && s.dutyId=="actionlab"?"開始練習":"進入練習場";
            Modes.IsEnabled=!Pending && !running;
            Launch.IsEnabled=!Pending && reason==null;
            var job=s?.practiceJob;
            var label=job?.supportedJobs?.FirstOrDefault(p=>p!=null && p.jobId==job.effectiveJob && p.level==90)?.name;
            if(label?.EndsWith(" 90",StringComparison.Ordinal)==true)label=label.Substring(0,label.Length-3);
            Profile.Text=(!string.IsNullOrEmpty(label) && job.effectiveLevel==100?label+"  Lv.100":"100 級戰鬥職業")+"   ·   裝等 735 基準配裝";
            var current=running?s.phaseId:mode;
            string title=current=="duel"?"單人對練":current=="crossfire"?"雙敵夾擊":current=="rogue"?"肉鴿冒險":"自由練招";
            Progression.Text=current=="rogue"?"在遊戲內的冒險面板選擇祝福、查看下場敵人。前三場勝利可選遺物，3 枚代幣刷新，20 枚加購。":
                "輸入 /tataruhelper 打開局內強化。開局有一點，每命中四次再得一點。學會的新月島技能會放進遊戲熱鍵欄。";
            Goal.Text=current=="duel"?"練習目標   ·   在直刺讀條將滿時閃步，隨後用職業攻擊反擊。":
                current=="crossfire"?"練習目標   ·   先引導落焰，再橫向閃步，轉向兩名對手打出穿透反擊。":
                current=="rogue"?"冒險目標   ·   連贏四場。生命和復唱跨場保留，選擇獎勵期間暫停計時。":
                "練習目標   ·   先學魔彗星，再命中四次，將它進化為隕石。";
            Status.Text=Pending?launch.Message:running?title+"   ·   "+reason:
                !string.IsNullOrEmpty(launch.Message)?launch.Message:reason??"旅館與職業已就緒，點擊上方按鈕開始「"+title+"」。";
            Indicator.Fill=running || Launch.IsEnabled?new SolidColorBrush(Color.FromRgb(82,202,165)):
                new SolidColorBrush(Color.FromRgb(148,161,181));
        }
    }
}

