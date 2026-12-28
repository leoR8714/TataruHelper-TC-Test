using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Moniqi.Control.Protocol;
using Moniqi.Control.Transport;

namespace Moniqi.Desktop
{
    public partial class ConsoleWindow
    {
        private bool aiBonusDirty;

        private void RenderAiBonuses(ControlClientView view)
        {
            if (AiBonusCard == null) return;
            var bonuses = current?.aiBonuses;
            bool canSet = view.Can("setAiBonuses");
            AiBonusCard.Visibility = bonuses != null || view.Can(ControlContract.AiBonusesFeature) ? Visibility.Visible : Visibility.Collapsed;
            AiDamageBonus.IsEnabled = AiHealingBonus.IsEnabled = AiHealingPriority.IsEnabled = canSet;
            AiAutoStop.IsEnabled = canSet;
            AiMuteVoices.IsEnabled = view.Can("setAiPresentation") || canSet;
            SaveAiBonusButton.IsEnabled = canSet && aiBonusDirty;
            ResetAiBonusButton.IsEnabled = canSet;
            if (syncingOptions || aiBonusDirty || bonuses == null) return;
            syncingOptions = true;
            try
            {
                AiDamageBonus.Value = Math.Max(0, Math.Min(AiBonusSettings.Maximum, bonuses.damagePercent < 0 ? AiBonusSettings.DefaultDamage : bonuses.damagePercent));
                AiHealingBonus.Value = Math.Max(0, Math.Min(AiBonusSettings.Maximum, bonuses.healingPercent < 0 ? AiBonusSettings.DefaultHealing : bonuses.healingPercent));
                AiHealingPriority.Value = Math.Max(0, Math.Min(AiBonusSettings.MaxPriority, bonuses.healingPriority));
                AiAutoStop.IsChecked = bonuses.autoStop;
                AiMuteVoices.IsChecked = bonuses.muteVoices;
                AiBonusHint.Text = canSet ? "修改後按儲存即時生效。" : "連線遊戲後可用。";
            }
            finally { syncingOptions = false; }
        }

        private AiBonusSettings ReadAiBonusUi() => new()
        {
            damagePercent = (int)Math.Round(AiDamageBonus.Value),
            healingPercent = (int)Math.Round(AiHealingBonus.Value),
            healingPriority = (int)Math.Round(AiHealingPriority.Value),
            autoStop = AiAutoStop.IsChecked == true,
            muteVoices = AiMuteVoices.IsChecked == true,
            model = 0
        };

        private void AiBonusChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!initialized || syncingOptions) return;
            aiBonusDirty = true;
            SaveAiBonusButton.IsEnabled = client.View.Can("setAiBonuses");
        }

        private void AiOptionChanged(object sender, RoutedEventArgs e)
        {
            if (!initialized || syncingOptions) return;
            aiBonusDirty = true;
            SaveAiBonusButton.IsEnabled = client.View.Can("setAiBonuses");
        }

        private void SaveAiBonuses(object sender, RoutedEventArgs e)
        {
            if (!client.View.Can("setAiBonuses")) return;
            var settings = ReadAiBonusUi();
            client.Submit(new ControlCommand { action = "setAiBonuses", dutyId = current?.dutyId ?? "", aiBonuses = settings });
            if (client.View.Can("setAiPresentation"))
                client.Submit(new ControlCommand { action = "setAiPresentation", aiBonuses = settings });
            aiBonusDirty = false;
            Refresh();
        }

        private void ResetAiBonuses(object sender, RoutedEventArgs e)
        {
            syncingOptions = true;
            try
            {
                AiDamageBonus.Value = AiBonusSettings.DefaultDamage;
                AiHealingBonus.Value = AiBonusSettings.DefaultHealing;
                AiHealingPriority.Value = 0;
                AiAutoStop.IsChecked = false;
                AiMuteVoices.IsChecked = false;
            }
            finally { syncingOptions = false; }
            aiBonusDirty = true;
            SaveAiBonuses(sender, e);
        }
    }
}
