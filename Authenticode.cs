using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace SilNet;
internal static class Authenticode
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FileInfo { public uint Size; [MarshalAs(UnmanagedType.LPWStr)] public string Path; public IntPtr Handle, Subject; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct TrustData
    {
        public uint Size; public IntPtr Policy, Sip; public uint Ui, Revocation, Choice; public IntPtr File;
        public uint Action; public IntPtr State, Url; public uint Flags, Context; public IntPtr SignatureSettings;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Signer { public uint Size, TimeLow, TimeHigh, Count; public IntPtr Chain; }
    [StructLayout(LayoutKind.Sequential)] private struct ProviderCertificate { public uint Size; public IntPtr Context; }
    [StructLayout(LayoutKind.Sequential)] private struct CertificateContext { public uint Encoding; public IntPtr Encoded; public uint Length; public IntPtr Info, Store; }
    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);
    [DllImport("wintrust.dll", ExactSpelling = true)] private static extern IntPtr WTHelperProvDataFromStateData(IntPtr state);
    [DllImport("wintrust.dll", ExactSpelling = true)] private static extern IntPtr WTHelperGetProvSignerFromChain(IntPtr data, uint signer, [MarshalAs(UnmanagedType.Bool)] bool counterSigner, uint counter);
    internal static void AssertCloudflare(string path)
    {
        var file = new FileInfo { Size = (uint)Marshal.SizeOf<FileInfo>(), Path = path };
        IntPtr memory = Marshal.AllocHGlobal(Marshal.SizeOf<FileInfo>());
        Marshal.StructureToPtr(file, memory, false);
        var data = new TrustData { Size = (uint)Marshal.SizeOf<TrustData>(), Ui = 2, Choice = 1, File = memory, Action = 1, Flags = 0x80 };
        var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
        try
        {
            if (WinVerifyTrust(new IntPtr(-1), ref action, ref data) != 0) throw new IOException("Cloudflare dosyasının Windows yayıncı imzası doğrulanamadı.");
            IntPtr provider = WTHelperProvDataFromStateData(data.State);
            if (provider == IntPtr.Zero) throw new IOException("Cloudflare imza zinciri bulunamadı.");
            IntPtr signerPointer = WTHelperGetProvSignerFromChain(provider, 0, false, 0);
            if (provider == IntPtr.Zero || signerPointer == IntPtr.Zero) throw new IOException("Cloudflare imza zinciri bulunamadı.");
            var signer = Marshal.PtrToStructure<Signer>(signerPointer);
            if (signer.Count == 0 || signer.Chain == IntPtr.Zero) throw new IOException("Cloudflare imza sertifikası eksik.");
            var contextPointer = Marshal.PtrToStructure<ProviderCertificate>(signer.Chain).Context;
            if (contextPointer == IntPtr.Zero) throw new IOException("Cloudflare sertifikası okunamadı.");
            var context = Marshal.PtrToStructure<CertificateContext>(contextPointer);
            if (context.Length == 0 || context.Length > 65536) throw new IOException("Geçersiz yayıncı sertifikası.");
            byte[] encoded = new byte[context.Length]; Marshal.Copy(context.Encoded, encoded, 0, encoded.Length);
            using var certificate = X509CertificateLoader.LoadCertificate(encoded);
            if (!certificate.GetNameInfo(X509NameType.SimpleName, false).Equals("Cloudflare, Inc.", StringComparison.OrdinalIgnoreCase)) throw new IOException("Beklenen Cloudflare yayıncısı bulunamadı.");
        }
        finally
        {
            data.Action = 2; WinVerifyTrust(new IntPtr(-1), ref action, ref data);
            Marshal.DestroyStructure<FileInfo>(memory); Marshal.FreeHGlobal(memory);
        }
    }
}
