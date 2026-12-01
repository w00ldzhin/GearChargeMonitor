using GearChargeMonitor.Models;
using GearChargeMonitor.Services;
using H.NotifyIcon;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace GearChargeMonitor
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        HidExplore hidExplore = new HidExplore();
        private TaskbarIcon? _trayIcon;
        private readonly HidExplore _hidExplore = new();
        private readonly IconGeneratorService _iconGenerator = new();
        private readonly AutoStartService _autoStartService = new();
        private readonly BluetoothBatteryService _bluetoothService = new();
        private DispatcherTimer? _timer;
        private int? _lastKnownPercent;

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            _trayIcon = (TaskbarIcon)FindResource("TrayIcon");
            SetTrayIcon("..", Color.White);
            _trayIcon.ForceCreate();

            if (_trayIcon.ContextMenu?.Items.OfType<MenuItem>()
              .FirstOrDefault(m => m.Name == "AutoStartMenuItem") is MenuItem autoStartItem)
            {
                autoStartItem.IsChecked = _autoStartService.IsEnabled();
            }

            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(30)
            };
            _timer.Tick += async (s, args) => await UpdateBatteryStatusAsync();
            _timer.Start();

            await UpdateBatteryStatusAsync();
        }

        private void SetTrayIcon(string text, Color color)
        {
            if (_trayIcon == null) return;

            Icon? oldIcon = _trayIcon.Icon;
            _trayIcon.Icon = _iconGenerator.CreateTextIcon(text, color);
            oldIcon?.Dispose();
        }

        private async Task UpdateBatteryStatusAsync()
        {
            if (_trayIcon == null) return;

            DeviceBatteryInfo? info = await Task.Run(() => _hidExplore.FindDongleInterfaces());
            IReadOnlyList<DeviceBatteryInfo> bluetoothDevices = await _bluetoothService.GetConnectedBluetoothDevicesAsync();
            string bluetoothTooltip = BuildBluetoothTooltip(bluetoothDevices);

            if (info == null)
            {
                // Донгла нет - если есть Bluetooth-устройства, показываем самое разряженное
                if (bluetoothDevices.Count > 0)
                {
                    DeviceBatteryInfo worst = bluetoothDevices.OrderBy(d => d.BatteryPercent).First();
                    Color worstColor = worst.BatteryPercent <= 20 ? Color.OrangeRed : Color.White;

                    SetTrayIcon(worst.BatteryPercent.ToString(), worstColor);
                    _trayIcon.ToolTipText = TrimTooltip($"{worst.Name}: {worst.BatteryPercent}%{bluetoothTooltip}");
                    return;
                }

                SetTrayIcon("?", Color.Gray);
                _trayIcon.ToolTipText = "Cant find dongle";
                return;
            }

            if (info.isAsleep)
            {
                string iconText = _lastKnownPercent.HasValue ? _lastKnownPercent.Value.ToString() : "?";
                string tipText = _lastKnownPercent.HasValue ? $"{_lastKnownPercent}%" : "unknown";

                SetTrayIcon(iconText, Color.Gray);
                _trayIcon.ToolTipText = TrimTooltip($"{info.Name}: {tipText} (sleeping){bluetoothTooltip}");
                return;
            }

            _lastKnownPercent = info.BatteryPercent;

            Color textColor = Color.White;
            if (info.isCharging)
            {
                textColor = Color.LightGreen;
            }
            else if (info.BatteryPercent <= 20)
            {
                textColor = Color.OrangeRed;
            }

            SetTrayIcon(info.BatteryPercent.ToString(), textColor);
            string tooltip = info.isCharging
                ? $"{info.Name}: {info.BatteryPercent}%  (charging)"
                : $"{info.Name}: {info.BatteryPercent}%";

            _trayIcon.ToolTipText = TrimTooltip(tooltip + bluetoothTooltip);
        }

        private static string BuildBluetoothTooltip(IReadOnlyList<DeviceBatteryInfo> devices)
        {
            if (devices.Count == 0) return string.Empty;

            var builder = new StringBuilder();
            foreach (DeviceBatteryInfo device in devices)
            {
                builder.Append('\n').Append($"{device.Name}: {device.BatteryPercent}%");
            }

            return builder.ToString();
        }

        // Windows режет текст подсказки трея по длине, поэтому не даём ему вырасти
        private static string TrimTooltip(string text)
        {
            const int maxLength = 120;
            return text.Length <= maxLength ? text : text[..maxLength];
        }

        private async void RefreshMenuItem_Click(object sender, RoutedEventArgs e)
        {
            await UpdateBatteryStatusAsync();
        }

        private void AutoStartMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem)
            {
                if (menuItem.IsChecked)
                {
                    _autoStartService.Enable();
                }
                else
                {
                    _autoStartService.Disable();
                }
            }
        }
        private void ExitMenuItem_Click(object sender, RoutedEventArgs e)
        {
            _timer?.Stop();
            _trayIcon?.Icon?.Dispose();
            _trayIcon?.Dispose();
            Shutdown();
        }
    }
}