using System.Runtime.InteropServices;
using PolyInstall.Install;

namespace PolyInstall.Uninstall;

internal static class WindowsUninstallPrompt
{
    private const uint MbYesno = 0x00000004;
    private const uint MbIconquestion = 0x00000020;
    private const uint MbDefbutton2 = 0x00000100;
    private const int Idyes = 6;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(nint hWnd, string text, string caption, uint type);

    public static bool Confirm(string displayName)
    {
        var r = MessageBoxW(
            0,
            UninstallConfirmation.Message(displayName),
            UninstallConfirmation.Caption(displayName),
            MbYesno | MbIconquestion | MbDefbutton2);
        return r == Idyes;
    }
}
