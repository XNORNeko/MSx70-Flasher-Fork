using System;
using System.IO;
using System.Linq;
using System.Text;

namespace MSx70_Flasher
{
    public enum MonitorState { AlreadyRight, Corrected, NotKnown }
    public enum LoaderState { Locked, Unlocked, NotKnown }
    public enum FlashKind { Tune, Program, Bypass }

    //Full read = external flash (0x180000) + MPC flash (0x80000). The tune starts at 0x40000 and is flashed to 0x840000.
    public static class FlashImages
    {
        public const int FullLength = 0x200000, ExtLength = 0x180000, MpcLength = 0x80000;
        public const int CalInFull = 0x40000, CalFlashLength = 0x1EB00, Boot = 0x20000, BootLength = 0x1FF80;

        public static string Text(byte[] data, int at, int length)
        {
            return new string(Encoding.ASCII.GetString(data, at, length).Select(c => c >= ' ' && c < 127 ? c : '.').ToArray());
        }

        public static byte[] External(byte[] full) { return full.Take(ExtLength).ToArray(); }
        public static byte[] Mpc(byte[] full) { return full.Skip(ExtLength).Take(MpcLength).ToArray(); }

        public static byte[] CalOf(byte[] file)
        {
            return file.Length >= FullLength ? file.Skip(CalInFull).Take(CalFlashLength).ToArray() : file.Take(CalFlashLength).ToArray();
        }

        public static string ProgramReference(byte[] external) { return Text(external, 0x80724, 12); }   //e.g. 0049PP0L921S
        public static string CalReference(byte[] cal) { return Text(cal, 0x10, 12); }

        public static byte[] PrepareTune(byte[] file)
        {
            byte[] cal = CalOf(file);
            if (cal.Length < CalFlashLength)
                throw new InvalidDataException("The calibration file is too short.");
            CheckCalLayout(cal);
            return new Checksums_Signatures().CorrectParameterChecksums(cal);
        }

        public static byte[] PrepareProgram(byte[] full, bool bypassRSA)
        {
            if (full.Length != FullLength)
                throw new InvalidDataException("A full binary has to be " + FullLength + " bytes.");
            byte[] external = External(full), mpc = Mpc(full);
            CheckProgramLayout(external);
            external = new Checksums_Signatures().PrepareProgram(external, mpc, bypassRSA);
            if (Checksums_Signatures.Loader(external.Skip(0x60000).Take(BootLength).ToArray()) != LoaderState.Unlocked)
                throw new InvalidDataException("The flasher does not know the boot loader in this file, so it can not unlock it. The DME would be locked after the flash.\n\n" +
                    "Use a file with a boot loader the flasher knows.");
            if (bypassRSA)
            {
                byte[] inDme = (byte[])external.Clone();
                Buffer.BlockCopy(external, 0x20000, inDme, 0x40000, BootLength);
                if (!Checksums_Signatures.SignatureGood(inDme, mpc))
                    throw new InvalidDataException("The program in this file is not an unchanged BMW program, so a locked DME would refuse it after the erase.\n\n" +
                        "Use a stock full binary for the RSA bypass. The tune inside it does not matter. After the bypass, flash your modified file with Flash Program.");
            }
            return external;
        }

        public static MonitorState ProgramMonitor(byte[] full)
        {
            ulong sum;
            if (full.Length != FullLength)
                return MonitorState.NotKnown;
            byte[] external = External(full);
            if (!Checksums_Signatures.ProgramMonitorSum(external, Mpc(full), out sum))
                return MonitorState.NotKnown;
            return sum == Checksums_Signatures.ProgramMonitorStored(external) ? MonitorState.AlreadyRight : MonitorState.Corrected;
        }

        public static bool TuneMonitorKnown(byte[] file) { return Checksums_Signatures.KnownMO3(CalOf(file)); }

        //With a damaged checksum table the DME would refuse the file, but only after the erase
        static void CheckCalLayout(byte[] cal)
        {
            uint count = Checksums_Signatures.Be32(cal, 0xA8);
            bool good = count >= 1 && count <= 4;
            for (int i = 0; good && i < count; ++i)
            {
                long start = (long)Checksums_Signatures.Be32(cal, 0xA8 + 4 + 8 * i) - 0x840000;
                long end = (long)Checksums_Signatures.Be32(cal, 0xA8 + 8 + 8 * i) - 0x840000;
                good = start >= 0 && end >= start && end < CalFlashLength;
            }
            if (!good)
                throw new InvalidDataException("The checksum table in this calibration is damaged. This is probably not an MSV70 tune.");
        }

        static void CheckProgramLayout(byte[] external)
        {
            uint count = Checksums_Signatures.Be32(external, 0x80108);
            bool good = count >= 1 && count <= 32;
            for (int i = 0; good && i < count; ++i)
            {
                uint start = Checksums_Signatures.Be32(external, 0x80108 + 4 + 8 * i);
                uint end = Checksums_Signatures.Be32(external, 0x80108 + 8 + 8 * i);
                good = end >= start && ((start >= 0x80000 && end < 0x180000) || (start >= 0x400000 && end < 0x480000));
            }
            if (!good)
                throw new InvalidDataException("The checksum table in this program is damaged. This is probably not an MSV70 full read.");
        }
    }
}
