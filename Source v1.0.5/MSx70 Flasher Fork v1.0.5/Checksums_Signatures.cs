using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;

namespace MSx70_Flasher
{
    class Checksums_Signatures
    {
        public byte[] GetSecurityAccessMessage(byte[] userID, byte[] serialNumber, byte[] seed)
        {
            BigInteger n = 1; //modulus -- initialized to 1 to avoid a potential divide by 0 scenario -- should be overwritten below regardless
            BigInteger d = 0; //private exponent

            if (Global.HW_Ref == "0049R20") //MSS70
            {
                n = BigInteger.Parse("8217010497678429229943401791603749355846925215942375750258843727037258323774333432291824564430360214786797252479495103649991108486846288119543565027508177");
                d = BigInteger.Parse("7043151855152939339951487249946070876440221613664893500221866051746221420377841774672464468823790466059829844480042727836817363328493068037797229849955103");
            }
            if (Global.HW_Ref == "0049PP0") //MSV70
            {
                n = BigInteger.Parse("8806306843379798992853111245198774700528705475723069265707220991618051039931302477183469869457986639335679139019018788335207607895197742283782592839289633");
                d = BigInteger.Parse("3774131504305628139794190533656617728798016632452743971017380424979164731399047585139420836879747609597530237254645640097349845943512098793420096824927003");
            }

            byte[] toHash = userID.Concat(serialNumber.Concat(seed)).ToArray(); //Hash of UserID + Serial Number + Random number = authentication message
            byte[] hash = MD5.Create().ComputeHash(toHash); //generate MD5 

            BigInteger toEncrypt = new BigInteger(Append0(hash)); //Need to add a leading zero to hash so that we don't run into +/- issues
            byte[] encryptedArray = BigInteger.ModPow(toEncrypt, d, n).ToByteArray(); //RSA encrypt the result (message ^ private exponent % modulus)
            byte[] authPayload = new byte[65]; //Need to swap endianness
            authPayload[64] = 3;
            for (int i = 0; i < 16; ++i)
            {
                authPayload[0 + 4 * i] = encryptedArray[3 + 4 * i];
                authPayload[1 + 4 * i] = encryptedArray[2 + 4 * i];
                authPayload[2 + 4 * i] = encryptedArray[1 + 4 * i];
                authPayload[3 + 4 * i] = encryptedArray[0 + 4 * i];
            }

            byte[] authHeader = { 01, 00, 00, 00, 0x0A, 00, 00, 00, 00, 00, 00, 00, 00, 0x44, 00, 00, 00, 00, 00, 00, 00, 00, 00, 00, 0x10 }; //Ediabas wants to see this header -- full meaning can be seen in those comments
            return authHeader.Concat(authPayload).ToArray();
        }

        public byte[] CorrectParameterChecksums(byte[] DataToFlash)
        {
            FixMO3CheckSum(DataToFlash);
            uint dataInitial = Be32(DataToFlash, 0xA0);
            uint crc = GetChecksum(DataToFlash, 0xA8, dataInitial, 0x840000);
            Put32(DataToFlash, 0xA4, crc);
            return DataToFlash;
        }

        public byte[] FixMO3CheckSum(byte[] array)
        {
            /*
            Decided to hardcode the checksum ranges and locations for known program variants. 
            Could theoretically also write a fallback to search for the locations in a full bin if an unknown binary is encountered, but not sure that's really needed. 
            Below should be all of the common variants and then some.
            */
            int location, start, end;
            bool known = FindMO3(array, out location, out start, out end);
            if (!known)
                return array;

            ulong sum = MonitorStart;
            for (int i = start; i < end; i += 4)
                sum = unchecked(sum + Be32(array, i));

            byte[] mo3 = BitConverter.GetBytes((uint)sum).Reverse().ToArray()
                .Concat(BitConverter.GetBytes((uint)(sum >> 32)).Reverse().ToArray()).ToArray();  //low word, then high word
            for (int i = 0; i < mo3.Length; ++i)
                array[location + i] = mo3[i];
            return array;
        }

