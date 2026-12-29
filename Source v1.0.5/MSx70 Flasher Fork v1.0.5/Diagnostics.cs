using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

using EdiabasLib;

namespace MSx70_Flasher
{
    public class FaultCode
    {
        public int Number { get; private set; }
        public string Code { get { return Number.ToString("X4"); } }
        public string PCode { get; private set; }
        public string Text { get; private set; }
        public string Status { get; private set; }
        public string Symptom { get; private set; }
        public string Lamp { get; private set; }
        public string Details { get; private set; }

        public static FaultCode FromResults(Dictionary<string, EdiabasNet.ResultData> set)
        {
            long? number = Whole(set, "F_ORT_NR");
            if (number == null || number == 0)
                return null;
            FaultCode fault = new FaultCode { Number = (int)number, PCode = "" };

            string sgbdText = Words(set, "F_ORT_TEXT");
            if (sgbdText.StartsWith(fault.Code, StringComparison.OrdinalIgnoreCase))
                sgbdText = sgbdText.Substring(4).Trim();
            string english;
            fault.Text = FaultTexts.Faults.TryGetValue(fault.Number, out english) ? english
                : sgbdText.Length == 0 || sgbdText.StartsWith("FFFF") ? "Unknown fault" : sgbdText;

            //Bit 1 = present now, bit 0 = seen often enough for OBD
            long? present = Whole(set, "F_VORHANDEN_NR");
            fault.Status = present == null ? "?" : ((present & 2) != 0 ? "Present" : "Stored") + ((present & 1) != 0 ? ", confirmed" : "");
            long? lamp = Whole(set, "F_WARNUNG_NR");
            fault.Lamp = lamp == null ? "?" : lamp == 0x31 ? "Yes" : "No";
            switch (Whole(set, "F_SYMPTOM_NR") ?? 0)
            {
                case 1: fault.Symptom = "Signal too high"; break;
                case 2: fault.Symptom = "Signal too low"; break;
                case 4: fault.Symptom = "No signal"; break;
                case 8: fault.Symptom = "Not plausible"; break;
                default: fault.Symptom = "-"; break;
            }
            fault.Details = "No details read.";
            return fault;
        }

        public void AddDetails(IEnumerable<Dictionary<string, EdiabasNet.ResultData>> sets)
        {
            Dictionary<string, EdiabasNet.ResultData> set = sets == null ? null : sets.FirstOrDefault(s => Whole(s, "F_ORT_NR") == Number);
            if (set == null)
                return;
            string pcode = Words(set, "F_PCODE_STRING");
            if (pcode.StartsWith("P") || pcode.StartsWith("U") || pcode.StartsWith("C") || pcode.StartsWith("B"))
                PCode = pcode;

            List<string> parts = new List<string>();
            long? count = Whole(set, "F_HFK"), km = Whole(set, "F_UW_KM");
            if (count != null && count >= 0)
                parts.Add("Seen " + count + (count == 1 ? " time" : " times"));
            if (km != null)
                parts.Add("Mileage " + km + " km");
            for (int i = 1; i <= (Whole(set, "F_UW_ANZ") ?? 0); ++i)
            {
                string name = Words(set, "F_UW" + i + "_TEXT"), english;
                if (FaultTexts.Conditions.TryGetValue((int)(Whole(set, "F_UW" + i + "_NR") ?? 0), out english))
                    name = english;
                string value = Value(set, "F_UW" + i + "_WERT"), unit = Words(set, "F_UW" + i + "_EINH"), state;
                if (FaultTexts.States.TryGetValue(value, out state))
                    value = state;
                if (unit == "0-n" || unit == "-")      //SGBD units for a state and for no unit
                    unit = "";
                else if (unit == "1/min")
                    unit = "rpm";
                if (name.Length > 0 && value.Length > 0)
                    parts.Add(name + " " + (value + " " + unit).Trim());
            }
            if (parts.Count > 0)
                Details = string.Join("  |  ", parts);
        }

