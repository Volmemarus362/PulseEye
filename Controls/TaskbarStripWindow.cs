using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using PulseEye.Themes;
using Rectangle = System.Drawing.Rectangle;
using DrawingPoint = System.Drawing.Point;
using DrawingSize = System.Drawing.Size;

namespace PulseEye.Controls;

/// <summary>
/// Лёгкая мини-полоска телеметрии прямо на панели задач Windows (аналог TrafficMonitor без инжекта в Explorer):
/// автоматически прижимается слева от области системного трея (TrayNotifyWnd), не перехватывает фокус,
/// показывает выбранные в настройках показатели в одном из стилей (aurora / classic / mono / curve)
/// и открывает Центр управления по клику. Прячется вместе с автоскрытой панелью задач и под полноэкранными окнами.
/// </summary>
public sealed class TaskbarStripWindow : Window
{
    private readonly StripElement _view;
    private readonly DispatcherTimer _dockTimer;
    private IntPtr _hwnd;
    private bool _docking;

    public event Action? Clicked;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string? lpszClass, string? lpszWindow);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(Native.POINT point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, ref ToolbarRect lParam, uint flags, uint timeout, out IntPtr result);

    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(IntPtr hWnd, ref Native.POINT point);

    private const uint GaRoot = 2;
    private const uint TbButtonCount = 0x0400 + 24;
    private const uint TbGetItemRect = 0x0400 + 29;
    private const uint SmtoAbortIfHung = 0x0002;
    private const int MaxTaskbarButtons = 64;
    private const long BandCacheMs = 750;
    private const long UiaRefreshMs = 2000;
    private const long UiaMaxRetryMs = 60000;
    private const int UiaTimeoutMs = 4000;

    private struct ToolbarRect { public int Left, Top, Right, Bottom; }

    private static readonly object BandLock = new();
    private static IntPtr _bandTaskbar;
    private static Rectangle _bandBar;
    private static int _bandRight;
    private static long _bandStamp;
    private static IntPtr _uiaTaskbar;
    private static Rectangle _uiaBar;
    private static int _uiaRight;
    private static long _uiaStartStamp;
    private static int _uiaFailures;
    internal static string AutomationDiagnostics = "";

    public TaskbarStripWindow(AppSettings settings)
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        // До первой привязки к панели задач окно остаётся за пределами экрана.
        Left = Top = -10000;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Width;
        Height = 30;
        Cursor = System.Windows.Input.Cursors.Hand;

        _view = new StripElement(settings);
        Content = _view;

        MouseLeftButtonUp += (_, _) => Clicked?.Invoke();
        SourceInitialized += OnSourceInitialized;
        _dockTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _dockTimer.Tick += (_, _) => RepositionOnTaskbar();
        Loaded += (_, _) => { RepositionOnTaskbar(); _dockTimer.Start(); };
        // Длинный текст растит окно вправо, на значки трея, поэтому сдвигаем его сразу, не дожидаясь таймера.
        SizeChanged += (_, _) => { if (_dockTimer.IsEnabled) RepositionOnTaskbar(); };
        Closed += (_, _) => _dockTimer.Stop();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Dispatcher.BeginInvoke(new Action(() => { if (_dockTimer.IsEnabled) RepositionOnTaskbar(); }));
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        long ex = Native.GetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE).ToInt64();
        Native.SetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE, new IntPtr(ex | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE));
        HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Native.WM_MOUSEACTIVATE) { handled = true; return new IntPtr(Native.MA_NOACTIVATE); }
        return IntPtr.Zero;
    }

    public void UpdateSnapshot(SensorSnapshot s) => _view.SetSnapshot(s);

    /// <summary>Настройки стиля и набора показателей поменялись — перерисовать и заново прижаться к трею.</summary>
    public void ApplySettings()
    {
        _view.InvalidateMeasure();
        _view.InvalidateVisual();
        if (_dockTimer.IsEnabled) RepositionOnTaskbar();
    }

    private sealed class StripElement : FrameworkElement
    {
        private readonly AppSettings _settings;
        private SensorSnapshot _snapshot = new();
        private double _h = 30;

        public StripElement(AppSettings settings) => _settings = settings;

        public double H
        {
            get => _h;
            set { if (Math.Abs(_h - value) > 0.01) { _h = value; InvalidateMeasure(); InvalidateVisual(); } }
        }

        public void SetSnapshot(SensorSnapshot s)
        {
            _snapshot = s;
            InvalidateMeasure();
            InvalidateVisual();
        }

        public double Budget { get; set; } = double.PositiveInfinity;
        private double Ppd => VisualTreeHelper.GetDpi(this).PixelsPerDip;

        protected override Size MeasureOverride(Size availableSize)
        {
            double w;
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
                w = TaskbarStripView.Render(new Painter(dc, Ppd), _h, _snapshot, _settings, Budget);
            return new Size(Math.Ceiling(w), _h);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double h = ActualHeight > 0.5 ? ActualHeight : _h;
            TaskbarStripView.Render(new Painter(dc, Ppd), h, _snapshot, _settings, Budget);
        }
    }

    /// <summary>
    /// Место полоски в физических пикселях или null, если панель задач скрыта. На горизонтальной панели —
    /// слева от трея, у вертикальной — рядом с ней, у нижнего края: внутрь узкой колонки полоска не помещается.
    /// </summary>
    internal static Rectangle? Place(Rectangle bar, Rectangle tray, IEnumerable<Rectangle> monitors, double scale, DrawingSize strip, int appRight = 0)
    {
        var touched = monitors.Where(m => m.IntersectsWith(bar)).ToList();
        // Видимая панель целиком лежит на одном мониторе; автоскрытая заходит на соседний или за край экрана.
        if (touched.Count != 1) return null;
        var monitor = touched[0];
        var shown = Rectangle.Intersect(bar, monitor);
        bool vertical = bar.Height > bar.Width;
        int thickness = vertical ? bar.Width : bar.Height;
        if (thickness < 16 || (vertical ? shown.Width : shown.Height) < thickness * 3 / 4) return null;

        int pad = (int)Math.Round(10 * scale);
        int x, y;
        if (vertical)
        {
            bool atLeft = bar.Left - monitor.Left < monitor.Right - bar.Right;
            x = atLeft ? bar.Right + pad : bar.Left - strip.Width - pad;
            y = bar.Bottom - strip.Height - pad;
        }
        else
        {
            int edge = tray.Width > 0 && tray.Left > bar.Left ? tray.Left : bar.Right;
            int minLeft = bar.Left + pad;
            // Кнопки запущенных приложений в Win11 живут в центре панели, и трогать их нельзя:
            // если полоска шире свободного коридора, она прижимается к правому краю приложений,
            // а не заезжает на них.
            // Place — чистая геометрия по переданной границе; отсутствие границы (appRight = 0) и запрет
            // ставить полоску при неизвестной границе проверяет PlaceOnBar, которым пользуется Dock.
            if (appRight != 0 && appRight > bar.Left && appRight < edge) minLeft = Math.Max(minLeft, appRight + pad);
            if (strip.Width <= 0 || appRight != 0 && appRight > bar.Left && (appRight >= edge || strip.Width > edge - minLeft)) return null;
            x = Math.Max(minLeft, edge - strip.Width - pad);
            y = bar.Top + (bar.Height - strip.Height) / 2;
        }
        x = Math.Max(monitor.Left, Math.Min(x, monitor.Right - strip.Width));
        y = Math.Max(monitor.Top, Math.Min(y, monitor.Bottom - strip.Height));
        return new Rectangle(x, y, strip.Width, strip.Height);
    }

    /// <summary>
    /// Размещение полоски для реальной панели: на горизонтальной панели без известной правой границы кнопок
    /// приложений (AppBandRight вернул 0 — левое выравнивание, Explorer не ответил, неизвестная оболочка)
    /// полоску не показываем, иначе она заезжает на значки приложений и область уведомлений.
    /// </summary>
    internal static Rectangle? PlaceOnBar(Rectangle bar, Rectangle tray, IEnumerable<Rectangle> monitors, double scale, DrawingSize strip, int appRight = 0)
    {
        if (bar.Height <= bar.Width && appRight <= bar.Left) return null;
        return Place(bar, tray, monitors, scale, strip, appRight);
    }

    /// <summary>
    /// Правый край группы кнопок запущенных приложений в физических пикселях (0 — неизвестен).
    /// В Win11 центральная группа (Start + приложения) симметрична относительно центра панели,
    /// поэтому правый край = 2·центр − левый край скрытого окна Start. Для левой панели
    /// (Windows 10, выравнивание влево) и когда эвристика не сработала, измеряем кнопки напрямую:
    /// панель инструментов списка задач (Win10) или элементы TaskListButtonAutomationPeer (Win11,
    /// через отдельный процесс Windows PowerShell 5.1 — встроенный UIA-клиент .NET 10 XAML-дерево панели не видит).
    /// Если измерить не удалось, возвращаем 0 — Dock не показывает полоску, пока граница неизвестна.
    /// </summary>
    internal static int AppBandRight(IntPtr taskbar, Rectangle bar)
    {
        if (bar.Height > bar.Width) return 0;
        int right = CenteredBandRight(taskbar, bar);
        if (right != 0) return right;
        long now = Environment.TickCount64;
        lock (BandLock)
        {
            if (_bandTaskbar == taskbar && _bandBar == bar && now - _bandStamp < BandCacheMs) return _bandRight;
        }
        int? toolbar = ToolbarBandRight(taskbar, bar);
        if (toolbar.HasValue)
        {
            lock (BandLock)
            {
                _bandTaskbar = taskbar;
                _bandBar = bar;
                _bandRight = toolbar.Value;
                _bandStamp = now;
            }
            return toolbar.Value;
        }
        return UiaBandRight(taskbar, bar, now);
    }

    /// <summary>Диагностика для внешних проб: что измеряется на текущей панели задач.</summary>
    internal static string MeasureSummary()
    {
        IntPtr taskbar = FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero || !TryGetBounds(taskbar, out var bar)) return "taskbar=missing";
        int centered = CenteredBandRight(taskbar, bar);
        int? toolbar = ToolbarBandRight(taskbar, bar);
        int uia = MeasureUiaBand(taskbar, bar);
        return $"taskbar={bar.Left},{bar.Top},{bar.Right},{bar.Bottom} appRight={AppBandRight(taskbar, bar)} centered={centered} toolbar={toolbar?.ToString() ?? "-"} uia={uia} ({AutomationDiagnostics})";
    }

    private static int CenteredBandRight(IntPtr taskbar, Rectangle bar)
    {
        IntPtr start = FindWindowEx(taskbar, IntPtr.Zero, "Start", null);
        if (start == IntPtr.Zero || !TryGetBounds(start, out var s) || s.Width <= 0) return 0;
        int center = bar.Left + bar.Width / 2;
        if (s.Left <= bar.Left + bar.Width / 4 || s.Left >= bar.Left + bar.Width * 3 / 4) return 0;
        int mirrored = center * 2 - s.Left;
        return mirrored > bar.Left && mirrored < bar.Right ? mirrored : 0;
    }

    /// <summary>
    /// Прямое измерение кнопок на панели задач через MSTaskListWClass (Win10 и оболочки с классическим списком задач):
    /// правый край последней кнопки в экранных координатах. Пустой список или нулевые прямоугольники — неизвестно.
    /// </summary>
    private static int? ToolbarBandRight(IntPtr taskbar, Rectangle bar)
    {
        try
        {
            IntPtr list = FindTaskList(taskbar);
            if (list == IntPtr.Zero) return null;
            if (SendMessageTimeout(list, TbButtonCount, IntPtr.Zero, IntPtr.Zero, SmtoAbortIfHung, 150, out IntPtr count) == IntPtr.Zero) return null;
            int total = count.ToInt32();
            if (total <= 0 || total > MaxTaskbarButtons) return null;
            var origin = new Native.POINT();
            if (!ClientToScreen(list, ref origin)) return null;
            int best = 0;
            for (int i = 0; i < total; i++)
            {
                var rect = new ToolbarRect();
                if (SendMessageTimeout(list, TbGetItemRect, (IntPtr)i, ref rect, SmtoAbortIfHung, 150, out _) == IntPtr.Zero) return null;
                if (rect.Right <= rect.Left || rect.Bottom <= rect.Top) continue;
                int rightEdge = origin.X + rect.Right;
                if (rightEdge > bar.Left && rightEdge <= bar.Right && rightEdge > best) best = rightEdge;
            }
            return best > bar.Left ? best : null;
        }
        catch { return null; }
    }

    private static IntPtr FindTaskList(IntPtr taskbar)
    {
        IntPtr list = FindWindowEx(taskbar, IntPtr.Zero, "MSTaskListWClass", null);
        if (list != IntPtr.Zero) return list;
        IntPtr switcher = FindWindowEx(taskbar, IntPtr.Zero, "MSTaskSwWClass", null);
        if (switcher == IntPtr.Zero)
        {
            IntPtr rebar = FindWindowEx(taskbar, IntPtr.Zero, "ReBarWindow32", null);
            if (rebar == IntPtr.Zero) return IntPtr.Zero;
            switcher = FindWindowEx(rebar, IntPtr.Zero, "MSTaskSwWClass", null);
        }
        return switcher == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(switcher, IntPtr.Zero, "MSTaskListWClass", null);
    }

    /// <summary>
    /// Кэшированный асинхронный замер кнопок приложений Win11 через UI Automation. Панель задач Win11 —
    /// XAML-остров: классического MSTaskListWClass нет, а UIA-клиент .NET (UIA2) видит только HWND.
    /// Поэтому раз в UiaRefreshMs запускается фоновый замер отдельным процессом Windows PowerShell 5.1
    /// (он обращается к UIAutomationCore и получает TaskListButtonAutomationPeer). Замер видит XAML-дерево,
    /// только пока наш процесс не ниже Проводника по целостности (UIPI режет запросы из Low IL).
    /// Пока идёт первый замер или после смены геометрии панели, граница неизвестна (0) — полоска скрыта;
    /// при обновлении кэша используется прошлый результат, чтобы не мигать. После неудачи следующие
    /// попытки идут реже (до UiaMaxRetryMs), чтобы не запускать процессы впустую.
    /// </summary>
    private static int UiaBandRight(IntPtr taskbar, Rectangle bar, long now)
    {
        int stale;
        lock (BandLock)
        {
            if (_uiaTaskbar != taskbar || _uiaBar != bar)
            {
                _uiaTaskbar = taskbar;
                _uiaBar = bar;
                _uiaRight = 0;
                _uiaStartStamp = 0;
                _uiaFailures = 0;
            }
            stale = _uiaRight;
            long interval = (long)UiaRefreshMs << Math.Min(_uiaFailures, 6);
            if (interval > UiaMaxRetryMs) interval = UiaMaxRetryMs;
            if (now - _uiaStartStamp < interval) return stale;
            _uiaStartStamp = now;
        }
        Task.Run(() =>
        {
            int value = MeasureUiaBand(taskbar, bar);
            lock (BandLock)
            {
                if (_uiaTaskbar == taskbar && _uiaBar == bar)
                {
                    _uiaRight = value;
                    _uiaFailures = value > 0 ? 0 : Math.Min(_uiaFailures + 1, 6);
                    _uiaStartStamp = Environment.TickCount64;
                }
            }
        });
        return stale;
    }

    /// <summary>Синхронный замер правого края кнопок приложений Win11 (вызывается из фонового потока и из MeasureSummary).</summary>
    private static int MeasureUiaBand(IntPtr taskbar, Rectangle bar)
    {
        try
        {
            string ps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");
            if (!File.Exists(ps)) { AutomationDiagnostics = "ps=missing"; return 0; }
            string script =
                "$ErrorActionPreference='Stop';" +
                "Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes;" +
                "$tb=[System.Windows.Automation.AutomationElement]::FromHandle([IntPtr]" + taskbar.ToInt64().ToString(CultureInfo.InvariantCulture) + ");" +
                "if ($null -eq $tb) { Write-Output 'null'; exit 0 };" +
                "$cond=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'Taskbar.TaskListButtonAutomationPeer');" +
                "$all=$tb.FindAll([System.Windows.Automation.TreeScope]::Descendants,$cond);" +
                "$max=0;" +
                "foreach($e in $all){$r=$e.Current.BoundingRectangle;if($r.Right -gt $max){$max=$r.Right}};" +
                "Write-Output ('count=' + $all.Count + ' right=' + [int][Math]::Ceiling($max))";
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            var info = new ProcessStartInfo(ps)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (string arg in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand", encoded }) info.ArgumentList.Add(arg);
            long started = Environment.TickCount64;
            using Process? process = Process.Start(info);
            if (process == null) { AutomationDiagnostics = "ps=null"; return 0; }
            Task<string> output = process.StandardOutput.ReadToEndAsync();
            Task<string> errors = process.StandardError.ReadToEndAsync();
            if (!output.Wait(UiaTimeoutMs))
            {
                try { process.Kill(true); } catch { }
                AutomationDiagnostics = "ps=timeout";
                return 0;
            }
            if (!process.WaitForExit(UiaTimeoutMs))
            {
                try { process.Kill(true); } catch { }
                AutomationDiagnostics = "ps=exit-timeout";
                return 0;
            }
            string text = output.GetAwaiter().GetResult().Trim();
            long ms = Environment.TickCount64 - started;
            int right = 0;
            if (text.StartsWith("count=", StringComparison.Ordinal))
            {
                int space = text.IndexOf(" right=", StringComparison.Ordinal);
                if (space > 0) int.TryParse(text.Substring(space + 7), NumberStyles.Integer, CultureInfo.InvariantCulture, out right);
            }
            if (right <= bar.Left || right > bar.Right)
            {
                string err = errors.IsCompletedSuccessfully ? errors.Result.Trim() : "stderr-pending";
                AutomationDiagnostics = $"ps='{text.Replace('\r', ' ').Replace('\n', ' ')}' ({ms} ms, exit={process.ExitCode}, hwnd={taskbar}, err='{err.Replace('\r', ' ').Replace('\n', ' ')}')";
                return 0;
            }
            AutomationDiagnostics = $"ps={right} ({ms} ms, exit={process.ExitCode})";
            return right;
        }
        catch (Exception ex) { AutomationDiagnostics = "ps-ex: " + ex.GetType().Name + ": " + ex.Message; return 0; }
    }

    /// <summary>Точка самой панели рядом с полоской: по ней видно, не закрыта ли панель другим окном.</summary>
    internal static DrawingPoint BarProbe(Rectangle bar, Rectangle strip) => bar.Height > bar.Width
        ? new DrawingPoint(bar.Left + bar.Width / 2, strip.Top + strip.Height / 2)
        : new DrawingPoint(Math.Max(bar.Left, strip.Left - 4), bar.Top + bar.Height / 2);

    public void RepositionOnTaskbar()
    {
        if (_hwnd == IntPtr.Zero || _docking) return;
        _docking = true;
        try { Dock(); }
        catch { }
        finally { _docking = false; }
    }

    private void Dock()
    {
        // Дескриптор ищем каждый раз: после перезапуска Проводника у панели задач новое окно.
        IntPtr taskbar = FindWindow("Shell_TrayWnd", null);
        Rectangle? place = null;
        if (taskbar != IntPtr.Zero && TryGetBounds(taskbar, out var bar))
        {
            var tray = Rectangle.Empty;
            IntPtr trayWindow = FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
            if (trayWindow != IntPtr.Zero && TryGetBounds(trayWindow, out var trayBounds)) tray = trayBounds;

            double scale = VisualTreeHelper.GetDpi(this).DpiScaleY;
            int maxHeight = bar.Height > bar.Width ? 32 : (int)Math.Clamp(Math.Round(bar.Height / scale - 8), 24, 36);
            int minHeight = bar.Height > bar.Width ? 32 : 24;
            int appRight = bar.Height > bar.Width ? 0 : AppBandRight(taskbar, bar);
            int pad = (int)Math.Round(10 * scale);
            int edge = tray.Width > 0 && tray.Left > bar.Left ? tray.Left : bar.Right;
            int freeLeft = appRight != 0 && appRight > bar.Left ? appRight + pad : bar.Left + pad;
            int free = edge - pad - freeLeft;
            double height = maxHeight;
            DrawingSize size = default;
            // Ширина Classic растёт с высотой полоски. Если все показатели не помещаются
            // в коридор между приложениями и треем, аккуратно уменьшаем высоту до 24 DIP,
            // чтобы не потерять ни один показатель и ничего не перекрыть.
            for (int h = maxHeight; h >= minHeight; h--)
            {
                height = h;
                if (Math.Abs(Height - height) > 0.5) Height = height;
                _view.H = height;
                _view.Budget = h == minHeight && bar.Height <= bar.Width ? Math.Floor(free / scale) : double.PositiveInfinity;
                _view.InvalidateMeasure();
                _view.InvalidateVisual();
                _view.Measure(new Size(double.PositiveInfinity, height));
                if (IsVisible) UpdateLayout();
                size = new DrawingSize((int)Math.Ceiling(_view.DesiredSize.Width * scale), (int)Math.Round(height * scale));
                if (size.Width <= free || h == minHeight) break;
            }
            var monitors = System.Windows.Forms.Screen.AllScreens.Select(m => m.Bounds).ToList();
            if (bar.Height > bar.Width || (size.Width > 0 && size.Width <= free))
                place = PlaceOnBar(bar, tray, monitors, scale, size, appRight);
            if (place is { } spot && CoveredByFullScreen(taskbar, BarProbe(bar, spot), monitors)) place = null;
        }
        if (place is not { } target)
        {
            if (IsVisible) Hide();
            return;
        }

        bool appearing = !IsVisible;
        // Поверх панели поднимаемся, только если она закрыла полоску: иначе полоска вставала бы и над меню, и над подсказками.
        bool raise = appearing || RootAt(new DrawingPoint(target.Left + target.Width / 2, target.Top + target.Height / 2)) == taskbar;
        if (raise || !TryGetBounds(_hwnd, out var current) || current.Location != target.Location)
            Native.SetWindowPos(_hwnd, new IntPtr(Native.HWND_TOPMOST), target.Left, target.Top, 0, 0,
                Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | (raise ? 0 : Native.SWP_NOZORDER));
        // Именно Show() WPF: показанное в обход него окно остаётся пустым.
        if (appearing) Show();
    }

    private bool CoveredByFullScreen(IntPtr taskbar, DrawingPoint probe, List<Rectangle> monitors)
    {
        IntPtr top = RootAt(probe);
        return top != IntPtr.Zero && top != taskbar && top != _hwnd && TryGetBounds(top, out var cover)
            && monitors.Any(m => m.Contains(probe) && cover.Contains(m));
    }

    private static IntPtr RootAt(DrawingPoint p)
    {
        IntPtr hit = WindowFromPoint(new Native.POINT { X = p.X, Y = p.Y });
        return hit == IntPtr.Zero ? hit : GetAncestor(hit, GaRoot);
    }

    private static bool TryGetBounds(IntPtr window, out Rectangle bounds)
    {
        bool ok = Native.GetWindowRect(window, out var r);
        bounds = ok ? Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom) : Rectangle.Empty;
        return ok;
    }
}
