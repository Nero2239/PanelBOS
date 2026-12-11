using Microsoft.Win32;

namespace PhoneBox;

static class StartupRegistration
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "PhoneBox";
    static string Command => $"\"{Environment.ProcessPath ?? throw new IOException("No se encontró el ejecutable de Stream Deck.")}\" --startup";

    public static bool Enabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string existing &&
                string.Equals(existing, Command, StringComparison.OrdinalIgnoreCase);
        }
        set
        {
            if (value)
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunKey);
                key.SetValue(ValueName, Command, RegistryValueKind.String);
            }
            else
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
                key?.DeleteValue(ValueName, throwOnMissingValue: false);
            }
        }
    }

    public static bool IsUnavailable(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or System.Security.SecurityException;
}
