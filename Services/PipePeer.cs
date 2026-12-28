using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace PulseEye.Services;

/// <summary>
/// Кто на другом конце именованного канала PulseEye: PID процесса, путь его exe, пользователь и признак повышения.
/// Нужно обеим сторонам: клиент проверяет, что помощник — это именно он, а помощник — что команды шлёт тот же
/// PulseEye из того же пользователя сеанса.
/// </summary>
internal static class PipePeer
{
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint TokenQuery = 0x0008;
    private const int TokenUserClass = 1;
    private const int TokenElevationClass = 20;

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder name, ref uint size);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetTokenInformation(IntPtr token, int infoClass, IntPtr buffer, uint length, out uint returnLength);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ConvertSidToStringSid(IntPtr sid, out IntPtr stringSid);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);

    [DllImport("wtsapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTSQueryUserToken(uint sessionId, out IntPtr token);

    /// <summary>PID на клиентском конце канала (для сервера).</summary>
    public static uint GetClientProcessId(NamedPipeServerStream pipe) =>
        GetNamedPipeClientProcessId(pipe.SafePipeHandle, out uint pid) ? pid : 0;

    /// <summary>PID на серверном конце канала (для клиента).</summary>
    public static uint GetServerProcessId(NamedPipeClientStream pipe) =>
        GetNamedPipeServerProcessId(pipe.SafePipeHandle, out uint pid) ? pid : 0;

    /// <summary>Полный путь exe процесса или пустая строка.</summary>
    public static string GetImagePath(uint processId)
    {
        if (processId == 0) return "";
        IntPtr process = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (process == IntPtr.Zero) return "";
        try
        {
            var name = new StringBuilder(1024);
            uint size = (uint)name.Capacity;
            return QueryFullProcessImageName(process, 0, name, ref size) ? name.ToString() : "";
        }
        finally { CloseHandle(process); }
    }

    /// <summary>У процесса повышенные права (администратор)?</summary>
    public static bool IsElevated(uint processId)
    {
        if (!OpenProcessForToken(processId, out IntPtr token)) return false;
        try
        {
            IntPtr buffer = Marshal.AllocHGlobal(4);
            try
            {
                Marshal.WriteInt32(buffer, 0);
                if (!GetTokenInformation(token, TokenElevationClass, buffer, 4, out _)) return false;
                return Marshal.ReadInt32(buffer) != 0;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        finally { CloseHandle(token); }
    }

    /// <summary>SID пользователя процесса или пустая строка.</summary>
    public static string GetUserSid(uint processId)
    {
        if (!OpenProcessForToken(processId, out IntPtr token)) return "";
        try { return UserSidFromToken(token); }
        finally { CloseHandle(token); }
    }

    /// <summary>SID пользователя, вошедшего в интерактивный сеанс (обычно того, кто подтверждал UAC).</summary>
    public static string? GetInteractiveUserSid()
    {
        uint session = (uint)Process.GetCurrentProcess().SessionId;
        // Если помощник работает от SYSTEM, токен пользователя сеанса доступен напрямую.
        if (WTSQueryUserToken(session, out IntPtr token))
        {
            try
            {
                string sid = UserSidFromToken(token);
                if (sid.Length > 0) return sid;
            }
            finally { CloseHandle(token); }
        }
        // Обычный повышенный помощник (администратор) может открыть токен оболочки своего сеанса.
        try
        {
            foreach (var explorer in Process.GetProcessesByName("explorer"))
            {
                using (explorer)
                {
                    if ((uint)explorer.SessionId != session) continue;
                    string sid = GetUserSid((uint)explorer.Id);
                    if (sid.Length > 0) return sid;
                }
            }
        }
        catch { }
        return null;
    }

    /// <summary>SID процесса совпадает с текущим помощником или с пользователем интерактивного сеанса.</summary>
    public static bool IsCurrentUserOrInteractive(uint processId)
    {
        string sid = GetUserSid(processId);
        if (sid.Length == 0) return false;
        try
        {
            var current = WindowsIdentity.GetCurrent().User;
            if (current != null && string.Equals(current.Value, sid, StringComparison.OrdinalIgnoreCase)) return true;
        }
        catch { }
        string? interactive = GetInteractiveUserSid();
        return interactive != null && string.Equals(interactive, sid, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Процесс — PulseEye из того же exe, что и мы. <paramref name="requireElevated"/>: для сервера канала
    /// помощник обязан быть повышенным.
    /// </summary>
    public static bool IsExpectedPulseEyeProcess(uint processId, bool requireElevated)
    {
        string own = Environment.ProcessPath ?? "";
        string image = GetImagePath(processId);
        if (own.Length == 0 || image.Length == 0) return false;
        bool same;
        try
        {
            same = string.Equals(Path.GetFullPath(image), Path.GetFullPath(own), StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
        if (!same) return false;
        if (requireElevated && !IsElevated(processId)) return false;
        return true;
    }

    /// <summary>Сервер на другом конце канала — повышенный PulseEye (кроме отладочного запуска без UAC).</summary>
    public static bool IsExpectedPulseEyeServer(NamedPipeClientStream pipe, bool requireElevated)
    {
        uint pid = GetServerProcessId(pipe);
        return pid != 0 && IsExpectedPulseEyeProcess(pid, requireElevated);
    }

    private static bool OpenProcessForToken(uint processId, out IntPtr token)
    {
        token = IntPtr.Zero;
        if (processId == 0) return false;
        IntPtr process = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (process == IntPtr.Zero) return false;
        try
        {
            if (!OpenProcessToken(process, TokenQuery, out token)) return false;
            return true;
        }
        finally { CloseHandle(process); }
    }

    private static string UserSidFromToken(IntPtr token)
    {
        IntPtr buffer = Marshal.AllocHGlobal(512);
        try
        {
            if (!GetTokenInformation(token, TokenUserClass, buffer, 512, out _)) return "";
            IntPtr sid = Marshal.ReadIntPtr(buffer, 0);
            if (sid == IntPtr.Zero) return "";
            if (!ConvertSidToStringSid(sid, out IntPtr text)) return "";
            try { return Marshal.PtrToStringUni(text) ?? ""; }
            finally { LocalFree(text); }
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }
}
