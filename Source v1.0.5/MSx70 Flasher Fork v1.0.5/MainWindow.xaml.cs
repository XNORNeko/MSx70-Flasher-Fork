using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.ComponentModel;
using System.IO;
using Microsoft.Win32;
using System.Runtime.InteropServices;

using EdiabasLib;

namespace MSx70_Flasher
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        static extern EXECUTION_STATE SetThreadExecutionState(EXECUTION_STATE esFlags);

        [FlagsAttribute]
        public enum EXECUTION_STATE : uint
        {
            ES_AWAYMODE_REQUIRED = 0x00000040,
            ES_CONTINUOUS = 0x80000000,
            ES_DISPLAY_REQUIRED = 0x00000002,
            ES_SYSTEM_REQUIRED = 0x00000001
            // Legacy flag, should not be used.
            // ES_USER_PRESENT = 0x00000004
        }

        internal static Func<string, string, MessageBoxButton, MessageBoxImage, MessageBoxResult> ShowBox =
            (text, title, buttons, image) =>
            {
                MessageBoxResult normal = buttons == MessageBoxButton.YesNo ? MessageBoxResult.No : MessageBoxResult.OK;
                Window front = FrontWindow();
                return front == null ? MessageBox.Show(text, title, buttons, image, normal) : MessageBox.Show(front, text, title, buttons, image, normal);
            };
        internal static Func<string, string, bool> AskTyped = (text, word) => TypedDialog(text, word).ShowDialog() == true;
        internal static Func<string, string> AskSaveName = AskSaveNameDialog;
        internal static Func<string, int> CableLatency = ComPorts.Latency;

        const string FlashModeHelp = "The DME is not dead: it waits in flash mode and can be flashed again.\n" +
                                     "1. Leave the battery charger on. Do not close the flasher.\n" +
                                     "2. Ignition off for 30 seconds, then on again.\n" +
                                     "3. Click Identify DME, then flash again. If it does not identify, you can still press the flash button.\n" +
                                     "4. If it fails again, turn off Options > Fast Write.";

        internal static int RestartPause = 1000;    //ms
        const int PumpHold = 3000;                  //s, the longest time the fuel pump module accepts
        internal static int LoginHold = 3500;       //ms, a DME that just started drops the login after 3 seconds

        bool busy = false;
        bool flashing = false;          //the window cannot be closed
        bool identified = false;
        string identProblem = null;     //what the last identify did not read, or why it failed
        bool declined = false;          //the user answered No to the boot loader question
        bool flashFailed = false;       //allows a retry without identify
        bool erased = false;            //an erase was sent and the flash after it did not finish
        bool tuneMissing = false;       //a program was flashed, its tune is not back yet
        string dmeProgram = null;       //ZIF program version in the DME
        string dmeTune = null;          //calibration (SW) reference in the DME
        string dmeStatus = null;        //programming status, "Normalbetrieb" if nothing is missing

        public MainWindow()
        {
            InitializeComponent();
            Closing += MainWindow_Closing;
            InitDiagnosis();
            FastWrite.IsChecked = Global.FastWrite;
            UpdateButtons();
        }

        private void MainWindow_Closing(object sender, CancelEventArgs e)
        {
            if (flashing)
            {
                e.Cancel = true;
                Warn("The DME is being flashed. Wait until it is done.");
            }
            else if (tuneMissing && !AskYesNo("You flashed a program, but not its tune yet.\n\nDo not start the engine like this. Close anyway?"))
                e.Cancel = true;
        }

        //Owner of the message boxes and file dialogs, keeps them in front
        internal static Window FrontWindow()
        {
            Window main = Application.Current == null ? null : Application.Current.MainWindow;
            return main != null && main.IsVisible ? main : null;
        }

        internal static bool ShowFileDialog(FileDialog dialog)
        {
            Window front = FrontWindow();
            return (front == null ? dialog.ShowDialog() : dialog.ShowDialog(front)) == true;
        }

        private static string AskSaveNameDialog(string name)
        {
            SaveFileDialog saveFile = new SaveFileDialog();
            saveFile.FileName = name;
            saveFile.InitialDirectory = System.IO.Path.GetDirectoryName(System.AppDomain.CurrentDomain.BaseDirectory);
            saveFile.Filter = "Binary|*.bin|Original File|*.ori|All Files|*.*";
            return ShowFileDialog(saveFile) ? saveFile.FileName : null;
        }

        private void Status(string text)
        {
            this.Dispatcher.Invoke(() => statusTextBlock.Text = text);
        }

        private void Warn(string text)
        {
            this.Dispatcher.Invoke(() => ShowBox(text, Global.Name, MessageBoxButton.OK, MessageBoxImage.Warning));
        }

        private void Stop(string status, string text)
        {
            Status(status);
            this.Dispatcher.Invoke(() => ShowBox(status + "\n\n" + text, Global.Name + " - stopped", MessageBoxButton.OK, MessageBoxImage.Error));
        }

        private static bool AskYesNo(string text)
        {
            return ShowBox(text, "Warning", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
        }

        //Goes on only after the word is typed in
        internal static Window TypedDialog(string text, string word)
        {
            TextBox typed = new TextBox { Margin = new Thickness(0, 12, 0, 12) };
            Button go = new Button { Content = "Flash anyway", Width = 100, IsEnabled = false };
            Button cancel = new Button { Content = "Cancel", Width = 100, Margin = new Thickness(8, 0, 0, 0), IsCancel = true, IsDefault = true };
            StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(go);
            buttons.Children.Add(cancel);
            StackPanel all = new StackPanel { Margin = new Thickness(16) };
            all.Children.Add(new TextBlock { Text = text + "\n\nType " + word + " to flash anyway:", TextWrapping = TextWrapping.Wrap });
            all.Children.Add(typed);
            all.Children.Add(buttons);

            Window dialog = new Window { Title = "Warning", Content = all, Width = 460, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false };
            Window main = FrontWindow();
            if (main != null)
            {
                dialog.Owner = main;
                dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            typed.TextChanged += (s, e) => go.IsEnabled = typed.Text.Trim() == word;
            go.Click += (s, e) => dialog.DialogResult = true;
            dialog.Loaded += (s, e) => typed.Focus();
            return dialog;
        }

        private void UpdateButtons()
        {
            bool full = FullBin_CheckBox.IsChecked == true;
            bool ready = !busy && (identified || flashFailed);
            bool haveProgram = Global.openedFlash != null && Global.openedFlash.Length == FlashImages.FullLength;

            IdentifyDME.IsEnabled = !busy;
            LoadSGBD.IsEnabled = !busy;
            ReadTune.IsEnabled = !busy && identified;
            FullBin_CheckBox.IsEnabled = ready;
            LoadFile.IsEnabled = ready;
            FlashDME.IsEnabled = ready && Global.openedFlash != null;
            FlashProgram.IsEnabled = ready && haveProgram;
            FlashRSA.IsEnabled = ready && haveProgram;
            PortBox.IsEnabled = !busy;
            ReadFaults.IsEnabled = !busy;
            ClearFaults.IsEnabled = !busy && faults != null;
            SaveFaults.IsEnabled = !busy && faults != null;
            ClearAdaptations.IsEnabled = !busy && AdaptationGroup.MaskOf(adaptations) != 0;
            AdaptationList.IsEnabled = SelectAll.IsEnabled = SelectNone.IsEnabled = !busy;
        }

        private void SetBusy(bool isBusy, bool isFlashing)
        {
            busy = isBusy;
            FastWrite.IsEnabled = !isBusy;
            flashing = isBusy && isFlashing;
            UpdateButtons();
        }

        private void FastWrite_Click(object sender, RoutedEventArgs e)
        {
            Global.FastWrite = FastWrite.IsChecked == true;
            string state = Global.FastWrite ? "Fast Write is on" : "Fast Write is off";
            string problem = ComPorts.Save("FastWrite", Global.FastWrite ? "on" : "off");
            Status(problem == null ? state : state + " until you close the flasher. It was not saved: " + problem);
        }

        private void UnloadFiles()
        {
            Global.openedFlash = null;
            UpdateButtons();
        }

        private void ClearScreen()
        {
            Program_Box.Content = Tune_Box.Content = "";
            DMEType_Box.Content = HWRef_Box.Content = SWRef_Box.Content = programStatus_Box.Content = VIN_Box.Content = diagProtocol_Box.Content = "";
        }

        private async void IdentifyDME_Click(object sender, RoutedEventArgs e)
        {
            await Identify();
        }

        private async Task<bool> Identify()
        {
            UpdateProgressBar(0);
            Status("Identifying");
            string problem = null;
            bool ok = false;
            SetBusy(true, false);
            try
            {
                ok = await IdentDME();
                problem = identProblem;
            }
            catch (Exception ex)
            {
                problem = ex.Message;
            }
            finally
            {
                SetBusy(false, false);
            }
            if (!ok)
                Stop("Identify failed", problem);
            else
                Status(problem ?? "DME identified");
            return ok;
        }

        private void LoadSGBD_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog fileDialog = new OpenFileDialog();
            fileDialog.InitialDirectory = Global.ecuPath;
            fileDialog.Filter = "SGBD File|*.prg";
            if (ShowFileDialog(fileDialog))
            {
                Global.ecuPath = System.IO.Path.GetDirectoryName(fileDialog.FileName);
                Global.sgbd = System.IO.Path.GetFileName(fileDialog.FileName);
                Status("Using " + Global.sgbd);
            }
        }

        private void ReadTune_Click(object sender, RoutedEventArgs e)
        {
            ReadDME();
        }

        private void LoadFile_Click(object sender, RoutedEventArgs e)
        {
            UpdateProgressBar(0);
            OpenFileDialog openFile = new OpenFileDialog();
            openFile.InitialDirectory = System.IO.Path.GetDirectoryName(System.AppDomain.CurrentDomain.BaseDirectory);
            openFile.Filter = "Binary|*.bin|Original File|*.ori|All Files|*.*";
            if (ShowFileDialog(openFile))
                LoadFile_1(openFile.FileName);
        }

        private void FlashData_Click(object sender, RoutedEventArgs e)
        {
            FlashDME_Data();
        }

        private void FlashProgram_Click(object sender, RoutedEventArgs e)
        {
            Flashfull(false);
        }

        private void FlashRSA_Click(object sender, RoutedEventArgs e)
        {
            if (!AskYesNo("Flash program with RSA bypass.\n\nUse this once, for a DME whose boot loader is still locked. Load a stock full binary for it: a locked DME refuses a modified program. It patches the boot loader so later program flashes need no BMW signature, and it erases the tune.\n\nAfter it you MUST flash a tune before you start the engine.\n\nContinue?"))
            {
                Status("Program not flashed");
                return;
            }
            Flashfull(true);
        }

        private void FullBin_CheckBox_Changed(object sender, RoutedEventArgs e)
        {
            UnloadFiles();
            UpdateProgressBar(0);
            statusTextBlock.Text = null;
        }


        //Returns false if the DME cannot be used. On success, identProblem lists the less important values that were not read.
        private async Task<bool> IdentDME()
        {
            string problem = null;
            const string NotRead = "not read";
            string DMEType = "Unknown / Unsupported";
            string vin = null, hwRef = null, swRef = null, zif = null, programming_status = null, protocol = null;
            List<string> missing = new List<string>();

            identified = false;
            ClearScreen();
            ShowFaults(null);
            identProblem = null;

            await Task.Run(() =>
            {
                using (EdiabasNet ediabas = StartEdiabas())
                {
                    if (ediabas == null)
                    {
                        problem = lastError + "\n\nCheck the cable, the ignition, the COM port, and ecuPath and defaultSGBD in the .config file.";
                    }
                    else
                    {
                        vin = ReadValue(ediabas, "aif_lesen", "AIF_FG_NR", "VIN", missing);
                        hwRef = ReadValue(ediabas, "hardware_referenz_lesen", "HARDWARE_REFERENZ", "HW Reference", missing);
                        if (hwRef == null)
                            problem = "The DME did not send its hardware number (" + lastError + ").\n\nCheck the cable, the ignition and the COM port.";

                        swRef = ReadValue(ediabas, "daten_referenz_lesen", "DATEN_REFERENZ", "SW Reference", missing);
                        if (swRef != null && swRef.Length > 12)
                            swRef = swRef.Substring(12);

                        zif = ReadZif(ediabas, hwRef);
                        if (zif == null)
                            missing.Add("Program Version");

                        programming_status = ReadValue(ediabas, "flash_programmier_status_lesen", "FLASH_PROGRAMMIER_STATUS_TEXT", "Program Status", missing);

                        if (!ReadJob(ediabas, "DIAGNOSEPROTOKOLL_LESEN", string.Empty, 3))
                            problem = problem ?? "The diagnosis protocol was not read (" + lastError + "). Without it the flasher does not know how to talk to this DME.";
                        else
                            protocol = GetResult_String("DIAG_PROT_IST", ediabas.ResultSets);
                    }
                }
            });

            if (hwRef == "0049PP0")
                DMEType = "MSV70";
            if (hwRef == "0049R20")
                DMEType = "MSS70";

            DMEType_Box.Content = DMEType;
            HWRef_Box.Content = hwRef ?? NotRead;
            SWRef_Box.Content = swRef ?? NotRead;
            Program_Box.Content = zif ?? NotRead;
            programStatus_Box.Content = programming_status ?? NotRead;
            VIN_Box.Content = vin ?? NotRead;
            diagProtocol_Box.Content = protocol ?? NotRead;
            Tune_Box.Content = swRef ?? NotRead;

            if (problem == null && DMEType == "Unknown / Unsupported")
                problem = "Hardware number " + hwRef + " is not an MSV70 or MSS70.";
            if (problem != null)
            {
                identProblem = problem;
                UpdateButtons();
                return false;
            }

            if (Global.HW_Ref != null && Global.HW_Ref != hwRef && Global.openedFlash != null)
            {
                UnloadFiles();
                missing.Add("(other DME type than before: load the file again)");
            }
            //Flashing relies on these, so only a complete identify changes them
            Global.HW_Ref = hwRef;
            Global.SW_Ref = swRef ?? string.Empty;
            Global.ZIF = zif ?? string.Empty;
            Global.VIN = vin ?? "unknown VIN";
            Global.diagProtocol = protocol;
            dmeProgram = zif;
            dmeTune = swRef;
            dmeStatus = programming_status;
            identified = true;
            flashFailed = false;
            erased = false;
            UpdateButtons();
            if (missing.Count > 0)
                identProblem = "DME identified. Not read: " + string.Join(", ", missing);
            return true;
        }

        private static string ReadValue(EdiabasNet ediabas, string job, string result, string name, List<string> missing)
        {
            string value = ReadJob(ediabas, job, string.Empty, 3) ? GetResult_String(result, ediabas.ResultSets) : string.Empty;
            if (value.Trim().Length > 0)
                return value.Trim();
            missing.Add(name);
            return null;
        }

        //The program version sits in the active program block, or in the backup block.
        private static string ReadZif(EdiabasNet ediabas, string hwRef)
        {
            if (ReadJob(ediabas, "zif_lesen", string.Empty, 3) && GetResult_String("ZIF_PROGRAMM_REFERENZ", ediabas.ResultSets).Contains(hwRef ?? "\0"))
                return GetResult_String("ZIF_PROGRAMM_STAND", ediabas.ResultSets).Trim();
            if (ReadJob(ediabas, "zif_backup_lesen", string.Empty, 3) && GetResult_String("ZIF_BACKUP_PROGRAMM_REFERENZ", ediabas.ResultSets).Contains(hwRef ?? "\0"))
                return GetResult_String("ZIF_BACKUP_PROGRAMM_STAND", ediabas.ResultSets).Trim();
            return null;
        }

        private static byte[] ReadFile(string name)
        {
            try
            {
                return File.ReadAllBytes(name);
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
                return null;
            }
        }

        private void LoadFile_1(string name)
        {
            bool full = FullBin_CheckBox.IsChecked == true;
            Global.openedFlash = null;
            UpdateButtons();

            byte[] file = ReadFile(name);
            if (file == null)
            {
                Stop("File not loaded", lastError);
                return;
            }

            if (full)
            {
                if (file.Length != FlashImages.FullLength)
                {
                    Status("A full binary has to be " + FlashImages.FullLength + " bytes. This file is " + file.Length + ".");
                    return;
                }
                if (!VerifyProgramMatch(file, Global.HW_Ref) && !AskYesNo("The program in this file does not match the DME hardware.\n\nFlash anyway?"))
                {
                    Status("File not loaded");
                    return;
                }
                if (!VerifyFlashMPCMatch(file) && !AskYesNo("The external flash and the internal (MPC) flash in this file do not match. Flashing it may permanently brick the DME.\n\nContinue?"))
                {
                    Status("File not loaded");
                    return;
                }
            }
            else
            {
                if (file.Length < FlashImages.CalFlashLength || file.Length > 0x20000)
                {
                    Status(file.Length == FlashImages.FullLength ? "This is a full binary. Tick Full Binary, then load it again." : "A tune file has to be a calibration read (" + FlashImages.CalFlashLength + " to 0x20000 bytes). This file is " + file.Length + ".");
                    return;
                }
                if (!VerifyParameterMatch(FlashImages.CalOf(file), Global.HW_Ref, Global.ZIF) && !AskYesNo("This tune does not match the program in the DME.\n\nFlash anyway?"))
                {
                    Status("File not loaded");
                    return;
                }
            }

            Global.openedFlash = file;
            UpdateButtons();
            Status("Loaded " + Path.GetFileName(name) + "\n" + Describe(file));
        }

        private string Describe(byte[] file)
        {
            if (file.Length == FlashImages.FullLength)
                return "Full binary. Program " + FlashImages.ProgramReference(FlashImages.External(file)) + ", tune " + FlashImages.CalReference(FlashImages.CalOf(file)) + ".";
            return "Tune " + FlashImages.CalReference(FlashImages.CalOf(file)) + ".";
        }

        private static bool VerifyParameterMatch(byte[] cal, string hwRef, string zif)
        {
            string binref = FlashImages.Text(cal, 0x10, 0xC);
            return !string.IsNullOrEmpty(hwRef) && binref.Contains(hwRef) && (string.IsNullOrEmpty(zif) || binref.Contains(zif));
        }

        private static bool VerifyProgramMatch(byte[] external, string hwRef)
        {
            string binref = FlashImages.Text(external, 0x80724, 0xC);
            return !string.IsNullOrEmpty(hwRef) && binref.Contains(hwRef);
        }

        //The external flash number is the internal (MPC) flash number plus 500.
        private static bool VerifyFlashMPCMatch(byte[] full)
        {
            byte[] external = FlashImages.External(full), mpc = FlashImages.Mpc(full);
            ulong flashNumber, mpcNumber;
            string flashString = FlashImages.Text(external, 0x80714, 0xA);
            string mpcString = FlashImages.Text(mpc, 0x7FFC0, 0xA);
            return ulong.TryParse(flashString, out flashNumber) && ulong.TryParse(mpcString, out mpcNumber) && flashNumber - mpcNumber == 500;
        }

        private void UpdateProgressBar(uint progress)
        {
            ProgressDME.Dispatcher.Invoke(() => ProgressDME.Value = Math.Min(progress, 100), System.Windows.Threading.DispatcherPriority.Background);
        }

        private void ProgressDME_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
        }


        //Read, Write, Erase
        private async void ReadDME()
        {
            bool full = FullBin_CheckBox.IsChecked == true;
            byte[] external = null, mpc = null;

            if (!ConfirmCable())
            {
                Status("Nothing read");
                return;
            }
            SetBusy(true, false);
            try
            {
                using (EdiabasNet ediabas = StartEdiabas())
                {
                    if (ediabas == null)
                    {
                        Stop("Read failed", lastError + "\n\nNothing was saved.");
                        return;
                    }
                    if (Global.diagProtocol != "BMW-FAST" && !await Task.Run(() => RequestSecurityAccess(ediabas)))
                    {
                        Stop("Security access denied", lastError + "\n\nNothing was read. Ignition off for 30 seconds, then try again.");
                        return;
                    }

                    Status(full ? "Reading External Flash" : "Reading parameters");
                    await Task.Run(() => external = full ? ReadMemory(ediabas, 0x00000, 0x17FFFF, "LAR") : ReadMemory(ediabas, 0x40000, 0x5FFFF, "LAR"));

                    if (full && external != null)
                    {
                        Status("Reading Internal Flash");
                        await Task.Run(() => mpc = ReadMemory(ediabas, 0x00000, 0x7FFFF, "FLASH"));
                    }

                    string readError = lastError;
                    bool complete = external != null && (!full || mpc != null);
                    bool saved = false;
                    if (complete)
                    {
                        Status(null);
                        byte[] data = full ? external.Concat(mpc).ToArray() : external;
                        saved = SaveRead(Global.VIN + "_" + (string.IsNullOrEmpty(Global.ZIF) ? Global.HW_Ref : Global.ZIF) + (full ? "_Full" : "_" + Global.SW_Ref), data);
                    }

                    bool back = true;
                    if (Global.diagProtocol != "BMW-FAST")
                        back = ExecuteJob(ediabas, "diagnose_mode", "DEFAULT;PC9600") && ExecuteJob(ediabas, "SET_PARAMETER", ";9600");

                    if (!complete)
                        Stop("Read failed", readError + "\n\nNothing was saved, because the read is not complete. The DME was not changed.\nIgnition off for 30 seconds, then try again.");
                    else if (!back)
                        Stop(saved ? "Read saved, DME not switched back" : "Not saved", "The DME did not go back to normal diagnosis (" + lastError + "). Ignition off for 30 seconds.");
                    else
                        Status(saved ? "Read complete and saved" : "Not saved");
                }
            }
            catch (Exception ex)
            {
                Stop("Read failed", ex.Message + "\n\nThe DME was not changed.");
            }
            finally
            {
                SetThreadExecutionState(EXECUTION_STATE.ES_CONTINUOUS);
                SetBusy(false, false);
            }
        }

        private bool SaveRead(string name, byte[] data)
        {
            try
            {
                string file = AskSaveName(name);
                if (file == null)
                    return false;
                File.WriteAllBytes(file, data);
                return true;
            }
            catch (Exception ex)
            {
                Warn("Error trying to save file: " + ex.Message);
                return false;
            }
        }

        //Without the DME on the CAN bus the pump module runs the pump by itself and drains the battery
        private static bool StopFuelPump()
        {
            using (EdiabasNet pump = OpenSgbd("D_EKP.GRP"))
                return pump != null && ExecuteJob(pump, "STEUERN_PWM_VORGEBEN_VAR_TIMEOUT", "0;" + PumpHold);
        }

        private static bool ReleaseFuelPump()
        {
            using (EdiabasNet pump = OpenSgbd("D_EKP.GRP"))
                return pump != null && ReadJob(pump, "STEUERN_RET_CONTR_TO_ECU", string.Empty, 3);
        }

        //Only for jobs that are safe to repeat, never for erase or write. The DME misses a request now and then after a restart.
        private static bool ReadJob(EdiabasNet ediabas, string job, string arg, int tries)
        {
            for (int i = 1; !ExecuteJob(ediabas, job, arg); ++i)
            {
                if (i >= tries)
                    return false;
                System.Threading.Thread.Sleep(300);
            }
            return true;
        }

        //After a program flash the DME copies its new boot loader first, so this can take a while
        private static void WaitForRestart(EdiabasNet ediabas)
        {
            DateTime end = DateTime.Now.AddSeconds(30);
            System.Threading.Thread.Sleep(RestartPause);
            while (!ExecuteJob(ediabas, "hardware_referenz_lesen", string.Empty) && DateTime.Now < end)
                System.Threading.Thread.Sleep(RestartPause);
        }

        //Consider adding RAM reading
        private byte[] ReadMemory(EdiabasNet ediabas, uint start, uint end, string MemSegment, int tries = 5)
        {
            SetThreadExecutionState(EXECUTION_STATE.ES_CONTINUOUS | EXECUTION_STATE.ES_SYSTEM_REQUIRED | EXECUTION_STATE.ES_AWAYMODE_REQUIRED);

            uint length = end - start + 1;
            byte[] MemoryDump = new byte[length];
            uint lengthRemaining = length;
            uint segLength = 254;
            uint bytesRead = 0;

            while (bytesRead < length)
            {
                if (lengthRemaining < segLength)
                    segLength = lengthRemaining;
                byte[] MemoryRead = ReadJob(ediabas, "speicher_lesen_ascii", MemSegment + ";" + start + ";" + segLength, tries) ? GetResult_ByteArray("DATEN", ediabas.ResultSets) : null;
                if (MemoryRead == null || MemoryRead.Length != segLength)
                {
                    if (MemoryRead != null)
                        lastError = "the DME sent " + MemoryRead.Length + " bytes instead of " + segLength;
                    lastError = "Stopped at " + MemSegment + " 0x" + start.ToString("X") + ": " + lastError;
                    SetThreadExecutionState(EXECUTION_STATE.ES_CONTINUOUS);
                    return null;
                }

                Buffer.BlockCopy(MemoryRead, 0, MemoryDump, (int)bytesRead, MemoryRead.Length);
                bytesRead += segLength;
                start += segLength;
                lengthRemaining -= segLength;
                UpdateProgressBar(bytesRead * 100 / length);
            }

            SetThreadExecutionState(EXECUTION_STATE.ES_CONTINUOUS);
            return MemoryDump;
        }

        private static bool ConfirmCable()
        {
            const int Most = 1;
            int latency = CableLatency(Global.Port);
            return latency <= Most || AskYesNo("The latency timer of the cable on " + Global.Port + " is " + latency + " ms. It has to be 1 ms, otherwise the transfer breaks off. After an erase the engine would not start.\n\n" +
                "Windows Device Manager > Ports > " + Global.Port + " > Properties > Port Settings > Advanced > Latency Timer: 1. Then unplug the cable and plug it in again.\n\nContinue anyway?");
        }

        private static bool ConfirmMonitor(bool known, string what)
        {
            return known || AskYesNo("The flasher does not know where this " + what + " keeps its monitor checksum, so it can not correct it.\n\n" +
                "An unchanged " + what + " is fine. A changed one can leave the DME in limp home.\n\nFlash anyway?");
        }

        private bool ConfirmNotIdentified()
        {
            return identified || AskYesNo("The DME is not identified. The last good identify was " + Global.HW_Ref + ", " + Global.VIN + ".\n\nOnly continue if this is still the same DME. Flash anyway?");
        }

        private async void FlashDME_Data()
        {
            byte[] toFlash = null;

            //Prepare everything first. An error after the erase would leave the DME without a tune.
            try
            {
                toFlash = FlashImages.PrepareTune(Global.openedFlash);
            }
            catch (Exception ex)
            {
                Stop("Tune not flashed", ex.Message + "\n\nThe DME was not contacted.");
                return;
            }

            //A tune file was already compared with the DME when it was loaded
            if (Global.openedFlash.Length == FlashImages.FullLength && !VerifyParameterMatch(toFlash, Global.HW_Ref, Global.ZIF) &&
                !AskYesNo("The tune in this file is " + FlashImages.CalReference(toFlash) + ", but the program in the DME is " + Global.ZIF + ". The engine may not run with it.\n\nFlash the program of this file first, or load the right file. Flash anyway?"))
            {
                Status("Tune not flashed");
                return;
            }

            if (!ConfirmMonitor(FlashImages.TuneMonitorKnown(Global.openedFlash), "tune") || !ConfirmCable() || !ConfirmNotIdentified())
            {
                Status("Tune not flashed");
                return;
            }

            bool success = await FlashParts("Flash Tune", "Daten", new[] { new Erase(0x840000, 0x1EB00) }, "Tune flash successful", FlashKind.Tune,
                new FlashPart("Flashing ECU", toFlash, 0x840000, 0x85EAFF));
            if (success)
            {
                tuneMissing = false;
                Tune_Box.Content = Global.SW_Ref;
            }
        }

        private async void Flashfull(bool patchRSA)
        {
            byte[] full = Global.openedFlash;
            byte[] external = null, mpc = null;
            MonitorState monitor = MonitorState.NotKnown;

            try
            {
                monitor = FlashImages.ProgramMonitor(full);
                mpc = FlashImages.Mpc(full);
                external = FlashImages.PrepareProgram(full, patchRSA);
            }
            catch (Exception ex)
            {
                Stop("Program not flashed", ex.Message + "\n\nThe DME was not contacted.");
                return;
            }

            if (!ConfirmMonitor(patchRSA || monitor != MonitorState.NotKnown, "program") || !ConfirmCable() || !ConfirmNotIdentified())
            {
                Status("Program not flashed");
                return;
            }

            List<Erase> erases = new List<Erase> { new Erase(0x60000, 0x10) };
            List<FlashPart> parts = new List<FlashPart>();
            if (patchRSA)
            {
                erases.Add(new Erase(0x40000, 0x10));
                parts.Add(new FlashPart("Flashing RSA Patch", external.Skip(0x20000).Take(FlashImages.BootLength).ToArray(), 0x40000, 0x5FF7F));
            }
            parts.Add(new FlashPart("Flashing Boot", external.Skip(0x60000).Take(FlashImages.BootLength).ToArray(), 0x60000, 0x7FF7F));
            parts.Add(new FlashPart("Flashing External Program", external.Skip(0x80100).ToArray(), 0x80100, 0x17FFFF));
            parts.Add(new FlashPart("Flashing Internal Program", mpc, 0x400000, 0x47FFFF));

            string done = "Program flash successful." + (!patchRSA && monitor == MonitorState.Corrected ? " Program monitor checksum corrected." : "") + " NOW press Flash Tune with the same file.";
            bool success = await FlashParts(patchRSA ? "Flash RSA Bypass" : "Flash Program", "Programm", erases.ToArray(), done, patchRSA ? FlashKind.Bypass : FlashKind.Program, parts.ToArray());
            if (success)
            {
                tuneMissing = true;
                Program_Box.Content = FlashImages.ProgramReference(external);
            }
        }

        private class Erase
        {
            public readonly uint Start, Block;
            public Erase(uint start, uint block) { Start = start; Block = block; }
        }

        private class FlashPart
        {
            public readonly string Text;
            public readonly byte[] Data;    //Data[0] is the byte at address Start
            public readonly uint Start, End;
            public FlashPart(string text, byte[] data, uint start, uint end) { Text = text; Data = data; Start = start; End = end; }
        }

        //Login, erase, write, signature check, reset. Stops at the first step that fails.
        private async Task<bool> FlashParts(string button, string signatureArea, Erase[] erases, string done, FlashKind kind, params FlashPart[] parts)
        {
            bool isTune = kind == FlashKind.Tune;
            byte[] tune = isTune ? parts[0].Data : null;
            bool eraseSent = false;
            string failed = null;
            string warning = null;  //flashed, but something after it went wrong
            bool success = false;

            foreach (FlashPart part in parts)
                if (part.Data.Length < part.End - part.Start + 1)
                {
                    Stop(button + " not started", "Internal error: wrong data length. The DME was not contacted.");
                    return false;
                }

            bool fast = Global.diagProtocol == "BMW-FAST";
            bool pumpOff = false;

            declined = false;
            SetBusy(true, true);
            try
            {
                if (fast)
                {
                    Status("Switching off the fuel pump");
                    pumpOff = await Task.Run(() => StopFuelPump());

                    if (!pumpOff)
                        done += "\nThe fuel pump module did not accept the command, so the pump may have run during the flash.";
                }

                using (EdiabasNet ediabas = StartEdiabas())
                {
                    //BMW-FAST reads without a login, the others only after it
                    if (ediabas == null)
                        failed = "Connection";
                    else if (fast && !await LoaderAllows(ediabas, kind, tune))
                        failed = "Boot loader check";
                    else if (!await Task.Run(() => RequestSecurityAccess(ediabas)))
                        failed = "Security access";
                    else if (!fast && !await LoaderAllows(ediabas, kind, tune))
                        failed = "Boot loader check";
                    else if (Global.diagProtocol == "BMW-FAST" &&
                             !(ExecuteJob(ediabas, "normaler_datenverkehr", "nein;nein;ja") && ExecuteJob(ediabas, "normaler_datenverkehr", "ja;nein;nein")))
                        failed = "Stopping the CAN traffic";

                    foreach (Erase erase in erases)
                    {
                        if (failed != null)
                            break;
                        Status("Erasing Flash");
                        bool first = !eraseSent, erasedBefore = erased;
                        eraseSent = erased = true;
                        if (!await Task.Run(() => EraseECU(ediabas, erase.Block, erase.Start)))
                        {
                            failed = "Erase";
                            if (first && lastError.Contains("SECURITY_ACCESS_DENIED"))     //refused, so nothing happened
                            {
                                eraseSent = false;
                                erased = erasedBefore;
                            }
                        }
                    }

                    foreach (FlashPart part in parts)
                    {
                        if (failed != null)
                            break;
                        Status(part.Text);
                        if (!await Task.Run(() => FlashAreas(ediabas, part)))
                            failed = part.Text;
                    }

                    if (failed == null)
                        await Task.Run(() => failed = FinishFlash(ediabas, signatureArea, isTune, out warning));

                    //Back to 9600 baud
                    if (declined && !fast && !(ExecuteJob(ediabas, "diagnose_mode", "DEFAULT;PC9600") && ExecuteJob(ediabas, "SET_PARAMETER", ";9600")))
                        declined = false;

                    success = failed == null;

                    //Nothing was erased, so the DME still controls the pump
                    if (pumpOff && !success && !eraseSent && !erased && !tuneMissing)
                        await Task.Run(() => ReleaseFuelPump());

                    if (success)
                    {
                        erased = false;
                        Status("Waiting for the DME to restart");
                        await Task.Run(() => WaitForRestart(ediabas));
                        Status(done);

                        //After a program flash the pump stays off until the tune is back
                        if (pumpOff && isTune && !await Task.Run(() => ReleaseFuelPump()))
                            warning = (warning == null ? "" : warning + "\n\n") + "The fuel pump may still be switched off, its module did not confirm the release. It ends by itself after " + PumpHold / 60 + " minutes.";

                        flashFailed = !await IdentDME();
                        string problem = identProblem;
                        if (flashFailed)
                            warning = (warning == null ? "" : warning + "\n\n") + "The DME did not answer completely after the flash: " + problem;
                        else if (problem != null)
                            Status(done + "\n" + problem);
                    }
                }
            }
            catch (Exception ex)
            {
                if (success)    //the flash itself is done and its signature is good
                {
                    flashFailed = true;
                    warning = (warning == null ? "" : warning + "\n\n") + "The DME was not identified after the flash: " + ex.Message;
                }
                else
                {
                    failed = failed ?? "Unexpected error";
                    lastError = ex.Message;
                }
            }
            finally
            {
                SetThreadExecutionState(EXECUTION_STATE.ES_CONTINUOUS);
                if (!success && !declined)
                {
                    identified = false;
                    flashFailed = true;
                    ClearScreen();
                }
                SetBusy(false, false);
            }

            if (declined)
                Status(button + " stopped. Nothing was erased.");
            else if (!success)
                Stop(button + " FAILED", "Step: " + failed + "\nReason: " + lastError + "\n\n" + (eraseSent
                    ? (isTune ? "The tune" : "The program") + " in the DME is erased, incomplete or not accepted. The engine will not start.\n" + FlashModeHelp
                    : "Nothing was erased. The DME still has its old program and tune.\nIgnition off for 30 seconds, click Identify DME and try again."));
            else if (warning != null)
                Warn(done + "\n\n" + warning + "\n\nIgnition off for 30 seconds, on again, then click Identify DME.");
            return success;
        }

        //A locked DME refuses a changed file, but only after the erase. So look at its boot loader first.
        private async Task<bool> LoaderAllows(EdiabasNet ediabas, FlashKind kind, byte[] tune)
        {
            Status("Checking the boot loader");
            LoaderState state = LoaderState.NotKnown;
            bool wasRead = false, tuneSigned = false;
            await Task.Run(() =>
            {
                int at = Global.openedFlash.Length == FlashImages.FullLength
                    ? Checksums_Signatures.FindCheck(Global.openedFlash.Skip(FlashImages.Boot).Take(FlashImages.BootLength).ToArray()) : -1;
                byte[] read = ReadLoader(ediabas, at >= 0 ? at : Checksums_Signatures.UsualCheck, Checksums_Signatures.CheckLength);
                state = Checksums_Signatures.Loader(read);
                if (state == LoaderState.NotKnown && read != null)      //another boot loader version: look through all of it
                {
                    read = ReadLoader(ediabas, 0, FlashImages.BootLength);
                    state = Checksums_Signatures.Loader(read);
                }
                if (state == LoaderState.Locked && kind == FlashKind.Tune)
                {
                    read = ReadLoader(ediabas, Checksums_Signatures.UsualKey, Checksums_Signatures.KeyLength);
                    if (read != null && !Checksums_Signatures.HasSignatureKey(read))
                        read = ReadLoader(ediabas, 0, FlashImages.BootLength);
                    tuneSigned = read != null && Checksums_Signatures.TuneSignatureGood(tune, read);
                }
                wasRead = read != null;
            });
            UpdateProgressBar(0);

            if (state == LoaderState.Unlocked)
            {
                if (kind != FlashKind.Bypass || AskYesNo("The boot loader of this DME is already unlocked. It does not need the RSA bypass again, and the bypass erases the tune.\n\n" +
                    "Use Flash Program instead. Flash the bypass anyway?"))
                    return true;
                lastError = "you stopped it";
                declined = true;
                return false;
            }
            if (state == LoaderState.Locked && wasRead)
            {
                if (kind == FlashKind.Bypass || tuneSigned)
                    return true;
                lastError = kind == FlashKind.Tune
                    ? "the boot loader of this DME is still locked, and this tune is not an unchanged BMW tune. The DME would refuse it after the erase.\n\n" +
                      "Load a stock full binary and use Flash Program (RSA Bypass) first. If you just did that, turn the ignition off for 30 seconds first"
                    : "the boot loader of this DME is still locked, so it would refuse this program after the erase.\n\n" +
                      "Load a stock full binary and use Flash Program (RSA Bypass) first. You only do that once";
                return false;
            }

            //A DME that waits in flash mode may not let its boot loader be read, and still has to be saved
            bool halfFlashed = erased || tuneMissing || dmeStatus != "Normalbetrieb";
            if (!wasRead && !halfFlashed)
            {
                lastError = "the boot loader of this DME could not be read, so the flasher does not know if it is locked (" + lastError + ")";
                return false;
            }
            if (AskTyped((wasRead ? "The flasher does not know the boot loader of this DME, so it can not tell if it is locked."
                    : "The boot loader of this DME could not be read, so the flasher can not tell if it is locked.") + "\n\n" +
                (kind == FlashKind.Bypass ? "Only continue to save a DME whose flash broke off before."
                    : "Only continue if this DME already had the RSA bypass. A locked DME refuses a changed file after the erase, and the engine will not start."), "FLASH"))
                return true;
            lastError = "you stopped it";
            declined = true;
            return false;
        }

        private byte[] ReadLoader(EdiabasNet ediabas, int at, int length)
        {
            uint start = (uint)(FlashImages.Boot + at);
            return ReadMemory(ediabas, start, start + (uint)length - 1, "LAR", 3);
        }

        private string FinishFlash(EdiabasNet ediabas, string signatureArea, bool isTune, out string warning)
        {
            warning = null;
            if (Global.diagProtocol != "BMW-FAST")
            {
                if (!ExecuteJob(ediabas, "diagnose_mode", "DEFAULT;PC9600"))
                    return "Back to normal diagnosis";
                if (!ExecuteJob(ediabas, "SET_PARAMETER", ";9600"))
                    return "Back to normal speed";
            }
            else
            {
                if (isTune && !ExecuteJob(ediabas, "diagnose_mode", "DEFAULT"))
                    return "Back to normal diagnosis";
                if (!ExecuteJob(ediabas, "normaler_datenverkehr", "ja;nein;ja"))
                    return "Restarting the CAN traffic";
            }

            if (!ExecuteJob(ediabas, "FLASH_PROGRAMMIER_STATUS_LESEN", String.Empty))
                return "Reading the flash status before the signature check";

            Status("Checking signature");
            if (!ExecuteJob(ediabas, "FLASH_SIGNATUR_PRUEFEN", signatureArea + ";64"))
            {
                string error = lastError;
                bool reset = ExecuteJob(ediabas, "STEUERGERAETE_RESET", String.Empty);
                lastError = error + (reset ? "" : " (the DME did not confirm the reset either)");
                return "Signature check";
            }
            if (!ExecuteJob(ediabas, "FLASH_PROGRAMMIER_STATUS_LESEN", String.Empty))
                return "Reading the flash status after the signature check";

            Status("Resetting ECU");
            if (!ExecuteJob(ediabas, "STEUERGERAETE_RESET", String.Empty))
                warning = "The signature is good, but the DME did not confirm the reset (" + lastError + ").";
            return null;
        }

        //Fast Write leaves out empty (FF) areas, the erase already made them empty. Not needed with BMW-FAST.
        private bool FlashAreas(EdiabasNet ediabas, FlashPart part)
        {
            const uint Page = 64, Worth = 1024;     //a smaller gap takes less time than a new download
            uint start = part.Start, at = part.Start, end = part.End + 1;

            while (Global.FastWrite && Global.diagProtocol != "BMW-FAST" && at < end)
            {
                uint filled = at;
                while (filled < end && part.Data[filled - part.Start] == 0xFF)
                    ++filled;
                uint gapStart = (at + Page - 1) / Page * Page, gapEnd = filled == end ? end : filled / Page * Page;
                if (gapEnd >= gapStart + Worth)
                {
                    if (gapStart > start && !FlashBlock(ediabas, part.Data, start, gapStart - 1, part.Start, part.End))
                        return false;
                    start = gapEnd;
                }
                at = filled + 1;
            }
            return start >= end || FlashBlock(ediabas, part.Data, start, end - 1, part.Start, part.End);
        }

        private static byte[] FlashTelegram(byte[] header, byte[] data, int at, int length)
        {
            byte[] telegram = new byte[header.Length + length + 1];
            header.CopyTo(telegram, 0);
            Buffer.BlockCopy(data, at, telegram, header.Length, length);
            telegram[telegram.Length - 1] = 3;
            return telegram;
        }

        private bool FlashBlock(EdiabasNet ediabas, byte[] toFlash, uint blockStart, uint blockEnd, uint dataStart, uint dataEnd)
        {
            SetThreadExecutionState(EXECUTION_STATE.ES_CONTINUOUS | EXECUTION_STATE.ES_SYSTEM_REQUIRED | EXECUTION_STATE.ES_AWAYMODE_REQUIRED); //Should prevent system from going idle while flashing

            uint blockLength = blockEnd - blockStart + 1;

            //See ediabas comments on flash_schreiben_adresse to see details on how this array should be set
            byte[] flashAddressSet = new Byte[22];
            flashAddressSet[0] = 1;
            flashAddressSet[21] = 3;
            BitConverter.GetBytes(blockStart).CopyTo(flashAddressSet, 17);
            BitConverter.GetBytes(blockLength).CopyTo(flashAddressSet, 13);

            byte[] flashHeader = new Byte[21];
            int flashSegLength = 0xFD;
            flashHeader[0] = 1;
            flashHeader[13] = (byte)flashSegLength;

            if (!ExecuteJob(ediabas, "flash_schreiben_adresse", flashAddressSet))
            {
                lastError = "Failed to set flash address: " + lastError;
                SetThreadExecutionState(EXECUTION_STATE.ES_CONTINUOUS);
                return false;
            }

            while (blockLength > 0)
            {
                if (blockLength < flashSegLength)
                {
                    flashSegLength = (int)blockLength;
                    flashHeader[13] = (byte)flashSegLength;
                }
                BitConverter.GetBytes(blockStart).CopyTo(flashHeader, 17);

                if (!ExecuteJob(ediabas, "flash_schreiben", FlashTelegram(flashHeader, toFlash, (int)(blockStart - dataStart), flashSegLength))
                    || !ResultNotBad(ediabas, "FLASH_SCHREIBEN_STATUS", "the DME reports that the block was not written")) //See Ediabas comments for details on what the flash message should look like
                {
                    string error = "Flash failed at 0x" + blockStart.ToString("X") + ": " + lastError;
                    Status("Flash failed. Resetting DME.");
                    bool reset = ExecuteJob(ediabas, "STEUERGERAETE_RESET", String.Empty);
                    lastError = error + (reset ? "" : " (the DME did not confirm the reset either)");
                    SetThreadExecutionState(EXECUTION_STATE.ES_CONTINUOUS);
                    return false;
                }
                blockStart += (uint)flashSegLength;
                blockLength -= (uint)flashSegLength;
                UpdateProgressBar((blockStart - dataStart) * 100 / (dataEnd - dataStart));
            }

            if (!ExecuteJob(ediabas, "flash_schreiben_ende", flashAddressSet))
            {
                lastError = "Failed to end flash job: " + lastError;
                SetThreadExecutionState(EXECUTION_STATE.ES_CONTINUOUS);
                return false;
            }
            SetThreadExecutionState(EXECUTION_STATE.ES_CONTINUOUS); //Allow system to idle
            return true;
        }

        private bool EraseECU(EdiabasNet ediabas, uint blockLength, uint blockStart)
        {
            //byte[] eraseCommand = { 01, 01, 00, 00, 0xFE, 00, 00, 00, 00, 0xFF, 00, 00, 00, 0x44, 0xEA, 01, 00, 00, 00, 0x84, 00, 03 };
            byte[] eraseCommand = new Byte[22];
            eraseCommand[0] = 1;
            eraseCommand[4] = 0xFE;
            BitConverter.GetBytes(blockStart).CopyTo(eraseCommand, 17); //Start address
            BitConverter.GetBytes(blockLength).CopyTo(eraseCommand, 13); //Length - doesn't really matter for erases. 
                                                                         //Erasing something in the program space will erase the entire program space, erasing anything in the parameter space will erase entire parameter space)
            return ExecuteJob(ediabas, "flash_loeschen", eraseCommand)
                && ResultNotBad(ediabas, "FLASH_LOESCHEN_STATUS", "the DME reports that the flash was not erased");
        }

        //If an erase or write fails, JOB_STATUS still says OKAY. The DME reports it as status 2 or 5.
        private static bool ResultNotBad(EdiabasNet ediabas, string resultName, string text)
        {
            foreach (Dictionary<string, EdiabasNet.ResultData> dictionary in ediabas.ResultSets)
                foreach (EdiabasNet.ResultData resultData in dictionary.Values)
                    if (resultData.Name == resultName && resultData.OpData is long && ((long)resultData.OpData == 2 || (long)resultData.OpData == 5))
                    {
                        lastError = text + " (status " + resultData.OpData + ")";
                        return false;
                    }
            return true;
        }


        //Security Access
        //For about 20 seconds after power up or a flash the DME drops every login, so a refused one is tried again
        private bool RequestSecurityAccess(EdiabasNet ediabas)
        {
            Status("Requesting Security Access");
            int refusals = 0, errors = 0;
            while (!Login(ediabas) || !LoginHeld(ediabas))
            {
                bool refused = lastError.Contains("ERROR_AUTHENTICATION") || lastError.Contains("SECURITY_ACCESS");
                if (refused ? ++refusals >= 15 : ++errors >= 2)
                    return false;
                if (refused)
                    Status("The DME is not ready for the login yet, trying again");
                System.Threading.Thread.Sleep(refused ? 2 * RestartPause : RestartPause);
            }
            //If not using the BMW-FAST protocol (BN2000 cars, i.e E6x/E9x), raise baudrate (from 9600 default) to 115200
            //"BMW-FAST" cars communicate @ 115200 natively and don't need all those parameters set
            return Global.diagProtocol == "BMW-FAST"
                || (ExecuteJob(ediabas, "SET_PARAMETER", ";115200") //Sets serial port baudrate to 115200
                    && ExecuteJob(ediabas, "ACCESS_TIMING_PARAMETER", "00;120;0;240;00") //WinKFP does this -- not 100% sure of what it actually changes. If job is skipped, communications don't work
                                                                                         //If not set to what the specific module wants, the job doesn't execute. 
                    && ExecuteJob(ediabas, "SET_PARAMETER", ";115200;;15"));
        }

        //Makes sure the login lasts before anything is erased
        private static bool LoginHeld(EdiabasNet ediabas)
        {
            DateTime end = DateTime.Now.AddMilliseconds(LoginHold);
            while (DateTime.Now < end)
            {
                System.Threading.Thread.Sleep(LoginHold / 14);
                //Without BMW-FAST this job also changes the speed, so only wait
                if (Global.diagProtocol == "BMW-FAST" && !ExecuteJob(ediabas, "diagnose_mode", "ECUPM") && lastError.Contains("SECURITY_ACCESS"))
                    return false;
            }
            return true;
        }

        private bool Login(EdiabasNet ediabas)
        {
            Checksums_Signatures ChecksumsSignatures = new Checksums_Signatures();

            if (!ExecuteJob(ediabas, "seriennummer_lesen", string.Empty))
                return false;
            byte[] serialReply = GetResult_ByteArray("_TEL_ANTWORT", ediabas.ResultSets);
            if (serialReply == null || serialReply.Length < 5)
            {
                lastError = "the serial number of the DME was not read";
                return false;
            }
            byte[] serialNumber = serialReply.Skip(serialReply.Length - 5).Take(4).ToArray(); //DME uses last 4 bytes of serial number in authentication message
            byte[] userID = new byte[4]; //user ID can be any 4 bytes. 
            Random rng = new Random();
            byte[] message = null;
            for (int i = 0; i < 20 && message == null; ++i)
            {
                rng.NextBytes(userID);
                if (!ExecuteJob(ediabas, "authentisierung_zufallszahl_lesen", "3;0x" + BitConverter.ToUInt32(userID.Reverse().ToArray(), 0).ToString("X")))//Request random number, passing the "userID" generated above as an argument
                    return false;
                byte[] seed = GetResult_ByteArray("ZUFALLSZAHL", ediabas.ResultSets); //DME sends a random number
                try
                {
                    message = ChecksumsSignatures.GetSecurityAccessMessage(userID, serialNumber, seed);
                    //The MS45 refuses small signatures even when they are right, so skip them here too. Byte 85 is the highest one.
                    if (message[85] < 16)
                        message = null;
                }
                catch (Exception) { }  //an answer with leading zeros cannot be sent
            }
            if (message == null)
            {
                lastError = "no usable random number from the DME, just try again";
                return false;
            }

            //Sign message using level 3 private key. If DME decrypts successfully and it matches its own calculation, security access is granted
            return ExecuteJob(ediabas, "authentisierung_start", message)
                && ExecuteJob(ediabas, "diagnose_mode", Global.diagProtocol == "BMW-FAST" ? "ECUPM" : "ECUPM;PC115200");
        }


        private EdiabasNet StartEdiabas()
        {
            EdiabasNet ediabas = OpenSgbd(Global.sgbd);
            if (ediabas != null || noAnswer || !Global.sgbd.EndsWith(".grp", StringComparison.OrdinalIgnoreCase))
                return ediabas;

            //The group file needs numbers from the tune, and after the RSA bypass there is no tune. So try the SGBDs directly.
            string error = lastError;
            foreach (string[] dme in new[] { new[] { "MSV70.prg", "0049PP0" }, new[] { "MSS70.prg", "0049R20" } })
            {
                ediabas = OpenSgbd(dme[0]);
                if (ediabas == null)
                    continue;
                if (ReadJob(ediabas, "hardware_referenz_lesen", string.Empty, 3) && GetResult_String("HARDWARE_REFERENZ", ediabas.ResultSets).Trim() == dme[1])
                    return ediabas;
                ediabas.Dispose();
            }
            lastError = error;
            return null;
        }

        private static volatile bool noAnswer = false;  //nothing answered at all, another SGBD does not help

        //The below is basically ripped straight out of example ediabaslib code
        private static EdiabasNet OpenSgbd(string sgbd)
        {
            noAnswer = false;
            EdiabasNet ediabas = new EdiabasNet();
            EdInterfaceBase edInterface = new EdInterfaceObd();

            ediabas.EdInterfaceClass = edInterface;
            ediabas.ProgressJobFunc = ProgressJobFunc;
            ediabas.ErrorRaisedFunc = ErrorRaisedFunc;
            ((EdInterfaceObd)edInterface).ComPort = Global.Port;

            ediabas.ArgBinary = null;
            ediabas.ArgBinaryStd = null;
            ediabas.ResultsRequests = string.Empty;
            ediabas.SetConfigProperty("EcuPath", Global.ecuPath);
            ediabas.ResultsRequests = string.Empty;

            try
            {
                ediabas.ResolveSgbdFile(sgbd);
            }
            catch (Exception ex2)
            {
                System.Diagnostics.Debug.WriteLine("ResolveSgbdFile failed: " + EdiabasNet.GetExceptionText(ex2));
                lastError = "No connection to the DME, or " + sgbd + " was not found in " + Global.ecuPath + " (" + ErrorText(ediabas, ex2) + ")";
                noAnswer = ediabas.ErrorCodeLast == EdiabasNet.ErrorCodes.EDIABAS_IFH_0009;
                ediabas.Dispose();
                return null;
            }
            return ediabas;
        }

        private static void ProgressJobFunc(EdiabasNet ediabas)
        {
            string infoProgressText = ediabas.InfoProgressText;
            int infoProgressPercent = ediabas.InfoProgressPercent;
            string text = string.Empty;
            if (infoProgressPercent >= 0)
                text += string.Format("{0,3}% ", infoProgressPercent);
            if (infoProgressText.Length > 0)
                text += string.Format("'{0}'", infoProgressText);
            if (text.Length > 0)
                System.Diagnostics.Debug.WriteLine("Progress: " + text);
        }

        private static void ErrorRaisedFunc(EdiabasNet.ErrorCodes error)
        {
            System.Diagnostics.Debug.WriteLine("Error occured: 0x{0:X08} {1}", new object[] { (uint)error, EdiabasNet.GetErrorDescription(error) });
        }

        private static string GetResult_String(string resultName, List<Dictionary<string, EdiabasNet.ResultData>> resultSets)
        {
            string result = string.Empty;
            if (resultSets != null)
                foreach (Dictionary<string, EdiabasNet.ResultData> dictionary in resultSets)
                    foreach (string key in from x in dictionary.Keys orderby x select x)
                    {
                        EdiabasNet.ResultData resultData = dictionary[key];
                        if (resultData.Name == resultName && resultData.OpData is string)
                            result = (string)resultData.OpData;
                    }
            return result;
        }

        private static byte[] GetResult_ByteArray(string resultName, List<Dictionary<string, EdiabasNet.ResultData>> resultSets)
        {
            byte[] result = null;
            if (resultSets != null)
                foreach (Dictionary<string, EdiabasNet.ResultData> dictionary in resultSets)
                    foreach (string key in from x in dictionary.Keys orderby x select x)
                    {
                        EdiabasNet.ResultData resultData = dictionary[key];
                        if (resultData.Name == resultName && resultData.OpData is byte[])
                            result = (byte[])resultData.OpData;
                    }
            return result;
        }

        private static volatile string lastError = string.Empty;

        private static string ErrorText(EdiabasNet ediabas, Exception ex)
        {
            return ediabas.ErrorCodeLast != EdiabasNet.ErrorCodes.EDIABAS_ERR_NONE ? EdiabasNet.GetErrorDescription(ediabas.ErrorCodeLast) : ex.Message;
        }

        private static bool JobOkay(EdiabasNet ediabas, string Job)
        {
            string status = GetResult_String("JOB_STATUS", ediabas.ResultSets);
            if (status == "OKAY")
                return true;
            lastError = Job.ToLower() + ": " + (status.Length > 0 ? status : "no answer");
            return false;
        }

        private static bool ExecuteJob(EdiabasNet ediabas, string Job, string Arg)
        {
            ediabas.ArgString = Arg;
            try
            {
                ediabas.ExecuteJob(Job);
            }
            catch (Exception ex)
            {
                if (ediabas.ErrorCodeLast == EdiabasNet.ErrorCodes.EDIABAS_ERR_NONE)
                    System.Diagnostics.Debug.WriteLine("Job execution failed: " + EdiabasNet.GetExceptionText(ex));
                lastError = Job.ToLower() + ": " + ErrorText(ediabas, ex);
                return false;
            }
            return JobOkay(ediabas, Job);
        }

        private static bool ExecuteJob(EdiabasNet ediabas, string Job, byte[] Arg)
        {
            ediabas.ArgBinary = Arg;
            try
            {
                ediabas.ExecuteJob(Job);
            }
            catch (Exception ex)
            {
                if (ediabas.ErrorCodeLast == EdiabasNet.ErrorCodes.EDIABAS_ERR_NONE)
                    System.Diagnostics.Debug.WriteLine("Job execution failed: " + EdiabasNet.GetExceptionText(ex));
                lastError = Job.ToLower() + ": " + ErrorText(ediabas, ex);
                return false;
            }
            return JobOkay(ediabas, Job);
        }
    }
}