        public static bool KnownMO3(byte[] cal)
        {
            int location, start, end;
            return FindMO3(cal, out location, out start, out end);
        }

        private static bool FindMO3(byte[] array, out int location, out int start, out int end)
        {
            string binref = System.Text.Encoding.ASCII.GetString(array.Skip(0x10).Take(0xC).ToArray());
            bool known = false;
            location = start = end = 0;

            if (binref.Contains("0049R20")) //MSS70 -- thus far have only seen 820S and 840S in the wild, which appear to have similar (if not identical) layouts
            {
                if (binref.Contains("820S") || binref.Contains("840S")) { location = 0x8EA8; start = 0x8EC0; end = 0x96F0; known = true; }
            }
            if (binref.Contains("0049PP0")) //MSV70
            {
                if (binref.Contains("921S")) { location = 0x8E28; start = 0x8E40; end = 0x966C; known = true; }
                else if (binref.Contains("912S") || binref.Contains("911S")) { location = 0x8E4C; start = 0x8E64; end = 0x9690; known = true; }
                else if (binref.Contains("901S")) { location = 0x8E3C; start = 0x8E54; end = 0x9680; known = true; }
                else if (binref.Contains("823S") || binref.Contains("822S")) { location = 0x8E54; start = 0x8E6C; end = 0x9698; known = true; }
                else if (binref.Contains("810S")) { location = 0x8E38; start = 0x8E50; end = 0x967C; known = true; }
                else if (binref.Contains("740S")) { location = 0x8D54; start = 0x8D6C; end = 0x9598; known = true; }
                else if (binref.Contains("732S") || binref.Contains("731S") || binref.Contains("730S")) { location = 0x8D50; start = 0x8D68; end = 0x9594; known = true; }
                else if (binref.Contains("721S")) { location = 0x8D48; start = 0x8D60; end = 0x958C; known = true; }
                else if (binref.Contains("620S")) { location = 0x88F4; start = 0x890C; end = 0x9150; known = true; }
                else if (binref.Contains("502S")) { location = 0x8EE4; start = 0x8EFC; end = 0x96B0; known = true; }
            }
            return known;
        }

        //Signature check in the boot loader, stock and patched
        static readonly byte[] rsa_check = { 0x81, 0x86, 00, 00, 0x28, 0x0C, 00, 0x20, 0x40, 0x81, 00, 0x0C, 0x38, 0x60, 0xFF, 0xFF };
        static readonly byte[] rsa_patch = { 0x81, 0x86, 00, 00, 0x28, 0x0C, 00, 0x00, 0x41, 0x80, 00, 0x0C, 0x38, 0x60, 0x00, 0x00 };
        public const int CheckLength = 16;
        public const int UsualCheck = 0x130E4;                  //its place in the 921S boot loader

        //Where the check is in a boot loader, or -1
        public static int FindCheck(byte[] boot)
        {
            return Math.Max(SearchBytes(boot, rsa_check), SearchBytes(boot, rsa_patch));
        }

        public static LoaderState Loader(byte[] boot)
        {
            return boot == null ? LoaderState.NotKnown : SearchBytes(boot, rsa_check) >= 0 ? LoaderState.Locked
                : SearchBytes(boot, rsa_patch) >= 0 ? LoaderState.Unlocked : LoaderState.NotKnown;
        }

