using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using PulseEye;
using PulseEye.Controls;
using PulseEye.Services;

/// <summary>WPF-проверки состояний UI из UI/UX-ревью 4.0.4: пустые отчёты, sticky-кнопка Auto, график, веб-карточка, фокус, tooltip, «Быстрые».</summary>
internal static class UiReview405Tests
{
    public static void Run()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { Check(); }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if (!thread.Join(TimeSpan.FromMinutes(2))) { T.Check(false, "ui-review: window did not finish in 2 minutes"); return; }
        if (error != null) T.Check(false, "ui-review: " + error);
    }

    private static void Check()
    {
        string data = Directory.CreateTempSubdirectory("pulseeye-review405-").FullName;
        try
        {
            Loc.SetLanguage("ru");
            var cfg = new AppSettings { WebPanelEnabled = false, WebPanelLanAccess = true, GameProfilesEnabled = true, PingEnabled = true };
            cfg.Normalize();
            using var monitor = new MonitorService();
            var snapshot = Snapshot();
            SetLatest(monitor, snapshot);
            var sessions = new SessionAnalyzer(10, TimeSpan.FromSeconds(3), data);
            var alerts = new AlertService();
            alerts.Evaluate(snapshot, cfg);
            using var web = new WebPanelServer();
            var window = new ControlCenterWindow(monitor, new HistoryJournal(), sessions, cfg, () => Loc.SetLanguage(cfg.Language), () => { },
                null, null, alerts, web, new GameProfileService()) { Width = 920, Height = 620 };
            var select = typeof(ControlCenterWindow).GetMethod("SelectPage", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var root = (FrameworkElement)window.Content;

            void Show(int tab, double w = 920, double h = 620)
            {
                select.Invoke(window, new object[] { tab });
                Pump();
                root.Measure(new Size(w, h));
                root.Arrange(new Rect(0, 0, w, h));
                root.UpdateLayout();
                Pump();
            }

            // Находка 8: при 0 отчётов команды без цели недоступны, сравнение скрыто, есть единая подсказка.
            Show(3);
            var texts = VisibleTexts(root).ToList();
            T.Check(texts.Any(t => t.Contains("Запустите игру с помощником датчиков. Первая сессия появится здесь.")),
                "ui-review: empty reports show the single first-session hint");
            T.Check(!texts.Any(t => t.Contains("Сравнение A")), "ui-review: comparison card is hidden with zero reports");
            var endButton = FindVisibleButton(root, "Завершить текущую сессию");
            T.Check(endButton != null && !endButton.IsEnabled, "ui-review: finish-session is disabled without an active session");
            var clearButton = FindVisibleButton(root, "Очистить историю");
            T.Check(clearButton != null && !clearButton.IsEnabled, "ui-review: clear-history is disabled with zero reports");

            // Карточка обновлений на вкладке «Быстрые»: кнопка установки остаётся на месте, даже когда ставить нечего, — просто недоступна.
            Show(7, 1100, 760);
            var installButton = FindVisibleButton(root, "Установить обновление");
            T.Check(installButton != null && !installButton.IsEnabled, "ui-review: update install button stays visible but disabled when there is no checked update");

            // Находка 3: «Вернуть авто» закреплена вне прокрутки и видна при 920×620.
            Show(4);
            var returnButton = FindVisibleButton(root, "Вернуть авто");
            T.Check(returnButton != null, "ui-review: Auto button exists on the fans page");
            if (returnButton != null)
            {
                bool inScroll = HasAncestor<ScrollViewer>(returnButton, root);
                T.Check(!inScroll, "ui-review: Auto button is sticky, outside the scroll viewer");
                var p = returnButton.TransformToAncestor(root).Transform(new Point(0, 0));
                T.Check(p.Y + returnButton.ActualHeight <= 620.5, "ui-review: Auto button is reachable without scrolling at 920×620");
            }
            var fanTexts = VisibleTexts(root).ToList();
            T.Check(fanTexts.Count(t => t.Contains("ВНИМАНИЕ: УПРАВЛЕНИЕ ВЕНТИЛЯТОРАМИ")) == 1,
                "ui-review: fan risk warning is shown once");
            var editor = Descendants(root).OfType<FanCurveEditor>().FirstOrDefault();
            T.Check(editor != null, "ui-review: fan curve editor is present");
            if (editor != null)
            {
                bool before = editor.Focusable;
                editor.SetEditable(true);
                bool editable = editor.Focusable;
                editor.SetEditable(false);
                T.Check(!before && editable && !editor.Focusable, "ui-review: curve editor becomes keyboard-focusable only when editable");
                editor.SetEditable(true);
                int points = editor.Points.Count;
                T.Check(editor.ApplyKey(Key.End, false) && editor.ApplyKey(Key.Insert, false) && editor.Points.Count == points + 1,
                    "ui-review: keyboard Insert adds a curve point");
                T.Check(editor.ApplyKey(Key.Delete, false) && editor.Points.Count == points,
                    "ui-review: keyboard Delete removes the selected curve point");
                editor.ApplyKey(Key.Home, false);
                double temp = editor.Points[0].TempC;
                T.Check(editor.ApplyKey(Key.Right, true) && editor.Points[0].TempC == temp + 5,
                    "ui-review: keyboard right arrow edits the selected point");
                editor.SetEditable(false);
            }

            // Находки 1–2: «Обзор» и карточка оборудования различают подтверждённые 0 об/мин и отсутствие датчика.
            Show(0);
            T.Check(VisibleTexts(root).Any(t => t == "58% · 1740 об/мин"),
                "ui-review: overview shows confirmed rpm on one line");
            var zero = Snapshot();
            zero.GpuFanRpm = 0;
            SetLatest(monitor, zero);
            Show(0);
            T.Check(VisibleTexts(root).Any(t => t == "58% · 0 об/мин"),
                "ui-review: overview keeps confirmed zero rpm instead of a dash");
            var noRpm = Snapshot();
            noRpm.GpuFanRpmKnown = false;
            SetLatest(monitor, noRpm);
            Show(0);
            var dash = Descendants(root).OfType<TextBlock>().FirstOrDefault(tb => tb.Visibility == Visibility.Visible && tb.Text == "58% · —");
            T.Check(dash != null, "ui-review: overview uses a single-line dash when rpm is unknown");
            T.Check(dash?.ToolTip as string == "Датчик оборотов недоступен",
                "ui-review: overview explains unknown rpm in a tooltip");
            // Находка 6: при 920×620 график получает звёздную высоту, а не обрезанные 380 px.
            Show(1);
            var chart = Descendants(root).OfType<FrameworkElement>().FirstOrDefault(e => e.GetType().Name == "MetricChart");
            T.Check(chart != null && chart.ActualHeight >= 200 && chart.ActualHeight <= 470,
                "ui-review: chart gets the remaining height in a 920×620 window");

            // Находка 11: при выключенной веб-панели нет обещания доступа, PIN и QR скрыты.
            Show(6);
            texts = VisibleTexts(root).ToList();
            T.Check(texts.Any(t => t.Contains("Веб-панель выключена.")), "ui-review: stopped web server shows the disabled status");
            T.Check(!texts.Any(t => t.Contains("Сейчас панель открывается только на этом компьютере")),
                "ui-review: disabled web panel does not promise local access");
            T.Check(!texts.Any(t => t.Contains("PIN-код")), "ui-review: PIN is hidden before LAN access is actually running");
            T.Check(texts.Any(t => t.Contains("QR-код недоступен: веб-панель не запущена.")),
                "ui-review: QR placeholder explains why it is empty");
            var showSecret = FindVisibleButton(root, "Показать PIN и QR-код");
            T.Check(showSecret != null, "ui-review: secret can still be revealed by an explicit command");
            if (showSecret != null)
            {
                showSecret.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Pump();
                T.Check(VisibleTexts(root).Any(t => t.Contains("PIN-код для доступа по сети")),
                    "ui-review: explicit reveal shows the PIN row");
                var lanToggle = Descendants(root).OfType<CheckBox>()
                    .FirstOrDefault(c => c.Content is TextBlock tb && tb.Text == "Доступ из локальной сети (телефон, планшет)");
                T.Check(lanToggle != null, "ui-review: LAN toggle exists");
                if (lanToggle != null)
                {
                    T.Check(lanToggle.IsChecked == true, "ui-review: LAN toggle starts checked");
                    var togglePeer = new System.Windows.Automation.Peers.CheckBoxAutomationPeer(lanToggle);
                    var togglePattern = togglePeer.GetPattern(System.Windows.Automation.Peers.PatternInterface.Toggle)
                        as System.Windows.Automation.Provider.IToggleProvider;
                    T.Check(togglePattern != null, "ui-review: LAN toggle exposes the UIA Toggle pattern");
                    togglePattern?.Toggle();
                    Pump();
                    T.Check(cfg.WebPanelLanAccess == false, "ui-review: UIA Toggle changes the LAN setting");
                    T.Check(lanToggle.IsChecked == false, "ui-review: the checkbox reflects the new LAN state");
                    T.Check(!VisibleTexts(root).Any(t => t.Contains("PIN-код для доступа по сети")) && FindVisibleButton(root, "Показать PIN и QR-код") != null,
                        "ui-review: revealed PIN hides again after the LAN toggle changes");
                    togglePattern?.Toggle();
                    Pump();
                    T.Check(cfg.WebPanelLanAccess == true && lanToggle.IsChecked == true,
                        "ui-review: UIA Toggle can switch the LAN setting back on");
                }
            }

            // Находка 12: у вкладок есть контрастный фокус-триггер в шаблоне.
            var nav = FindVisibleButton(root, "Обзор");
            T.Check(nav != null && nav.FocusVisualStyle != null, "ui-review: navigation buttons keep a focus visual style");
            bool focusTrigger = false;
            if (nav != null)
            {
                nav.ApplyTemplate();
                if (nav.Template != null)
                    foreach (var t in nav.Template.Triggers)
                        if (t is Trigger tr && tr.Property == UIElement.IsKeyboardFocusedProperty) focusTrigger = true;
            }
            T.Check(focusTrigger, "ui-review: nav template draws keyboard focus");

            // Находки 13–14: tooltip процесса с PID и условный текст «Быстрых».
            Show(2);
            T.Check(VisibleTexts(root).Any(t => t.Contains("Counter-Strike 2")), "ui-review: process rows are rendered");
            var tipped = Descendants(root).OfType<FrameworkElement>()
                .Where(e => e.ToolTip is string tip && tip.Contains("PID")).ToList();
            T.Check(tipped.Count > 0 && tipped.Any(e => ((string)e.ToolTip!).Contains("Counter-Strike 2")),
                "ui-review: process row exposes a full-name PID tooltip");
            Show(7);
            T.Check(VisibleTexts(root).Any(t => t.Contains("При включении останутся FPS, загрузка и температуры ЦП/ГП")),
                "ui-review: potato-mode text is conditional and honest");

            window.Close();
        }
        finally
        {
            Loc.SetLanguage("ru");
            try { Directory.Delete(data, true); } catch { }
            Dispatcher.CurrentDispatcher.InvokeShutdown();
        }
    }

    private static SensorSnapshot Snapshot() => new()
    {
        Time = DateTime.Now, CpuLoad = 37.4, CpuTempC = 61, RamLoadPercent = 54, RamUsedGb = 17.3, RamTotalGb = 32,
        GpuOk = true, GpuName = "GeForce RTX 4070", GpuVendor = "NVIDIA", GpuLoad = 96, GpuTemp = 88, GpuTempSensorAvailable = true, GpuHotspotC = 97,
        GpuMemUsedMb = 9321, GpuMemTotalMb = 12282, GpuPowerW = 214, GpuPowerLimitW = 220, GpuPowerMaxW = 242, GpuFanCount = 2, GpuFanPercent = 58, GpuFanRpm = 1740, GpuFanRpmKnown = true,
        GpuDriverVersion = "572.83", GpuClockGraphicsMhz = 2610, GpuClockMaxGraphicsMhz = 3105, GpuClockMemMhz = 10501, GpuClockMaxMemMhz = 10501,
        FpsOk = true, Fps = 143, FpsLabel = "cs2", FrametimeMs = 7, Low1Fps = 98, GpuBusyMs = 6.4, BottleneckLabel = "GPU",
        NetOk = true, NetDownMbps = 84.2, NetUpMbps = 6.1, PingOk = true, PingMs = 14, JitterMs = 1.4, ProcessGpuAvailable = true,
        TopProcesses = new[]
        {
            new ProcessUsage { Pid = 1, Name = "cs2", DisplayName = "Counter-Strike 2", CpuPercent = 31.2, RamWorkingSetMb = 5120 },
            new ProcessUsage { Pid = 2, Name = "chrome", DisplayName = "Counter-Strike 2", CpuPercent = 3.2, RamWorkingSetMb = 256 },
        },
        TopProcessesGpu = new[] { new ProcessUsage { Pid = 1, Name = "cs2", DisplayName = "Counter-Strike 2", GpuPercent = 95, VramMb = 6120 } },
    };

    private static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        int n = VisualTreeHelper.GetChildrenCount(node);
        for (int i = 0; i < n; i++)
        {
            var child = VisualTreeHelper.GetChild(node, i);
            yield return child;
            foreach (var d in Descendants(child)) yield return d;
        }
    }

    private static bool IsShown(DependencyObject node, DependencyObject root)
    {
        for (DependencyObject? p = node; p != null; p = VisualTreeHelper.GetParent(p))
            if (p is UIElement { Visibility: not Visibility.Visible }) return false;
        return true;
    }

    private static IEnumerable<string> VisibleTexts(DependencyObject root)
    {
        foreach (var d in Descendants(root))
        {
            if (!IsShown(d, root)) continue;
            switch (d)
            {
                case TextBlock block:
                    yield return new TextRange(block.ContentStart, block.ContentEnd).Text;
                    break;
                case TextBox box:
                    yield return box.Text;
                    break;
                case ContentControl { Content: string s }:
                    yield return s;
                    break;
            }
        }
    }

    private static Button? FindVisibleButton(DependencyObject root, string text) =>
        Descendants(root).OfType<Button>().FirstOrDefault(b => ButtonText(b) == text && IsShown(b, root));

    // В Ember-оболочке кнопки разделов несут значок и подпись в StackPanel, а не одну строку.
    private static string? ButtonText(Button b) => b.Content switch
    {
        string s => s,
        TextBlock tb => tb.Text,
        Panel p => p.Children.OfType<TextBlock>().Select(t => t.Text).FirstOrDefault(t => !string.IsNullOrEmpty(t) && t.Length > 1),
        _ => null,
    };

    private static bool HasAncestor<T>(DependencyObject node, DependencyObject root)
    {
        for (DependencyObject? p = VisualTreeHelper.GetParent(node); p != null; p = VisualTreeHelper.GetParent(p))
        {
            if (p is T) return true;
            if (ReferenceEquals(p, root)) break;
        }
        return false;
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static void SetLatest(MonitorService monitor, SensorSnapshot snapshot) =>
        typeof(MonitorService).GetProperty(nameof(MonitorService.Latest))!.SetValue(monitor, snapshot);
}
