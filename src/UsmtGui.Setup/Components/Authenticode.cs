using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace UsmtGui.Setup.Components;

/// <summary>Confere se um executável baixado tem assinatura digital válida da Microsoft antes de rodar ou copiar.</summary>
public static class Authenticode
{
    public static bool IsMicrosoftSigned(string path, out string detail)
    {
        var result = Verify(path);
        if (result != 0)
        {
            detail = $"assinatura digital inválida ou ausente (0x{result:X8})";
            return false;
        }

        try
        {
            using var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
            var org = cert.GetNameInfo(X509NameType.SimpleName, false);
            if (cert.Subject.IndexOf("O=Microsoft Corporation", StringComparison.OrdinalIgnoreCase) < 0)
            {
                detail = $"assinado por \"{org}\", não pela Microsoft";
                return false;
            }

            detail = $"assinado por {org}";
            return true;
        }
        catch (Exception ex)
        {
            detail = ex.Message;
            return false;
        }
    }

    private static readonly Guid GenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    private static int Verify(string path)
    {
        var fileInfo = new WinTrustFileInfo
        {
            cbStruct = (uint)Marshal.SizeOf(typeof(WinTrustFileInfo)),
            pcwszFilePath = path,
        };

        var filePtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WinTrustFileInfo)));
        var dataPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WinTrustData)));
        try
        {
            Marshal.StructureToPtr(fileInfo, filePtr, false);
            var data = new WinTrustData
            {
                cbStruct = (uint)Marshal.SizeOf(typeof(WinTrustData)),
                dwUIChoice = 2,              // WTD_UI_NONE
                fdwRevocationChecks = 0,     // WTD_REVOKE_NONE
                dwUnionChoice = 1,           // WTD_CHOICE_FILE
                pFile = filePtr,
                dwProvFlags = 0x00000080,    // WTD_REVOCATION_CHECK_NONE (funciona offline)
            };
            Marshal.StructureToPtr(data, dataPtr, false);
            return WinVerifyTrust(IntPtr.Zero, GenericVerifyV2, dataPtr);
        }
        finally
        {
            Marshal.DestroyStructure(filePtr, typeof(WinTrustFileInfo));
            Marshal.FreeHGlobal(filePtr);
            Marshal.FreeHGlobal(dataPtr);
        }
    }

    [DllImport("wintrust.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid pgActionId, IntPtr pWvtData);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WinTrustFileInfo
    {
        public uint cbStruct;
        [MarshalAs(UnmanagedType.LPWStr)] public string pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinTrustData
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }
}
