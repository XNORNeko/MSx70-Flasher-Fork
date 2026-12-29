using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO.Ports;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;

namespace MSx70_Flasher
{
    public class ComPort
    {
        public readonly string Name;
        private readonly string text;
        public ComPort(string name, string device) { Name = name; text = string.IsNullOrEmpty(device) ? name : name + " - " + device; }
        public override string ToString() { return text; }
    }

    public static class ComPorts
    {
        //The port in use stays in the list even when its cable is unplugged
        public static List<ComPort> Find(string inUse)
        {
            string[] names;
            try { names = SerialPort.GetPortNames(); }
            catch (Exception) { names = new string[0]; }

            Dictionary<string, string> devices = DeviceNames();
            List<ComPort> ports = new List<ComPort>();
            foreach (string name in names.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(Number).ThenBy(x => x))
            {
                string device;
                devices.TryGetValue(name, out device);
                ports.Add(new ComPort(name, device));
            }
            if (!string.IsNullOrEmpty(inUse) && !ports.Any(p => Same(p.Name, inUse)))
                ports.Insert(0, new ComPort(inUse, "not found"));
            return ports;
        }

        //Latency timer of an FTDI cable in ms, 0 = unknown. It is only read, never changed.
        //Windows sets it to 16, but fast mode only allows gaps of 15 ms, so longer transfers break off.
        public static int Latency(string port)
        {
            try
            {
                using (Microsoft.Win32.RegistryKey root = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\FTDIBUS"))
                {
                    if (root == null)
                        return 0;
                    foreach (string cable in root.GetSubKeyNames())
                        using (Microsoft.Win32.RegistryKey key = root.OpenSubKey(cable + @"\0000\Device Parameters"))
                            if (key != null && Same(key.GetValue("PortName") as string, port))
                                return Convert.ToInt32(key.GetValue("LatencyTimer", 0));
                }
            }
            catch (Exception) { }
            return 0;
        }

        public static bool Same(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private static int Number(string name)
        {
            int number;
            return int.TryParse(Regex.Match(name, @"\d+").Value, out number) ? number : int.MaxValue;
        }

        private static Dictionary<string, string> DeviceNames()
        {
            Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (ManagementObjectSearcher search = new ManagementObjectSearcher("SELECT Name FROM Win32_PnPEntity WHERE Name LIKE '%(COM%'"))
                using (ManagementObjectCollection found = search.Get())
                    foreach (ManagementBaseObject device in found)
                    {
                        Match m = Regex.Match((string)device["Name"] ?? "", @"^(.*?)\s*\((COM\d+)\)");
                        if (m.Success)
                            names[m.Groups[2].Value] = m.Groups[1].Value;
                    }
            }
            catch (Exception) { }
            return names;
        }

        //Saves a setting to the .config file. Returns null, or the reason why it failed.
        public static string Save(string name, string value)
        {
            try
            {
                Configuration config = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.None);
                KeyValueConfigurationCollection settings = config.AppSettings.Settings;
                if (settings[name] == null)
                    settings.Add(name, value);
                else
                    settings[name].Value = value;
                config.Save(ConfigurationSaveMode.Modified);
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }
    }
}
