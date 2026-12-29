using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

using EdiabasLib;

namespace MSx70_Flasher
{
    public partial class MainWindow
    {
        internal static Func<string, string> AskReportName = AskReportNameDialog;

        AdaptationGroup[] adaptations = AdaptationGroup.All();
        List<FaultCode> faults = null;
        bool fillingPorts = false;

        private void InitDiagnosis()
        {
            AdaptationList.ItemsSource = adaptations;
            ShowPorts(new List<ComPort> { new ComPort(Global.Port, null) });
            Loaded += (s, e) => RefreshPorts();
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void About_Click(object sender, RoutedEventArgs e)
        {
            ShowBox(Global.Title + "\nby XNORNeko\n\n" +
                "Based on the MSx70 Flasher by terraphantm.\nUses EdiabasLib by uholeschak.\n\n" +
                "Copyright \u00A9 terraphantm, \u00A9 2026 XNORNeko\nFree software under the GNU GPL v3, without any warranty. The source code is available from wherever you got this program.",
                "About", MessageBoxButton.OK, MessageBoxImage.Information);
        }


        //COM port
        private void PortBox_DropDownOpened(object sender, EventArgs e)
        {
            RefreshPorts();
        }

        private async void RefreshPorts()
        {
            string inUse = Global.Port;
            List<ComPort> ports = await Task.Run(() => ComPorts.Find(inUse));
            if (inUse == Global.Port)
                ShowPorts(ports);
        }

        private void ShowPorts(List<ComPort> ports)
        {
            fillingPorts = true;
            PortBox.ItemsSource = ports;
            PortBox.SelectedItem = ports.FirstOrDefault(p => ComPorts.Same(p.Name, Global.Port));
            fillingPorts = false;
        }

        private void PortBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ComPort port = PortBox.SelectedItem as ComPort;
            if (fillingPorts || port == null || ComPorts.Same(port.Name, Global.Port))
                return;
            Global.Port = port.Name;
            ForgetDME();
            string problem = ComPorts.Save("Port", port.Name);
            Status(problem == null ? "Using " + port.Name : "Using " + port.Name + " until you close the flasher. It was not saved: " + problem);
        }

        private void ForgetDME()
        {
            identified = false;
            dmeProgram = null;
            dmeTune = null;
            ClearScreen();
            ShowFaults(null);
        }


        //Fault codes and adaptations
        //Makes sure it is still the same DME, then runs work in the background. If it returns false, lastError says why.
        private async Task<bool> RunDiagnosis(string failed, string status, Func<EdiabasNet, bool> work)
        {
            if (!identified && !await Identify())
                return false;

            string hwRef = Global.HW_Ref;
            bool ok = false;
            SetBusy(true, false);
            UpdateProgressBar(0);
            Status(status);
            try
            {
                ok = await Task.Run(() =>
                {
                    using (EdiabasNet ediabas = StartEdiabas())
                    {
                        if (ediabas == null)
                            return false;
                        if (!ExecuteJob(ediabas, "hardware_referenz_lesen", string.Empty))
                            return false;
                        string now = GetResult_String("HARDWARE_REFERENZ", ediabas.ResultSets);
                        if (now != hwRef)
                        {
                            lastError = "This is another DME (" + now + ") than the one on screen. Click Identify DME first";
                            return false;
                        }
                        return work(ediabas);
                    }
                });
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
                ok = false;
            }
            finally
            {
                SetBusy(false, false);
            }
            if (!ok)
                Stop(failed, FriendlyError(lastError));
            return ok;
        }

        private static string FriendlyError(string error)
        {
            if (error.Contains("CONDITIONS_NOT_CORRECT"))
                return "The DME refused. The ignition has to be on and the engine off.\n\n(" + error + ")";
            return error + "\n\nCheck the cable, the ignition and the COM port.";
        }

        private List<FaultCode> ReadFaultMemory(EdiabasNet ediabas)
        {
            if (!ExecuteJob(ediabas, "FS_LESEN", string.Empty))
                return null;
            List<FaultCode> found = ediabas.ResultSets.Select(FaultCode.FromResults).Where(f => f != null).ToList();
            for (int i = 0; i < found.Count; ++i)
            {
                if (ExecuteJob(ediabas, "FS_LESEN_DETAIL", "0x" + found[i].Code))
                    found[i].AddDetails(ediabas.ResultSets);
                UpdateProgressBar((uint)((i + 1) * 100 / found.Count));
            }
            return found;
        }

