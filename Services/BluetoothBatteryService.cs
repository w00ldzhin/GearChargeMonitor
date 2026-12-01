using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using GearChargeMonitor.Models;
using Windows.Devices.Enumeration;

namespace GearChargeMonitor.Services
{
    public class BluetoothBatteryService
    {
        private const string BatteryPropertyKey = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";

        private const string IsConnectedPropertyKey = "{83DA6326-97A6-4088-9453-A1923F573B29} 15";

        private const string BatteryLifePropertyKey = "System.Devices.BatteryLife";

        private const string BluetoothAqsFilter =
            "(System.Devices.Aep.ProtocolId:=\"{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}\" OR " +
            "System.Devices.Aep.ProtocolId:=\"{bb7bb05e-5972-42b5-94fc-76eaa7084d49}\")";

        public async Task<IReadOnlyList<DeviceBatteryInfo>> GetConnectedBluetoothDevicesAsync()
        {
            var result = new List<DeviceBatteryInfo>();

            DeviceInformationCollection devices;
            try
            {
                devices = await DeviceInformation.FindAllAsync(
                    BluetoothAqsFilter,
                    new[] { BatteryPropertyKey, IsConnectedPropertyKey, BatteryLifePropertyKey },
                    DeviceInformationKind.AssociationEndpoint);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Bluetooth survey error: {ex.Message}");
                return result;
            }

            foreach (DeviceInformation device in devices)
            {
                if (!IsConnected(device))
                {
                    continue;
                }

                if (!TryGetBatteryPercent(device, out int percent))
                {
                    continue;
                }

                result.Add(new DeviceBatteryInfo
                {
                    Name = string.IsNullOrWhiteSpace(device.Name) ? device.Id : device.Name,
                    BatteryPercent = percent,
                    isCharging = false,
                    isAsleep = false
                });
            }

            return result
                .GroupBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(g => g.First())
                .OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        private static bool IsConnected(DeviceInformation device)
        {
            if (device.Properties.TryGetValue(IsConnectedPropertyKey, out object? value) && value is bool connected)
            {
                return connected;
            }

            return device.IsEnabled;
        }

        private static bool TryGetBatteryPercent(DeviceInformation device, out int percent)
        {
            percent = 0;

            object? raw = null;
            if (!device.Properties.TryGetValue(BatteryPropertyKey, out raw) &&
                !device.Properties.TryGetValue(BatteryLifePropertyKey, out raw))
            {
                return false;
            }

            if (raw == null)
            {
                return false;
            }

            try
            {
                percent = Math.Clamp(Convert.ToInt32(raw), 0, 100);
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Bluetooth battery parse error [{device.Name}]: {ex.Message}");
                return false;
            }
        }
    }
}
