using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace SpotifyLyrics
{
    /// <summary>Checks the digital signature of a file, as Windows does before running it.</summary>
    internal static class Signature
    {
        /// <summary>True when the signature is valid, trusted, and of this organization.</summary>
        public static bool IsValid(string file, string organization)
        {
            if (!IsTrusted(file)) return false;
            try
            {
                using (var certificate = new X509Certificate2(X509Certificate.CreateFromSignedFile(file)))
                    foreach (var line in certificate.SubjectName.Format(true).Split('\r', '\n'))
                        if (line.Trim() == "O=" + organization) return true;
            }
            catch (CryptographicException) { }
            return false;
        }

        private static bool IsTrusted(string file)
        {
            var info = new FileInfo { Size = (uint)Marshal.SizeOf(typeof(FileInfo)), Path = file };
            var infoPointer = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(FileInfo)));
            Marshal.StructureToPtr(info, infoPointer, false);
            try
            {
                var data = new TrustData
                {
                    Size = (uint)Marshal.SizeOf(typeof(TrustData)),
                    UiChoice = 2, // no windows
                    UnionChoice = 1, // a file
                    File = infoPointer,
                    StateAction = 0,
                };
                var verify = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"); // WINTRUST_ACTION_GENERIC_VERIFY_V2
                return WinVerifyTrust(new IntPtr(-1), ref verify, ref data) == 0;
            }
            finally
            {
                Marshal.DestroyStructure(infoPointer, typeof(FileInfo));
                Marshal.FreeHGlobal(infoPointer);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FileInfo
        {
            public uint Size;
            [MarshalAs(UnmanagedType.LPWStr)] public string Path;
            public IntPtr Handle, KnownSubject;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TrustData
        {
            public uint Size;
            public IntPtr PolicyCallback, SipClient;
            public uint UiChoice, RevocationChecks, UnionChoice;
            public IntPtr File;
            public uint StateAction;
            public IntPtr StateData, UrlReference;
            public uint ProviderFlags, UiContext;
            public IntPtr SignatureSettings;
        }

        [DllImport("wintrust.dll")]
        private static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);
    }
}
