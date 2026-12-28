using System;
using System.Linq;
using Moniqi.Control.Protocol;
using Moniqi.Control.Transport;

namespace Moniqi.Control.Transport
{
    public sealed partial class ControlClient
    {
        // Submit fills in the generation from the current snapshot. Prevent a
        // change between the user's selection and that read from retargeting it.
        internal string SubmitLab(RuntimeSnapshot shown,string phase)
        {
            lock(gate)
            {
                if(shown==null || snapshot==null || shown.runtimeId!=snapshot.runtimeId ||
                    shown.generation!=snapshot.generation || shown.state!=snapshot.state ||
                    shown.dutyId!=snapshot.dutyId || shown.phaseId!=snapshot.phaseId ||
                    shown.practiceJob?.effectiveJob!=snapshot.practiceJob?.effectiveJob ||
                    Desktop.ActionLabLaunch.Block(View,phase)!=null)return null;
                return Submit(new ControlCommand {
                    action=shown.state=="offline"?"enter":"start",dutyId="actionlab",phaseId=phase,seed=phase=="rogue"?0:1
                });
            }
        }
    }
}

namespace Moniqi.Desktop
{
    // A launch is a single user decision. Never infer permission to start
    // from finding a ready arena after reconnecting or switching clients.
    internal sealed class ActionLabLaunch
    {
        private string runtime,phase,id,action;
        private int job;
        private long generation;
        private DateTime deadline;
        internal bool Pending => id!=null;
        internal string Message {get;private set;}="";
        internal static string Block(ControlClientView view,string mode)
        {
            var s=view?.Snapshot;
            if(view?.State!="connected" || s==null || string.IsNullOrEmpty(s.runtimeId))
                return "請登入練習客戶端，在旅館客房內開始。";
            if(!s.loggedIn)return "請先登入角色並進入旅館客房。";
            if(s.room!=null && s.room.state!="idle")return "請先退出聯機房間。";
            if(s.dutyId=="actionlab" && (s.state=="running" || s.state=="paused"))
                return s.dutyComplete?"本輪已完成，可在遊戲內再來一輪。":s.phaseId=="rogue"?
                    "請在遊戲內選擇祝福和遺物。輸入 /tataruhelper 可重新打開面板。":
                    "練習已在遊戲內打開。使用原有熱鍵，輸入 /tataruhelper 強化或離場。";
            if(!string.IsNullOrEmpty(s.dutyId) && s.dutyId!="actionlab")return "請先結束目前練習並回到旅館。";
            if(s.state=="entering" || s.state=="stopping" || s.busy || view.CommandPending)return "正在切換場地，請稍候。";
            if(!string.IsNullOrWhiteSpace(s.blockReason))return s.blockReason;
            var duty=s.duties?.FirstOrDefault(d=>d?.id=="actionlab");
            if(duty?.available!=true)return "目前遊戲插件沒有動作練習場，請使用配套的本機測試版。";
            if((mode!="drill" && mode!="duel" && mode!="crossfire" && mode!="rogue") ||
                duty.phases?.Any(p=>p?.available==true && p.id==mode)!=true)return "所選模式暫不可用。";
            var j=s.practiceJob;
            if(j==null || j.effectiveJob<=0 || j.effectiveLevel!=100 ||
                j.supportedJobs?.Any(p=>p!=null && p.jobId==j.effectiveJob)!=true)
                return "請在旅館切換到已支持的 100 級戰鬥職業。";
            if(mode=="rogue" && j.effectiveJob!=22 && j.effectiveJob!=23 && j.effectiveJob!=32)
                return "肉鴿冒險請在旅館換成 100 級龍騎士、暗黑騎士或吟遊詩人。";
            if(j.selectedJob!=0 || j.restorationPending)return "請等待練習職業和臨時效果恢復。";
            if((s.capabilities??Array.Empty<string>()).Any(c=>c==ControlContract.WaitingForPull || c==ControlContract.CountingDown))
                return "請先取消目前的開場準備。";
            bool enter=s.state=="offline" && string.IsNullOrEmpty(s.dutyId);
            bool start=s.state=="ready" && s.dutyId=="actionlab" && string.IsNullOrEmpty(s.phaseId);
            return (enter && view.Can("enter") || start && view.Can("start"))?null:"請等待旅館或動作練習場就緒。";
        }

        internal void Cancel(string message="")
        {
            runtime=phase=id=action=null;
            Message=message;
        }

        internal void Begin(ControlClient client,ControlClientView shown,string mode,DateTime now)
        {
            if(Pending || client==null)return;
            if(Block(shown,mode) is string reason){Cancel(reason);return;}
            var s=shown.Snapshot;
            runtime=s.runtimeId;
            phase=mode;
            job=s.practiceJob.effectiveJob;
            Issue(client,s,now);
        }

        private void Issue(ControlClient client,RuntimeSnapshot s,DateTime now)
        {
            action=s.state=="offline"?"enter":"start";
            generation=s.generation;
            deadline=now.AddSeconds(38);
            id=client.SubmitLab(s,phase);
            if(id==null){Cancel("角色或場地已變化，請重新確認。");return;}
            Message=action=="enter"?"正在進入動作練習場…":"正在準備練習目標…";
        }

        internal void Observe(ControlClient client,ControlClientView view,DateTime now)
        {
            if(!Pending)return;
            var s=view?.Snapshot;
            if(now>=deadline || client==null || view?.State!="connected" || s==null || runtime!=s.runtimeId)
            {Cancel("連線已變化或確認超時。請檢查遊戲內狀態，未自動重試。");return;}
            var receipt=view.Receipts?.FirstOrDefault(r=>r.commandId==id && r.action==action);
            if(receipt==null || receipt.status=="unknown")
            {Cancel("未取得本次操作的確認，請查看遊戲內狀態。");return;}
            if(receipt.status=="queued" || receipt.status=="sending" || receipt.status=="executing")return;
            if(receipt.status!="completed")
            {Cancel(string.IsNullOrWhiteSpace(receipt.message)?"練習啟動失敗，請查看遊戲內提示。":receipt.message);return;}
            // A completed command and its snapshot arrive in the same reply.
            // A stale snapshot cannot authorize a second command.
            if(receipt.generation<=generation || s.generation!=receipt.generation || s.dutyId!="actionlab" ||
                s.practiceJob?.effectiveJob!=job || !s.loggedIn || (s.room!=null && s.room.state!="idle"))
            {Cancel("場地或職業已變化，已停止後續操作。");return;}
            if(action=="start")
            {
                Cancel(s.state=="running" && s.phaseId==phase?"":"練習狀態發生變化，請在遊戲內查看。");
                return;
            }
            if(s.state!="ready" || Block(view,phase)!=null)
            {Cancel("已收到入場回執，場地尚未滿足開練條件。請重新確認。");return;}
            Issue(client,s,now);
        }
    }
}