        public byte[] PrepareProgram(byte[] external, byte[] mpc, bool bypassRSA)
        {
            /*RSA Defeat discussion:
            With current state of technology, it is not feasible to factor the public key itself (RSA 1024). Therefore have to find flaws in the siganture verification

            Employed strategy is similar to other Siemens DMEs of same vintage. Broad Overview:
                Erase tune, copy unmodified boot loader to 0x40000 (location of tune normally)
                Patch RSA check in new bootloader to be flashed (at 0x60000)
                Copy original checksums etc to empty space
                Modify pointers to look at data you copied above, pad to desired length
                Generated hash should match original if done correctly.
                If check passes, DME will erase active bootloader and copy new patched bootloader from 0x60000. 
                Future RSA checks will always result as passed until a stock bootloader is flashed back (i.e with WinKFP)
                Tune will have been erased, so needs to be flashed back after this procedure
            

            Potential issue: Is the empty space we're using truly empty in all MSV70 / MSS70 variants?   

            Other potential strategies for RSA bypass
                If the signature validation only checks the bottom 16 bytes (i.e length of MD5) or some other padding flaw exists, an attack similar to this may be feasible: https://arxiv.org/pdf/1802.00359.pdf
                Alternatively, is there a flaw that would allow us to write the "check passed" bytes directly like on the MSS65, avoiding the need for a boot sector modification altogether?          
            */

            //Note, this routine will always patch the actual RSA check, so programs will not be flashable without performing the RSA bypass procedure first
            //In theory it should not break other methods to patch the RSA check, but difficult to guarantee, so generally recommend starting from a stock binary if you don't have means to recover a brick

            byte[] boot = external.Skip(0x20000).Take(0x1FF80).ToArray();
            byte[] boot_patched = boot;

            int indexOfRSASequence = SearchBytes(boot, rsa_check);
            if (indexOfRSASequence != -1)
                for (int i = 0; i < rsa_patch.Length; ++i)
                    boot_patched[indexOfRSASequence + i] = rsa_patch[i];

            uint bootCS1 = GetChecksum(boot_patched, 0x48, Be32(boot, 0x40), 0x20000);
            Put32(boot_patched, 0x44, bootCS1);
            uint bootCS2 = GetChecksum(boot_patched, 0x18, Be32(boot_patched, 0x10), 0x60000);
            Put32(boot_patched, 0x14, bootCS2);

            uint[] RSA_Pointers =
            {
                5, //Number of segments

                //Segment Start and End Addreses -- originals in comments
                0x00040000, 0x0005FF7F, //00060000 0007FF7F
                0x0017F000, 0x0017F2FF, //00080100 0008023F
                0x00080540, 0x0017EFFF, //00080380 000FFFFF
                0x0017E000, 0x0017EFFF, //00100000 0017FFFF
                0x00400000, 0x0047FFFF, //00400000 0047FFFF

                0x0001FF80, 0x00000300, 0x000FEAC0, 0x00001000, 0x00080000 //Lengths
            };
            byte[] OriginalProgramHeader = external.Skip(0x80100).Take(0x140).Concat(external.Skip(0x80380).Take(0x1C0)).ToArray();

            for (int i = 0; i < boot_patched.Length; ++i)
                external[0x60000 + i] = boot_patched[i];

            if (bypassRSA)
            {
                for (int i = 0; i < RSA_Pointers.Length; ++i)
                    Put32(external, SignedAreas + 4 * i, RSA_Pointers[i]);
                for (int i = 0; i < OriginalProgramHeader.Length; ++i)
                    external[0x17F000 + i] = OriginalProgramHeader[i];
            }

            //The bypass needs an unchanged program, its sum is already right
            ulong sum;
            if (!bypassRSA && ProgramMonitorSum(external, mpc, out sum))
                Put64BE(external, MonitorStore, sum);

            uint programCS = GetChecksumProgram(external, mpc, 0x80108, Be32(external, 0x80100));
            Put32(external, 0x80104, programCS);
            return external;
        }

        const int MonitorStore = 0x80380, MonitorTable = 0x80388, SignedAreas = 0x80500, Signature = 0x80240;
        const ulong MonitorStart = 0x0123456789ABCDEF;

