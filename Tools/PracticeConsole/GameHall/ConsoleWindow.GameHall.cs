using System;

namespace Moniqi.Desktop
{
    public partial class ConsoleWindow
    {
        private void InitializeGameHall()
        {
            gameHall.Lab.CheckTarget = CheckLabTarget;
            gameHall.PageChanged = () =>
            {
                if (IsLoaded && page == 4) Dispatcher.BeginInvoke(new Action(RefreshGameHall));
            };
        }

        private string CheckLabTarget()
        {
            if (page != 4 || !gameHall.InLab || !gameHall.IsVisible) return "請先開啟動作練習場。";
            if (boundGame == null) return GameInstance.Items.Count > 1 ? "請在右上角選擇要練習的客戶端。" : "請登入練習客戶端並進入旅館客房。";
            if (!scopedPipe) return "請確認遊戲已載入配套版本的塔塔露幫手。";
            if (gameHall.CardsActive) return "請先結束目前牌局。";
            if (!gameHall.CardsConfirmed) return "正在確認牌室狀態…";
            return null;
        }

        // Both pages follow the existing process claim. Switching clients cancels a pending lab launch.
        private void RefreshGameHall()
        {
            if (page != 4) return;
            gameHall.Target(boundGame);
            if (!gameHall.InLab) gameHall.Poll();
            if (gameHall.InLab)
            {
                var problem = CheckLabTarget();
                gameHall.Lab.Refresh(problem == null ? client : null, problem);
            }
            gameHall.CardsTab.IsEnabled = !gameHall.Lab.Pending;
        }
    }
}
