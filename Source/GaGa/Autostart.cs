// GaGa.
// A minimal radio player for the Windows Tray.


using System;
using System.Windows.Forms;

using Microsoft.Win32;


namespace GaGa
{
    /// <summary>
    /// "Start with Windows": a value under the current user's Run key.
    /// Only written when the user turns the option on.
    ///
    /// Windows' own switch (Settings > Apps > Startup, Task Manager > Startup)
    /// doesn't remove that value: it marks it as disabled under StartupApproved.
    /// Both are read, so the checkmark tells what really happens at logon.
    /// </summary>
    internal static class Autostart
    {
        private const String RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const String ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        private const String ValueName = "GaGa";

        private static String Command
        {
            get { return "\"" + Application.ExecutablePath + "\""; }
        }

        /// <summary>
        /// Whether Windows starts GaGa at logon (this exe or another copy,
        /// see OtherCopy).
        /// </summary>
        public static Boolean IsEnabled
        {
            get
            {
                try
                {
                    return RunCommand() != null && !IsDisabledByWindows();
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>
        /// When Windows starts another GaGa.exe than this one (an older copy,
        /// one in the browser's download folder...): its path, otherwise null.
        /// That copy has its own settings file next to it.
        /// </summary>
        public static String OtherCopy
        {
            get
            {
                try
                {
                    String command = RunCommand();
                    if (command == null || String.Equals(command, Command, StringComparison.OrdinalIgnoreCase))
                        return null;

                    return command.Trim('"');
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        private static String RunCommand()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, false))
            {
                String value = (key != null) ? key.GetValue(ValueName) as String : null;
                return String.IsNullOrEmpty(value) ? null : value.Trim();
            }
        }

        /// <summary>
        /// Turned off in Windows' Startup apps list: the first byte
        /// of the StartupApproved value is odd (0x03) when disabled,
        /// even (0x02, 0x06) when enabled. No value means enabled.
        /// </summary>
        private static Boolean IsDisabledByWindows()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(ApprovedKey, false))
            {
                Byte[] state = (key != null) ? key.GetValue(ValueName) as Byte[] : null;
                return state != null && state.Length > 0 && (state[0] & 1) != 0;
            }
        }

        /// <summary>
        /// Turn starting with Windows on or off. Throws on registry errors.
        /// </summary>
        public static void Set(Boolean enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enabled)
                    key.SetValue(ValueName, Command, RegistryValueKind.String);
                else if (key.GetValue(ValueName) != null)
                    key.DeleteValue(ValueName, false);
            }

            // Windows' switch would keep it off after turning it on here
            // (and is stale once the Run value is gone): drop it
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(ApprovedKey, true))
            {
                if (key != null && key.GetValue(ValueName) != null)
                    key.DeleteValue(ValueName, false);
            }
        }
    }
}