        //Checksum of the safety monitor over the program and MPC code. If it is wrong, the throttle stays closed.
        //The areas are in a table in the program, marked with "Cks2". Returns false if there is none.
        public static bool ProgramMonitorSum(byte[] external, byte[] mpc, out ulong sum)
        {
            sum = MonitorStart;
            uint low = unchecked((uint)MonitorStart), high = (uint)(MonitorStart >> 32);
            if (Be32(external, MonitorTable) != low || Be32(external, MonitorTable + 4) != high || Be32(external, MonitorTable + 0x18) != 0x436B7332)
                return false;
            int areas = external[MonitorTable + 8];
            if (areas < 1 || areas > 4)
                return false;
            for (int n = 0; n < areas; ++n)
            {
                uint start = Be32(external, MonitorTable + 0x1C + 8 * n), end = Be32(external, MonitorTable + 0x20 + 8 * n);   //end is not included
                bool inMpc = start >= 0x400000;
                if (start >= end || ((start | end) & 3) != 0 || (inMpc ? end > 0x480000 : start < 0x80540 || end > 0x180000))
                    return false;
                byte[] data = inMpc ? mpc : external;
                int offset = inMpc ? 0x400000 : 0;
                for (int i = (int)start - offset; i < (int)end - offset; i += 4)
                    sum = unchecked(sum + Be32(data, i));
            }
            return true;
        }

        public static ulong ProgramMonitorStored(byte[] external)
        {
            return ((ulong)Be32(external, MonitorStore) << 32) | Be32(external, MonitorStore + 4);
        }

        //Same signature check the DME does after a program flash
        public static bool SignatureGood(byte[] external, byte[] mpc)
        {
            BigInteger n, e, signature;
            if (!FindSignatureKey(external.Skip(0x20000).Take(FlashImages.BootLength).ToArray(), out n, out e) || !ReadNumber(external, Signature, out signature))
                return false;

            uint areas = Be32(external, SignedAreas);
            if (areas < 1 || areas > 16)
                return false;
            using (MD5 md5 = MD5.Create())
            {
                for (int i = 0; i < areas; ++i)
                {
                    uint start = Be32(external, SignedAreas + 4 + 8 * i), end = Be32(external, SignedAreas + 8 + 8 * i);
                    uint length = Be32(external, SignedAreas + 4 + 8 * (int)areas + 4 * i);
                    bool inMpc = start >= 0x400000;
                    byte[] data = inMpc ? mpc : external;
                    uint offset = inMpc ? 0x400000u : 0;
                    if (end < start || end - offset >= data.Length || length != end - start + 1)
                        return false;
                    md5.TransformBlock(data, (int)(start - offset), (int)length, null, 0);
                }
                md5.TransformFinalBlock(new byte[0], 0, 0);
                return BigInteger.ModPow(signature, e, n) == new BigInteger(Append0(md5.Hash));
            }
        }

        //Same signature check the DME does after a tune flash
        public static bool TuneSignatureGood(byte[] cal, byte[] boot)
        {
            const uint Base = 0x840000;
            const int TuneSignature = 0x100, TuneAreas = 0x240;
            BigInteger n, e, signature;
            if (!FindSignatureKey(boot, out n, out e) || !ReadNumber(cal, TuneSignature, out signature))
                return false;

            uint areas = Be32(cal, TuneAreas);
            if (areas < 1 || areas > 16)
                return false;
            using (MD5 md5 = MD5.Create())
            {
                for (int i = 0; i < areas; ++i)
                {
                    uint start = Be32(cal, TuneAreas + 4 + 8 * i), end = Be32(cal, TuneAreas + 8 + 8 * i);
                    uint length = Be32(cal, TuneAreas + 4 + 8 * (int)areas + 4 * i);
                    if (start < Base || end < start || end - Base >= cal.Length || length != end - start + 1)
                        return false;
                    md5.TransformBlock(cal, (int)(start - Base), (int)length, null, 0);
                }
                md5.TransformFinalBlock(new byte[0], 0, 0);
                return BigInteger.ModPow(signature, e, n) == new BigInteger(Append0(md5.Hash));
            }
        }

        public const int UsualKey = 0x2DF4, KeyLength = 0x90;   //place of the key in the 921S boot loader

        public static bool HasSignatureKey(byte[] boot)
        {
            BigInteger n, e;
            return boot != null && FindSignatureKey(boot, out n, out e);
        }

