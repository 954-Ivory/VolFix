using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Windows.Win32;
using Windows.Win32.Storage.FileSystem;
using Windows.Win32.System.Com.StructuredStorage;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.Shell.PropertiesSystem;

namespace VolFix.Storage;

// The media flyout looks up a desktop app by the AppUserModelID of its Start shortcut.
internal static class ShellIdentity
{
    internal const string Id = "VolFix.Desktop";

    public static void Initialize()
    {
        string? exe = Environment.ProcessPath;
        if (exe == null || !Path.GetFileName(exe).Equals("VolFix.exe", StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            string folder = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            if (string.IsNullOrWhiteSpace(folder)) return;
            Directory.CreateDirectory(folder);
            string shortcut = Path.Combine(folder, "VolFix.lnk");
            EnsureShortcut(shortcut, exe);
            PInvoke.SetCurrentProcessExplicitAppUserModelID(Id).ThrowOnFailure();
        }
        catch (Exception ex)
        {
            // Failure to publish branding must not interrupt audio.
            LocalData.Log("Media app identity unavailable · " + ex.Message);
        }
    }

    private static void EnsureShortcut(string shortcut, string exe)
    {
        var link = (IShellLinkW)new ShellLink();
        try
        {
            var file = (IPersistFile)link;
            var properties = (IPropertyStore)link;
            bool exists = File.Exists(shortcut);
            if (exists)
            {
                file.Load(shortcut, 0);
                properties.GetValue(PInvoke.PKEY_AppUserModel_ID, out var existing);
                try
                {
                    if (existing.vt != VARENUM.VT_LPWSTR || existing.pwszVal.ToString() != Id)
                        throw new IOException("An unrelated Start menu shortcut already uses this name.");
                }
                finally { PInvoke.PropVariantClear(ref existing); }

                var target = new char[32768];
                WIN32_FIND_DATAW data = default;
                link.GetPath(target, ref data, (uint)SLGP_FLAGS.SLGP_RAWPATH).ThrowOnFailure();
                if (exe.AsSpan().Equals(target.AsSpan().TrimEnd('\0'), StringComparison.OrdinalIgnoreCase)) return;
            }

            link.SetPath(exe);
            link.SetWorkingDirectory(Path.GetDirectoryName(exe)!);
            link.SetDescription("VolFix");
            link.SetIconLocation(exe, 0);
            if (!exists) SetAppId(properties);
            file.Save(shortcut, true);
            NotifyShortcutChanged(shortcut, exists);
            LocalData.Log("Registered VolFix Start menu shortcut");
        }
        finally { Marshal.FinalReleaseComObject(link); }
    }

    private static unsafe void SetAppId(IPropertyStore properties)
    {
        // SetValue copies the string before the pinned buffer is released.
        fixed (char* id = Id)
        {
            PROPVARIANT value = default;
            value.vt = VARENUM.VT_LPWSTR;
            value.pwszVal = id;
            properties.SetValue(PInvoke.PKEY_AppUserModel_ID, value);
        }
        properties.Commit();
    }

    private static unsafe void NotifyShortcutChanged(string shortcut, bool exists)
    {
        var change = exists ? SHCNE_ID.SHCNE_UPDATEITEM : SHCNE_ID.SHCNE_CREATE;
        fixed (char* path = shortcut)
            PInvoke.SHChangeNotify(change, SHCNF_FLAGS.SHCNF_PATHW, path, null);
    }
}
