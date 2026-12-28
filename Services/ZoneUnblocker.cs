using System.IO;
using System.Runtime.InteropServices;

namespace PulseEye.Services;

/// <summary>
/// Снимает метку «скачано из Интернета» (Zone.Identifier) только с собственных двоичных файлов
/// PulseEye в корне установленной копии. Windows показывает предупреждение безопасности при
/// каждом запуске помеченного exe; после первого подтверждения PulseEye очищает метку у себя,
/// но не трогает чужие файлы, подпапки и вложенные компоненты.
/// </summary>
public static class ZoneUnblocker
{
    private const string ZoneStream = ":Zone.Identifier";

    // Собственные двоичные файлы приложения (без рекурсии по подпапкам).
    private static readonly string[] OwnBinaries = { "PulseEye.exe", "PulseEye.dll" };

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteFileW(string lpFileName);

    public static int TryClearOwnDirectory()
    {
        try
        {
            string root = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return TryClearOwnFiles(root, OwnBinaries);
        }
        catch { return 0; }
    }

    /// <summary>Снимает метку только с перечисленных файлов в указанном каталоге (для тестов).</summary>
    internal static int TryClearOwnFiles(string root, IEnumerable<string> fileNames)
    {
        int removed = 0;
        try
        {
            if (!Directory.Exists(root)) return 0;
            foreach (string name in fileNames)
            {
                if (string.IsNullOrWhiteSpace(name) || name.Contains('/') || name.Contains('\\') || name.Contains("..")) continue;
                string path = Path.Combine(root, name);
                try
                {
                    if (!File.Exists(path)) continue;
                    if (!DeleteFileW(path + ZoneStream)) continue;
                    removed++;
                }
                catch { }
            }
        }
        catch { }
        return removed;
    }
}