        //The key is a 32 word number, one spare word and a one word exponent, in the boot loader
        private static bool FindSignatureKey(byte[] boot, out BigInteger n, out BigInteger e)
        {
            n = e = 0;
            for (int at = 0; at + KeyLength <= boot.Length; at += 4)
                if (Be32(boot, at) == 32 && Be32(boot, at + 0x88) == 1 && Be32(boot, at + 0x8C) == 7)
                    return ReadNumber(boot, at, out n) && ReadNumber(boot, at + 0x88, out e) && !n.IsEven;
            return false;
        }

        //Number of words, then the words, lowest first
        private static bool ReadNumber(byte[] data, int at, out BigInteger number)
        {
            number = 0;
            uint words = Be32(data, at);
            if (words < 1 || words > 32)
                return false;
            for (int i = (int)words; i > 0; --i)
                number = (number << 32) + Be32(data, at + 4 * i);
            return true;
        }

        private static byte[] Append0(byte[] array) //Array to BigInt function needs a 0 appended to the result to ensure the value is interpreted as positive
        {
            byte[] appended = new byte[array.Length + 1];
            Array.Copy(array, appended, array.Length);
            return appended;
        }

        private uint GetChecksum(byte[] binary, uint segmentPointer, uint initialValue, uint memSubtract)
        {
            uint segments = Be32(binary, (int)segmentPointer);
            uint crc = initialValue;
            for (int i = 0; i < segments; ++i)
            {
                uint start = Be32(binary, (int)segmentPointer + 4 + 8 * i) - memSubtract;
                uint end = Be32(binary, (int)segmentPointer + 8 + 8 * i) - memSubtract;
                crc = Crc32(binary.Skip((int)start).Take((int)(end - start) + 1).ToArray(), crc);
            }
            return crc;
        }

        private uint GetChecksumProgram(byte[] external, byte[] mpc, uint segmentPointer, uint initialValue)
        {
            uint segments = Be32(external, (int)segmentPointer);
            uint crc = initialValue;
            for (int i = 0; i < segments; ++i)
            {
                uint start = Be32(external, (int)segmentPointer + 4 + 8 * i);
                uint end = Be32(external, (int)segmentPointer + 8 + 8 * i);
                if (start >= 0x400000)
                    crc = Crc32(mpc.Skip((int)(start - 0x400000)).Take((int)(end - start) + 1).ToArray(), crc);
                else
                    crc = Crc32(external.Skip((int)start).Take((int)(end - start) + 1).ToArray(), crc);
            }
            return crc;
        }

        public static uint Be32(byte[] data, int at)
        {
            return ((uint)data[at] << 24) | ((uint)data[at + 1] << 16) | ((uint)data[at + 2] << 8) | data[at + 3];
        }

        private static void Put32(byte[] data, int at, uint value)
        {
            data[at] = (byte)(value >> 24);
            data[at + 1] = (byte)(value >> 16);
            data[at + 2] = (byte)(value >> 8);
            data[at + 3] = (byte)value;
        }

        private static void Put64BE(byte[] data, int at, ulong value)
        {
            Put32(data, at, (uint)(value >> 32));
            Put32(data, at + 4, (uint)value);
        }

        private uint Crc32(byte[] buffer, uint initial)
        {
            uint crc = initial;
            for (int i = 0; i < buffer.Length; ++i)
                crc = ((crc << 8) & 0xFFFFFF00) ^ Table[((crc >> 24) & 0xFF) ^ buffer[i]];
            return crc;
        }

        static int SearchBytes(byte[] haystack, byte[] needle)
        {
            int limit = haystack.Length - needle.Length;
            for (int i = 0; i <= limit; i++)
            {
                int k = 0;
                while (k < needle.Length && needle[k] == haystack[i + k]) ++k;
                if (k == needle.Length) return i;
            }
            return -1;
        }

        //CRC32, polynomial 0x04C11DB7
        static readonly uint[] Table = BuildTable();

        static uint[] BuildTable()
        {
            uint[] t = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint c = i << 24;
                for (int k = 0; k < 8; k++)
                    c = (c & 0x80000000) != 0 ? (c << 1) ^ 0x04C11DB7 : c << 1;
                t[i] = c;
            }
            return t;
        }
    }
}
