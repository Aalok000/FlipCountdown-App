using Microsoft.Win32;

namespace FlipCountdown.Core;

public static class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "FlipCountdown";

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
        if (enabled)
            key.SetValue(ValueName, $"\"{Application.ExecutablePath}\"", RegistryValueKind.String);
        else
            key.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    public static void EnsureEnabled(bool enabled)
    {
        // The Run entry can be removed by cleanup tools or become stale if the
        // single-file executable is moved. Recreate it from the running path.
        if (enabled && !IsEnabled()) SetEnabled(true);
        else if (!enabled && IsEnabled()) SetEnabled(false);
    }

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string value
            && string.Equals(Unquote(value), Application.ExecutablePath, StringComparison.OrdinalIgnoreCase);
    }

    private static string Unquote(string value)
    {
        value = Environment.ExpandEnvironmentVariables(value.Trim());
        return value.Length >= 2 && value[0] == '"' && value[^1] == '"'
            ? value[1..^1]
            : value;
    }
}