        public static string Report(IEnumerable<FaultCode> faults, string header)
        {
            StringBuilder text = new StringBuilder(header + "\r\n\r\n");
            foreach (FaultCode f in faults)
                text.Append(f.Code + "  " + f.PCode.PadRight(5) + "  " + f.Text + "\r\n             " + f.Status + ", " + f.Symptom + ", engine light: " + f.Lamp
                    + "\r\n             " + f.Details + "\r\n\r\n");
            if (!faults.Any())
                text.Append("No fault codes stored.\r\n");
            return text.ToString();
        }

        private static object Find(Dictionary<string, EdiabasNet.ResultData> set, string name)
        {
            EdiabasNet.ResultData data = set.Values.FirstOrDefault(d => d.Name == name);
            return data == null ? null : data.OpData;
        }

        private static long? Whole(Dictionary<string, EdiabasNet.ResultData> set, string name)
        {
            object data = Find(set, name);
            return data is long ? (long?)data : null;
        }

        private static string Words(Dictionary<string, EdiabasNet.ResultData> set, string name)
        {
            return ((Find(set, name) as string) ?? "").Trim();
        }

        private static string Value(Dictionary<string, EdiabasNet.ResultData> set, string name)
        {
            object data = Find(set, name);
            if (data is double)
                return ((double)data).ToString("0.##", CultureInfo.InvariantCulture);
            return data == null || data is byte[] ? "" : Convert.ToString(data, CultureInfo.InvariantCulture).Trim();
        }
    }

    //Groups that ADAP_SELEKTIV_LOESCHEN can clear, one bit each. The DME does not use the missing bits.
    public class AdaptationGroup
    {
        public const string SelectiveJob = "ADAP_SELEKTIV_LOESCHEN";

        public int Mask { get; private set; }
        public string Name { get; private set; }
        public string Hint { get; private set; }
        public string Warning { get; private set; }
        public bool InSelectAll { get { return Warning == null; } }     //the others have to be ticked by hand
        public bool Selected { get; set; }

        private AdaptationGroup(int bit, string name, string hint, string warning = null) { Mask = 1 << bit; Name = name; Hint = hint; Warning = warning; }

        public static AdaptationGroup[] All()
        {
            return new[]
            {
                new AdaptationGroup(2, "Fuel trims and O2 sensors", "Long term fuel trims, O2 sensor values"),
                new AdaptationGroup(5, "Throttle", "Learned throttle stops"),
                new AdaptationGroup(4, "Intake manifold model", "Learned correction of the calculated air mass"),
                new AdaptationGroup(8, "Load control", "Learned values of the load control"),
                new AdaptationGroup(16, "VANOS", "Learned camshaft positions"),
                new AdaptationGroup(1, "Knock control", "Learned ignition retard"),
                new AdaptationGroup(13, "Octane", "Learned fuel quality"),
                new AdaptationGroup(17, "Crankshaft wheel", "Learned tooth errors of the crankshaft wheel, used to detect misfires"),
                new AdaptationGroup(18, "Combustion control", "Learned values of the combustion control"),
                new AdaptationGroup(10, "Secondary air", "Learned values of the secondary air system"),
                new AdaptationGroup(14, "Learned equipment", "Which parts the DME found in the car"),
                new AdaptationGroup(15, "Valvetronic", "Learned Valvetronic end stops",
                    "Valvetronic: the engine can stay in limp home until the end stops are learned again. Switch the ignition on for 20 seconds without starting the engine."),
                new AdaptationGroup(12, "Battery change", "Tells the DME that a new battery was fitted", "Battery change: only tick this after you fitted a new battery."),
            };
        }

        public static int MaskOf(IEnumerable<AdaptationGroup> groups)
        {
            return groups.Where(g => g.Selected).Aggregate(0, (mask, g) => mask | g.Mask);
        }

        public static string JobArgument(int mask)
        {
            return (mask & 0xFF) + ";" + ((mask >> 8) & 0xFF) + ";" + ((mask >> 16) & 0xFF);
        }
    }
}