        private void ShowFaults(List<FaultCode> list)
        {
            faults = list;
            FaultList.ItemsSource = list;
            FaultDetails.Text = list == null ? "" : list.Count == 0 ? "No fault codes stored." : "Click a code to see when it was stored.";
            UpdateButtons();
        }

        private static string FaultCount(int n)
        {
            return n == 0 ? "No fault codes stored" : n == 1 ? "1 fault code" : n < 10 ? n + " fault codes" : n + " fault codes. The memory is full: there may be more faults that did not fit.";
        }

        private void FaultList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            FaultCode fault = FaultList.SelectedItem as FaultCode;
            if (fault != null)
                FaultDetails.Text = fault.Details;
        }

        private async void ReadFaults_Click(object sender, RoutedEventArgs e)
        {
            ShowFaults(null);
            List<FaultCode> found = null;
            if (await RunDiagnosis("Fault codes not read", "Reading fault codes", ediabas => (found = ReadFaultMemory(ediabas)) != null))
            {
                ShowFaults(found);
                Status(FaultCount(found.Count));
            }
        }

        private async void ClearFaults_Click(object sender, RoutedEventArgs e)
        {
            if (!AskYesNo("Clear all fault codes?\n\nThis also deletes the stored conditions and the OBD readiness results."))
                return;
            List<FaultCode> left = null;
            string readError = null;
            if (!await RunDiagnosis("Fault codes not cleared", "Clearing fault codes", ediabas =>
                {
                    if (!ExecuteJob(ediabas, "FS_LOESCHEN", string.Empty))
                        return false;
                    left = ReadFaultMemory(ediabas);
                    readError = lastError;
                    return true;
                }))
                return;
            ShowFaults(left);
            Status(left == null ? "Fault codes cleared, but reading them again failed (" + readError + ")"
                : left.Count == 0 ? "Fault codes cleared" : "Cleared. " + left.Count + (left.Count == 1 ? " fault is" : " faults are") + " back already, so " + (left.Count == 1 ? "it is" : "they are") + " present now.");
        }

        private void SaveFaults_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string name = AskReportName(Global.VIN + "_Faults_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm"));
                if (name == null)
                    return;
                File.WriteAllText(name, FaultCode.Report(faults, "Fault codes, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm")
                    + "\r\nVIN " + Global.VIN + ", hardware " + Global.HW_Ref + ", software " + Global.SW_Ref), Encoding.UTF8);
                Status("Saved " + Path.GetFileName(name));
            }
            catch (Exception ex)
            {
                Warn("Error trying to save file: " + ex.Message);
            }
        }

        private static string AskReportNameDialog(string name)
        {
            SaveFileDialog saveFile = new SaveFileDialog();
            saveFile.FileName = name;
            saveFile.Filter = "Text|*.txt";
            return ShowFileDialog(saveFile) ? saveFile.FileName : null;
        }

        private void Adaptation_Click(object sender, RoutedEventArgs e)
        {
            UpdateButtons();
        }

        private void SelectAll_Click(object sender, RoutedEventArgs e)
        {
            SelectAdaptations(true);
        }

        private void SelectNone_Click(object sender, RoutedEventArgs e)
        {
            SelectAdaptations(false);
        }

        private void SelectAdaptations(bool on)
        {
            foreach (AdaptationGroup group in adaptations)
                group.Selected = on && group.InSelectAll;
            AdaptationList.Items.Refresh();
            UpdateButtons();
        }

        private async void ClearAdaptations_Click(object sender, RoutedEventArgs e)
        {
            int mask = AdaptationGroup.MaskOf(adaptations);
            if (mask == 0)
                return;
            string names = string.Join("\n", adaptations.Where(g => g.Selected).Select(g => "- " + g.Name));
            if (!AskYesNo("Clear these learned values?\n\n" + names + "\n\nThe engine can run a little rough until the DME has learned them again. They can not be restored."
                + string.Concat(adaptations.Where(g => g.Selected && g.Warning != null).Select(g => "\n\n" + g.Warning))))
                return;
            if (await RunDiagnosis("Adaptations not cleared", "Clearing adaptations", ediabas => ExecuteJob(ediabas, AdaptationGroup.SelectiveJob, AdaptationGroup.JobArgument(mask))))
            {
                SelectAdaptations(false);
                Status("Adaptations cleared. Switch the ignition off for 30 seconds before you start the engine.");
            }
        }
    }
}
