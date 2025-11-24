using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices; // ضروري للطباعة الخام

namespace AutoQRPrint
{
    class Program
    {
        static void Main(string[] args)
        {
            string printDirectory = @"C:\Print";
            string logFile = Path.Combine(printDirectory, "debug_log.txt");

            try
            {
                if (!Directory.Exists(printDirectory)) Directory.CreateDirectory(printDirectory);

                // استقبال الملف ومعالجته (نفس المنطق السابق)
                if (args.Length == 0) return;

                string inputArgument = args[0].Trim().Trim('"');
                string[] filePaths = inputArgument.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                string targetFileName = filePaths.Length > 0 ? filePaths[0].Trim() : "";

                string finalPath = Path.IsPathRooted(targetFileName)
                                   ? targetFileName
                                   : Path.Combine("E:\\QRCode-Print", targetFileName);

                if (!File.Exists(finalPath)) return;

                string content = File.ReadAllText(finalPath);
                string number = Regex.Replace(content, "[^0-9]", "");

                if (string.IsNullOrEmpty(number)) return;

                // --- التغيير الجوهري هنا ---
                // بدلاً من توليد صورة، نولد كود ZPL ونرسله للطابعة مباشرة
                string zplCommand = GenerateZPL(number);

                // ضع اسم الطابعة هنا بدقة
                string printerName = "Xprinter XP-490BB";

                RawPrinterHelper.SendStringToPrinter(printerName, zplCommand);

                File.AppendAllText(logFile, $"Success: ZPL sent for number {number}\n");
            }
            catch (Exception ex)
            {
                try { File.AppendAllText(logFile, $"Error: {ex.Message}\n"); } catch { }
            }
        }

        // دالتك بعد تعديل المقاسات لتناسب 60x40mm
        static string GenerateZPL(string number)
        {
            var num = number.Substring(0,number.Length / 2);// لتقصير الرقم إلى النصف إذا كان طويلاً جداً
            return $@"                                      
                    ^XA
                    ^PW400
                    ^LL300
                    ^CF0,30
                    ^FO20,30^FDN#{num}^FS
                    ^FO130,80^BQN,2,8^FDQA,{num}^FS
                    ^XZ";                             // 400 dots width for 60mm, 300 dots length for 40mm

        }
    }

    // =========================================================
    // هذا الكلاس ضروري جداً لإرسال ZPL للطابعة (انسخه كما هو)
    // =========================================================
    public class RawPrinterHelper
    {
        // Structure and API declarations:
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        public class DOCINFOA
        {
            [MarshalAs(UnmanagedType.LPStr)] public string pDocName;
            [MarshalAs(UnmanagedType.LPStr)] public string pOutputFile;
            [MarshalAs(UnmanagedType.LPStr)] public string pDataType;
        }
        [DllImport("winspool.Drv", EntryPoint = "OpenPrinterA", SetLastError = true, CharSet = CharSet.Ansi, ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        public static extern bool OpenPrinter([MarshalAs(UnmanagedType.LPStr)] string szPrinter, out IntPtr hPrinter, IntPtr pd);

        [DllImport("winspool.Drv", EntryPoint = "ClosePrinter", SetLastError = true, ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        public static extern bool ClosePrinter(IntPtr hPrinter);

        [DllImport("winspool.Drv", EntryPoint = "StartDocPrinterA", SetLastError = true, CharSet = CharSet.Ansi, ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        public static extern bool StartDocPrinter(IntPtr hPrinter, Int32 level, [In, MarshalAs(UnmanagedType.LPStruct)] DOCINFOA di);

        [DllImport("winspool.Drv", EntryPoint = "EndDocPrinter", SetLastError = true, ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        public static extern bool EndDocPrinter(IntPtr hPrinter);

        [DllImport("winspool.Drv", EntryPoint = "StartPagePrinter", SetLastError = true, ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        public static extern bool StartPagePrinter(IntPtr hPrinter);

        [DllImport("winspool.Drv", EntryPoint = "EndPagePrinter", SetLastError = true, ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        public static extern bool EndPagePrinter(IntPtr hPrinter);

        [DllImport("winspool.Drv", EntryPoint = "WritePrinter", SetLastError = true, ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        public static extern bool WritePrinter(IntPtr hPrinter, IntPtr pBytes, Int32 dwCount, out Int32 dwWritten);

        public static bool SendStringToPrinter(string szPrinterName, string szString)
        {
            IntPtr pBytes;
            Int32 dwCount;
            dwCount = szString.Length;
            pBytes = Marshal.StringToCoTaskMemAnsi(szString);
            SendBytesToPrinter(szPrinterName, pBytes, dwCount);
            Marshal.FreeCoTaskMem(pBytes);
            return true;
        }

        public static bool SendBytesToPrinter(string szPrinterName, IntPtr pBytes, Int32 dwCount)
        {
            Int32 dwError = 0, dwWritten = 0;
            IntPtr hPrinter = new IntPtr(0);
            DOCINFOA di = new DOCINFOA();
            bool bSuccess = false;

            di.pDocName = "ZPL Command";
            di.pDataType = "RAW";

            if (OpenPrinter(szPrinterName.Normalize(), out hPrinter, IntPtr.Zero))
            {
                if (StartDocPrinter(hPrinter, 1, di))
                {
                    if (StartPagePrinter(hPrinter))
                    {
                        bSuccess = WritePrinter(hPrinter, pBytes, dwCount, out dwWritten);
                        EndPagePrinter(hPrinter);
                    }
                    EndDocPrinter(hPrinter);
                }
                ClosePrinter(hPrinter);
            }
            if (bSuccess == false)
            {
                dwError = Marshal.GetLastWin32Error();
            }
            return bSuccess;
        }
    }
}