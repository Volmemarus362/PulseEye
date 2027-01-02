using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace PulseEye.Services;

/// <summary>
/// Разрешает входящие подключения к веб-панели только для процесса PulseEye и только на выбранный TCP-порт.
/// Без правила брандмауэра Windows (особенно в профиле «Общедоступная сеть») телефон бесконечно ждёт ответа,
/// поэтому правило покрывает все три профиля: Windows по умолчанию помечает домашние Wi-Fi как общедоступные.
/// Чтение правила работает без прав администратора; добавление — одноразовый запрос UAC.
/// </summary>
public static class LanFirewallService
{
    public static string RuleName(int port) => "PulseEye Web Panel TCP " + port;

    private static string NetshPath
    {
        get
        {
            // Never resolve netsh.exe through PATH: the rule is added with elevation.
            string system = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string path = Path.Combine(system, "netsh.exe");
            if (!File.Exists(path)) throw new FileNotFoundException("System netsh.exe is missing", path);
            return path;
        }
    }

    private static string RuleArguments(int port, string? exe = null)
    {
        if (exe == null)
            return $"advfirewall firewall show rule name=\"{RuleName(port)}\" verbose";
        // Only the local subnet: the panel stays unreachable from routed networks. All three profiles
        // (including Public) are covered because Windows marks new home Wi-Fi networks as Public by default
        // and otherwise silently blocks every phone connection.
        return $"advfirewall firewall add rule name=\"{RuleName(port)}\" dir=in action=allow " +
               $"program=\"{exe}\" protocol=TCP localport={port} profile=private,domain,public " +
               "remoteip=localsubnet enable=yes";
    }

    public static bool HasRule(int port)
    {
        try
        {
            string exe = Environment.ProcessPath ?? "";
            if (exe.Length == 0) return false;
            // netsh печатает названия профилей и «localsubnet» на языке системы, поэтому разбирать его
            // вывод нельзя. NetSecurity возвращает те же свойства объекта независимо от локали.
            string script =
                "$ErrorActionPreference='SilentlyContinue';" +
                "$n='" + RuleName(port).Replace("'", "''") + "';" +
                "$out=@(Get-NetFirewallRule -DisplayName $n | ForEach-Object {" +
                "$a=$_ | Get-NetFirewallApplicationFilter;$p=$_ | Get-NetFirewallPortFilter;$f=$_ | Get-NetFirewallAddressFilter;" +
                "[pscustomobject]@{Enabled=[string]$_.Enabled;Direction=[string]$_.Direction;Action=[string]$_.Action;" +
                "Profile=[string]$_.Profile;Program=[string]$a.Program;LocalPort=[string]$p.LocalPort;" +
                "RemoteAddress=@($f.RemoteAddress | ForEach-Object { [string]$_ })}});" +
                "if($out.Count -eq 0){'NONE'}else{$out | ConvertTo-Json -Compress -Depth 3}";
            var psi = new ProcessStartInfo(PowerShellPath)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            };
            foreach (string a in new[] { "-NoProfile", "-NonInteractive", "-Command", script }) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi);
            if (p == null) return false;
            string output = p.StandardOutput.ReadToEnd();
            if (!p.WaitForExit(8000)) { try { p.Kill(); } catch { } return false; }
            if (p.ExitCode != 0) return false;
            output = output.Trim();
            if (output.Length == 0 || output == "NONE") return false;
            using var doc = JsonDocument.Parse(output);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in doc.RootElement.EnumerateArray())
                    if (RuleMatches(el, exe, port)) return true;
                return false;
            }
            return doc.RootElement.ValueKind == JsonValueKind.Object && RuleMatches(doc.RootElement, exe, port);
        }
        catch { return false; }
    }

    private static string PowerShellPath
    {
        get
        {
            string system = Environment.GetFolderPath(Environment.SpecialFolder.System);
            return Path.Combine(system, "WindowsPowerShell", "v1.0", "powershell.exe");
        }
    }

    private static string Text(JsonElement rule, string name)
    {
        if (!rule.TryGetProperty(name, out var v)) return "";
        if (v.ValueKind == JsonValueKind.String) return v.GetString() ?? "";
        if (v.ValueKind == JsonValueKind.True) return "True";
        if (v.ValueKind == JsonValueKind.False) return "False";
        return v.ToString();
    }

    /// <summary>Правило действительно только если оно покрывает все профили сети: Public, Private и Domain.</summary>
    public static bool RuleMatches(JsonElement rule, string exe, int port)
    {
        // Не доверять правилу только по имени: широкая старая правило или правило для другой программы не подходят.
        if (!string.Equals(Text(rule, "Enabled"), "True", StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.Equals(Text(rule, "Direction"), "Inbound", StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.Equals(Text(rule, "Action"), "Allow", StringComparison.OrdinalIgnoreCase)) return false;
        string profile = Text(rule, "Profile");
        if (profile.IndexOf("Public", StringComparison.OrdinalIgnoreCase) < 0) return false;
        if (profile.IndexOf("Private", StringComparison.OrdinalIgnoreCase) < 0) return false;
        if (profile.IndexOf("Domain", StringComparison.OrdinalIgnoreCase) < 0) return false;
        if (!string.Equals(Text(rule, "Program"), exe, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.Equals(Text(rule, "LocalPort"), port.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)) return false;
        if (!rule.TryGetProperty("RemoteAddress", out var remote)) return false;
        if (remote.ValueKind == JsonValueKind.Array)
        {
            bool any = false;
            foreach (var address in remote.EnumerateArray())
            {
                any = true;
                if (!string.Equals(address.GetString() ?? "", "LocalSubnet", StringComparison.OrdinalIgnoreCase)) return false;
            }
            return any;
        }
        return string.Equals(remote.GetString() ?? "", "LocalSubnet", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Создаёт правило (при необходимости показывает UAC). true — правило есть; false — пользователь не разрешил или ошибка.</summary>
    public static bool EnsureRule(int port, string? executable = null)
    {
        if (HasRule(port)) return true;
        string exe = executable ?? Environment.ProcessPath ?? "";
        if (exe.Length == 0) return false;
        try
        {
            var psi = new ProcessStartInfo(NetshPath)
            {
                UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden,
                Arguments = RuleArguments(port, exe),
            };
            using var p = Process.Start(psi);
            if (p == null) return false;
            p.WaitForExit(30000);
            return p.HasExited && p.ExitCode == 0 && HasRule(port);
        }
        catch (Win32Exception) { return false; } // 1223 — UAC отменён пользователем
        catch { return false; }
    }
}
