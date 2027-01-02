using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Windows.Shell;
using System.Windows.Interop;
using Microsoft.Win32;
using PulseEye.Controls;
using PulseEye.Services;
using PulseEye.Services.Fans;
using PulseEye.Themes;
using Color = System.Windows.Media.Color;
using Brush = System.Windows.Media.Brush;
using FontFamily = System.Windows.Media.FontFamily;
using Button = System.Windows.Controls.Button;
using Path = System.IO.Path;

namespace PulseEye;

/// <summary>Тон строки фактического режима кулера: зелёный только у подтверждённого «Авто».</summary>
internal enum FanStatusTone { Good, Info, Warning }

/// <summary>Центр управления PulseEye: диагностика, история, процессы, отчёты, вентиляторы, веб-панель, профили игр и настройки.</summary>
public sealed class ControlCenterWindow : Window
{
    public const int SettingsTabIndex = 8;

    private readonly MonitorService _monitor;
    private readonly HistoryJournal _journal;
    private readonly SessionAnalyzer _sessions;
    private readonly AppSettings _settings;
    private readonly Action _apply;
    private readonly Action _openSettings;
    private readonly Action _requestHelper;
    private readonly Func<string, bool>? _installUpdate;
    private readonly AlertService? _alerts;
    private readonly WebPanelServer? _webPanel;
    private readonly GameProfileService? _profiles;
    private readonly SettingsService? _store;
    private Border? _warningBanner;
    private TextBlock? _warningText;
    private Button? _forceSaveButton;
    private readonly DispatcherTimer _timer;
    private StackPanel? _batteryRows;
    private TextBlock? _batteryStatus;
    private readonly FanControlService _lhmFans;
    private bool _lhmBusy, _syncingLhm;
    /// <summary>Обороты, выбранные ползунком, но ещё не применённые.</summary>
    private readonly Dictionary<string, double> _lhmPending = new();
    private StackPanel? _lhmRows;
    private TextBlock? _lhmStatus;
    private string _lhmRowsSig = "";
    private int _activeTab;
    private string _lastQrUrl = "";
    private readonly Dictionary<string, (Slider? Slider, TextBlock State)> _lhmControls = new();
    public SettingsWindow? SettingsView { get; private set; }

    // Палитра центра — из CenterStyle (6 стилей HTML-макета; по умолчанию Ember).
    private static Brush Bg => CenterStyle.Bg;
    private static Brush Panel => CenterStyle.Panel;
    private static Brush Panel2 => CenterStyle.Panel2;
    private static Brush Stroke => CenterStyle.Line;
    private static Brush Ink => CenterStyle.Ink;
    private static Brush Muted => CenterStyle.Muted;
    private static Brush Cyan => CenterStyle.Accent;
    private static Brush Good => CenterStyle.Good;
    private static Brush Amber => CenterStyle.Warn;
    private static Brush Bad => CenterStyle.Bad;

    private readonly Dictionary<string, TextBlock> _values = new();
    private readonly WrapPanel _nav = new();
    private readonly StackPanel _rail = new();
    private readonly Dictionary<Button, TextBlock> _railText = new();
    private readonly List<(TextBlock Text, string Key)> _railGroups = new();
    private readonly ContentControl _host = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly List<(Button Btn, FrameworkElement Page, string TitleKey)> _pages = new();
    private readonly TextBlock _headerTitle;
    private readonly TextBlock _headerSub;
    private readonly TextBlock _vitalGpu = new(), _vitalCpu = new(), _vitalFps = new();
    private readonly Ellipse _fpsDot = new() { Width = 6, Height = 6, Fill = CenterStyle.Dim, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private Button? _capMin, _capMax, _capClose;
    private readonly ComboBox _langCombo;
    private bool _syncingLang;
    private SensorSnapshot _last = new();
    private MetricChart? _chart;
    private TextBlock? _chartInfo, _chartName, _chartValue;
    private readonly List<Button> _metricButtons = new();
    private readonly List<TextBlock> _metricValues = new();
    private readonly List<Button> _rangeButtons = new();
    private readonly List<TextBlock> _chartStats = new();
    private StackPanel? _procRows, _reportRows;
    private TextBlock? _procStatus, _reportStatus, _ignoredStatusText;
    private string _procQuery = "";
    private int _procSort; // 0 CPU, 1 RAM, 2 GPU
    private readonly List<Button> _sortButtons = new();
    private int _tick;
    private bool _languagePending, _closed;
    private readonly Action<int>? _reopenCenter;

    public ControlCenterWindow(MonitorService monitor, HistoryJournal journal, SessionAnalyzer sessions,
        AppSettings settings, Action apply, Action openSettings, Action? requestHelper = null, Func<string, bool>? installUpdate = null,
        AlertService? alerts = null, WebPanelServer? webPanel = null, GameProfileService? profiles = null, SettingsService? store = null,
        Action<int>? reopenCenter = null)
    {
        CenterStyle.Apply(settings.CenterStyle);
        _monitor = monitor;
        _journal = journal;
        _sessions = sessions;
        _settings = settings;
        _apply = apply;
        _openSettings = openSettings;
        _requestHelper = requestHelper ?? openSettings;
        _installUpdate = installUpdate;
        _alerts = alerts;
        _webPanel = webPanel;
        _profiles = profiles;
        _store = store;
        _reopenCenter = reopenCenter;
        _lhmFans = new FanControlService(_monitor.Helper);

        Title = Loc.T("PulseEye — Центр управления");
        Width = 1120;
        Height = 760;
        MinWidth = 920;
        MinHeight = 620;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.CanResize;
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(6),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(12),
            UseAeroCaptionButtons = false
        });
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Bg;
        Foreground = Ink;
        FontFamily = new FontFamily("Segoe UI");
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        InstallDarkTemplates();

        var root = new Grid { Background = Bg };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(58) });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(212) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Шапка: бренд, живые показатели, язык и кнопки окна.
        var head = new Border { Background = CenterStyle.Bg, BorderBrush = CenterStyle.Line, BorderThickness = new Thickness(0, 0, 0, 1) };
        head.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2 && e.OriginalSource is not Button)
            {
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                e.Handled = true;
            }
            else if (e.LeftButton == System.Windows.Input.MouseButtonState.Pressed && e.OriginalSource is not Button)
            {
                try { DragMove(); } catch { /* отпустили кнопку мыши */ }
            }
        };
        var hg = new Grid { Margin = new Thickness(14, 0, 12, 0) };
        hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        hg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titlePanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        titlePanel.Children.Add(new BrandMarkElement { Width = 30, Height = 30, VerticalAlignment = VerticalAlignment.Center });
        var brandText = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        _headerTitle = new TextBlock { Text = "PulseEye", FontSize = 15.5, FontWeight = FontWeights.Bold, Foreground = Ink };
        brandText.Children.Add(_headerTitle);
        _headerSub = new TextBlock { Text = Loc.T("Центр управления"), FontSize = 10.5, Foreground = Muted, Margin = new Thickness(0, 1, 0, 0) };
        brandText.Children.Add(_headerSub);
        titlePanel.Children.Add(brandText);
        Grid.SetColumn(titlePanel, 0);
        hg.Children.Add(titlePanel);

        // Живые показатели в шапке.
        var vitals = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(30, 0, 0, 0) };
        vitals.Children.Add(Vital("GPU", _vitalGpu));
        vitals.Children.Add(VitalSep());
        vitals.Children.Add(Vital("CPU", _vitalCpu));
        vitals.Children.Add(VitalSep());
        var fpsBlock = Vital("FPS", _vitalFps);
        fpsBlock.Children.Add(_fpsDot);
        vitals.Children.Add(fpsBlock);
        Grid.SetColumn(vitals, 1);
        hg.Children.Add(vitals);

        var rightBar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        rightBar.Children.Add(BuildStyleDots());
        _langCombo = Combo(132, Loc.Languages.Select(l => ($"{l.ShortCode} · {l.NativeName}", (object)l.Id)).ToArray());
        _langCombo.SelectedValue = Loc.Language;
        _langCombo.Height = 28;
        _langCombo.FontSize = 11.5;
        _langCombo.Margin = new Thickness(0, 0, 8, 0);
        _langCombo.SelectionChanged += (_, _) =>
        {
            if (_syncingLang || _langCombo.SelectedValue is not string code || code == _settings.Language) return;
            // Страницы перестроит Loc.Changed — так же, как при смене языка на вкладке настроек.
            _settings.Language = code;
            SaveApply();
        };
        rightBar.Children.Add(_langCombo);
        Button Caption(string glyph, string tip, RoutedEventHandler click)
        {
            var b = new Button { Content = glyph, ToolTip = Loc.T(tip), Width = 28, Height = 28, Padding = new Thickness(0), Margin = new Thickness(6, 0, 0, 0), FontSize = 13, Foreground = Muted, Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(0), Template = CaptionButtonTemplate, Cursor = System.Windows.Input.Cursors.Hand };
            b.Click += (_, e) => { click(b, e); e.Handled = true; };
            return b;
        }
        _capMin = Caption("—", "Свернуть", (_, _) => WindowState = WindowState.Minimized);
        _capMax = Caption("□", "Развернуть", (_, _) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
        _capClose = Caption("✕", "Закрыть", (_, _) => Close());
        rightBar.Children.Add(_capMin);
        rightBar.Children.Add(_capMax);
        rightBar.Children.Add(_capClose);
        Grid.SetColumn(rightBar, 2);
        hg.Children.Add(rightBar);
        Loc.Changed += OnLanguageChanged;
        head.Child = hg;
        Grid.SetColumnSpan(head, 2);
        Grid.SetRow(head, 0);
        root.Children.Add(head);

        // Левая колонка разделов.
        var railFrame = new Border { Background = CenterStyle.Bg, BorderBrush = CenterStyle.Line, BorderThickness = new Thickness(0, 0, 1, 0) };
        railFrame.Child = new ScrollViewer { Content = _rail, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(10, 12, 8, 12) };
        Grid.SetRow(railFrame, 1);
        Grid.SetColumn(railFrame, 0);
        root.Children.Add(railFrame);

        var body = new Grid { Margin = new Thickness(22, 16, 18, 14) };
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // Предупреждение о непрочитанном профиле настроек: видно на всех вкладках, пока
        // пользователь не перезапустит приложение или сам не решит сохранить поверх (с бэкапом).
        var warn = new Border { Background = CenterStyle.WarnSoft, BorderBrush = CenterStyle.WarnBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10, 12, 10), Margin = new Thickness(0, 0, 0, 10), Visibility = Visibility.Collapsed };
        var warnGrid = new Grid();
        warnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        warnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _warningText = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Ink, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        _forceSaveButton = MakeButton("Сохранить поверх (с бэкапом)", (_, _) =>
        {
            if (_store?.SaveBlocked == true) ForceSaveOverUnreadable();
            else _apply();
        });
        _forceSaveButton.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_warningText, 0);
        Grid.SetColumn(_forceSaveButton, 1);
        warnGrid.Children.Add(_warningText);
        warnGrid.Children.Add(_forceSaveButton);
        warn.Child = warnGrid;
        Grid.SetRow(warn, 0);
        body.Children.Add(warn);
        _warningBanner = warn;

        _host.Margin = new Thickness(0);
        Grid.SetRow(_host, 1);
        body.Children.Add(_host);
        Grid.SetRow(body, 1);
        Grid.SetColumn(body, 1);
        root.Children.Add(body);
        Content = root;
        UpdateSettingsWarning();

        _builders = new Func<FrameworkElement>[]
        {
            BuildOverview, BuildCharts, BuildProcesses, BuildReports, BuildFans, BuildBatteries, BuildWebAndProfiles, BuildQuickSettings,
        };
        var titles = new[] { "Обзор", "Графики", "Процессы", "Сессии", "Вентиляторы", "Устройства", "Web и профили", "Быстрые" };
        for (int i = 0; i < _builders.Length; i++) AddPage(titles[i], _builders[i]());
        AddPage("Настройки", BuildEmbeddedSettings());
        SelectPage(0);
        UpdateVitals();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => { _tick++; RefreshLive(); };
        _timer.Start();
        Closed += (_, _) =>
        {
            _closed = true;
            Loc.Changed -= OnLanguageChanged;
            _timer.Stop();
            _updateCancel?.Cancel();
            _lhmFans.Dispose();
            // Окно настроек не показывалось само, но остаётся в списке окон приложения, пока его не закрыть.
            SettingsView?.StopEmbeddedTimers();
            SettingsView?.Close();
        };
    }

    /// <summary>Построители всех вкладок, кроме встроенных настроек: их при смене языка переводит само окно настроек.</summary>
    private readonly Func<FrameworkElement>[] _builders;

    public void OnSnapshot(SensorSnapshot s)
    {
        _last = s;
        // RefreshLive renders only the active page.
    }

    /// <summary>Маленькие цветовые кнопки стиля центра в шапке — как переключатель тем в HTML-макете.</summary>
    private StackPanel BuildStyleDots()
    {
        var dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        foreach (var spec in CenterStyle.All)
        {
            var style = spec;
            var content = new Grid { Width = 24, Height = 24 };
            if (string.Equals(style.Id, CenterStyle.CurrentId, StringComparison.OrdinalIgnoreCase))
                content.Children.Add(new Ellipse { Width = 22, Height = 22, Stroke = CenterStyle.Accent, StrokeThickness = 1.6, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            content.Children.Add(new Ellipse
            {
                Width = 14, Height = 14,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Fill = new LinearGradientBrush(style.MarkA, style.MarkB, new Point(0, 0), new Point(1, 1)),
            });
            var b = new Button
            {
                Width = 24, Height = 24, Padding = new Thickness(0), Margin = new Thickness(0, 0, 3, 0),
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Template = StyleDotTemplate, Content = content, ToolTip = style.Name,
                Cursor = System.Windows.Input.Cursors.Hand,
            };
            System.Windows.Automation.AutomationProperties.SetName(b, style.Name);
            b.Click += (_, _) =>
            {
                if (string.Equals(style.Id, CenterStyle.CurrentId, StringComparison.OrdinalIgnoreCase)) return;
                _settings.CenterStyle = style.Id;
                CenterStyle.Apply(style.Id);
                SaveApply();
                if (_reopenCenter == null) return;
                int tab = _activeTab;
                Close();
                _reopenCenter(tab);
            };
            dots.Children.Add(b);
        }
        return dots;
    }

    private void SwitchWorkspaceStyle()
    {
        _settings.UiStyle = string.Equals(_settings.UiStyle, "classic", StringComparison.OrdinalIgnoreCase) ? "studio" : "classic";
        _apply();
        // Новый экземпляр соберёт панели в выбранной палитре; закрытие синхронно освободит App._controlCenter.
        Close();
        _openSettings();
    }

    private void RefreshLive()
    {
        _last = _monitor.Latest ?? _last;
        if (!IsVisible) return;
        UpdateVitals();
        UpdateSettingsWarning();
        // Только обнаружение и heartbeat. Режим канала меняется исключительно
        // явной командой пользователя из карточки «Вентиляторы и охлаждение».
        try { _lhmFans.Poll(); } catch { }
        RefreshActivePage();
    }

    private void RefreshActivePage()
    {
        foreach (var sync in _syncers) sync();
        switch (_activeTab)
        {
            case 0: RefreshOverview(); break;
            case 1: RefreshCharts(); break;
            case 2: RefreshProcesses(); break;
            case 3: RefreshReports(); break;
            case 4: RefreshFans(); break;
            case 5: RefreshBatteries(); break;
            case 6: RefreshWebAndProfiles(); break;
        }
    }

    private void OnLanguageChanged()
    {
        if (_languagePending) return;
        _languagePending = true;
        // Событие приходит из обработчика списка, который сам может быть перестроен, поэтому — сразу после него.
        Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
        {
            _languagePending = false;
            if (!_closed) ApplyLanguageChrome();
        }));
    }

    private void ApplyLanguageChrome()
    {
        Title = Loc.T("PulseEye — Центр управления");
        _headerTitle.Text = "PulseEye";
        _headerSub.Text = Loc.T("Центр управления");
        foreach (var (text, key) in _railGroups) text.Text = Upper(key);
        foreach (var (btn, label) in _railText)
            if (_pages.FirstOrDefault(p => p.Btn == btn) is { TitleKey: { } title } && !string.IsNullOrEmpty(title))
            {
                label.Text = Loc.T(title);
                btn.ToolTip = Loc.T(title);
            }
        if (_capMin != null) _capMin.ToolTip = Loc.T("Свернуть");
        if (_capMax != null) _capMax.ToolTip = Loc.T("Развернуть");
        if (_capClose != null) _capClose.ToolTip = Loc.T("Закрыть");
        _syncingLang = true;
        try { _langCombo.SelectedValue = Loc.Language; } finally { _syncingLang = false; }

        // Страницы строятся заново на новом языке, а введённое, выбранное и место прокрутки остаются прежними.
        double scroll = (_pages[_activeTab].Page as ScrollViewer)?.VerticalOffset ?? 0;
        _keptEdits = _edits.Select(e => (e.Key, Value: e.Value())).Where(e => e.Value != null).ToDictionary(e => e.Key, e => e.Value!);
        _edits.Clear();
        _syncers.Clear();
        _values.Clear();
        _sortButtons.Clear();
        _lhmRowsSig = _cmpSig = _lastQrUrl = "";
        for (int i = 0; i < _pages.Count; i++)
        {
            var (btn, page, key) = _pages[i];
            _pages[i] = (btn, i < _builders.Length ? _builders[i]() : BuildEmbeddedSettings(), key);
        }
        _keptEdits.Clear();
        SettingsView?.ApplyLanguage();
        SelectPage(_activeTab);
        UpdateSettingsWarning();
        if (scroll > 0 && _pages[_activeTab].Page is ScrollViewer viewer)
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => viewer.ScrollToVerticalOffset(scroll)));
    }

    /// <summary>Показывает предупреждение о непрочитанном профиле настроек и кнопку явной замены файла.</summary>
    private void UpdateSettingsWarning()
    {
        if (_warningBanner == null || _warningText == null || _forceSaveButton == null) return;
        bool warn = _store != null && (!_store.LoadProblem.IsEmpty || _store.LastError != null || _store.ReportConflict != null);
        _warningBanner.Visibility = warn ? Visibility.Visible : Visibility.Collapsed;
        if (!warn) return;
        _warningText.Text = !_store!.LoadProblem.IsEmpty ? _store.LoadProblem.ToString()
            : _store.ReportConflict != null ? Loc.T("Конфликт отчётов") + " · " + _store.ReportConflict
            : Loc.Format("Не удалось сохранить настройки: {0}", _store.LastError);
        _forceSaveButton.Visibility = _store.SaveBlocked || _store.LastError != null ? Visibility.Visible : Visibility.Collapsed;
        _forceSaveButton.Content = _store.SaveBlocked ? Loc.T("Сохранить поверх (с бэкапом)") : Loc.T("Повторить запись");
    }

    private void ForceSaveOverUnreadable()
    {
        if (_store == null) return;
        if (MessageBox.Show(this, Loc.T("Заменить старый файл настроек текущими настройками? Прежний файл будет сохранён как резервная копия."), Loc.T("Настройки PulseEye"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        if (_store.ForceSave(_settings))
        {
            string? copy = _store.LastBackupPath;
            MessageBox.Show(this, copy != null ? Loc.Format("Настройки сохранены. Копия прежнего файла: {0}", copy) : Loc.T("Настройки сохранены."), Loc.T("Настройки PulseEye"), MessageBoxButton.OK, MessageBoxImage.Information);
            UpdateSettingsWarning();
        }
        else if (_warningText != null)
        {
            _warningText.Text = Loc.Format("Не удалось сохранить настройки: {0}", _store.LastError ?? "");
        }
    }

    private void AddPage(string title, FrameworkElement page)
    {
        int index = _pages.Count;
        if (index == 0) RailLabel("НАБЛЮДЕНИЕ");
        else if (index == 3) RailLabel("ИГРЫ");
        else if (index == 4) RailLabel("ОБОРУДОВАНИЕ");
        else if (index == 6) RailLabel("СИСТЕМА");
        var label = new TextBlock { Text = Loc.T(title), FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Width = 134 };
        var icon = new TextBlock { Text = RailIcons[Math.Min(index, RailIcons.Length - 1)], FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 14, Foreground = Muted, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(icon);
        row.Children.Add(label);
        var btn = new Button
        {
            Content = row, Height = 34, Margin = new Thickness(0, 1, 0, 1), HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(12, 0, 8, 0), FontSize = 13, Cursor = System.Windows.Input.Cursors.Hand,
            BorderThickness = new Thickness(0), Background = Brushes.Transparent, Foreground = Muted, ToolTip = Loc.T(title),
        };
        btn.Template = NavButtonTemplate();
        btn.Click += (_, _) => SelectPage(index);
        _rail.Children.Add(btn);
        _railText[btn] = label;
        _pages.Add((btn, page, title));
    }

    private static readonly string[] RailIcons = { "\uE80F", "\uE9D2", "\uE8FD", "\uE81C", "\uE9CA", "\uE772", "\uE774", "\uE945", "\uE713" };

    private void RailLabel(string key)
    {
        var tb = new TextBlock { Text = Upper(key), FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Muted, Margin = new Thickness(12, 14, 0, 6), Opacity = 0.85 };
        _railGroups.Add((tb, key));
        _rail.Children.Add(tb);
    }

    public void ShowTab(int index) => SelectPage(index);

    private void SelectPage(int index)
    {
        if (index < 0 || index >= _pages.Count) return;
        _activeTab = index;
        for (int i = 0; i < _pages.Count; i++)
        {
            _pages[i].Btn.Tag = i == index ? "active" : "";
            _pages[i].Btn.Background = Brushes.Transparent;
            _pages[i].Btn.Foreground = i == index ? Ink : Muted;
            _pages[i].Btn.BorderBrush = Brushes.Transparent;
            if (_railText.TryGetValue(_pages[i].Btn, out var label)) label.Foreground = i == index ? Ink : Muted;
            if (_pages[i].Btn.Content is StackPanel row && row.Children.Count > 0 && row.Children[0] is TextBlock glyph)
                glyph.Foreground = i == index ? Cyan : Muted;
        }
        _host.Content = _pages[index].Page;
        if (_ovFan != null) _ovFan.Spinning = index == 0;
        if (_fanStage != null) _fanStage.Spinning = index == 4;
        if (index == SettingsTabIndex && SettingsView != null) SettingsView.RefreshFromModel();
        _last = _monitor.Latest ?? _last;
        if (index == SettingsTabIndex) SettingsView?.SyncTogglesFromSettings();
        RefreshActivePage();
    }

    private FrameworkElement BuildEmbeddedSettings()
    {
        // Прежний экземпляр (например, после смены языка) снимаем: его таймер и подписки больше не нужны.
        try { SettingsView?.StopEmbeddedTimers(); SettingsView?.Close(); } catch { }
        SettingsView = new SettingsWindow(_settings, _apply, _requestHelper, _monitor.Hardware.Disks);
        var content = SettingsView.TakeEmbeddedContent();
        SettingsView.EmbeddedCloseRequested += Close;
        SettingsView.EmbeddedDragRequested += () => { try { DragMove(); } catch { } };
        // Вкладка живёт внутри уже оформленной рабочей области: не оборачиваем её
        // ещё одной цветной рамкой и не дублируем фон. Сверху — тот же заголовок
        // страницы, что у остальных разделов.
        var wrap = new Grid();
        wrap.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        wrap.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        wrap.Children.Add(PageTitle(Loc.T("Настройки"), Loc.T("Показатели виджета, оформление, масштаб и прозрачность.")));
        // Список показателей и блок настроек прокручиваются одним общим скроллом страницы.
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            Content = content,
        };
        Grid.SetRow(scroll, 1);
        wrap.Children.Add(scroll);
        return wrap;
    }

    // ───────────────────────── Overview ─────────────────────────
    // ───────────────────────── Overview (Ember) ─────────────────────────
    private readonly Dictionary<string, TextBlock> _eqVal = new();
    private readonly Dictionary<string, TextBlock> _eqUnit = new();
    private readonly Dictionary<string, TextBlock> _eqAux = new();
    private readonly Dictionary<string, SparkChart> _eqSpark = new();
    private readonly List<double> _ramHist = new();
    private TextBlock? _ovFpsVal, _ovFpsSub, _ovFpsGame, _ovLow1, _ovWorst, _ovStutters, _ovBottleneck, _ovFpsEmpty;
    private TextBlock? _ovFanMain, _ovBattChip;
    private Border? _ovFanFill;
    private SparkChart? _ovFpsChart;
    private FanR1? _ovFan;
    private StackPanel? _ovBatt, _ovProc;
    private string _ovBattSig = "", _ovProcSig = "";
    private const double FanTrackWidth = 190;

    private FrameworkElement BuildOverview()
    {
        _eqVal.Clear(); _eqUnit.Clear(); _eqAux.Clear(); _eqSpark.Clear(); _ramHist.Clear();
        var panel = new StackPanel();
        panel.Children.Add(PageTitle(Loc.T("Обзор"), Loc.T("Что происходит с системой и игрой прямо сейчас. Данные помощника датчиков идут каждую секунду.")));

        // Оборудование: три карточки в один ряд (Видеокарта / Процессор / Память), клик открывает график.
        var equip = new StackPanel();
        var eqHead = new Grid();
        eqHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        eqHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var eqTitles = new StackPanel();
        eqTitles.Children.Add(new TextBlock { Text = Loc.T("Оборудование"), FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = Ink });
        eqTitles.Children.Add(new TextBlock { Text = Loc.T("Клик по любому показателю открывает график этого показателя"), FontSize = 11, Foreground = Muted, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap });
        eqHead.Children.Add(eqTitles);
        var eqChip = new Border { Background = CenterStyle.ChipBg, CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 4, 10, 4), VerticalAlignment = VerticalAlignment.Top, Child = new TextBlock { Text = Loc.T("обновлено сейчас"), FontSize = 10.5, Foreground = Muted } };
        Grid.SetColumn(eqChip, 1);
        eqHead.Children.Add(eqChip);
        equip.Children.Add(eqHead);
        var cards = new UniformGrid { Columns = 3, Margin = new Thickness(-6, 12, -6, 0) };
        cards.Children.Add(BuildEquipCard("gpu", "Видеокарта", "gpu"));
        cards.Children.Add(BuildEquipCard("cpu", "Процессор", "cpu"));
        cards.Children.Add(BuildEquipCard("ram", "Память", "ram"));
        equip.Children.Add(cards);
        panel.Children.Add(PanelCard(equip));

        // FPS-герой и колонка кулера — одна строка, одинаковой высоты.
        var heroRow = new Grid();
        heroRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        heroRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        heroRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(244) });
        heroRow.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        heroRow.Children.Add(BuildFpsHero());
        var fanCol = BuildFanColumn();
        Grid.SetColumn(fanCol, 2);
        heroRow.Children.Add(fanCol);
        heroRow.Margin = new Thickness(0, 0, 0, 12);
        panel.Children.Add(heroRow);

        // Батареи и топ процессов.
        var bottom = new Grid();
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bottom.Children.Add(BuildBatteriesPanel());
        var procPanel = BuildTopProcessesPanel();
        Grid.SetColumn(procPanel, 2);
        bottom.Children.Add(procPanel);
        panel.Children.Add(bottom);

        RefreshOverview();
        return Scroll(panel);
    }

    private static Border PanelCard(UIElement child, double bottom = 0) => new()
    {
        Background = Panel, BorderBrush = Stroke, BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(14), Padding = Th(16, 13, 16, 12), Margin = new Thickness(0, 0, 0, bottom), Child = child,
    };

    private FrameworkElement BuildEquipCard(string key, string label, string target)
    {
        // Карточка как на референсе заказчика: иконка + название, крупное значение, вторичная строка
        // (температура / занято памяти) и спарклайн с заливкой справа.
        var (accent, tint) = key switch
        {
            "gpu" => (CenterStyle.Accent, CenterStyle.Soft(CenterStyle.Current.Accent, 0.14)),
            "cpu" => (CenterStyle.Good, CenterStyle.Soft(CenterStyle.Current.Good, 0.14)),
            _ => (CenterStyle.Info, CenterStyle.Soft(CenterStyle.Current.Info, 0.14)),
        };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var nameRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var icon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 8,5 H 16 A 3,3 0 0 1 19,8 V 16 A 3,3 0 0 1 16,19 H 8 A 3,3 0 0 1 5,16 V 8 A 3,3 0 0 1 8,5 Z"),
            Fill = accent, Width = 15, Height = 15, Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        nameRow.Children.Add(new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(8), Background = tint,
            Margin = new Thickness(0, 0, 8, 0), Child = icon,
        });
        nameRow.Children.Add(new TextBlock { Text = Loc.T(label), FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center });
        info.Children.Add(nameRow);

        var valRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 12, 0, 0) };
        var val = new TextBlock { Text = "—", FontSize = 30, FontWeight = FontWeights.Bold, FontFamily = new FontFamily("Bahnschrift, Segoe UI"), Foreground = Ink, VerticalAlignment = VerticalAlignment.Bottom };
        _eqVal[key] = val;
        valRow.Children.Add(val);
        var unit = new TextBlock { Text = "%", FontSize = 12.5, Foreground = Muted, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(3, 0, 0, 5) };
        _eqUnit[key] = unit;
        valRow.Children.Add(unit);
        info.Children.Add(valRow);

        var aux = new TextBlock { Text = "", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = accent, Margin = new Thickness(0, 6, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        _eqAux[key] = aux;
        info.Children.Add(aux);
        grid.Children.Add(info);

        var spark = new SparkChart { Height = 58, Stroke = accent, Fill = true, Thickness = 2, MinValue = 0, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 4, 0, 0) };
        _eqSpark[key] = spark;
        Grid.SetColumn(spark, 1);
        grid.Children.Add(spark);

        var b = new Button
        {
            Background = CenterStyle.Panel, BorderBrush = CenterStyle.Line, BorderThickness = new Thickness(1),
            Padding = new Thickness(14, 12, 14, 12), Margin = new Thickness(6, 0, 6, 0), Cursor = System.Windows.Input.Cursors.Hand,
            Template = ActionButtonTemplate, Content = grid, ToolTip = null,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center,
        };
        b.Click += (_, _) => OpenChartFor(target);
        return b;
    }

    private void OpenChartFor(string key)
    {
        _chartMetric = key switch { "gpu" => 3, "cpu" => 0, "ram" => 2, "net" => 10, "fps" => 8, _ => 0 };
        SelectPage(1);
        RefreshCharts();
    }

    private FrameworkElement BuildFpsHero()
    {
        var g = new Grid();
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 96 });
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(new TextBlock { Text = Loc.T("FPS в игре"), FontSize = 11, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center });
        var gameText = new TextBlock { Text = "", FontSize = 10.5, Foreground = Cyan, FontWeight = FontWeights.SemiBold };
        _ovFpsGame = gameText;
        var gameChip = new Border { Background = CenterStyle.ChipBg, CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 4, 10, 4), Child = gameText };
        Grid.SetColumn(gameChip, 1);
        head.Children.Add(gameChip);
        g.Children.Add(head);

        var big = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        big.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        big.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var valRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom };
        _ovFpsVal = new TextBlock { Text = "—", FontSize = 52, FontWeight = FontWeights.Bold, FontFamily = new FontFamily("Bahnschrift, Segoe UI"), Foreground = Ink };
        valRow.Children.Add(_ovFpsVal);
        valRow.Children.Add(new TextBlock { Text = "FPS", FontSize = 12, Foreground = Muted, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(8, 0, 0, 9) });
        big.Children.Add(valRow);
        _ovFpsSub = new TextBlock { Text = "", FontSize = 11.5, Foreground = Muted, VerticalAlignment = VerticalAlignment.Bottom, TextAlignment = TextAlignment.Right, Margin = new Thickness(8, 0, 0, 8), TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(_ovFpsSub, 1);
        big.Children.Add(_ovFpsSub);
        Grid.SetRow(big, 1);
        g.Children.Add(big);

        var chartHost = new Grid { Margin = new Thickness(0, 10, 0, 6) };
        _ovFpsChart = new SparkChart { Fill = true, Stroke = Cyan, Thickness = 2, MinValue = 0 };
        chartHost.Children.Add(_ovFpsChart);
        _ovFpsEmpty = new TextBlock { Text = Loc.T("нет активной игры"), FontSize = 12, Foreground = Muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        chartHost.Children.Add(_ovFpsEmpty);
        Grid.SetRow(chartHost, 2);
        g.Children.Add(chartHost);

        var stats = new UniformGrid { Columns = 4, Margin = new Thickness(0, 2, 0, 0) };
        stats.Children.Add(StatCell("1% low", out _ovLow1));
        stats.Children.Add(StatCell("Худший кадр", out _ovWorst));
        stats.Children.Add(StatCell("Статтеры", out _ovStutters));
        stats.Children.Add(StatCell("Ограничивает", out _ovBottleneck));
        Grid.SetRow(stats, 3);
        g.Children.Add(stats);

        return PanelCard(g);
    }

    private static FrameworkElement StatCell(string label, out TextBlock value)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 2, 8, 0) };
        sp.Children.Add(new TextBlock { Text = Loc.T(label), FontSize = 10.5, Foreground = Muted });
        value = new TextBlock { Text = "—", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Ink, FontFamily = new FontFamily("Bahnschrift, Segoe UI"), TextTrimming = TextTrimming.CharacterEllipsis };
        sp.Children.Add(value);
        return sp;
    }

    private FrameworkElement BuildFanColumn()
    {
        var g = new Grid();
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(new TextBlock { Text = Loc.T("Кулер ГП"), FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = Ink });
        var chip = new Border { Background = CenterStyle.ChipBg, CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 4, 10, 4), Child = new TextBlock { Text = Loc.T("Авто"), FontSize = 10.5, Foreground = Good, FontWeight = FontWeights.SemiBold } };
        Grid.SetColumn(chip, 1);
        head.Children.Add(chip);
        g.Children.Add(head);

        _ovFan = new FanR1 { Width = 196, Height = 196, Margin = new Thickness(0, 12, 0, 10), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Rpm = 1740 };
        Grid.SetRow(_ovFan, 1);
        g.Children.Add(_ovFan);

        var foot = new StackPanel { HorizontalAlignment = HorizontalAlignment.Stretch };
        _ovFanMain = new TextBlock { Text = "—", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Ink, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center };
        foot.Children.Add(_ovFanMain);
        var track = new Border { Height = 4, Width = FanTrackWidth, Background = CenterStyle.Track, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 12), ClipToBounds = true };
        _ovFanFill = new Border { Height = 4, Background = Cyan, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
        track.Child = _ovFanFill;
        foot.Children.Add(track);
        foot.Children.Add(new TextBlock { Text = Loc.T("Автоуправление прошивки подтверждено"), FontSize = 10.5, Foreground = Muted, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 10) });
        var btn = MakeButton("Открыть кривую", (_, _) => SelectPage(4));
        btn.HorizontalAlignment = HorizontalAlignment.Stretch;
        foot.Children.Add(btn);
        Grid.SetRow(foot, 2);
        g.Children.Add(foot);
        return PanelCard(g);
    }

    private FrameworkElement BuildBatteriesPanel()
    {
        var sp = new StackPanel();
        var head = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(new TextBlock { Text = Loc.T("Батареи"), FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = Ink });
        var chipText = new TextBlock { Text = "", FontSize = 10.5, Foreground = Muted };
        _ovBattChip = chipText;
        var chip = new Border { Background = CenterStyle.ChipBg, CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 4, 10, 4), Child = chipText };
        Grid.SetColumn(chip, 1);
        head.Children.Add(chip);
        sp.Children.Add(head);
        _ovBatt = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
        sp.Children.Add(_ovBatt);
        return PanelCard(sp);
    }

    private FrameworkElement BuildTopProcessesPanel()
    {
        var sp = new StackPanel();
        var head = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(new TextBlock { Text = Loc.T("Топ процессов"), FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = Ink });
        var link = new Button { Content = Loc.T("Все процессы"), Foreground = Cyan, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Template = ActionButtonTemplate, Padding = new Thickness(0), Height = 20 };
        link.Click += (_, _) => SelectPage(2);
        Grid.SetColumn(link, 1);
        head.Children.Add(link);
        sp.Children.Add(head);
        _ovProc = new StackPanel { Margin = new Thickness(0, 2, 0, 0) };
        sp.Children.Add(_ovProc);
        return PanelCard(sp);
    }

    private static double[] BuildFpsSeries(double[] frameTimes)
    {
        if (frameTimes.Length == 0) return Array.Empty<double>();
        var result = new List<double>(frameTimes.Length);
        foreach (double ms in frameTimes)
            result.Add(ms > 0.05 && double.IsFinite(ms) ? Math.Round(1000.0 / ms, 1) : double.NaN);
        return result.ToArray();
    }

    private static FrameworkElement BuildOverviewBatteryRow(WirelessBatteryInfo b)
    {
        var row = new Grid { Margin = new Thickness(0, 6, 0, 6) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(b.Name) ? Loc.T("Устройство") : b.Name, FontSize = 12.5, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        double pct = b.Percent ?? 0;
        var track = new Border
        {
            Height = 4, Background = CenterStyle.Track, CornerRadius = new CornerRadius(2), VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 12, 0), ClipToBounds = true,
            Child = new Border { Height = 4, Width = 96 * Math.Clamp(pct, 0, 100) / 100.0, Background = Cyan, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left },
        };
        Grid.SetColumn(track, 1);
        row.Children.Add(track);
        var val = new TextBlock { Text = b.ReportsLevel ? $"{Fmt.N(pct)}%" : "—", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center, Width = 38, TextAlignment = TextAlignment.Right };
        Grid.SetColumn(val, 2);
        row.Children.Add(val);
        return row;
    }

    private void RefreshOverview()
    {
        if (_eqVal.Count == 0) return;
        var s = _last;
        string none = Loc.T("н/д");

        if (_eqVal.TryGetValue("gpu", out var gpuVal))
        {
            gpuVal.Text = s.GpuOk ? Fmt.N(s.GpuLoad) : "—";
            _eqUnit["gpu"].Visibility = s.GpuOk ? Visibility.Visible : Visibility.Collapsed;
            _eqAux["gpu"].Text = s.GpuOk ? (s.GpuTempOk ? $"{Fmt.N(s.GpuTemp)} °C" : none) : "—";
            _eqAux["gpu"].Foreground = s.GpuOk && s.GpuTempOk ? Good : Muted;
            _eqSpark["gpu"].ToolTip = s.GpuOk && !string.IsNullOrWhiteSpace(s.GpuTitle) ? s.GpuTitle : null;
            _eqSpark["gpu"].SetValues(s.GpuHistory);
        }
        if (_eqVal.TryGetValue("cpu", out var cpuVal))
        {
            cpuVal.Text = s.CpuLoadOk ? Fmt.N(s.CpuLoad) : "—";
            _eqUnit["cpu"].Visibility = s.CpuLoadOk ? Visibility.Visible : Visibility.Collapsed;
            _eqAux["cpu"].Text = s.CpuTempC is double ct ? $"{Fmt.N(ct)} °C" : none;
            _eqAux["cpu"].Foreground = s.CpuTempC is double ? Good : Muted;
            _eqSpark["cpu"].ToolTip = string.IsNullOrWhiteSpace(s.CpuName) ? null : s.CpuName;
            _eqSpark["cpu"].SetValues(s.CpuHistory);
        }
        if (_eqVal.TryGetValue("ram", out var ramVal))
        {
            ramVal.Text = s.RamTotalGb > 0 ? Fmt.N(s.RamLoadPercent) : "—";
            _eqUnit["ram"].Visibility = Visibility.Visible;
            _eqAux["ram"].Text = s.RamTotalGb <= 0 ? "—" : Loc.Format("{0:0.0} / {1:0.0} ГБ", s.RamUsedGb, s.RamTotalGb);
            _eqAux["ram"].Foreground = Muted;
            _eqSpark["ram"].ToolTip = string.IsNullOrWhiteSpace(s.RamSpeedText) ? null : s.RamSpeedText;
            if (s.RamTotalGb > 0) _ramHist.Add(s.RamLoadPercent);
            if (_ramHist.Count > 60) _ramHist.RemoveRange(0, _ramHist.Count - 60);
            _eqSpark["ram"].SetValues(_ramHist.ToArray());
        }

        // FPS-герой.
        _ovFpsVal!.Text = s.FpsOk ? Fmt.N(s.Fps) : "—";
        _ovFpsSub!.Text = s.FpsOk
            ? JoinParts(s.FrametimeMs is double ft ? Loc.Format("кадр {0:0.0} мс", ft) : "", string.IsNullOrWhiteSpace(s.BottleneckLabel) ? "" : Loc.Format("ограничивает: {0}", Loc.T(s.BottleneckLabel)))
            : "";
        string game = s.FpsOk && !string.IsNullOrWhiteSpace(s.FpsLabel) ? s.FpsLabel : Loc.T("нет активной игры");
        _ovFpsGame!.Text = game.Length > 36 ? game[..36] : game;
        var fpsSeries = BuildFpsSeries(s.FrametimeHistory);
        _ovFpsChart!.SetValues(fpsSeries);
        _ovFpsChart.MinValue = double.NaN;
        _ovFpsEmpty!.Visibility = fpsSeries.Length < 2 ? Visibility.Visible : Visibility.Collapsed;
        _ovLow1!.Text = s.Low1Fps is double low ? $"{Fmt.N(low)} FPS" : "—";
        _ovWorst!.Text = s.WorstFrameMs is double worst ? Loc.Format("{0:0.0} мс", worst) : "—";
        _ovStutters!.Text = s.FpsOk ? Fmt.N(s.StutterCountDelta) : "—";
        _ovBottleneck!.Text = s.FpsOk && !string.IsNullOrWhiteSpace(s.BottleneckLabel) ? Loc.T(s.BottleneckLabel) : "—";

        // Колонка кулера.
        bool fanOk = s.GpuOk && s.GpuFanCount > 0;
        _ovFanMain!.Text = fanOk ? FanSpeedMainText(s.GpuFanPercent, s.GpuFanRpm, s.GpuFanRpmKnown) : "—";
        _ovFanMain.ToolTip = fanOk && !s.GpuFanRpmKnown ? Loc.T("Датчик оборотов недоступен") : null;
        double pct = fanOk ? Math.Clamp(s.GpuFanPercent, 0, 100) : 0;
        _ovFanFill!.Width = FanTrackWidth * pct / 100.0;
        if (_ovFan != null)
        {
            _ovFan.Rpm = fanOk ? (s.GpuFanRpmKnown ? s.GpuFanRpm : 580 + pct * 20) : 0;
            _ovFan.Spinning = _activeTab == 0 && IsVisible;
        }

        // Батареи.
        var battSig = string.Join("|", s.WirelessBatteries.Select(b => $"{b.Name}:{b.Percent}:{b.Status}"));
        if (battSig != _ovBattSig)
        {
            _ovBattSig = battSig;
            _ovBatt!.Children.Clear();
            _ovBattChip!.Text = s.WirelessBatteries.Count == 0 ? "—" : s.WirelessBatteries.Count.ToString(CultureInfo.InvariantCulture);
            if (s.WirelessBatteries.Count == 0)
                _ovBatt.Children.Add(new TextBlock { Text = Loc.T("Нет беспроводных устройств"), Foreground = Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 8) });
            foreach (var b in s.WirelessBatteries) _ovBatt.Children.Add(BuildOverviewBatteryRow(b));
        }

        // Топ процессов.
        var procList = s.TopProcesses.Take(5).ToArray();
        var procSig = string.Join("|", procList.Select(p => $"{p.Pid}:{p.CpuPercent:F1}:{p.RamWorkingSetMb:F0}:{p.GpuPercent}"));
        if (procSig != _ovProcSig)
        {
            _ovProcSig = procSig;
            _ovProc!.Children.Clear();
            if (procList.Length == 0)
                _ovProc.Children.Add(new TextBlock { Text = Loc.T("нет данных о процессах"), Foreground = Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 8) });
            foreach (var p in procList)
            {
                var row = new Grid { Margin = new Thickness(0, 5, 0, 5) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var nameCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                nameCol.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(p.DisplayName) ? p.Name : p.DisplayName, FontSize = 12.5, Foreground = Ink, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                nameCol.Children.Add(new TextBlock { Text = p.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? p.Name : p.Name + ".exe", FontSize = 10, Foreground = Muted, TextTrimming = TextTrimming.CharacterEllipsis });
                row.Children.Add(nameCol);
                var cpu = new TextBlock { Text = $"{Fmt.N(p.CpuPercent, "0.0")}% {Loc.T("ЦП")}", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center, Width = 82, TextAlignment = TextAlignment.Right };
                Grid.SetColumn(cpu, 1); row.Children.Add(cpu);
                var ram = new TextBlock { Text = SizeText(p.RamWorkingSetMb), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center, Width = 84, TextAlignment = TextAlignment.Right };
                Grid.SetColumn(ram, 2); row.Children.Add(ram);
                var gpu = new TextBlock { Text = p.GpuPercent is double g ? $"{Fmt.N(g, "0.0")}% {Loc.T("ГП")}" : "—", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center, Width = 82, TextAlignment = TextAlignment.Right };
                Grid.SetColumn(gpu, 3); row.Children.Add(gpu);
                _ovProc.Children.Add(row);
            }
        }
    }

    private static string JoinParts(params string[] parts) => string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));

    /// <summary>Причины троттлинга приходят одной строкой через «·»; переводится каждая отдельно.</summary>
    private static string ReasonList(string reasons)
    {
        var parts = reasons.Split('·', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(r => Loc.T(r)).ToArray();
        return parts.Length == 0 ? Loc.T("нет ограничений") : string.Join(" · ", parts);
    }
    private void Set(string key, string text) { if (_values.TryGetValue(key, out var tb)) tb.Text = text; }

    // ───────────────────────── Ember chrome helpers ─────────────────────────
    private static StackPanel Vital(string label, TextBlock value)
    {
        value.FontSize = 12.5;
        value.FontWeight = FontWeights.SemiBold;
        value.Foreground = Ink;
        value.VerticalAlignment = VerticalAlignment.Center;
        value.FontFamily = new FontFamily("Bahnschrift, Segoe UI");
        value.Text = "—";
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0) };
        sp.Children.Add(new TextBlock { Text = label, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        sp.Children.Add(value);
        return sp;
    }

    private static Border VitalSep() => new() { Width = 1, Height = 18, Background = CenterStyle.Line, Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center };

    private void UpdateVitals()
    {
        var s = _last;
        string none = Loc.T("н/д");
        _vitalGpu.Text = s.GpuOk ? JoinParts($"{Fmt.N(s.GpuLoad)}%", s.GpuTempOk ? $"{Fmt.N(s.GpuTemp)}°C" : none) : "—";
        _vitalCpu.Text = JoinParts(s.CpuLoadOk ? $"{Fmt.N(s.CpuLoad)}%" : none, s.CpuTempC is double ct ? $"{Fmt.N(ct)}°C" : none);
        _vitalFps.Text = s.FpsOk ? $"{Fmt.N(s.Fps)} FPS" : "—";
        _fpsDot.Fill = s.FpsOk ? Good : CenterStyle.Dim;
    }

    private sealed class BrandMarkElement : FrameworkElement
    {
        protected override void OnRender(DrawingContext dc)
        {
            double size = Math.Min(ActualWidth, ActualHeight);
            if (size <= 0) return;
            PulseEye.Themes.BrandMark.Draw(new PulseEye.Themes.Painter(dc, VisualTreeHelper.GetDpi(this).PixelsPerDip), 0, 0, size, CenterStyle.Brand);
        }
    }

    // ───────────────────────── Charts ─────────────────────────
    private static (string, object)[] Indexed(params string[] labels) => labels.Select((label, i) => (label, (object)i)).ToArray();
    private int _chartMetric, _chartMinutes = 5;
    private static readonly int[] ChartRanges = { 1, 5, 30 };
    private static readonly (HistoryMetric Metric, string Label, string Token)[] MetricCatalog =
    {
        (HistoryMetric.CpuLoad, "Нагрузка ЦП, %", "good"),
        (HistoryMetric.CpuTemp, "Температура ЦП, °C", "good"),
        (HistoryMetric.RamLoadPercent, "Занятость ОЗУ, %", "info"),
        (HistoryMetric.GpuLoad, "Нагрузка ГП, %", "accent"),
        (HistoryMetric.GpuTemp, "Температура ГП, °C", "accent"),
        (HistoryMetric.GpuClockMhz, "Частота ГП, МГц", "accent"),
        (HistoryMetric.GpuPower, "Мощность ГП, Вт", "accent"),
        (HistoryMetric.GpuFanPercent, "Кулер ГП, %", "accent"),
        (HistoryMetric.Fps, "FPS", "accent"),
        (HistoryMetric.FrametimeMs, "Время кадра, мс", "info"),
        (HistoryMetric.NetDownMbps, "Сеть, приём, Мбит/с", "info"),
        (HistoryMetric.NetUpMbps, "Сеть, отдача, Мбит/с", "info"),
        (HistoryMetric.PingMs, "Пинг, мс", "bad"),
    };

    private static Brush MetricBrush(string token) => token switch { "good" => Good, "info" => CenterStyle.Info, "bad" => Bad, _ => Amber };

    private FrameworkElement BuildCharts()
    {
        // Страница растягивается на высоту окна: слева список 13 показателей, справа —
        // панель выбранного показателя с отрезками 1/5/30 мин, графиком и статистикой.
        _metricButtons.Clear();
        _metricValues.Clear();
        _rangeButtons.Clear();
        _chartStats.Clear();
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var head = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(PageTitle(Loc.T("Графики"), Loc.T("История показателей за выбранный отрезок. Разрыв на линии — пауза в данных, а не ноль.")));
        var export = MakeButton("Экспорт CSV…", (_, _) => _ = ExportCsvAsync());
        export.VerticalAlignment = VerticalAlignment.Top;
        Grid.SetColumn(export, 1);
        head.Children.Add(export);
        root.Children.Add(head);

        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(214) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(body, 1);
        root.Children.Add(body);

        var list = new StackPanel();
        var listCard = new Border { Background = Panel, BorderBrush = Stroke, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(8) };
        for (int i = 0; i < MetricCatalog.Length; i++)
        {
            int index = i;
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = MetricBrush(MetricCatalog[i].Token), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            var label = new TextBlock { Text = Loc.T(MetricCatalog[i].Label), FontSize = 12, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(label, 1);
            row.Children.Add(label);
            var value = new TextBlock { Text = "—", FontSize = 11.5, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), FontFamily = new FontFamily("Bahnschrift, Segoe UI") };
            Grid.SetColumn(value, 2);
            row.Children.Add(value);
            _metricValues.Add(value);
            var b = new Button
            {
                Content = row, Height = 32, Padding = new Thickness(8, 0, 8, 0), Margin = new Thickness(0, 0, 0, 2),
                Background = Brushes.Transparent, BorderThickness = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand,
                Template = NavButtonTemplate(), HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            b.Click += (_, _) => { _chartMetric = index; RefreshCharts(); };
            _metricButtons.Add(b);
            list.Children.Add(b);
        }
        listCard.Child = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        body.Children.Add(listCard);

        var panel = new Border { Background = Panel, BorderBrush = Stroke, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 13, 16, 12) };
        Grid.SetColumn(panel, 2);
        body.Children.Add(panel);
        var pg = new Grid();
        pg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        pg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        pg.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 120 });
        pg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var title = new Grid();
        title.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        title.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var names = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(_chartName = new TextBlock { Text = "", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center });
        names.Children.Add(_chartValue = new TextBlock { Text = "", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Cyan, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        title.Children.Add(names);
        var ranges = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (int minutes in ChartRanges)
        {
            int m = minutes;
            var rb = new Button
            {
                Content = Loc.Format("{0} мин", minutes), Height = 26, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(2),
                FontSize = 11.5, Foreground = Ink, Background = CenterStyle.Panel2, BorderBrush = Stroke, BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand, Template = ActionButtonTemplate,
            };
            rb.Click += (_, _) => { _chartMinutes = m; RefreshCharts(); };
            _rangeButtons.Add(rb);
            ranges.Children.Add(rb);
        }
        Grid.SetColumn(ranges, 1);
        title.Children.Add(ranges);
        pg.Children.Add(title);

        _chartInfo = new TextBlock { Foreground = Muted, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 6) };
        Grid.SetRow(_chartInfo, 1);
        pg.Children.Add(_chartInfo);
        _chart = new MetricChart { MinHeight = 120 };
        Grid.SetRow(_chart, 2);
        pg.Children.Add(_chart);
        var stats = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        for (int i = 0; i < 4; i++)
        {
            stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var cell = new StackPanel();
            cell.Children.Add(new TextBlock { Text = Loc.T(new[] { "Минимум", "Среднее", "Максимум", "Последнее" }[i]), FontSize = 10.5, Foreground = Muted });
            var val = new TextBlock { Text = "—", FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Ink, Margin = new Thickness(0, 2, 0, 0), FontFamily = new FontFamily("Bahnschrift, Segoe UI") };
            _chartStats.Add(val);
            cell.Children.Add(val);
            Grid.SetColumn(cell, i);
            stats.Children.Add(cell);
        }
        Grid.SetRow(stats, 3);
        pg.Children.Add(stats);
        panel.Child = pg;
        return root;
    }

    private static string ChartUnit(HistoryMetric metric) => metric switch
    {
        HistoryMetric.CpuTemp or HistoryMetric.GpuTemp => "{0:0.#}°C",
        HistoryMetric.CpuLoad or HistoryMetric.RamLoadPercent or HistoryMetric.GpuLoad or HistoryMetric.GpuFanPercent => "{0:0.#}%",
        HistoryMetric.GpuClockMhz => "{0:0.#} МГц",
        HistoryMetric.GpuPower => "{0:0.#} Вт",
        HistoryMetric.FrametimeMs or HistoryMetric.PingMs => "{0:0.#} мс",
        HistoryMetric.NetDownMbps or HistoryMetric.NetUpMbps => "{0:0.#} Мбит/с",
        _ => "{0:0.#} FPS",
    };

    private static double? LiveMetric(SensorSnapshot s, HistoryMetric m) => m switch
    {
        HistoryMetric.CpuLoad => s.CpuLoadOk ? s.CpuLoad : null,
        HistoryMetric.CpuTemp => s.CpuTempC,
        HistoryMetric.RamLoadPercent => s.RamTotalGb > 0 ? s.RamLoadPercent : null,
        HistoryMetric.GpuLoad => s.GpuOk ? s.GpuLoad : null,
        HistoryMetric.GpuTemp => s.GpuTempOk ? s.GpuTemp : null,
        HistoryMetric.GpuClockMhz => s.GpuOk ? s.GpuClockMhz : null,
        HistoryMetric.GpuPower => s.GpuOk ? s.GpuPowerW : null,
        HistoryMetric.GpuFanPercent => s.GpuOk ? s.GpuFanPercent : null,
        HistoryMetric.Fps => s.FpsOk ? s.Fps : null,
        HistoryMetric.FrametimeMs => s.FpsOk ? s.FrametimeMs : null,
        HistoryMetric.NetDownMbps => s.NetDownMbps,
        HistoryMetric.NetUpMbps => s.NetUpMbps,
        HistoryMetric.PingMs => s.PingOk ? s.PingMs : null,
        _ => null,
    };

    private static StackPanel Labelled(string label, FrameworkElement input)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 16, 8) };
        sp.Children.Add(new TextBlock { Text = Loc.T(label), Foreground = Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        sp.Children.Add(input);
        return sp;
    }

    private void ChooseChart() => RefreshCharts();

    private void RefreshCharts()
    {
        if (_chart == null || _chartInfo == null) return;
        int mi = Math.Clamp(_chartMetric, 0, MetricCatalog.Length - 1);
        var item = MetricCatalog[mi];
        var metric = item.Metric;
        string unit = ChartUnit(metric);
        var window = TimeSpan.FromMinutes(_chartMinutes);
        var points = _journal.GetGraph(window, 600, metric);
        _chart.SetData(points, metric);
        _chart.InvalidateVisual();
        if (_chartName != null) _chartName.Text = Loc.T(item.Label);
        for (int i = 0; i < _metricButtons.Count; i++)
        {
            _metricButtons[i].Tag = i == mi ? "active" : "";
            _metricValues[i].Text = LiveMetric(_last, MetricCatalog[i].Metric) is { } live
                ? Loc.Format(ChartUnit(MetricCatalog[i].Metric), live)
                : "—";
        }
        for (int i = 0; i < _rangeButtons.Count; i++)
        {
            bool on = ChartRanges[i] == _chartMinutes;
            _rangeButtons[i].Background = on ? CenterStyle.ActiveBg : CenterStyle.Panel2;
            _rangeButtons[i].BorderBrush = on ? Cyan : Stroke;
        }
        var recordedStats = _journal.GetStats(window, metric);
        double? lastValid = recordedStats?.Last;
        if (_chartValue != null) _chartValue.Text = lastValid is { } lv ? Loc.Format(unit, lv) : "";
        // Среднее — по всем замерам отрезка: на графике остаются только крайние точки, и их среднее было бы завышено.
        string recorded = Loc.Format("В памяти хранится {0} мин истории.", _settings.HistoryMinutes);
        if (recordedStats is not { } stats)
        {
            _chartInfo.Text = (metric == HistoryMetric.PingMs && !_settings.PingEnabled
                ? Loc.T("Пинг не измеряется: включите его на вкладке «Web / Профили».")
                : Loc.T("За этот отрезок данных пока нет.")) + " " + recorded;
            foreach (var cell in _chartStats) cell.Text = "—";
            return;
        }
        double[] values = { stats.Min, stats.Average, stats.Max, lastValid ?? stats.Max };
        for (int i = 0; i < _chartStats.Count; i++) _chartStats[i].Text = Loc.Format(unit, values[i]);
        _chartInfo.Text = recorded;
    }

    private static double? MetricValue(HistorySample p, HistoryMetric m) => HistoryJournal.GetMetric(p, m);
    private sealed class MetricChart : FrameworkElement
    {
        private IReadOnlyList<HistorySample> _pts = Array.Empty<HistorySample>();
        private HistoryMetric _metric;
        public void SetData(IReadOnlyList<HistorySample> pts, HistoryMetric metric) { _pts = pts; _metric = metric; }
        /// <summary>Подпись оси времени. На отрезке от часа добавляются часы, иначе после 59:59 счёт начинался бы заново.</summary>
        internal static string AxisTime(double seconds, double totalSeconds) =>
            TimeSpan.FromSeconds(seconds).ToString(totalSeconds >= 3600 ? @"h\:mm\:ss" : @"mm\:ss", CultureInfo.InvariantCulture);
        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 40 || h < 40) return;
            var vals = _pts.Select(p => MetricValue(p, _metric)).ToList();
            var valid = vals.Where(v => v.HasValue).Select(v => v.GetValueOrDefault()).ToList();
            if (valid.Count == 0)
            {
                var empty = new FormattedText(Loc.T("Ожидание данных…"), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 14, Muted, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                dc.DrawText(empty, new Point((w - empty.Width) / 2, (h - empty.Height) / 2));
                return;
            }
            double padL = 54, padR = 16, padT = 18, padB = 28;
            double lo = valid.Min(), hi = valid.Max();
            if (hi - lo < 0.001) { hi += 1; lo = Math.Max(0, lo - 1); }
            double span = hi - lo; lo -= span * 0.08; hi += span * 0.08;
            var gridPen = new Pen(CenterStyle.ChartGrid, 1) { DashStyle = new DashStyle(new double[] { 3, 4 }, 0) };
            var axisPen = Muted;
            var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            for (int i = 0; i <= 4; i++)
            {
                double yy = padT + (h - padT - padB) * i / 4.0;
                dc.DrawLine(gridPen, new Point(padL, yy), new Point(w - padR, yy));
                double vv = hi - (hi - lo) * i / 4.0;
                var ft = new FormattedText(Fmt.N(vv, "0.#"), Loc.Culture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11, axisPen, dpi);
                dc.DrawText(ft, new Point(padL - ft.Width - 8, yy - ft.Height / 2));
            }
            if (_metric == HistoryMetric.Fps && 120 >= lo && 120 <= hi)
            {
                // Целевые 120 FPS: пунктир, как на макете Ember.
                double targetY = padT + (1 - (120 - lo) / (hi - lo)) * (h - padT - padB);
                var targetPen = new Pen(Muted, 1) { DashStyle = new DashStyle(new double[] { 4, 4 }, 0) };
                dc.DrawLine(targetPen, new Point(padL, targetY), new Point(w - padR, targetY));
                var targetText = new FormattedText("120 FPS", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10, axisPen, dpi);
                dc.DrawText(targetText, new Point(w - padR - targetText.Width, targetY - targetText.Height - 2));
            }
            var start = _pts[0].Timestamp; var end = _pts[^1].Timestamp; double totalSec = Math.Max(1, (end - start).TotalSeconds);
            // На узком графике (окно 620 DIP) пять подписей времени наезжают друг на друга — оставляем три.
            int timeDivisions = w < 560 ? 2 : 4;
            for (int i = 0; i <= timeDivisions; i++)
            {
                var text = AxisTime(totalSec * i / (double)timeDivisions, totalSec);
                var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11, axisPen, dpi);
                double xx = padL + (w - padL - padR) * i / (double)timeDivisions;
                dc.DrawText(ft, new Point(xx - ft.Width / 2, h - padB + 7));
            }
            var line = new StreamGeometry();
            var area = new StreamGeometry();
            Point last = default;
            double baseY = h - padB;
            using (var g = line.Open()) using (var ag = area.Open())
            {
                bool pen = false;
                double runEndX = 0;
                for (int i = 0; i < vals.Count; i++)
                {
                    if (!vals[i].HasValue)
                    {
                        // Разрыв данных: закрываем заливку только этого участка и начинаем следующий
                        // с новой фигуры — иначе через пропуск протягивалась бы ложная прямая и трапеция.
                        if (pen) { ag.LineTo(new Point(runEndX, baseY), true, false); pen = false; }
                        continue;
                    }
                    double x = padL + (w - padL - padR) * (totalSec <= 0 ? 0 : (_pts[i].Timestamp - start).TotalSeconds / totalSec);
                    double y = padT + (1 - (vals[i]!.Value - lo) / (hi - lo)) * (h - padT - padB);
                    var p = new Point(x, y);
                    if (!pen) { g.BeginFigure(p, false, false); ag.BeginFigure(new Point(x, baseY), true, true); ag.LineTo(p, true, false); pen = true; }
                    else { g.LineTo(p, true, true); ag.LineTo(p, true, true); }
                    runEndX = x; last = p;
                }
                if (pen) ag.LineTo(new Point(runEndX, baseY), true, false);
            }
            area.Freeze();
            Brush fill = new LinearGradientBrush(CenterStyle.WithAlpha(CenterStyle.Accent.Color, 96.0 / 255), CenterStyle.WithAlpha(CenterStyle.Accent.Color, 0), 90);
            dc.DrawGeometry(fill, null, area);
            line.Freeze();
            dc.DrawGeometry(null, new Pen(Cyan, 2) { LineJoin = PenLineJoin.Round }, line);
            if (!double.IsNaN(last.X)) dc.DrawEllipse(Ink, new Pen(Cyan, 2), last, 3.5, 3.5);
        }
    }

    // ───────────────────────── Processes ─────────────────────────
    private FrameworkElement BuildProcesses()
    {
        var panel = new DockPanel();
        var top = new StackPanel();
        top.Children.Add(PageTitle(Loc.T("Процессы"), Loc.T("Поиск по всем процессам. Наведите на имя, чтобы увидеть имя и PID.")));
        DockPanel.SetDock(top, Dock.Top);
        panel.Children.Add(top);

        var card = new Border { Background = Panel, BorderBrush = Stroke, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 10, 12, 10) };
        var dg = new DockPanel();

        // Верхняя строка карточки: поиск, сортировка, количество и «Показано N из M» — как в макете Ember.
        var toolbar = new DockPanel { Margin = new Thickness(2, 0, 2, 10) };
        _procStatus = new TextBlock { Foreground = Muted, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 4, 0) };
        DockPanel.SetDock(_procStatus, Dock.Right);
        toolbar.Children.Add(_procStatus);
        var bar = new WrapPanel();
        var search = new Grid { Width = 232, Margin = new Thickness(0, 0, 10, 6) };
        var box = new TextBox
        {
            Height = 30, Background = CenterStyle.Panel, Foreground = Ink, CaretBrush = Cyan, BorderBrush = Stroke, BorderThickness = new Thickness(1),
            Padding = new Thickness(30, 3, 8, 3), VerticalContentAlignment = VerticalAlignment.Center, FontSize = 12.5,
        };
        var hint = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        hint.Children.Add(new TextBlock { Text = "\uE721", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 12, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center });
        hint.Children.Add(new TextBlock { Text = Loc.T("Найти процесс"), FontSize = 12, Foreground = Muted, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        box.TextChanged += (_, _) =>
        {
            _procQuery = box.Text ?? "";
            hint.Visibility = string.IsNullOrEmpty(_procQuery) ? Visibility.Visible : Visibility.Collapsed;
            RefreshProcesses();
        };
        search.Children.Add(box);
        search.Children.Add(hint);
        bar.Children.Add(search);

        bar.Children.Add(new TextBlock { Text = Loc.T("Сортировка"), Foreground = Muted, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 6) });
        var seg = new Border { Background = CenterStyle.Panel2, CornerRadius = new CornerRadius(10), Padding = new Thickness(3), Margin = new Thickness(0, 0, 10, 6), VerticalAlignment = VerticalAlignment.Center };
        var segRow = new StackPanel { Orientation = Orientation.Horizontal };
        var sortTitles = new[] { "ЦП", "Память", "ГП" };
        var sortHints = new[] { "По загрузке ЦП", "По памяти", "По нагрузке ГП" };
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            var b = new Button
            {
                Content = Loc.T(sortTitles[i]), Height = 26, Padding = new Thickness(10, 0, 10, 0), FontSize = 11.5, Foreground = Ink,
                Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand, Template = ActionButtonTemplate, ToolTip = Loc.T(sortHints[i]),
            };
            b.Click += (_, _) => { _procSort = k; RefreshProcesses(); };
            _sortButtons.Add(b);
            segRow.Children.Add(b);
        }
        seg.Child = segRow;
        bar.Children.Add(seg);

        bar.Children.Add(new TextBlock { Text = Loc.T("Показывать процессов"), Foreground = Muted, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 6) });
        bar.Children.Add(Margin(Choice(56, () => _settings.TopProcessCount, v => _settings.TopProcessCount = (int)v,
            new[] { 5, 8, 10, 12, 16, 20 }.Append(_settings.TopProcessCount).Distinct().Order().Select(n => (Invariant(n), (object)n)).ToArray()), 0, 0, 0, 6));
        toolbar.Children.Add(bar);
        DockPanel.SetDock(toolbar, Dock.Top);
        dg.Children.Add(toolbar);

        var body = new StackPanel();
        body.Children.Add(ProcHeader());
        _procRows = new StackPanel();
        body.Children.Add(_procRows);
        dg.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        card.Child = dg;
        panel.Children.Add(card);
        return panel;
    }

    // PID — служебное поле, поэтому оно последнее: ЦП → Память → ГП → Видеопамять → PID.
    private static readonly double[] ProcCols = { 3.2, 1.0, 1.15, 1.0, 1.05, 0.9 };
    private static Grid ProcHeader()
    {
        var g = RowGrid(new[] { Loc.T("Процесс"), Loc.T("ЦП"), Loc.T("Память"), Loc.T("ГП"), Loc.T("Видеопамять"), "PID" }, true);
        g.Margin = new Thickness(8, 0, 14, 8);
        return g;
    }
    private static Grid RowGrid(string[] cells, bool header)
    {
        var g = new Grid();
        for (int i = 0; i < ProcCols.Length; i++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ProcCols[i], GridUnitType.Star) });
        for (int i = 0; i < cells.Length && i < ProcCols.Length; i++)
        {
            var tb = new TextBlock
            {
                Text = cells[i], Foreground = header ? Muted : Ink, FontSize = header ? 10.5 : 12.5,
                FontWeight = header ? FontWeights.SemiBold : FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = i == 0 ? TextAlignment.Left : TextAlignment.Right,
            };
            if (!header) tb.ToolTip = cells[i];
            Grid.SetColumn(tb, i);
            g.Children.Add(tb);
        }
        return g;
    }

    private static Border ProcRowElement(string name, string exe, string[] values, string tip)
    {
        var g = new Grid();
        for (int i = 0; i < ProcCols.Length; i++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ProcCols[i], GridUnitType.Star) });
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(new TextBlock { Text = name, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Ink, TextTrimming = TextTrimming.CharacterEllipsis });
        left.Children.Add(new TextBlock { Text = exe, FontSize = 10.5, Foreground = Muted, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) });
        g.Children.Add(left);
        for (int i = 0; i < values.Length && i + 1 < ProcCols.Length; i++)
        {
            var tb = new TextBlock { Text = values[i], FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Ink, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(tb, i + 1);
            g.Children.Add(tb);
        }
        return new Border { Child = g, Padding = new Thickness(8, 8, 14, 8), BorderBrush = CenterStyle.Line, BorderThickness = new Thickness(0, 0, 0, 1), Background = Brushes.Transparent, ToolTip = tip };
    }

    internal static List<ProcessUsage> ProcessRows(SensorSnapshot s, int sort, string search, int limit,
        out List<ProcessUsage> all, out List<ProcessUsage> filtered)
    {
        // Каждая сортировка берёт свой список лидеров, а недостающие показатели добираются из двух других по PID.
        var main = sort switch { 1 => s.TopProcessesRam, 2 => s.TopProcessesGpu, _ => s.TopProcesses };
        if (search.Trim().Length > 0 && s.AllProcesses.Count > 0)
            main = sort switch
            {
                1 => s.AllProcesses.OrderByDescending(p => p.RamWorkingSetMb).ToArray(),
                2 => s.AllProcesses.OrderByDescending(p => p.GpuPercent).ThenByDescending(p => p.VramMb).ToArray(),
                _ => s.AllProcesses
            };
        var gpuByPid = s.TopProcesses.Concat(s.TopProcessesRam).Concat(s.TopProcessesGpu).Where(p => p.GpuPercent.HasValue || p.VramMb.HasValue)
            .GroupBy(p => p.Pid).ToDictionary(g => g.Key, g => g.First());
        all = main.Select(p => p.GpuPercent.HasValue || !gpuByPid.TryGetValue(p.Pid, out var g) ? p : p with { GpuPercent = g.GpuPercent, VramMb = g.VramMb }).ToList();
        string query = search.Trim();
        filtered = query.Length == 0 ? all : all.Where(p => p.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || (p.DisplayName ?? "").Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        return filtered.Take(Math.Clamp(limit, 1, 20)).ToList();
    }

    private void RefreshProcesses()
    {
        if (_procRows == null || _procStatus == null) return;
        for (int i = 0; i < _sortButtons.Count; i++)
        {
            bool on = i == _procSort;
            _sortButtons[i].Background = on ? CenterStyle.ActiveBg : Brushes.Transparent;
            _sortButtons[i].BorderBrush = on ? Cyan : Brushes.Transparent;
        }
        var s = _last;
        var rows = ProcessRows(s, _procSort, _procQuery, _settings.TopProcessCount, out var all, out var filtered);
        _procRows.Children.Clear();
        if (all.Count == 0)
        {
            _procRows.Children.Add(new TextBlock { Text = Loc.T("Нет данных: счётчики процессов ещё прогреваются или недоступны."), Foreground = Muted, Margin = new Thickness(8, 14, 8, 14), TextWrapping = TextWrapping.Wrap });
            _procStatus.Text = "";
            return;
        }
        foreach (var p in rows)
        {
            var name = string.IsNullOrWhiteSpace(p.DisplayName) ? p.Name : p.DisplayName;
            bool sameName = all.Count(r => (string.IsNullOrWhiteSpace(r.DisplayName) ? r.Name : r.DisplayName.Trim()) == name.Trim()) > 1;
            _procRows.Children.Add(ProcRowElement(name, sameName ? $"{p.Name}.exe · {name}" : $"{p.Name}.exe", new[]
            {
                $"{Fmt.N(p.CpuPercent, "0.0")}%",
                SizeText(p.RamWorkingSetMb),
                p.GpuPercent is double gp ? $"{Fmt.N(gp, "0.0")}%" : s.ProcessGpuAvailable ? "0%" : Loc.T("н/д"),
                p.VramMb is double vr ? SizeText(vr) : s.ProcessGpuAvailable ? "—" : Loc.T("н/д"),
                p.Pid.ToString(CultureInfo.InvariantCulture),
            }, Loc.Format("{0} · {1}.exe · PID {2}", name, p.Name, p.Pid)));
        }
        _procStatus.Text = Loc.Format("Показано {0} из {1}", rows.Count, filtered.Count);
        _procStatus.ToolTip = Loc.Format("Обновлено в {0:HH:mm:ss}", s.Time) + (s.ProcessGpuAvailable ? "" : " · " + Loc.T("Windows не отдаёт нагрузку ГП по процессам"));
    }

    private static string SizeText(double megabytes) =>
        megabytes >= 1024 ? Loc.Format("{0:0.00} ГБ", megabytes / 1024) : Loc.Format("{0:0} МБ", megabytes);

    // ───────────────────────── Reports & Autopsy & A/B Diff ─────────────────────────
    private ComboBox? _cmpBoxA, _cmpBoxB;
    private TextBlock? _cmpResult, _cmpChipText;
    private StackPanel? _cmpTable;
    private Border? _cmpCard, _cmpChip;
    private string _cmpSig = "", _reportsSig = "";
    private Button? _endSessionButton, _exportMdButton, _exportJsonButton, _clearReportsButton;
    /// <summary>Выбранные для сравнения отчёты. null — пользователь ещё не выбирал, сравниваются две последние сессии.</summary>
    private string? _cmpIdA, _cmpIdB;
    private bool _fillingCmp;

    private FrameworkElement BuildReports()
    {
        var panel = new DockPanel();
        var top = new StackPanel();
        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(PageTitle(Loc.T("Сессии"), Loc.T("Автоматические отчёты о кадрах, просадках и температурах. Сравнивайте две сессии одной игры.")));
        _endSessionButton = MakeButton("Завершить текущую сессию", async (_, _) =>
            {
                _endSessionButton!.IsEnabled = false;
                var ended = await Task.Run(() => _sessions.EndSession());
                RefreshReports();
                if (ended != null && ended.DurationSeconds < SessionAnalyzer.MinStoredSeconds)
                    MessageBox.Show(this, Loc.Format("Сессия короче {0} с, поэтому отчёт не сохранён.", (int)SessionAnalyzer.MinStoredSeconds), "PulseEye", MessageBoxButton.OK, MessageBoxImage.Information);
            });
        _exportMdButton = MakeButton("Экспорт отчётов .md…", (_, _) => _ = ExportReportsAsync());
        _exportJsonButton = MakeButton("Экспорт JSON…", (_, _) => _ = ExportReportsJsonAsync());
        _clearReportsButton = MakeButton("Очистить историю", (_, _) =>
            {
                if (MessageBox.Show(this, Loc.T("Удалить сохранённые отчёты игровых сессий?"), "PulseEye", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                _sessions.ClearReports();
                RefreshReports();
            });
        var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(16, 0, 0, 0), MaxWidth = 560 };
        actions.Children.Add(_endSessionButton);
        var retry = MakeButton("Повторить запись", async (_, _) =>
        {
            await Task.Run(() => _sessions.RetrySave());
            RefreshReports();
        });
        actions.Children.Add(retry);
        _syncers.Add(() => retry.Visibility = _sessions.LastError == null ? Visibility.Collapsed : Visibility.Visible);
        actions.Children.Add(MakeButton("Отслеживание сессий…", (_, _) => ShowSessionTrackingDialog()));
        actions.Children.Add(_clearReportsButton);
        actions.Children.Add(_exportMdButton);
        actions.Children.Add(_exportJsonButton);
        foreach (FrameworkElement b in actions.Children) b.Margin = new Thickness(0, 0, 8, 8);
        Grid.SetColumn(actions, 1);
        head.Children.Add(actions);
        top.Children.Add(head);

        // Панель сравнения A vs B (мини-CapFrameX)
        var cmpCard = new Border { Background = Panel, BorderBrush = Stroke, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 2, 0, 10) };
        var csp = new StackPanel();
        var chead = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        _cmpChip = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 2, 8, 2), Background = CenterStyle.ChipBg, BorderBrush = Stroke, BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center };
        _cmpChipText = new TextBlock { FontSize = 11, Foreground = Good };
        _cmpChip.Child = _cmpChipText;
        DockPanel.SetDock(_cmpChip, Dock.Right);
        chead.Children.Add(_cmpChip);
        chead.Children.Add(new TextBlock { Text = Loc.T("Сравнение A → B:"), Foreground = Cyan, FontWeight = FontWeights.Bold, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center });
        csp.Children.Add(chead);
        var crow = new WrapPanel();
        _cmpBoxA = Combo(290);
        _cmpBoxB = Combo(290);
        _cmpBoxA.SelectionChanged += (_, _) => ChooseComparison();
        _cmpBoxB.SelectionChanged += (_, _) => ChooseComparison();
        crow.Children.Add(_cmpBoxA);
        crow.Children.Add(new TextBlock { Text = "  →  ", Foreground = Muted, VerticalAlignment = VerticalAlignment.Center });
        crow.Children.Add(_cmpBoxB);
        csp.Children.Add(crow);
        _cmpTable = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        csp.Children.Add(_cmpTable);
        _cmpResult = new TextBlock { Foreground = Muted, FontSize = 12, Margin = new Thickness(0, 7, 0, 0), TextWrapping = TextWrapping.Wrap };
        csp.Children.Add(_cmpResult);
        cmpCard.Child = csp;
        _cmpCard = cmpCard;
        top.Children.Add(cmpCard);

        _reportStatus = new TextBlock { Foreground = Muted, FontSize = 12, Margin = new Thickness(2, 0, 0, 8), TextWrapping = TextWrapping.Wrap };
        top.Children.Add(_reportStatus);
        _ignoredStatusText = new TextBlock { Foreground = Muted, FontSize = 12, Margin = new Thickness(2, 0, 0, 8), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
        top.Children.Add(_ignoredStatusText);
        DockPanel.SetDock(top, Dock.Top);
        panel.Children.Add(top);
        _reportRows = new StackPanel();
        panel.Children.Add(new ScrollViewer { Content = _reportRows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        return panel;
    }

    private void ChooseComparison()
    {
        if (_fillingCmp) return;
        _cmpIdA = _cmpBoxA?.SelectedValue as string;
        _cmpIdB = _cmpBoxB?.SelectedValue as string;
        UpdateComparison(_sessions.GetReports());
    }

    private void FillComparison(IReadOnlyList<SessionReport> reps)
    {
        if (_cmpBoxA == null || _cmpBoxB == null) return;
        _fillingCmp = true;
        try
        {
            foreach (var box in new[] { _cmpBoxA, _cmpBoxB })
            {
                box.Items.Clear();
                foreach (var r in reps)
                    box.Items.Add(new ComboBoxItem { Content = $"{r.AppName} · {Fmt.DayTime(r.StartLocal)} ({Fmt.N(r.AvgFps)} FPS)", Tag = r.Id });
            }
            if (reps.Count < 2) return;
            // По умолчанию сравниваем две последние сессии одной игры; если такой пары нет — вторую
            // оставляем пустой и просим выбрать, а не подставляем чужую игру.
            var (defA, defB) = SessionComparer.DefaultPair(reps);
            _cmpBoxA.SelectedValue = reps.Any(r => r.Id == _cmpIdA) ? _cmpIdA : defA?.Id;
            _cmpBoxB.SelectedValue = reps.Any(r => r.Id == _cmpIdB) ? _cmpIdB : defB?.Id;
        }
        finally { _fillingCmp = false; }
    }

    private void UpdateComparison(IReadOnlyList<SessionReport> reps)
    {
        if (_cmpResult == null) return;
        _cmpResult.Foreground = Muted;
        _cmpResult.Inlines.Clear();
        _cmpTable?.Children.Clear();
        if (_cmpChip != null) _cmpChip.Visibility = Visibility.Collapsed;
        if (reps.Count < 2)
            _cmpResult.Text = Loc.Format("Нужно два сохранённых отчёта, чтобы сравнить «до» и «после». Сейчас: {0}.", reps.Count);
        else if (_cmpBoxA?.SelectedValue is not string || _cmpBoxB?.SelectedValue is not string)
            _cmpResult.Text = Loc.T("Выберите две сессии одной игры для честного сравнения.");
        else
        {
            var a = reps.FirstOrDefault(r => r.Id == _cmpBoxA?.SelectedValue as string);
            var b = reps.FirstOrDefault(r => r.Id == _cmpBoxB?.SelectedValue as string);
            if (a == null || b == null || a.Id == b.Id) { _cmpResult.Text = Loc.T("Выберите две разные сессии для сравнения."); return; }
            var diff = SessionComparer.Compare(a, b);
            bool same = SessionComparer.SameApp(a, b);
            if (_cmpChip != null && _cmpChipText != null)
            {
                _cmpChip.Visibility = Visibility.Visible;
                _cmpChipText.Text = same ? Loc.T("одна игра") : Loc.T("разные игры");
                _cmpChipText.Foreground = same ? Good : Amber;
            }
            if (_cmpTable != null)
            {
                const string none = "—";
                string Pct(double p) => (p > 0 ? "↑ " : "↓ ") + Fmt.N(Math.Abs(p), "0") + "%";
                _cmpTable.Children.Add(BuildCmpRow(Loc.T("Метрика"), "A", "B", Loc.T("Разница"), Muted, true));
                double avgPct = a.AvgFps > 0.1 ? (b.AvgFps - a.AvgFps) * 100.0 / a.AvgFps : 0;
                _cmpTable.Children.Add(BuildCmpRow(Loc.T("Средний FPS"), $"{Fmt.N(a.AvgFps, "0.0")} FPS", $"{Fmt.N(b.AvgFps, "0.0")} FPS",
                    same && Math.Abs(avgPct) >= 0.5 ? Pct(avgPct) : none,
                    !same || Math.Abs(avgPct) < 0.5 ? Muted : avgPct > 0 ? Good : Bad, false));
                double? lowPct = a.Low1Fps is double la && b.Low1Fps is double lb && la > 0.1 ? (lb - la) * 100.0 / la : null;
                _cmpTable.Children.Add(BuildCmpRow("1% low",
                    a.Low1Fps is double l1 ? $"{Fmt.N(l1, "0")} FPS" : none,
                    b.Low1Fps is double l2 ? $"{Fmt.N(l2, "0")} FPS" : none,
                    same && lowPct is double lp && Math.Abs(lp) >= 0.5 ? Pct(lp) : none,
                    !same || lowPct is null || Math.Abs(lowPct.Value) < 0.5 ? Muted : lowPct > 0 ? Good : Bad, false));
                double? worstPct = a.WorstFrameMs is double wa && b.WorstFrameMs is double wb && wa > 0.05 ? (wb - wa) * 100.0 / wa : null;
                _cmpTable.Children.Add(BuildCmpRow(Loc.T("Худший кадр"),
                    a.WorstFrameMs is double w1 ? Loc.Format("{0:0.0} мс", w1) : none,
                    b.WorstFrameMs is double w2 ? Loc.Format("{0:0.0} мс", w2) : none,
                    same && worstPct is double wp && Math.Abs(wp) >= 0.5 ? Pct(wp) : none,
                    !same || worstPct is null || Math.Abs(worstPct.Value) < 0.5 ? Muted : worstPct < 0 ? Good : Bad, false));
                int sd = b.StutterCount - a.StutterCount;
                _cmpTable.Children.Add(BuildCmpRow(Loc.T("Статтеры"), a.StutterCount.ToString(), b.StutterCount.ToString(),
                    same && sd != 0 ? (sd > 0 ? "↑ " : "↓ ") + Math.Abs(sd) : none,
                    Muted, false));
                if (a.DurationSeconds > 0 && b.DurationSeconds > 0)
                {
                    double ra = a.StutterCount * 60.0 / a.DurationSeconds;
                    double rb = b.StutterCount * 60.0 / b.DurationSeconds;
                    _cmpTable.Children.Add(BuildCmpRow(Loc.T("Статтеры") + " / 60 s", Fmt.N(ra, "0.###"), Fmt.N(rb, "0.###"),
                        same ? Fmt.N(rb - ra, "+0.###;-0.###;0") : none,
                        !same || ra == rb ? Muted : rb < ra ? Good : Bad, false));
                }
                double? td = a.GpuTempMaxC is double ta && b.GpuTempMaxC is double tb ? Math.Round(tb - ta, 1) : null;
                _cmpTable.Children.Add(BuildCmpRow(Loc.T("Темп. ГП макс."),
                    a.GpuTempMaxC is double t1 ? $"{Fmt.N(t1, "0")} °C" : none,
                    b.GpuTempMaxC is double t2 ? $"{Fmt.N(t2, "0")} °C" : none,
                    td is double dv && Math.Abs(dv) >= 0.5 ? (dv > 0 ? "↑ " : "↓ ") + Fmt.N(Math.Abs(dv), "0.0") + " °C" : none,
                    !same || td is null || Math.Abs(td.Value) < 0.5 ? Muted : td < 0 ? Good : Bad, false));
                // Абсолютные числа и длительность остаются в строке «Троттлинг»; оценка (цвет и разница)
                // выносится в отдельную строку доли времени под ограничением — число эпизодов само по себе
                // не говорит о тяжести, когда сессии разной длины (см. Start-Here, пункт 16).
                _cmpTable.Children.Add(BuildCmpRow(Loc.T("Троттлинг"),
                    a.ThrottleEvents > 0 ? Loc.Format("{0} раз · {1}", a.ThrottleEvents, Fmt.Duration(a.ThrottleSeconds)) : Loc.T("нет"),
                    b.ThrottleEvents > 0 ? Loc.Format("{0} раз · {1}", b.ThrottleEvents, Fmt.Duration(b.ThrottleSeconds)) : Loc.T("нет"),
                    a.ThrottleEvents == b.ThrottleEvents ? Loc.T("без изменений")
                        : (b.ThrottleEvents < a.ThrottleEvents ? "↓ " : "↑ ") + Math.Abs(b.ThrottleEvents - a.ThrottleEvents),
                    Muted, false));
                var throttle = SessionComparer.CompareThrottle(a, b);
                _cmpTable.Children.Add(BuildCmpRow(Loc.T("Доля троттлинга"),
                    a.ThrottleTimeSharePercent is double shareA ? Fmt.N(shareA, "0.0") + "%" : none,
                    b.ThrottleTimeSharePercent is double shareB ? Fmt.N(shareB, "0.0") + "%" : none,
                    same && throttle is { } thrDelta && Math.Abs(thrDelta.DeltaPercentPoints) >= 0.1
                        ? (thrDelta.DeltaPercentPoints < 0 ? "↓ " : "↑ ") + Fmt.N(Math.Abs(thrDelta.DeltaPercentPoints), "0.0") + "%"
                        : none,
                    same && throttle is { } thrTone && Math.Abs(thrTone.DeltaPercentPoints) >= 0.1 ? (thrTone.Tone == SessionVerdictTone.Better ? Good : Bad) : Muted, false));
            }
            if (!same)
                _cmpResult.Text = Loc.Format("Разные игры: FPS и 1% low не сравниваются. Температура ГП: {0} → {1} °C.",
                    a.GpuTempMaxC is double ga ? Fmt.N(ga, "0") : "—", b.GpuTempMaxC is double gb ? Fmt.N(gb, "0") : "—");
            else
            {
                double fpsChange = a.AvgFps > 0.1 ? (b.AvgFps - a.AvgFps) * 100.0 / a.AvgFps : 0;
                _cmpResult.Text = Math.Abs(fpsChange) < 0.5
                    ? Loc.T("Средний FPS не изменился. Смотрите на 1% low и статтеры: они показывают плавность.")
                    : Loc.Format("Сессия B {0} в среднем на {1}%. 1% low: {2} → {3} FPS.",
                        fpsChange > 0 ? Loc.T("быстрее") : Loc.T("медленнее"), Fmt.N(Math.Abs(fpsChange), "0"),
                        a.Low1Fps is double l1 ? Fmt.N(l1, "0") : "—", b.Low1Fps is double l2 ? Fmt.N(l2, "0") : "—");
            }
        }
    }

    private Border BuildCmpRow(string label, string aText, string bText, string deltaText, Brush deltaBrush, bool header)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(118) });
        TextBlock Cell(string t, int col, bool right, Brush fg, bool bold, double size)
        {
            var tb = new TextBlock { Text = t, Foreground = fg, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            if (right) { tb.TextAlignment = TextAlignment.Right; tb.HorizontalAlignment = HorizontalAlignment.Right; }
            Grid.SetColumn(tb, col);
            return tb;
        }
        g.Children.Add(Cell(label, 0, false, header ? Muted : Ink, header, header ? 10.5 : 12));
        g.Children.Add(Cell(aText, 1, true, header ? Muted : Ink, !header, header ? 10.5 : 12.5));
        g.Children.Add(Cell(bText, 2, true, header ? Muted : Ink, !header, header ? 10.5 : 12.5));
        g.Children.Add(Cell(deltaText, 3, true, header ? Muted : deltaBrush, !header, header ? 10.5 : 12));
        return new Border { Child = g, Padding = new Thickness(0, header ? 0 : 6, 0, 6), BorderBrush = Stroke, BorderThickness = new Thickness(0, 0, 0, 1) };
    }

    private void RefreshReports()
    {
        if (_reportRows == null || _reportStatus == null) return;
        var reps = _sessions.GetReports();
        var s = _last;
        string active = _sessions.HasActiveSession
            ? Loc.Format("Активная сессия: {0} · {1} · отчёт сохранится сам после выхода из игры.",
                string.IsNullOrWhiteSpace(s.FpsLabel) ? Loc.T("игра") : s.FpsLabel,
                s.FpsOk ? Loc.Format("сейчас {0:0} FPS", s.Fps) : Loc.T("кадров пока нет"))
            : reps.Count == 0
                ? Loc.T("Запустите игру с помощником датчиков. Первая сессия появится здесь.")
                : Loc.T("Активной игры сейчас нет. Запустите игру при работающем помощнике датчиков, и отчёт появится автоматически.");
        _reportStatus.Text = _sessions.HasActiveSession || reps.Count == 0 ? active : active + "\n" + Loc.Format("Сохранено отчётов: {0}.", reps.Count);
        if (_sessions.LastError is { } failure)
            _reportStatus.Text = Loc.T("Отчёты не записаны") + " · " + failure;
        if (_endSessionButton != null) _endSessionButton.IsEnabled = _sessions.HasActiveSession;
        bool hasReports = reps.Count > 0;
        if (_exportMdButton != null) _exportMdButton.IsEnabled = hasReports;
        if (_exportJsonButton != null) _exportJsonButton.IsEnabled = hasReports;
        if (_clearReportsButton != null) _clearReportsButton.IsEnabled = hasReports;
        // Сравнение имеет смысл только с двумя отчётами; без них карточку не показываем.
        if (_cmpCard != null) _cmpCard.Visibility = reps.Count >= 2 ? Visibility.Visible : Visibility.Collapsed;
        if (_ignoredStatusText != null)
        {
            string ignoredList = string.Join(", ", _settings.IgnoredSessionApps);
            _ignoredStatusText.Text = ignoredList.Length == 0 ? "" : Loc.Format("Не отслеживаются: {0}", ignoredList);
            _ignoredStatusText.Visibility = ignoredList.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        // Список меняется, только когда завершается или удаляется сессия: без причины строки не пересоздаём.
        string sig = string.Join("|", reps.Select(r => r.Id));
        if (sig != _cmpSig)
        {
            _cmpSig = sig;
            FillComparison(reps);
            UpdateComparison(reps);
        }
        if (_reportRows.Children.Count > 0 && sig == _reportsSig) return;
        _reportsSig = sig;
        _reportRows.Children.Clear();
        if (reps.Count == 0)
            return;
        var grid = new UniformGrid { Columns = 2 };
        foreach (var r in reps.Take(MaxReportCards)) grid.Children.Add(BuildReportCard(r));
        _reportRows.Children.Add(grid);
        if (reps.Count > MaxReportCards)
            _reportRows.Children.Add(new TextBlock { Text = Loc.Format("Показаны последние {0} из {1}. Остальные есть в экспорте.", MaxReportCards, reps.Count), Foreground = Muted, FontSize = 12, Margin = new Thickness(4, 2, 0, 8) });
    }

    private const int MaxReportCards = 12;

    /// <summary>
    /// Диалог «Отслеживание сессий»: список приложений из последних сессий и уже отключённых.
    /// Отметка снимает приложение с отслеживания: его отчёты удаляются, активная сессия закрывается
    /// без сохранения, новые кадры и снимки FPS от него игнорируются.
    /// </summary>
    private void ShowSessionTrackingDialog()
    {
        var ignored = new HashSet<string>(_settings.IgnoredSessionApps, StringComparer.OrdinalIgnoreCase);
        var recent = _sessions.GetReports();
        var apps = new List<string>();
        foreach (var r in recent)
            if (!string.IsNullOrWhiteSpace(r.AppName) && !apps.Contains(r.AppName, StringComparer.OrdinalIgnoreCase)) apps.Add(r.AppName);
        foreach (var name in _settings.IgnoredSessionApps)
            if (!apps.Contains(name, StringComparer.OrdinalIgnoreCase)) apps.Add(name);

        var dlg = new Window
        {
            Title = Loc.T("Отслеживание сессий"),
            Owner = this,
            Width = 540,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Background = Bg,
            Foreground = Ink,
            ShowInTaskbar = false,
        };
        dlg.SourceInitialized += (_, _) =>
        {
            IntPtr handle = new WindowInteropHelper(dlg).Handle;
            if (handle != IntPtr.Zero) Native.UseDarkTitleBar(handle);
        };
        var root = new StackPanel { Margin = Th(22, 16, 22, 16) };
        root.Children.Add(new TextBlock
        {
            Text = Loc.T("Отметьте игры и программы, которые не нужно записывать в сессии. Их отчёты будут удалены из истории, а новые сессии перестанут создаваться. Снимите отметку, чтобы снова включить отслеживание."),
            Foreground = Muted, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = Th(0, 0, 0, 12),
        });
        var rows = new StackPanel();
        var boxes = new List<(string App, CheckBox Box)>();
        if (apps.Count == 0)
            rows.Children.Add(new TextBlock { Text = Loc.T("Пока нет сохранённых сессий и отключённых приложений."), Foreground = Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap });
        foreach (var app in apps)
        {
            var last = recent.FirstOrDefault(r => string.Equals(r.AppName, app, StringComparison.OrdinalIgnoreCase));
            string label = last != null ? $"{app} · {Fmt.DayTime(last.StartLocal)}" : app;
            var box = CheckRow(label, ignored.Contains(app));
            boxes.Add((app, box));
            rows.Children.Add(box);
        }
        root.Children.Add(new ScrollViewer { Content = rows, MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = Th(0, 0, 0, 14) });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(Margin(MakeButton("Отменить", (_, _) => dlg.Close()), 0, 0, 8, 0));
        buttons.Children.Add(MakeButton("Применить", (_, _) =>
        {
            _settings.IgnoredSessionApps = boxes.Where(b => b.Box.IsChecked == true).Select(b => b.App).ToList();
            _settings.Normalize();
            _sessions.SetIgnoredApps(_settings.IgnoredSessionApps);
            _apply();
            dlg.Close();
            RefreshReports();
        }));
        root.Children.Add(buttons);
        dlg.Content = root;
        dlg.ShowDialog();
    }

    private static Border BuildReportCard(SessionReport r)
    {
        const string none = "—";
        var sp = new StackPanel();
        var hdr = new Grid();
        hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        hdr.Children.Add(new TextBlock { Text = r.AppName, FontSize = 17, FontWeight = FontWeights.Bold, Foreground = Ink, TextTrimming = TextTrimming.CharacterEllipsis });
        var when = new TextBlock { Text = $"{Fmt.DayTime(r.StartLocal)} — {r.EndLocal:HH:mm} · {Fmt.Duration(r.DurationSeconds)}", Foreground = Muted, FontSize = 12, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(when, 1);
        hdr.Children.Add(when);
        sp.Children.Add(hdr);
        var stats = new UniformGrid { Columns = 3, Margin = new Thickness(0, 10, 0, 0) };
        foreach (var (label, value, accent) in new[]
        {
            (Loc.T("Средний FPS"), r.AvgFps > 0 ? Fmt.N(r.AvgFps, "0.0") : none, true),
            (Loc.T("Минимум FPS (секунда)"), r.MinFps > 0 ? Fmt.N(r.MinFps, "0.0") : none, false),
            ("1% low", r.Low1Fps is double low ? Fmt.N(low, "0.0") : none, false),
            (Loc.T("Худший кадр"), r.WorstFrameMs is double worst ? Loc.Format("{0:0.0} мс", worst) : none, false),
            (Loc.T("Темп. ГП макс."), r.GpuTempMaxC is double hot ? $"{Fmt.N(hot)}°C" : none, false),
            (Loc.T("Троттлинг"), r.ThrottleEvents > 0 ? Loc.Format("{0} раз · {1}", r.ThrottleEvents, Fmt.Duration(r.ThrottleSeconds)) : Loc.T("нет"), false),
        })
        {
            var cell = new StackPanel { Margin = new Thickness(0, 0, 10, 8) };
            cell.Children.Add(new TextBlock { Text = label, FontSize = 10.5, Foreground = Muted, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = label });
            cell.Children.Add(Shrink(new TextBlock { Text = value, FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = accent ? Cyan : Ink, Margin = new Thickness(0, 3, 0, 0) }));
            stats.Children.Add(cell);
        }
        sp.Children.Add(stats);
        if (r.ThrottleReasons.Count > 0)
        {
            string reasons = string.Join(" · ", r.ThrottleReasons.Select(t => $"{Loc.T(t.Reason)} {Fmt.Duration(t.Seconds)}"));
            sp.Children.Add(new TextBlock { Text = Loc.Format("Причины троттлинга: {0}", reasons), Foreground = Amber, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) });
        }
        if (r.AutopsySummary is { Count: > 0 })
        {
            var box = new StackPanel();
            string title = Upper("Разбор сессии") + (string.IsNullOrEmpty(r.BottleneckVerdict) ? "" : " · " + Upper(r.BottleneckVerdict));
            box.Children.Add(new TextBlock { Text = title, FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Cyan, Margin = new Thickness(0, 0, 0, 4) });
            foreach (var line in r.AutopsySummary)
                box.Children.Add(new TextBlock { Text = "• " + line, Foreground = Ink, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
            sp.Children.Add(new Border { Background = CenterStyle.Panel, BorderBrush = CenterStyle.WarnBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 10, 0, 0), Child = box });
        }
        sp.Children.Add(new TextBlock
        {
            Text = Loc.Format("Кадров: {0} · статтеров: {1} · макс. ЦП {2}°C · пик VRAM {3}%", r.Frames, r.StutterCount,
                r.CpuTempMaxC is double cpu ? Fmt.N(cpu) : none, r.VramUsageMaxPercent is double vram ? Fmt.N(vram) : none),
            Foreground = Muted, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0),
        });
        return new Border { Background = Panel, BorderBrush = Stroke, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 13, 16, 13), Margin = new Thickness(0, 0, 10, 10), Child = sp };
    }
    // ───────────────────────── GPU fans & Power Limit ─────────────────────────
    private TextBlock? _fanCapText, _fanStatusText, _powerLimitStatusText, _curveStateText;
    private LocText _lhmMessage;
    private ComboBox? _fanModeBox, _fanTempSourceBox;
    private Slider? _fanSlider;
    private TextBlock? _fanSliderText;
    private TextBox? _fanMaxTempBox, _fanHysteresisBox;
    private FanCurveEditor? _curveEditor;
    private WrapPanel? _powerLimitButtons;
    private bool _powerBusy;
    private Button? _fanAutoButton, _curveResetButton;
    private FanR1? _fanStage;
    private TextBlock? _fanBigText, _fanSubText, _fanChipText;
    private Border? _fanBarFill;
    /// <summary>Черновик пользовательской кривой: применяется только кнопкой «Применить режим».</summary>
    private List<FanCurvePointDto>? _curveDraft;

    /// <summary>Крупное значение карточек: одна строка «58% · 1740 об/мин» или «58% · —» без пояснения.</summary>
    internal static string FanSpeedMainText(double percent, double rpm, bool rpmKnown)
    {
        string speed = rpmKnown ? Loc.Format("{0:0} об/мин", rpm) : "—";
        return $"{Fmt.N(percent)}% · {speed}";
    }

    /// <summary>Подробный формат для карточки оборудования: «58% · 1740 об/мин»; неизвестные обороты — «58% · —» с пояснением.</summary>
    internal static string FanSpeedText(double percent, double rpm, bool rpmKnown)
    {
        return FanSpeedMainText(percent, rpm, rpmKnown) + (rpmKnown ? "" : "\n" + Loc.T("Датчик оборотов недоступен"));
    }

    /// <summary>Текст и тон строки фактического режима. Зелёный — только при подтверждённом «Авто».</summary>
    internal static (string Text, FanStatusTone Tone) FanStatusView(string mode, LocText status, GpuFanAutoState auto, bool overridden)
    {
        string profile = overridden ? "\n" + Loc.T("Режим временно задан профилем игры. После выхода вернётся ваш.") : "";
        if (mode == "auto")
        {
            if (auto == GpuFanAutoState.Confirmed)
                return (Loc.Format("Текущий режим: {0}", status) + profile, FanStatusTone.Good);
            if (auto == GpuFanAutoState.Unconfirmed)
                return (Loc.T("Возврат в Auto не подтверждён. Повторяем…") + "\n" + status + profile, FanStatusTone.Warning);
            return (Loc.Format("Текущий режим: {0}", status) + profile, FanStatusTone.Info);
        }
        return (Loc.Format("Текущий режим: {0}", status) + profile, FanStatusTone.Info);
    }

    private FrameworkElement BuildFans()
    {
        // Фактический режим и возврат «Авто» закреплены над прокруткой: при 620 DIP кнопка
        // остаётся видимой, даже если настройки ниже не помещаются на экран.
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(PageTitle(Loc.T("Вентиляторы"), Loc.T("Кривая охлаждения ГП и режим управления. Изменения применяются только кнопкой «Применить режим».")));
        var sticky = Card(new StackPanel());
        sticky.Background = CenterStyle.WarnSoft;
        sticky.BorderBrush = Amber;
        sticky.BorderThickness = new Thickness(1.5);
        sticky.Margin = new Thickness(0, 0, 0, 8);
        var stickySp = (StackPanel)sticky.Child;
        stickySp.Children.Add(new TextBlock { Text = Loc.T("ВНИМАНИЕ: УПРАВЛЕНИЕ ВЕНТИЛЯТОРАМИ — НА ВАШ РИСК"), Foreground = Amber, FontSize = 12.5, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap });
        stickySp.Children.Add(new TextBlock { Text = Loc.T("Изменение оборотов может привести к перегреву, шуму, нестабильной работе, ускоренному износу или повреждению оборудования. Не запускайте одновременно MSI Afterburner, FanControl и другие программы ручного управления теми же кулерами. При сбое верните режим «Авто». Ответственность за выбранные режимы и возможные последствия лежит на пользователе."), Foreground = Ink, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, LineHeight = 19, Margin = new Thickness(0, 6, 0, 0) });
        var statusRow = new Grid { Margin = new Thickness(0, 6, 0, 0) };
        statusRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        statusRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _fanStatusText = new TextBlock { Foreground = Cyan, FontSize = 13, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        Grid.SetColumn(_fanStatusText, 0);
        statusRow.Children.Add(_fanStatusText);
        _fanAutoButton = MakeButton("Вернуть авто", (_, _) => ReturnFanAuto());
        _fanAutoButton.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_fanAutoButton, 1);
        statusRow.Children.Add(_fanAutoButton);
        stickySp.Children.Add(statusRow);
        Grid.SetRow(sticky, 1);
        root.Children.Add(sticky);

        var panel = new StackPanel();

        // Верхняя часть как в макете Ember: слева редактор кривой, справа крупный кулер R1.
        var topGrid = new Grid();
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var leftCol = new StackPanel();
        var rightCol = new StackPanel { Margin = new Thickness(14, 0, 0, 0) };
        Grid.SetColumn(leftCol, 0);
        Grid.SetColumn(rightCol, 1);
        topGrid.Children.Add(leftCol);
        topGrid.Children.Add(rightCol);
        panel.Children.Add(topGrid);

        // Левая карточка: визуальная кривая, сброс к шаблону и подсказка по управлению.
        var ctrl = Card(new StackPanel());
        ctrl.Margin = new Thickness(0);
        var sp = (StackPanel)ctrl.Child;
        sp.Children.Add(new TextBlock { Text = Loc.T("Своя кривая"), Foreground = Ink, FontSize = 14, FontWeight = FontWeights.SemiBold });
        _curveStateText = new TextBlock { Foreground = Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 8) };
        sp.Children.Add(_curveStateText);
        _curveEditor = new FanCurveEditor();
        _curveEditor.SetPoints(_settings.CustomFanCurve);
        _curveEditor.CurveChanged += pts =>
        {
            // Правка точки — только черновик: ни настройки, ни команда кулеру не меняются до «Применить режим».
            _curveDraft = pts.Select(p => new FanCurvePointDto { TempC = p.TempC, Percent = p.Percent }).ToList();
            if ((_fanModeBox?.SelectedValue as string ?? _settings.FanMode) == "custom")
                SetCurveState(Loc.T("Изменения не применены. Нажмите «Применить режим»."), true);
        };
        sp.Children.Add(_curveEditor);
        _curveResetButton = MakeButton("Сбросить кривую к шаблону", (_, _) =>
        {
            if ((_fanModeBox?.SelectedValue as string ?? _settings.FanMode) != "custom") return;
            _curveDraft = AppSettings.DefaultCustomFanCurve();
            RefreshFanCurvePreview();
            SetCurveState(Loc.T("Черновик сброшен к шаблону. Нажмите «Применить режим», чтобы сохранить его."), true);
        });
        sp.Children.Add(ButtonRow(10, _curveResetButton));
        sp.Children.Add(new TextBlock { Text = Loc.T("ВИЗУАЛЬНАЯ КРИВАЯ (перетаскивайте точки мышью · двойной клик — добавить · правая кнопка — удалить · с клавиатуры: PageUp/PageDown — выбрать точку, ←/→ — температура, ↑/↓ — обороты, Insert — добавить, Delete — удалить)"), FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) });
        leftCol.Children.Add(ctrl);

        // Правая карточка: кулер R1 (7 лопастей, тот же, что на Обзоре), проценты, обороты и полоса.
        var fanCard = Card(new StackPanel());
        var fsp = (StackPanel)fanCard.Child;
        var fhead = new Grid();
        fhead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fhead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        fhead.Children.Add(new TextBlock { Text = Loc.T("Кулер ГП"), Foreground = Ink, FontSize = 14, FontWeight = FontWeights.SemiBold });
        _fanChipText = new TextBlock { Text = Loc.T("Авто"), Foreground = Good, FontSize = 10.5, FontWeight = FontWeights.SemiBold };
        var chip = new Border { Background = CenterStyle.ChipBg, CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 4, 10, 4), Child = _fanChipText };
        Grid.SetColumn(chip, 1);
        fhead.Children.Add(chip);
        fsp.Children.Add(fhead);
        _fanStage = new FanR1 { Width = 212, Height = 212, Margin = new Thickness(0, 12, 0, 8), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Rpm = 1740 };
        fsp.Children.Add(_fanStage);
        _fanBigText = new TextBlock { Text = "—", FontSize = 30, FontWeight = FontWeights.SemiBold, Foreground = Ink, HorizontalAlignment = HorizontalAlignment.Center };
        fsp.Children.Add(_fanBigText);
        _fanSubText = new TextBlock { Text = "—", FontSize = 11.5, Foreground = Muted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) };
        fsp.Children.Add(_fanSubText);
        var track = new Border { Height = 4, Width = 190, Background = CenterStyle.Track, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0), ClipToBounds = true };
        _fanBarFill = new Border { Height = 4, Background = Cyan, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
        track.Child = _fanBarFill;
        fsp.Children.Add(track);
        rightCol.Children.Add(fanCard);

        var ctrlMode = Card(new StackPanel());
        var isp = (StackPanel)ctrlMode.Child;
        isp.Children.Add(Section("РЕЖИМ ОХЛАЖДЕНИЯ"));
        var modeRow = FormRow("Режим кулера");
        _fanModeBox = Combo(300, ("Авто · прошивка видеокарты", "auto"), ("Своя кривая · визуальный редактор", "custom"), ("Тихий · плавная кривая", "quiet"), ("Игровой · активнее под нагрузкой", "game"), ("Максимум · 100%", "max"), ("Вручную · ползунком", "manual"));
        _fanModeBox.SelectedValue = Kept("fanMode", _settings.FanMode);
        _edits["fanMode"] = () => _fanModeBox.SelectedValue is string mode && mode != _settings.FanMode ? mode : null;
        modeRow.Children.Add(_fanModeBox);
        isp.Children.Add(modeRow);
        _fanModeBox.SelectionChanged += (_, _) => RefreshFanCurvePreview();

        var srcRow = FormRow("Датчик для кривой");
        _fanTempSourceBox = Combo(300, ("GPU · температура ядра", "gpu"), ("GPU Hotspot · горячая точка", "gpu_hotspot"), ("CPU · пакет процессора", "cpu"), ("Максимум из CPU и GPU", "max_cpu_gpu"));
        _fanTempSourceBox.SelectedValue = Kept("fanSource", _settings.FanTempSource);
        _edits["fanSource"] = () => _fanTempSourceBox.SelectedValue is string source && source != _settings.FanTempSource ? source : null;
        srcRow.Children.Add(_fanTempSourceBox);
        isp.Children.Add(srcRow);

        var sliderRow = FormRow("Обороты вручную");
        _fanSlider = new Slider { Width = 280, Minimum = 30, Maximum = 100, TickFrequency = 1, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center };
        _fanSliderText = new TextBlock { Foreground = Ink, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), Width = 46 };
        _fanSlider.ValueChanged += (_, _) =>
        {
            _fanSliderText.Text = $"{Math.Round(_fanSlider.Value)}%";
            if (_fanModeBox?.SelectedValue as string == "manual") RefreshFanCurvePreview();
        };
        _fanSlider.Value = Kept("fanManual", (double)_settings.FanManualPercent);
        _fanSliderText.Text = $"{Math.Round(_fanSlider.Value)}%";
        _edits["fanManual"] = () => Math.Round(_fanSlider.Value) != _settings.FanManualPercent ? _fanSlider.Value : null;
        sliderRow.Children.Add(_fanSlider);
        sliderRow.Children.Add(_fanSliderText);
        isp.Children.Add(sliderRow);
        RefreshFanCurvePreview();
        var maxRow = FormRow("Аварийный порог температуры, °C");
        _fanMaxTempBox = EditBox("fanMaxTemp", Invariant(_settings.FanMaxTempC));
        maxRow.Children.Add(_fanMaxTempBox);
        maxRow.Children.Add(new TextBlock { Text = Loc.T("60–95; при достижении управление возвращается прошивке"), Foreground = Muted, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) });
        isp.Children.Add(maxRow);
        var hystRow = FormRow("Гистерезис кривой, °C");
        _fanHysteresisBox = EditBox("fanHysteresis", Invariant(_settings.FanHysteresisC));
        hystRow.Children.Add(_fanHysteresisBox);
        isp.Children.Add(hystRow);
        isp.Children.Add(ButtonRow(10, MakeButton("Применить режим", (_, _) => ApplyFanFromUi())));
        isp.Children.Add(Note("Кривые повышают обороты ступенями с гистерезисом. Режимы «Вручную» и «Максимум» действуют, пока вы не выберете другой. При выходе из PulseEye, потере связи с видеокартой, перегреве или ошибке команды управление сразу возвращается прошивке."));
        panel.Children.Add(ctrlMode);

        var info = Card(new StackPanel());
        var infoSp = (StackPanel)info.Child;
        infoSp.Children.Add(Section("ДОСТУПНОЕ ОБОРУДОВАНИЕ"));
        _fanCapText = new TextBlock { Foreground = Ink, FontSize = 13, TextWrapping = TextWrapping.Wrap, LineHeight = 21 };
        infoSp.Children.Add(_fanCapText);
        panel.Children.Add(info);

        // Быстрый лимит мощности GPU
        var plCard = Card(new StackPanel());
        var plSp = (StackPanel)plCard.Child;
        plSp.Children.Add(Section("ЛИМИТ МОЩНОСТИ GPU (NVIDIA)"));
        _powerLimitButtons = ButtonRow(0,
            MakeButton("65% · тихо", (_, _) => _ = SetPowerLimitAsync(65)),
            MakeButton("80% · экономно", (_, _) => _ = SetPowerLimitAsync(80)),
            MakeButton("100% · штатно", (_, _) => _ = SetPowerLimitAsync(null)),
            MakeButton("110% · максимум", (_, _) => _ = SetPowerLimitAsync(110)));
        plSp.Children.Add(_powerLimitButtons);
        _powerLimitStatusText = new TextBlock { Foreground = Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap };
        plSp.Children.Add(_powerLimitStatusText);
        panel.Children.Add(plCard);

        var hw = Card(new StackPanel());
        var hsp = (StackPanel)hw.Child;
        hsp.Children.Add(Section("ПЛАТА, ПРОЦЕССОР И ДРУГИЕ КАНАЛЫ"));
        _lhmStatus = new TextBlock { Foreground = Ink, FontSize = 13, TextWrapping = TextWrapping.Wrap, LineHeight = 21 };
        hsp.Children.Add(_lhmStatus);
        _lhmRows = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        hsp.Children.Add(_lhmRows);
        hsp.Children.Add(ButtonRow(8,
            MakeButton("Обновить обнаружение", (_, _) => _ = RunLhmAsync(async () =>
            {
                await _lhmFans.DiscoverAsync();
                return _lhmFans.IsConnected ? new LocText("Список каналов обновлён.") : _lhmFans.Snapshot.StatusText;
            })),
            MakeButton("Вернуть все каналы в «Авто»", (_, _) => _ = RunLhmAsync(async () =>
            {
                var r = await _lhmFans.ReleaseAllAsync();
                if (r.Ok) _lhmPending.Clear();
                return r.Ok ? new LocText("Все каналы, которыми управлял PulseEye, возвращены прошивке.") : r.Message;
            }))));
        hsp.Children.Add(Note("Заданные здесь обороты действуют, пока открыт Центр управления: при закрытии окна PulseEye возвращает каналы прошивке. Он не перехватывает каналы при запуске и не трогает чужие настройки, а датчики без управления показывает без ползунка."));
        panel.Children.Add(hw);
        var scroller = Scroll(panel);
        Grid.SetRow(scroller, 2);
        root.Children.Add(scroller);
        return root;
    }

    private static int ReadInt(TextBox? box, int fallback) =>
        double.TryParse(box?.Text?.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && Math.Abs(value) < 1_000_000
            ? (int)Math.Round(value) : fallback;

    internal void ApplyFanFromUi()
    {
        if (_fanModeBox == null || _fanSlider == null || _fanTempSourceBox == null) return;
        _settings.FanMode = _fanModeBox.SelectedValue as string ?? "auto";
        if (_settings.FanMode == "custom" && _curveDraft != null)
        {
            _settings.CustomFanCurve = _curveDraft;
            _curveDraft = null;
        }
        else if (_settings.FanMode != "custom")
        {
            // Черновик не сохраняется при выборе другого режима; сохранённая кривая остаётся в настройках.
            _curveDraft = null;
        }
        _settings.FanTempSource = _fanTempSourceBox.SelectedValue as string ?? "gpu";
        _settings.FanManualPercent = (int)Math.Round(_fanSlider.Value);
        // Ввод не из допустимого диапазона исправляет Normalize, а поля затем показывают то, что действует на деле.
        _settings.FanMaxTempC = Math.Max(1, ReadInt(_fanMaxTempBox, _settings.FanMaxTempC));
        _settings.FanHysteresisC = ReadInt(_fanHysteresisBox, _settings.FanHysteresisC);
        SaveApply();
        Commit(_fanMaxTempBox, Invariant(_settings.FanMaxTempC));
        Commit(_fanHysteresisBox, Invariant(_settings.FanHysteresisC));
        RefreshFanCurvePreview();
        ApplyFanPolicy();
    }

    internal void ReturnFanAuto()
    {
        _settings.FanMode = "auto";
        // Возврат в «Авто» не стирает сохранённую пользовательскую кривую: её точки пригодятся
        // при следующем включении «Своей кривой». Несохранённый черновик отбрасываем.
        _curveDraft = null;
        SaveApply();
        if (_fanModeBox != null) _fanModeBox.SelectedValue = "auto";
        RefreshFanCurvePreview();
        ApplyFanPolicy();
    }

    /// <summary>
    /// Показывает фактическую кривую выбранного режима. Редактируется только «Своя кривая»;
    /// для пресетов, ручного процента и «Авто» это предпросмотр, поэтому клики не меняют сохранённые точки.
    /// </summary>
    private void RefreshFanCurvePreview()
    {
        if (_curveEditor == null) return;
        string mode = _fanModeBox?.SelectedValue as string ?? _settings.FanMode;
        var custom = (_curveDraft ?? _settings.CustomFanCurve).Select(p => new FanCurvePoint(p.TempC, p.Percent));
        int manual = (int)Math.Round(_fanSlider?.Value ?? _settings.FanManualPercent);
        FanCurve curve;
        bool editable = mode == "custom";
        switch (mode)
        {
            case "quiet":
                curve = FanCurves.Quiet;
                SetCurveState(Loc.T("Тихий · предпросмотр фактической кривой. Чтобы менять точки, выберите «Своя кривая»."), false);
                break;
            case "game":
                curve = FanCurves.Game;
                SetCurveState(Loc.T("Игровой · предпросмотр фактической кривой. Чтобы менять точки, выберите «Своя кривая»."), false);
                break;
            case "max":
                curve = FanCurves.Max;
                SetCurveState(Loc.T("Максимум · 100% на всей шкале."), false);
                break;
            case "manual":
                curve = FanCurves.Manual(manual);
                SetCurveState(Loc.Format("Вручную · постоянные {0}% на всей шкале.", manual), false);
                break;
            case "custom":
                curve = FanCurves.ForMode("custom", custom);
                SetCurveState(Loc.T("Своя кривая · можно редактировать мышью или с клавиатуры: PageUp/PageDown выбирают точку, стрелки меняют °C и %, Insert добавляет, Delete удаляет."), true);
                break;
            default:
                curve = FanCurves.InitialTemplate;
                SetCurveState(Loc.T("Авто · управляет прошивка. Показан исходный шаблон для ориентира; сохранённая своя кривая не меняется."), false);
                break;
        }
        _curveEditor.SetPoints(curve.Points.Select(p => new FanCurvePointDto { TempC = p.TempC, Percent = p.Percent }));
        _curveEditor.SetEditable(editable);
        if (_curveResetButton != null) _curveResetButton.IsEnabled = editable;
    }

    private void SetCurveState(string text, bool editable)
    {
        if (_curveStateText == null) return;
        _curveStateText.Text = text;
        _curveStateText.Foreground = editable ? Cyan : Muted;
    }

    /// <summary>Режим выбран вручную, поэтому после игры профиль его уже не возвращает.</summary>
    private async void ApplyFanPolicy()
    {
        // A5: пользовательская настройка считается принятой только после успешной команды:
        // при отказе профиль сохраняет намерение вернуть прежний режим после игры.
        var res = await _monitor.SetGpuFanPolicyAsync(GpuFanPolicy.From(_settings));
        if (res.Ok) _profiles?.NotifyManualUiChange(fan: true);
        RefreshFans();
    }

    private async Task SetPowerLimitAsync(int? percent)
    {
        if (_powerBusy) return;
        _powerBusy = true;
        RefreshPowerLimit();
        try
        {
            var res = await _monitor.SetGpuPowerLimitPercentAsync(percent);
            if (res.Ok) _profiles?.NotifyManualUiChange(powerLimit: true);
        }
        finally
        {
            _powerBusy = false;
            RefreshPowerLimit();
        }
    }

    private void RefreshPowerLimit()
    {
        if (_powerLimitStatusText == null || _powerLimitButtons == null) return;
        var s = _monitor.Latest;
        int? now = MonitorService.CurrentPowerLimitPercent(s);
        _powerLimitButtons.IsEnabled = now.HasValue && !_powerBusy;
        string text = now is int percent
            ? Loc.Format("Сейчас действует {0:0} Вт — {1}% от штатного. Значение держится до перезагрузки компьютера или до выбора другого.", s.GpuPowerLimitW, percent)
            : Loc.T("Недоступно: лимит мощности меняется только на видеокартах NVIDIA, которые сообщают его драйверу.");
        var last = _monitor.GpuPowerLimitStatus;
        _powerLimitStatusText.Text = last.IsEmpty ? text : text + "\n" + last;
    }

    private void RefreshFans()
    {
        if (_fanCapText == null || _fanStatusText == null) return;
        var s = _monitor.Latest;
        var cap = _monitor.Gpu.GetFanControlCapability();
        string card = Loc.Format("Видеокарта: {0} · драйвер {1}", s.GpuOk ? s.GpuTitle : Loc.T("н/д"), string.IsNullOrWhiteSpace(s.GpuDriverVersion) ? Loc.T("н/д") : s.GpuDriverVersion);
        if (cap.Supported)
            _fanCapText.Text = card + "\n"
                + Loc.Format("Вентиляторов: {0} · диапазон {1}–{2}% · сейчас ", cap.FanCount, cap.MinPercent, cap.MaxPercent)
                + FanSpeedText(s.GpuFanPercent, s.GpuFanRpm, s.GpuFanRpmKnown) + "\n"
                + Loc.T(cap.CurrentPolicy == FanPolicy.Manual ? "Оборотами управляет программа" : "Оборотами управляет прошивка") + " · "
                + Loc.T(cap.AutoRestoreSupported ? "автоматический возврат прошивке поддерживается" : "драйвер не подтверждает автоматический возврат прошивке");
        else if (s.GpuOk)
            _fanCapText.Text = card + "\n" + Loc.Format("Управление кулером недоступно: {0}", cap.Message);
        else
            _fanCapText.Text = Loc.T("Видеокарта сейчас не отвечает. PulseEye повторит подключение сам, как только драйвер станет доступен.")
                + (s.GpuStatus.IsEmpty ? "" : "\n" + s.GpuStatus);
        var (fanText, fanTone) = FanStatusView(_monitor.GpuFanMode, _monitor.GpuFanStatus, _monitor.GpuFanAutoState, _profiles?.OverridesFan == true);
        _fanStatusText.Text = fanText;
        _fanStatusText.Foreground = fanTone switch { FanStatusTone.Good => Good, FanStatusTone.Warning => Amber, _ => Cyan };
        if (_fanChipText != null)
        {
            _fanChipText.Text = _monitor.GpuFanMode switch
            {
                "custom" => Loc.T("Своя кривая"),
                "quiet" => Loc.T("Тихий"),
                "game" => Loc.T("Игровой"),
                "max" => Loc.T("Максимум"),
                "manual" => Loc.T("Вручную"),
                _ => Loc.T("Авто"),
            };
            _fanChipText.Foreground = _monitor.GpuFanMode == "auto" ? Good : Cyan;
        }
        if (_fanStage != null)
        {
            bool fanOk = s.GpuOk && s.GpuFanCount > 0;
            double pct = fanOk ? Math.Clamp(s.GpuFanPercent, 0, 100) : 0;
            _fanStage.Rpm = fanOk ? (s.GpuFanRpmKnown ? s.GpuFanRpm : 580 + pct * 20) : 0;
            _fanStage.Spinning = _activeTab == 4 && IsVisible;
            if (_fanBigText != null) _fanBigText.Text = fanOk ? $"{Fmt.N(pct)}%" : "—";
            if (_fanSubText != null)
            {
                _fanSubText.Text = fanOk && s.GpuFanRpmKnown ? Loc.Format("{0:0} об/мин", s.GpuFanRpm) : "—";
                _fanSubText.ToolTip = fanOk && !s.GpuFanRpmKnown ? Loc.T("Датчик оборотов недоступен") : null;
            }
            if (_fanBarFill != null) _fanBarFill.Width = 190 * pct / 100.0;
        }
        if (_fanSlider != null && cap.Supported) { _fanSlider.Minimum = Math.Max(0, cap.MinPercent); _fanSlider.Maximum = Math.Max(cap.MinPercent + 1, cap.MaxPercent); }
        if (_curveEditor != null)
        {
            double? gpu = s.GpuTempOk ? s.GpuTemp : null;
            var (temp, source) = _settings.FanTempSource switch
            {
                "gpu_hotspot" => (s.GpuHotspotC ?? gpu, "Hotspot"),
                "cpu" => (s.CpuTempC, "CPU"),
                "max_cpu_gpu" => (gpu is double g && s.CpuTempC is double c ? Math.Max(g, c) : gpu ?? s.CpuTempC, "Max"),
                _ => (gpu, "GPU"),
            };
            // У прошивки своя кривая, её значения драйвер не отдаёт: для «Авто» шаблон не выдаём за реальную цель.
            string previewMode = _fanModeBox?.SelectedValue as string ?? _settings.FanMode;
            _curveEditor.SetLiveTemperature(previewMode == "auto" ? null : temp, source);
        }
        RefreshPowerLimit();
        RefreshHardwareFans();
    }

    private void RefreshHardwareFans()
    {
        if (_lhmStatus == null || _lhmRows == null) return;
        var snap = _lhmFans.Snapshot;
        var devices = snap.Devices;
        bool helper = _monitor.Helper.IsConnected;
        string status;
        if (!helper)
            status = Loc.T("Помощник датчиков не запущен. Каналы платы и процессора появятся после его запуска, а видеокарта выше управляется напрямую.");
        else if (!_lhmFans.IsConnected)
            status = snap.Error.IsEmpty ? Loc.T("Подключение к помощнику…") : snap.Error;
        else if (devices.Count == 0)
            status = Loc.T("Помощник работает, но управляемых вентиляторов для этого оборудования не нашёл.");
        else
            status = Loc.Format("Подключено · режим: {0} · управляемых каналов: {1} из {2}", Loc.T(snap.Mode.ToDisplayName()), devices.Count(d => d.Available), devices.Count);
        var inventory = _monitor.Latest.HardwareInventory;
        if (inventory.Count > 0) status += "\n" + Loc.Format("Компоненты: {0}", string.Join(" · ", inventory.Select(ComponentLabel)));
        if (!_lhmMessage.IsEmpty) status += "\n" + _lhmMessage;
        _lhmStatus.Text = status;
        _lhmStatus.Foreground = helper && _lhmFans.IsConnected ? Ink : Muted;

        string sig = string.Join("|", devices.Select(d => $"{d.Id}^{d.Name}^{d.Available}^{d.MinPercent:0.#}^{d.MaxPercent:0.#}"));
        if (!string.Equals(sig, _lhmRowsSig, StringComparison.Ordinal))
        {
            _lhmRowsSig = sig;
            _lhmRows.Children.Clear();
            _lhmControls.Clear();
            foreach (var d in devices) _lhmRows.Children.Add(BuildHardwareFanRow(d));
        }
        foreach (var d in devices)
        {
            if (!_lhmControls.TryGetValue(d.Id, out var ctl)) continue;
            if (!d.Available)
            {
                ctl.State.Text = Loc.Format("только чтение · {0}", d.UnavailableReason.IsEmpty ? Loc.T("управление не поддерживается") : d.UnavailableReason.ToString());
                continue;
            }
            string mode = d.Mode switch
            {
                "software" => d.AppliedPercent is double applied ? Loc.Format("задано {0:0.#}%", applied) : Loc.T("задано программой"),
                "auto" => Loc.T("авто · прошивка"),
                "undefined" => Loc.T("прошивка · PulseEye не управлял"),
                _ => d.Mode,
            };
            string current = d.CurrentPercent is double cur ? $"{Fmt.N(cur, "0.#")}%" : Loc.T("нет датчика %");
            if (d.Rpm is double rpm) current += " · " + Loc.Format("{0:0} об/мин", rpm);
            ctl.State.Text = $"{current} · {mode}";
            if (ctl.Slider == null || _lhmPending.ContainsKey(d.Id)) continue;
            double want = Math.Clamp(d.AppliedPercent ?? d.CurrentPercent ?? ctl.Slider.Value, ctl.Slider.Minimum, ctl.Slider.Maximum);
            if (Math.Abs(ctl.Slider.Value - want) <= 0.01) continue;
            _syncingLhm = true;
            try { ctl.Slider.Value = want; } finally { _syncingLhm = false; }
        }
    }

    private static string ComponentLabel(string raw)
    {
        int bar = raw.IndexOf('|');
        string kind = bar > 0 ? raw[..bar] : "";
        string name = bar > 0 ? raw[(bar + 1)..] : raw;
        string label = kind switch
        {
            "Cpu" => Loc.T("процессор"),
            "Motherboard" => Loc.T("плата"),
            "GpuNvidia" or "GpuAmd" or "GpuIntel" => Loc.T("видеокарта"),
            "Storage" => Loc.T("накопитель"),
            _ => kind,
        };
        return label.Length > 0 ? $"{label}: {name}" : name;
    }

    private FrameworkElement BuildHardwareFanRow(FanDeviceInfo d)
    {
        var block = new StackPanel { Margin = new Thickness(0, 7, 0, 5) };
        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var state = new TextBlock { Foreground = Muted, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), MaxWidth = 560, TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(state, 1);
        head.Children.Add(new TextBlock { Text = d.Name, Foreground = Ink, FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        head.Children.Add(state);
        block.Children.Add(head);
        if (!d.Available)
        {
            _lhmControls[d.Id] = (null, state);
            return block;
        }
        var ctl = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 0) };
        double lo = Math.Max(d.MinPercent, _lhmFans.Options.MinimumManualPercent);
        double hi = Math.Max(lo + 1, d.MaxPercent);
        string id = d.Id;
        double start = _lhmPending.TryGetValue(id, out double pending) ? pending : d.AppliedPercent ?? d.CurrentPercent ?? 50;
        var slider = new Slider { Width = 250, Minimum = lo, Maximum = hi, TickFrequency = 1, IsSnapToTickEnabled = true, Value = Math.Clamp(start, lo, hi), VerticalAlignment = VerticalAlignment.Center };
        var value = new TextBlock { Text = $"{Math.Round(slider.Value)}%", Foreground = Ink, Width = 48, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        slider.ValueChanged += (_, _) =>
        {
            value.Text = $"{Math.Round(slider.Value)}%";
            // Выбранное, но ещё не применённое значение не сбрасываем показаниями датчика.
            if (!_syncingLhm) _lhmPending[id] = slider.Value;
        };
        var apply = MakeButton("Применить", (_, _) => _ = RunLhmAsync(async () =>
        {
            var r = await _lhmFans.ApplyManualAsync(id, Math.Round(slider.Value));
            if (r.Ok) _lhmPending.Remove(id);
            return r.Message;
        }));
        apply.Height = 28;
        apply.Margin = new Thickness(8, 0, 0, 0);
        ctl.Children.Add(slider);
        ctl.Children.Add(value);
        ctl.Children.Add(apply);
        block.Children.Add(ctl);
        _lhmControls[id] = (slider, state);
        return block;
    }

    private async Task RunLhmAsync(Func<Task<LocText>> command)
    {
        if (_lhmBusy) return;
        _lhmBusy = true;
        try { _lhmMessage = await command(); }
        catch (Exception ex) { _lhmMessage = new LocText("Ошибка управления вентиляторами: {0}", LocText.From(ex)); }
        finally { _lhmBusy = false; if (IsVisible) RefreshFans(); }
    }

    // ───────────────────────── HID batteries ─────────────────────────
    private string _batterySig = "";

    private FrameworkElement BuildBatteries()
    {
        var panel = new StackPanel();
        panel.Children.Add(PageTitle(Loc.T("Устройства"), Loc.T("Logitech, Razer, SteelSeries, Corsair, Sony DualSense и DualShock 4, геймпады Xbox и Bluetooth-устройства — без фирменных программ.")));
        _batteryStatus = new TextBlock { Foreground = Muted, FontSize = 12, Margin = new Thickness(2, 0, 0, 12), TextWrapping = TextWrapping.Wrap };
        panel.Children.Add(_batteryStatus);
        _batteryRows = new StackPanel();
        panel.Children.Add(_batteryRows);
        return Scroll(panel);
    }

    private void RefreshBatteries()
    {
        if (_batteryRows == null || _batteryStatus == null) return;
        var devices = _monitor.Latest.WirelessBatteries is { Count: > 0 } live ? live : WirelessBatteryService.LatestDevices;
        _batteryStatus.Text = devices.Count == 0 && WirelessBatteryService.LatestRefreshUtc == DateTime.MinValue
            ? Loc.T("Поиск беспроводных мышей и клавиатур…")
            : Loc.Format("Устройств с зарядом: {0}. Опрос раз в 30 секунд.", devices.Count);
        string sig = string.Join("|", devices.Select(d => $"{d.DeviceId}^{d.Name}^{d.Percent}^{d.IsCharging}^{d.Status}"));
        if (_batteryRows.Children.Count > 0 && sig == _batterySig) return;
        _batterySig = sig;
        _batteryRows.Children.Clear();
        if (devices.Count == 0)
        {
            _batteryRows.Children.Add(EmptyCard("Устройств с известным уровнем заряда нет. Это нормально, если мышь или клавиатура подключены по проводу, выключены или не сообщают заряд. PulseEye не показывает такие устройства, чтобы не выводить выдуманные проценты."));
            return;
        }
        foreach (var d in devices) _batteryRows.Children.Add(BuildBatteryCard(d));
    }

    private static Border BuildBatteryCard(WirelessBatteryInfo d)
    {
        int? percent = d.ReportsLevel ? d.Percent : null;
        Brush color = percent switch { null => Muted, <= 15 => Bad, <= 35 => Amber, _ => Good };
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.Children.Add(new Border { Width = 48, Height = 48, CornerRadius = new CornerRadius(13), Background = CenterStyle.ActiveBg, Child = new TextBlock { Text = percent <= 15 ? "!" : "HID", Foreground = color, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 } });
        var mid = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        mid.Children.Add(new TextBlock { Text = d.Name, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Ink, TextTrimming = TextTrimming.CharacterEllipsis });
        string kind = d.DeviceKind switch
        {
            "keyboard" => Loc.T("Клавиатура"),
            "headphones" => Loc.T("Наушники"),
            "gamepad" => Loc.T("Геймпад"),
            _ => Loc.T("Мышь"),
        };
        string state = d.IsCharging == true ? Loc.T("заряжается") : d.Status switch
        {
            WirelessBatteryStatus.Ok => Loc.T("от батареи"),
            WirelessBatteryStatus.Sleeping => Loc.T("спит или выключена"),
            WirelessBatteryStatus.NotResponding => Loc.T("нет ответа"),
            _ => Loc.T("заряд неизвестен"),
        };
        mid.Children.Add(new TextBlock { Text = $"{kind} · {state}" + (string.IsNullOrWhiteSpace(d.Transport) ? "" : $" · {d.Transport}"), Foreground = Muted, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
        mid.Children.Add(new ProgressBar { Minimum = 0, Maximum = 100, Value = percent ?? 0, Height = 7, Width = 230, Foreground = color, Background = CenterStyle.Track, BorderThickness = new Thickness(0), Margin = new Thickness(0, 7, 0, 0), HorizontalAlignment = HorizontalAlignment.Left });
        Grid.SetColumn(mid, 1);
        g.Children.Add(mid);
        var value = new TextBlock { Text = percent is int p ? $"{p}%" : "—", FontSize = 25, FontWeight = FontWeights.Bold, Foreground = color, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0), FontFamily = new FontFamily("Bahnschrift, Segoe UI") };
        Grid.SetColumn(value, 2);
        g.Children.Add(value);
        return new Border { Background = Panel, BorderBrush = Stroke, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 13, 18, 13), Margin = new Thickness(0, 0, 0, 10), Child = g };
    }
    // ───────────────────────── Web SensorPanel, Profiles, Alerts & Taskbar ─────────────────────────
    private TextBlock? _webStatusText, _webUrlText, _webObsText, _webApiText, _webWarningText, _webNoteText, _webQrHint, _profileLiveText, _taskSchedStatusText, _taskResultText;
    private TextBox? _portBox, _pinBox;
    private Button? _openWebButton, _copyPhoneButton, _copyObsButton, _taskInstallButton, _taskRemoveButton, _showSecretButton, _firewallButton;
    private FrameworkElement? _pinRow;
    private Border? _qrBox;
    private bool _webShowSecret;
    private bool _webSecretLastRunning, _webSecretLastLan;
    private System.Windows.Controls.Image? _qrImage;
    private StackPanel? _alertsFeed;
    private GameProfilesEditor? _profilesEditor;
    private (LocText Text, Brush Color) _webNote, _taskResult;
    private bool _taskBusy;
    /// <summary>Права на файлы программы проверяются при построении вкладки, а не каждую секунду.</summary>
    private (bool CanInstall, LocText Reason) _taskAvailability;
    private string _alertsSig = "";

    private FrameworkElement BuildWebAndProfiles()
    {
        var panel = new StackPanel();
        panel.Children.Add(PageTitle(Loc.T("Web и профили"), Loc.T("Показатели в браузере, источник для OBS и автоматические профили игр.")));
        panel.Children.Add(BuildWebCard());
        panel.Children.Add(BuildProfilesCard());
        panel.Children.Add(BuildSystemCard());
        panel.Children.Add(BuildAlertsCard());
        return Scroll(panel);
    }

    private FrameworkElement BuildWebCard()
    {
        var sp = new StackPanel();
        sp.Children.Add(Section("ВЕБ-ПАНЕЛЬ: ТЕЛЕФОН, МИНИ-ЭКРАН И OBS"));
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
        left.Children.Add(Toggle("Включить веб-панель на этом компьютере", () => _settings.WebPanelEnabled, v => { _settings.WebPanelEnabled = v; _webShowSecret = false; }, RefreshWebAndProfiles));
        left.Children.Add(Toggle("Доступ из локальной сети (телефон, планшет)", () => _settings.WebPanelLanAccess, v => { _settings.WebPanelLanAccess = v; _webShowSecret = false; }, RefreshWebAndProfiles));
        _webWarningText = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        left.Children.Add(_webWarningText);

        _showSecretButton = MakeButton("Показать PIN и QR-код", (_, _) => { _webShowSecret = true; RefreshWebAndProfiles(); });
        left.Children.Add(_showSecretButton);
        var pinRow = FormRow("PIN-код для доступа по сети", 210);
        _pinBox = EditBox("pin", _settings.WebPanelToken, 120);
        _pinBox.MaxLength = WebPanelServer.MaxTokenLength;
        pinRow.Children.Add(_pinBox);
        pinRow.Children.Add(Margin(MakeButton("Сохранить", (_, _) => SavePin(_pinBox.Text.Trim())), 8, 0, 0, 0));
        pinRow.Children.Add(Margin(MakeButton("Новый PIN", (_, _) => SavePin(WebPanelServer.NewToken())), 8, 0, 0, 0));
        _pinRow = pinRow;
        pinRow.Visibility = Visibility.Collapsed;
        left.Children.Add(pinRow);

        var portRow = FormRow("Порт", 210);
        _portBox = EditBox("port", Invariant(_settings.WebPanelPort));
        portRow.Children.Add(_portBox);
        portRow.Children.Add(Margin(MakeButton("Применить", (_, _) =>
        {
            _settings.WebPanelPort = Math.Max(1, ReadInt(_portBox, _settings.WebPanelPort));
            SaveApply();
            Commit(_portBox, Invariant(_settings.WebPanelPort));
            RefreshWebAndProfiles();
        }), 8, 0, 0, 0));
        left.Children.Add(portRow);
        var themeRow = FormRow("Оформление страницы", 210);
        themeRow.Children.Add(Choice(140, () => _settings.WebPanelTheme, v => _settings.WebPanelTheme = (string)v, ("Horizon", "horizon"), ("Obsidian", "obsidian"), ("Ember", "ember"), ("Neon", "neon")));
        left.Children.Add(themeRow);

        _webStatusText = new TextBlock { Foreground = Cyan, FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 4) };
        left.Children.Add(_webStatusText);
        _webUrlText = new TextBlock { Foreground = Ink, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) };
        left.Children.Add(_webUrlText);
        _webObsText = new TextBlock { Foreground = Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) };
        left.Children.Add(_webObsText);
        _webApiText = new TextBlock { Foreground = Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) };
        left.Children.Add(_webApiText);
        _openWebButton = MakeButton("Открыть в браузере", (_, _) => { if (_webPanel is { IsRunning: true }) OpenUrl(_webPanel.BrowserUrl); });
        _copyPhoneButton = MakeButton("Копировать адрес для телефона", (_, _) => { if (_webPanel is { IsRunning: true }) CopyWebAddress(_webPanel.PhoneAccessUrl); });
        _copyObsButton = MakeButton("Копировать адрес для OBS", (_, _) =>
        {
            if (_webPanel is { IsRunning: true })
                CopyWebAddress(_webPanel.ObsUrl, "Адрес для OBS скопирован. Рекомендуемая ширина браузерного источника — 660 px; при 400 px полоса переносится на две строки.");
        });
        _firewallButton = MakeButton(Loc.T("Разрешить в брандмауэре"), (_, _) =>
        {
            if (_webPanel is not { IsRunning: true, LanAccess: true }) return;
            int port = _webPanel.Port;
            _webNote = (Loc.T("Запрос разрешения Windows… Подтвердите диалог контроля учётных записей (UAC)."), Muted);
            RefreshWebAndProfiles();
            _ = Task.Run(() =>
            {
                bool ok = LanFirewallService.EnsureRule(port);
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _webNote = ok
                        ? (Loc.T("Правило брандмауэра для PulseEye добавлено: телефон в этой сети сможет открыть панель."), Good)
                        : (Loc.T("Правило брандмауэра не добавлено: разрешение отменено или Windows не дала доступ. Без него телефон к панели не подключится."), Bad);
                    RefreshWebAndProfiles();
                }));
            });
        });
        left.Children.Add(ButtonRow(8, _openWebButton, _copyPhoneButton, _copyObsButton, _firewallButton));
        _webNoteText = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap };
        left.Children.Add(_webNoteText);
        grid.Children.Add(left);

        var qr = new Grid();
        _qrImage = new System.Windows.Controls.Image { Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(_qrImage, BitmapScalingMode.NearestNeighbor);
        _webQrHint = new TextBlock { Foreground = Muted, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8) };
        qr.Children.Add(_qrImage);
        qr.Children.Add(_webQrHint);
        var qrBox = new Border { Width = 176, Height = 176, Background = Brushes.Transparent, CornerRadius = new CornerRadius(12), Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Top, Child = qr };
        _qrBox = qrBox;
        Grid.SetColumn(qrBox, 1);
        grid.Children.Add(qrBox);
        sp.Children.Add(grid);
        return Card(sp);
    }

    private void SavePin(string pin)
    {
        if (!WebPanelServer.IsValidToken(pin))
        {
            _webNote = (new LocText("PIN не сохранён: нужно от {0} до {1} латинских букв и цифр без пробелов.", WebPanelServer.MinTokenLength, WebPanelServer.MaxTokenLength), Bad);
            RefreshWebAndProfiles();
            return;
        }
        bool changed = pin != _settings.WebPanelToken;
        _settings.WebPanelToken = pin;
        _webShowSecret = false;
        SaveApply();
        Commit(_pinBox, _settings.WebPanelToken);
        if (changed) _webNote = ("PIN изменён. Подключённые телефоны и OBS нужно подключить заново: старый адрес больше не действует.", Good);
        RefreshWebAndProfiles();
    }

    private void CopyWebAddress(string url, string? copiedNote = null)
    {
        // Буфер обмена может быть занят другой программой — тогда Windows отвечает ошибкой, а не ждёт.
        try { Clipboard.SetDataObject(url, true); _webNote = (copiedNote ?? "Адрес скопирован.", Good); }
        catch (Exception) { _webNote = ("Не удалось скопировать: буфер обмена занят другой программой. Повторите ещё раз.", Amber); }
        RefreshWebAndProfiles();
    }

    private static void OpenUrl(string url)
    {
        try { using var _ = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    private FrameworkElement BuildProfilesCard()
    {
        var sp = new StackPanel();
        sp.Children.Add(Section("ПРОФИЛИ ИГР"));
        _profileLiveText = new TextBlock { Foreground = Cyan, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        sp.Children.Add(_profileLiveText);
        sp.Children.Add(Toggle("Включать профили автоматически при запуске игры", () => _settings.GameProfilesEnabled, v => _settings.GameProfilesEnabled = v, RefreshWebAndProfiles));

        sp.Children.Add(SubSection("Для любой игры без своего профиля"));
        sp.Children.Add(Toggle("Сворачивать виджет в компактную полоску", () => _settings.AutoGameCompact, v => _settings.AutoGameCompact = v));
        sp.Children.Add(Toggle("Включать «клик-сквозь»", () => _settings.AutoGameClickThrough, v => _settings.AutoGameClickThrough = v));
        var fanRow = FormRow("Режим кулера GPU");
        fanRow.Children.Add(Choice(280, () => _settings.AutoGameFanMode, v => _settings.AutoGameFanMode = (string)v, GameProfilesEditor.FanOptions));
        sp.Children.Add(fanRow);
        var planRow = FormRow("Схема электропитания Windows");
        planRow.Children.Add(Choice(280, () => _settings.AutoGamePowerPlan, v => _settings.AutoGamePowerPlan = (string)v, GameProfilesEditor.PlanOptions));
        sp.Children.Add(planRow);

        sp.Children.Add(SubSection("Профили отдельных игр"));
        _profilesEditor = new GameProfilesEditor(_settings, SaveApply, _profilesEditor);
        sp.Children.Add(_profilesEditor);
        sp.Children.Add(Note("Профиль действует, пока игра запущена, а после выхода PulseEye возвращает прежние значения. Всё, что вы поменяли во время игры сами, остаётся как есть."));
        return Card(sp);
    }

    private FrameworkElement BuildSystemCard()
    {
        var sp = new StackPanel();
        sp.Children.Add(Section("ПАНЕЛЬ ЗАДАЧ, СЕТЬ И ЗАПУСК БЕЗ UAC"));
        sp.Children.Add(Toggle("Показывать мини-полоску на панели задач Windows", () => _settings.TaskbarStripEnabled, v => _settings.TaskbarStripEnabled = v));
        var stripStyleRow = FormRow("Стиль мини-полоски");
        stripStyleRow.Children.Add(Choice(300, () => _settings.TaskbarStripStyle, v => _settings.TaskbarStripStyle = (string)v,
            ("Aurora", "aurora"), ("Классика", "classic"), ("Моно", "mono"), ("С кривыми", "curve")));
        sp.Children.Add(stripStyleRow);
        sp.Children.Add(Toggle("Синхронизировать с дизайном виджета", () => _settings.TaskbarStripSyncWithWidget, v => _settings.TaskbarStripSyncWithWidget = v));
        sp.Children.Add(SubSection("ПОКАЗАТЕЛИ МИНИ-ПОЛОСКИ"));
        var stripMetricsPanel = new WrapPanel();
        foreach (var (kind, label) in new[] { ("cpu", "ЦП"), ("gpu", "ГП"), ("ram", "Память"), ("net", "Сеть"), ("ping", "Пинг"), ("fps", "FPS") })
        {
            var stripBox = CheckRow(label, _settings.TaskbarStripMetrics.Contains(kind, StringComparer.OrdinalIgnoreCase));
            stripBox.Margin = Th(0, 5, 16, 7);
            stripBox.Tag = kind;
            void OnStripMetricChanged(bool on)
            {
                if (_settings.TaskbarStripMetrics.Contains(kind, StringComparer.OrdinalIgnoreCase) == on) return;
                var next = new List<string>(_settings.TaskbarStripMetrics);
                if (on)
                {
                    if (!next.Contains(kind, StringComparer.OrdinalIgnoreCase)) next.Add(kind);
                }
                else next.RemoveAll(v => string.Equals(v, kind, StringComparison.OrdinalIgnoreCase));
                _settings.TaskbarStripMetrics = next;
                SaveApply();
                _settings.Normalize();
                foreach (var child in stripMetricsPanel.Children.OfType<CheckBox>())
                    child.IsChecked = child.Tag is string tag && _settings.TaskbarStripMetrics.Contains(tag, StringComparer.OrdinalIgnoreCase);
            }
            stripBox.Checked += (_, _) => OnStripMetricChanged(true);
            stripBox.Unchecked += (_, _) => OnStripMetricChanged(false);
            stripMetricsPanel.Children.Add(stripBox);
        }
        sp.Children.Add(stripMetricsPanel);
        sp.Children.Add(Note("Синхронизация берёт из активной темы виджета палитру, фон, шрифт и характер оформления, сохраняя выбранный стиль раскладки. Показатели, которые не помещаются в панель задач, временно скрываются, но остаются в настройках."));
        sp.Children.Add(Toggle("Измерять пинг и потери пакетов (отправляет запросы на сервер ниже раз в несколько секунд)", () => _settings.PingEnabled, v =>
        {
            _settings.PingEnabled = v;
            _settings.SetEnabled(MetricKind.Ping, v);
        }));
        var pingRow = FormRow("Сервер для пинга");
        var pingBox = EditBox("pingHost", _settings.PingTargetHost, 170);
        pingRow.Children.Add(pingBox);
        pingRow.Children.Add(Margin(MakeButton("Сохранить", (_, _) =>
        {
            _settings.PingTargetHost = pingBox.Text;
            SaveApply();
            Commit(pingBox, _settings.PingTargetHost);
        }), 8, 0, 0, 0));
        sp.Children.Add(pingRow);

        _taskAvailability = (ScheduledTaskHelper.CanInstall(Environment.ProcessPath, out LocText reason), reason);
        sp.Children.Add(SubSection("Запуск помощника датчиков без окна UAC"));
        _taskSchedStatusText = new TextBlock { Foreground = Muted, FontSize = 12, Margin = new Thickness(0, 0, 0, 6), TextWrapping = TextWrapping.Wrap };
        sp.Children.Add(_taskSchedStatusText);
        _taskInstallButton = MakeButton("Включить запуск без UAC", (_, _) => _ = ChangeHelperTaskAsync(install: true));
        _taskRemoveButton = MakeButton("Удалить задачу Планировщика", (_, _) => _ = ChangeHelperTaskAsync(install: false));
        sp.Children.Add(ButtonRow(0, _taskInstallButton, _taskRemoveButton));
        _taskResultText = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap };
        sp.Children.Add(_taskResultText);
        return Card(sp);
    }

    private async Task ChangeHelperTaskAsync(bool install)
    {
        if (_taskBusy) return;
        _taskBusy = true;
        _taskResult = ("Ожидаем подтверждение UAC…", Muted);
        RefreshHelperTask();
        try
        {
            // Ждёт ответа пользователя в окне UAC, поэтому не на UI-потоке.
            var (ok, message) = await Task.Run(() =>
            {
                bool done = install ? ScheduledTaskHelper.Install(null, out LocText text) : ScheduledTaskHelper.Uninstall(out text);
                return (done, text);
            });
            _taskResult = (message, ok ? Good : Amber);
        }
        catch (Exception ex) { _taskResult = (LocText.From(ex), Bad); }
        finally
        {
            _taskBusy = false;
            RefreshHelperTask();
        }
    }

    private void RefreshHelperTask()
    {
        if (_taskSchedStatusText == null || _taskInstallButton == null || _taskRemoveButton == null || _taskResultText == null) return;
        var state = ScheduledTaskHelper.GetStateCached(TimeSpan.FromSeconds(15));
        bool installed = ScheduledTaskHelper.IsInstalledCached(TimeSpan.FromSeconds(15));
        var (canInstall, reason) = _taskAvailability;
        (_taskSchedStatusText.Text, _taskSchedStatusText.Foreground) = state switch
        {
            HelperTaskState.Unknown => (Loc.T("Проверяем Планировщик заданий…"), Muted),
            HelperTaskState.Ready => (Loc.T("Включено: помощник датчиков запускается без окна UAC."), Good),
            HelperTaskState.OtherCopy => (Loc.T("Задача в Планировщике относится к другой копии PulseEye, поэтому эта копия её не использует."), Amber),
            _ when !canInstall => (reason.ToString(), Amber),
            _ => (Loc.T("Выключено: при запуске помощника Windows показывает окно UAC."), Muted),
        };
        _taskInstallButton.IsEnabled = canInstall && !_taskBusy && state is HelperTaskState.NotInstalled or HelperTaskState.OtherCopy;
        _taskRemoveButton.IsEnabled = installed && !_taskBusy;
        ShowNote(_taskResultText, _taskResult);
    }

    private FrameworkElement BuildAlertsCard()
    {
        var sp = new StackPanel();
        sp.Children.Add(Section("УВЕДОМЛЕНИЯ О ПЕРЕГРЕВЕ И ЗАРЯДЕ"));
        sp.Children.Add(Toggle("Включить уведомления (перегрев, остановка кулера, низкий заряд)", () => _settings.AlertsEnabled, v => _settings.AlertsEnabled = v, RefreshWebAndProfiles));
        sp.Children.Add(Toggle("Предупреждать об остановке кулера GPU под нагрузкой", () => _settings.AlertFanZeroRpm, v => _settings.AlertFanZeroRpm = v));
        sp.Children.Add(Toggle("Звук при критических предупреждениях", () => _settings.AlertSound, v => _settings.AlertSound = v));
        var row = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        TextBox Threshold(string label, string key, int value)
        {
            var box = EditBox(key, Invariant(value), 56);
            var cell = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 8) };
            cell.Children.Add(new TextBlock { Text = Loc.T(label), Foreground = Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            cell.Children.Add(box);
            row.Children.Add(cell);
            return box;
        }
        var battery = Threshold("Заряд ≤ %", "alertBattery", _settings.AlertBatteryPercent);
        var gpu = Threshold("GPU ≥ °C", "alertGpu", _settings.AlertGpuTempC);
        var hotspot = Threshold("GPU Hotspot ≥ °C", "alertHotspot", _settings.AlertGpuHotspotC);
        var cpu = Threshold("CPU ≥ °C", "alertCpu", _settings.AlertCpuTempC);
        var ssd = Threshold("SSD ≥ °C", "alertSsd", _settings.AlertSsdTempC);
        row.Children.Add(Margin(MakeButton("Применить пороги", (_, _) =>
        {
            _settings.AlertBatteryPercent = Math.Max(1, ReadInt(battery, _settings.AlertBatteryPercent));
            _settings.AlertGpuTempC = Math.Max(1, ReadInt(gpu, _settings.AlertGpuTempC));
            _settings.AlertGpuHotspotC = Math.Max(1, ReadInt(hotspot, _settings.AlertGpuHotspotC));
            _settings.AlertCpuTempC = Math.Max(1, ReadInt(cpu, _settings.AlertCpuTempC));
            _settings.AlertSsdTempC = Math.Max(1, ReadInt(ssd, _settings.AlertSsdTempC));
            SaveApply();
            Commit(battery, Invariant(_settings.AlertBatteryPercent));
            Commit(gpu, Invariant(_settings.AlertGpuTempC));
            Commit(hotspot, Invariant(_settings.AlertGpuHotspotC));
            Commit(cpu, Invariant(_settings.AlertCpuTempC));
            Commit(ssd, Invariant(_settings.AlertSsdTempC));
        }), 0, 0, 0, 8));
        sp.Children.Add(row);
        _alertsFeed = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        sp.Children.Add(_alertsFeed);
        return Card(sp);
    }

    private void RefreshWebAndProfiles()
    {
        RefreshWebPanel();
        if (_profileLiveText != null && _profiles != null)
        {
            bool playing = _profiles.ActiveGame is { Length: > 0 };
            string text = playing ? Loc.Format("Сейчас действует профиль «{0}» для игры {1}.", _profiles.ActiveProfileName, _profiles.ActiveGame)
                : _settings.GameProfilesEnabled ? Loc.T("Сейчас ни один профиль не действует. Он включится сам, когда запустится подходящая игра.")
                : Loc.T("Профили выключены: список ниже сохраняется, но не применяется.");
            var warning = _profiles.Warning;
            _profileLiveText.Text = warning.IsEmpty ? text : text + "\n" + warning;
            _profileLiveText.Foreground = !warning.IsEmpty ? Amber : playing ? Good : Muted;
        }
        RefreshHelperTask();
        RefreshAlertsFeed();
    }

    private void RefreshWebPanel()
    {
        if (_webPanel == null || _webStatusText == null || _webUrlText == null || _webObsText == null || _webApiText == null
            || _webWarningText == null || _webNoteText == null || _webQrHint == null || _qrImage == null) return;
        bool running = _webPanel.IsRunning, lan = running && _webPanel.LanAccess, enabled = _settings.WebPanelEnabled;
        // Подтверждённый PIN/QR перестаёт показываться, если меняется состояние доступа (сервер, LAN).
        if (running != _webSecretLastRunning || lan != _webSecretLastLan)
        {
            _webShowSecret = false;
            _webSecretLastRunning = running;
            _webSecretLastLan = lan;
        }
        // Один статус из четырёх по фактическому состоянию сервера, а не по одним только галочкам настроек.
        if (running)
        {
            _webStatusText.Text = lan
                ? Loc.Format("Веб-панель работает в локальной сети · подключено экранов: {0}", _webPanel.ConnectedClients)
                : Loc.Format("Веб-панель работает только на этом компьютере (PIN не нужен) · подключено экранов: {0}", _webPanel.ConnectedClients);
            _webStatusText.Foreground = Good;
        }
        else if (enabled)
        {
            _webStatusText.Text = Loc.Format("Веб-панель не запустилась: {0} Проверьте порт {1} ниже — возможно, он занят другой программой, и выберите свободный.", _webPanel.Status, _settings.WebPanelPort);
            _webStatusText.Foreground = Bad;
        }
        else
        {
            _webStatusText.Text = Loc.T("Веб-панель выключена. Включите её переключателем выше.");
            _webStatusText.Foreground = Muted;
        }
        _webWarningText.Text = lan
            ? Loc.T("Внимание: панель видна всем в вашей локальной сети. Открыть её может любой, кто знает PIN, а данные идут без шифрования. Не включайте доступ в чужих и общественных сетях Wi-Fi.")
              + " " + Loc.T("Телефону нужно разрешение брандмауэра Windows: если он не подключается, нажмите «Разрешить в брандмауэре» ниже и подтвердите запрос.")
            : running
                ? Loc.T("Для телефона включите «Доступ из локальной сети» — тогда страницу защитит PIN-код.")
                : "";
        _webWarningText.Foreground = lan ? Amber : Muted;

        // PIN и QR — только при реально работающем доступе из локальной сети; до этого секрет скрыт до явной команды.
        bool showSecret = lan || _webShowSecret;
        if (_pinRow != null) _pinRow.Visibility = showSecret ? Visibility.Visible : Visibility.Collapsed;
        if (_showSecretButton != null) _showSecretButton.Visibility = showSecret ? Visibility.Collapsed : Visibility.Visible;

        string phoneUrl = lan ? _webPanel.PhoneAccessUrl : "";
        ShowLine(_webUrlText, lan ? Loc.Format("Телефон или планшет: {0}", phoneUrl) : "");
        ShowLine(_webObsText, running ? Loc.Format("Источник «Браузер» в OBS: {0}", _webPanel.ObsUrl) : "");
        ShowLine(_webApiText, running ? $"JSON API: {_webPanel.ApiUrl}" : "");
        if (_openWebButton != null) _openWebButton.IsEnabled = running;
        if (_copyPhoneButton != null) _copyPhoneButton.IsEnabled = lan;
        if (_copyObsButton != null) _copyObsButton.IsEnabled = running;
        if (_firewallButton != null) _firewallButton.IsEnabled = lan;
        ShowNote(_webNoteText, _webNote);

        bool showQr = lan;
        _webQrHint.Text = showQr ? "" : running
            ? Loc.T("QR-код появится, когда веб-панель включена и открыт доступ из локальной сети.")
            : Loc.T("QR-код недоступен: веб-панель не запущена.");
        _webQrHint.Foreground = Muted;
        if (_qrBox != null)
        {
            _qrBox.Background = showQr ? Brushes.White : Brushes.Transparent;
            _qrBox.Padding = new Thickness(showQr ? 8 : 0);
        }
        if (phoneUrl == _lastQrUrl && (_qrImage.Source != null) == showQr) return;
        _lastQrUrl = phoneUrl;
        try { _qrImage.Source = showQr ? QrCodeGenerator.CreateWpfImage(phoneUrl) : null; }
        catch (Exception) { _qrImage.Source = null; }
    }

    private static void ShowLine(TextBlock target, string text)
    {
        target.Text = text;
        target.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private static void ShowNote(TextBlock target, (LocText Text, Brush Color) note)
    {
        ShowLine(target, note.Text);
        if (note.Color != null) target.Foreground = note.Color;
    }

    private void RefreshAlertsFeed()
    {
        if (_alertsFeed == null || _alerts == null) return;
        var list = _alerts.RecentAlerts;
        string sig = $"{_settings.AlertsEnabled}|" + string.Join("|", list.Take(6).Select(e => $"{e.Key}@{e.Timestamp.Ticks}"));
        if (_alertsFeed.Children.Count > 0 && sig == _alertsSig) return;
        _alertsSig = sig;
        _alertsFeed.Children.Clear();
        if (list.Count == 0)
        {
            _alertsFeed.Children.Add(new TextBlock { Text = Loc.T(_settings.AlertsEnabled ? "Предупреждений пока не было." : "Уведомления выключены."), Foreground = Muted, FontSize = 12 });
            return;
        }
        foreach (var ev in list.Take(6))
            _alertsFeed.Children.Add(new TextBlock { Text = $"[{ev.Timestamp:HH:mm:ss}] {ev.Title} — {ev.Message}", Foreground = ev.Severity == AlertSeverity.Critical ? Bad : Amber, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) });
    }

    // ───────────────────────── Quick settings ─────────────────────────
    private (LocText Text, Brush Color) _hkNote;

    private FrameworkElement BuildQuickSettings()
    {
        var panel = new StackPanel();
        panel.Children.Add(PageTitle(Loc.T("Быстрые настройки"), Loc.T("Применяются сразу и сохраняются. Полный набор параметров — на вкладке «Настройки».")));
        var potato = new StackPanel();
        var potatoToggle = Toggle("Режим картошки · FPS, ЦП, ГП и температуры", () => _settings.PotatoMode, v => _settings.PotatoMode = v);
        potatoToggle.FontWeight = FontWeights.SemiBold;
        potato.Children.Add(potatoToggle);
        potato.Children.Add(new TextBlock { Text = Loc.T("При включении останутся FPS, загрузка и температуры ЦП/ГП. Когда режим выключен, набор показателей обычный."), FontSize = 12, Foreground = Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) });
        panel.Children.Add(Card(potato));
        panel.Children.Add(BuildUpdatesCard());

        var sp2 = new StackPanel();
        sp2.Children.Add(Section("ТРЕЙ И ГОРЯЧИЕ КЛАВИШИ"));
        var trayRow = FormRow("Значок в системном трее");
        trayRow.Children.Add(Choice(260, () => _settings.TrayIconMode, v => _settings.TrayIconMode = (string)v, ("Логотип PulseEye", "default"), ("Температура GPU", "gpu_temp"), ("Температура CPU", "cpu_temp"), ("Занятость RAM", "ram")));
        sp2.Children.Add(trayRow);
        sp2.Children.Add(Toggle("Глобальные горячие клавиши включены", () => _settings.HotkeysEnabled, v => _settings.HotkeysEnabled = v));
        sp2.Children.Add(HotkeyRow("Открыть настройки", () => _settings.HotkeySettings, v => _settings.HotkeySettings = v));
        sp2.Children.Add(HotkeyRow("Клик-сквозь", () => _settings.HotkeyClickThrough, v => _settings.HotkeyClickThrough = v));
        sp2.Children.Add(HotkeyRow("Компактная полоска", () => _settings.HotkeyToggleCompact, v => _settings.HotkeyToggleCompact = v));
        _hkStatus = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
        ShowNote(_hkStatus, _hkNote);
        sp2.Children.Add(_hkStatus);
        panel.Children.Add(Card(sp2));

        var sp3 = new StackPanel();
        sp3.Children.Add(Section("ДИАГНОСТИКА И ДАННЫЕ"));
        var pollRow = FormRow("Обновление датчиков");
        pollRow.Children.Add(Choice(180, () => _settings.PollIntervalMs, v => _settings.PollIntervalMs = (int)v, ("250 мс · отзывчивее", 250), ("500 мс", 500), ("1 с · баланс", 1000), ("2 с · экономия", 2000)));
        sp3.Children.Add(pollRow);
        var historyRow = FormRow("История графиков в памяти");
        historyRow.Children.Add(Choice(180, () => _settings.HistoryMinutes, v => _settings.HistoryMinutes = (int)v, MinuteOptions(15, 30, 60, 120, 240, 720)));
        sp3.Children.Add(historyRow);
        sp3.Children.Add(Toggle("Включать выбранный режим кулера при старте PulseEye", () => _settings.FanApplyOnStart, v => _settings.FanApplyOnStart = v));
        var open = MakeButton("Открыть полные настройки", (_, _) => SelectPage(SettingsTabIndex));
        open.HorizontalAlignment = HorizontalAlignment.Left;
        open.Margin = new Thickness(0, 14, 0, 0);
        sp3.Children.Add(open);
        panel.Children.Add(Card(sp3));
        return Scroll(panel);
    }

    private static (string, object)[] MinuteOptions(params int[] minutes) =>
        minutes.Select(m => (Loc.Format("{0} мин", m), (object)m)).ToArray();

    private FrameworkElement BuildUpdatesCard()
    {
        var sp = new StackPanel();
        sp.Children.Add(Section("ОБНОВЛЕНИЯ PULSEEYE"));
        _updateStatus = new TextBlock { FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
        sp.Children.Add(_updateStatus);
        _updateCheckButton = MakeButton("Проверить обновления", (_, _) => _ = CheckUpdatesAsync());
        _updateInstallButton = MakeButton("Скачать и установить", (_, _) => _ = InstallUpdateAsync());
        _updateInstallButton.Background = Amber;
        _updateInstallButton.BorderBrush = Amber;
        _updateInstallButton.Foreground = CenterStyle.OnAccent;
        _updateCancelButton = MakeButton("Отменить", (_, _) => _updateCancel?.Cancel());
        sp.Children.Add(ButtonRow(0, _updateCheckButton, _updateInstallButton, _updateCancelButton, MakeButton("Открыть релизы на GitHub", (_, _) => OpenUrl(ReleasePage()))));
        _updateNotes = new TextBlock { Foreground = Ink, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), LineHeight = 18 };
        sp.Children.Add(_updateNotes);
        RefreshUpdatesCard();
        return Card(sp);
    }

    /// <summary>Адрес релиза пришёл из ответа сервера, поэтому открываем его, только если он ведёт в наш репозиторий.</summary>
    private string ReleasePage() =>
        _updateInfo?.ReleaseUrl is { } url && url.StartsWith(UpdateService.ReleasesPage + "/", StringComparison.OrdinalIgnoreCase) ? url : UpdateService.ReleasesPage;

    private void RefreshUpdatesCard()
    {
        if (_updateStatus == null || _updateNotes == null || _updateCheckButton == null || _updateInstallButton == null || _updateCancelButton == null) return;
        var (text, color) = _updateState;
        _updateStatus.Text = text.IsEmpty ? Loc.Format("Установлена версия {0}. Кнопка проверит последний релиз на GitHub.", UpdateCheckResult.Format(UpdateService.CurrentVersion)) : text;
        _updateStatus.Foreground = color ?? Muted;
        bool available = _updateInfo is { Ok: true, UpdateAvailable: true };
        bool hasInstaller = available && _updateInfo!.Installer != null && _updateInfo.Checksums != null;
        // Кнопка установки остаётся в карточке всегда: без проверенного обновления она просто недоступна.
        // Ставит обновление и копия, распакованная вручную: установщик положит свежую версию в Program Files
        // (или обновит уже установленную там) и запустит её, а эта папка останется как была.
        _updateCheckButton.IsEnabled = !_updateBusy;
        _updateInstallButton.Visibility = Visibility.Visible;
        _updateInstallButton.IsEnabled = hasInstaller && !_updateBusy;
        _updateInstallButton.Content = hasInstaller ? Loc.Format("Установить {0}", _updateInfo!.LatestText) : Loc.T("Установить обновление");
        _updateCancelButton.Visibility = _updateCancel != null ? Visibility.Visible : Visibility.Collapsed;
        if (!available) { ShowLine(_updateNotes, ""); return; }
        string about = Loc.T(!hasInstaller ? "К этому релизу ещё не приложен установщик. Загляните на страницу релиза."
            : UpdateService.InstallScope() != null
                ? "PulseEye скачает установщик с GitHub, проверит его по SHA-256, закроется, обновится и запустится снова."
                : "Эта копия распакована вручную: установщик поставит обновлённую версию в Program Files и запустит её; эта папка останется как есть.");
        string notes = UpdateService.NotesPreview(_updateInfo!);
        ShowLine(_updateNotes, string.IsNullOrWhiteSpace(notes) ? about : about + "\n\n" + Loc.T("Что нового:") + "\n" + notes);
    }

    private void SetUpdateState(LocText text, Brush color)
    {
        _updateState = (text, color);
        RefreshUpdatesCard();
    }

    private async Task CheckUpdatesAsync()
    {
        if (_updateBusy) return;
        _updateBusy = true;
        _updateInfo = null;
        SetUpdateState("Проверяем релизы на GitHub…", Muted);
        try
        {
            var info = await UpdateService.CheckAsync();
            _updateInfo = info;
            _updateState = (info.Message, !info.Ok ? Bad : info.UpdateAvailable ? Good : Muted);
        }
        catch (Exception ex) { _updateState = (new LocText("Ошибка проверки: {0}", LocText.From(ex)), Bad); }
        finally
        {
            _updateBusy = false;
            RefreshUpdatesCard();
        }
    }

    private async Task InstallUpdateAsync()
    {
        if (_updateBusy || _updateInfo is not { Ok: true, UpdateAvailable: true, Installer: not null } info) return;
        var answer = MessageBox.Show(this,
            Loc.Format("Скачать и установить PulseEye {0}?", info.LatestText) + "\n\n" + Loc.T(UpdateService.InstallScope() != null
                ? "PulseEye закроется, установщик заменит файлы и запустит новую версию. Настройки сохранятся."
                : "Эта копия распакована вручную: установщик поставит обновлённую версию в Program Files и запустит её; эта папка останется как есть.")
                + "\n\n" + (UpdateService.InstallScope() ?? "ZIP / Scoop → /ALLUSERS") + "\n" + UpdateService.InstallDestination,
            Loc.T("PulseEye · обновление"), MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes || _updateBusy) return;
        _updateBusy = true;
        using var cancel = new CancellationTokenSource();
        _updateCancel = cancel;
        bool started = false;
        try
        {
            SetUpdateState(new LocText("Скачиваем установщик… {0:0}%", 0), Cyan);
            var progress = new Progress<double>(percent =>
            {
                if (ReferenceEquals(_updateCancel, cancel)) SetUpdateState(new LocText("Скачиваем установщик… {0:0}%", percent), Cyan);
            });
            string path = await UpdateService.DownloadInstallerAsync(info, progress, cancel.Token);
            _updateCancel = null;
            SetUpdateState("Файл проверен по SHA-256. Запускаем установщик…", Good);
            if (_installUpdate != null) started = _installUpdate(path);
            else { UpdateService.ScheduleInstaller(path); started = true; }
            if (!started) _updateState = ("Установщик не запустился. Можно попробовать ещё раз.", Bad);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { _updateState = ("Загрузка отменена.", Muted); }
        catch (Exception ex) { _updateState = (new LocText("Не удалось установить обновление: {0}", LocText.From(ex)), Bad); }
        finally
        {
            _updateCancel = null;
            _updateBusy = started;
            RefreshUpdatesCard();
        }
    }

    private TextBlock? _hkStatus;
    private TextBlock? _updateStatus;
    private TextBlock? _updateNotes;
    private Button? _updateCheckButton, _updateInstallButton, _updateCancelButton;
    private UpdateCheckResult? _updateInfo;
    private (LocText Text, Brush? Color) _updateState;
    private CancellationTokenSource? _updateCancel;
    private bool _updateBusy;

    private FrameworkElement HotkeyRow(string label, Func<string> get, Action<string> set)
    {
        var row = FormRow(label);
        var box = EditBox("hotkey:" + label, get(), 160);
        row.Children.Add(box);
        row.Children.Add(Margin(MakeButton("Применить", (_, _) =>
        {
            if (!HotkeyBinding.TryParse(box.Text, out var parsed)) _hkNote = ("Такое сочетание не подходит. Пример: Ctrl+Alt+S", Bad);
            else if (parsed.Text != get() && new[] { _settings.HotkeySettings, _settings.HotkeyClickThrough, _settings.HotkeyToggleCompact }.Contains(parsed.Text))
                _hkNote = (new LocText("Сочетание {0} уже назначено другому действию PulseEye.", parsed.Text), Bad);
            else
            {
                set(parsed.Text);
                _settings.HotkeysEnabled = true;
                SaveApply();
                Commit(box, get());
                _hkNote = (new LocText("Сохранено: {0} — {1}.", new LocText(label), parsed.Text), Good);
            }
            if (_hkStatus != null) ShowNote(_hkStatus, _hkNote);
        }), 8, 0, 0, 0));
        return row;
    }

    private void SaveApply() { _settings.Normalize(); _apply(); }
    // ───────────────────────── Export ─────────────────────────
    private void ShowInfo(string text) => MessageBox.Show(this, text, "PulseEye", MessageBoxButton.OK, MessageBoxImage.Information);
    private void ShowSaveError(Exception ex) => MessageBox.Show(this, Loc.Format("Не удалось сохранить файл: {0}", LocText.From(ex)), "PulseEye", MessageBoxButton.OK, MessageBoxImage.Warning);

    private async Task ExportCsvAsync()
    {
        string? lastDirectory = string.IsNullOrWhiteSpace(_settings.LastCsvDirectory) ? null : Path.GetDirectoryName(_settings.LastCsvDirectory);
        var dlg = new SaveFileDialog
        {
            Title = Loc.T("Экспорт истории PulseEye"),
            Filter = Loc.T("Таблица CSV") + " (*.csv)|*.csv",
            FileName = $"PulseEye-history-{DateTime.Now:yyyyMMdd-HHmm}.csv",
            InitialDirectory = Directory.Exists(lastDirectory) ? lastDirectory : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            int count = _journal.Count;
            await _journal.ExportCsvToFileAsync(dlg.FileName);
            _settings.LastCsvDirectory = dlg.FileName;
            SaveApply();
            ShowInfo(Loc.Format("Сохранено записей: {0}.", count) + "\n" + dlg.FileName);
        }
        catch (Exception ex) { ShowSaveError(ex); }
    }

    private async Task ExportReportsAsync()
    {
        var dlg = new SaveFileDialog { Title = Loc.T("Экспорт отчётов PulseEye"), Filter = "Markdown (*.md)|*.md", FileName = $"PulseEye-sessions-{DateTime.Now:yyyyMMdd}.md" };
        if (dlg.ShowDialog(this) != true) return;
        var reps = _sessions.GetReports();
        try
        {
            await HistoryJournal.AtomicWriteAllTextAsync(dlg.FileName, BuildReportsMarkdown(reps, DateTime.Now));
            ShowInfo(Loc.Format("Сохранено отчётов: {0}.", reps.Count) + "\n" + dlg.FileName);
        }
        catch (Exception ex) { ShowSaveError(ex); }
    }

    internal static string BuildReportsMarkdown(IReadOnlyList<SessionReport> reps, DateTime now)
    {
        string none = Loc.T("н/д");
        string N(double? value) => value is double v ? Fmt.N(v, "0.0") : none;
        var sb = new StringBuilder();
        sb.AppendLine("# " + Loc.T("PulseEye · отчёты игровых сессий")).AppendLine();
        sb.AppendLine(Loc.Format("Сформировано: {0}. Отчётов: {1}.", now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), reps.Count)).AppendLine();
        foreach (var r in reps)
        {
            sb.AppendLine($"## {r.AppName} — {r.StartLocal.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} … {r.EndLocal.ToString("HH:mm", CultureInfo.InvariantCulture)}").AppendLine();
            sb.AppendLine("- " + Loc.Format("Длительность: {0}", Fmt.Duration(r.DurationSeconds)));
            sb.AppendLine("- " + Loc.Format("Средний FPS: {0}; худшая секунда: {1}; 1% low: {2}", N(r.AvgFps), N(r.MinFps), N(r.Low1Fps)));
            sb.AppendLine("- " + Loc.Format("Худший кадр: {0} мс; кадров: {1}; статтеров: {2}", N(r.WorstFrameMs), r.Frames, r.StutterCount));
            sb.AppendLine("- " + Loc.Format("GPU: макс. {0}°C, средняя {1}°C; CPU: макс. {2}°C", N(r.GpuTempMaxC), N(r.GpuTempAvgC), N(r.CpuTempMaxC)));
            string reasons = string.Join(", ", r.ThrottleReasons.Select(t => $"{Loc.T(t.Reason)}: {t.Events}"));
            sb.AppendLine("- " + Loc.Format("Троттлинг: {0} раз, {1}", r.ThrottleEvents, Fmt.Duration(r.ThrottleSeconds)) + (reasons.Length > 0 ? $" ({reasons})" : ""));
            if (r.AutopsySummary is { Count: > 0 })
            {
                sb.AppendLine("- " + Loc.T("Разбор сессии") + ":");
                foreach (var line in r.AutopsySummary) sb.AppendLine("  - " + line);
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static readonly System.Text.Json.JsonSerializerOptions ExportJson = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new LocTextPlainJsonConverter() },
    };

    private async Task ExportReportsJsonAsync()
    {
        var dlg = new SaveFileDialog { Title = Loc.T("Экспорт отчётов PulseEye"), Filter = "JSON (*.json)|*.json", FileName = $"PulseEye-sessions-{DateTime.Now:yyyyMMdd}.json" };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            var reps = _sessions.GetReports();
            await HistoryJournal.AtomicWriteAllTextAsync(dlg.FileName, System.Text.Json.JsonSerializer.Serialize(reps, ExportJson));
            ShowInfo(Loc.Format("Сохранено отчётов: {0}.", reps.Count) + "\n" + dlg.FileName);
        }
        catch (Exception ex) { ShowSaveError(ex); }
    }

    // ───────────────────────── UI helpers ─────────────────────────
    private static SolidColorBrush Solid(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }
    private static Thickness Th(double l, double t, double r, double b) => new(l, t, r, b);
    private static new FrameworkElement Margin(FrameworkElement e, double l, double t, double r, double b) { e.Margin = Th(l, t, r, b); return e; }
    private static string Invariant(int value) => value.ToString(CultureInfo.InvariantCulture);
    /// <summary>Перевод прописными буквами по правилам языка: в турецком «i» становится «İ».</summary>
    private static string Upper(string text) => Loc.T(text).ToUpper(Loc.Culture);
    private static StackPanel PageTitle(string title, string subtitle)
    {
        var sp = new StackPanel { Margin = Th(0, 2, 0, 14) };
        sp.Children.Add(new TextBlock { Text = Loc.T(title), FontSize = 22, FontWeight = FontWeights.Bold, Foreground = Ink, TextWrapping = TextWrapping.Wrap });
        sp.Children.Add(new TextBlock { Text = Loc.T(subtitle), FontSize = 12, Foreground = Muted, Margin = Th(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap });
        return sp;
    }
    private static Border Card(UIElement child) => new() { Background = Panel, BorderBrush = Stroke, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = Th(16, 13, 16, 13), Margin = Th(0, 0, 0, 12), Child = child };
    private static Border EmptyCard(string text) => new() { Background = Panel, BorderBrush = Stroke, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(16), Child = new TextBlock { Text = Loc.T(text), Foreground = Muted, TextWrapping = TextWrapping.Wrap } };
    private static TextBlock Section(string text) => new() { Text = Loc.T(text), FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Ink, TextWrapping = TextWrapping.Wrap, Margin = Th(0, 0, 0, 8) };
    private static TextBlock SubSection(string text) => new() { Text = Loc.T(text), FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Ink, TextWrapping = TextWrapping.Wrap, Margin = Th(0, 12, 0, 4) };
    private static TextBlock Note(string text) => new() { Text = Loc.T(text), Foreground = Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = Th(0, 12, 0, 0) };
    private static ScrollViewer Scroll(UIElement child) => new() { Content = child, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 8, 0) };
    /// <summary>Длинное значение уменьшается, чтобы не вылезать из своей ячейки.</summary>
    private static Viewbox Shrink(TextBlock text) => new() { Child = text, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left };
    internal static Button MakeButton(string text, RoutedEventHandler click)
    {
        var b = new Button { Content = Loc.T(text), Height = 30, Padding = Th(12, 0, 12, 0), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Ink, Background = Panel2, BorderBrush = Stroke, BorderThickness = new Thickness(1), Cursor = System.Windows.Input.Cursors.Hand, Template = ActionButtonTemplate };
        b.Click += click;
        return b;
    }
    /// <summary>Ряд кнопок, который переносится на новую строку, если подписи на выбранном языке длиннее.</summary>
    internal static WrapPanel ButtonRow(double top, params FrameworkElement[] buttons)
    {
        var row = new WrapPanel { Margin = Th(0, top, 0, 0) };
        foreach (var b in buttons) { b.Margin = Th(0, 0, 8, 8); row.Children.Add(b); }
        return row;
    }
    internal static CheckBox CheckRow(string text, bool value) => new()
    {
        Content = new TextBlock { Text = Loc.T(text), TextWrapping = TextWrapping.Wrap }, IsChecked = value, Foreground = Ink, FontSize = 13, Margin = Th(0, 5, 0, 7),
    };
    /// <summary>Переключатель настройки: сохраняет выбор и сам подхватывает изменения из трея, горячих клавиш и других вкладок.
    /// Слушает Checked/Unchecked (а не Click): состояние меняют и мышь, и Toggle из UI Automation.</summary>
    private CheckBox Toggle(string text, Func<bool> get, Action<bool> set, Action? after = null)
    {
        var cb = CheckRow(text, get());
        cb.Checked += (_, _) => ToggleChanged(cb, true, get, set, after);
        cb.Unchecked += (_, _) => ToggleChanged(cb, false, get, set, after);
        _syncers.Add(() => { if (cb.IsChecked != get()) cb.IsChecked = get(); });
        return cb;
    }
    private void ToggleChanged(CheckBox cb, bool value, Func<bool> get, Action<bool> set, Action? after)
    {
        if (get() == value) return;
        set(value);
        SaveApply();
        after?.Invoke();
        if (cb.IsChecked != get()) cb.IsChecked = get();
    }
    internal static StackPanel FormRow(string label, double labelWidth = 300)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = Th(0, 5, 0, 5) };
        row.Children.Add(new TextBlock { Text = Loc.T(label), Foreground = Ink, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Width = labelWidth - 12, Margin = Th(0, 0, 12, 0) });
        return row;
    }
    /// <summary>Список с переведёнными подписями. Ширина — не меньше заданной и достаточная для самой длинной подписи.</summary>
    internal static ComboBox Combo(double width, params (string Label, object Value)[] options)
    {
        var cb = new ComboBox { Height = 30, Background = CenterStyle.Panel, Foreground = Ink, BorderBrush = Stroke, BorderThickness = new Thickness(1), FontSize = 12.5, VerticalContentAlignment = VerticalAlignment.Center, SelectedValuePath = "Tag" };
        foreach (var (label, value) in options)
        {
            string text = Loc.T(label);
            width = Math.Max(width, Math.Min(420, TextWidth(text, 12.5) + 52));
            cb.Items.Add(new ComboBoxItem { Content = text, Tag = value });
        }
        cb.Width = width;
        return cb;
    }
    private static double TextWidth(string text, double size) =>
        Math.Ceiling(new FormattedText(text, Loc.Culture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, Brushes.White, 1.0).WidthIncludingTrailingWhitespace);
    /// <summary>Список, привязанный к настройке: выбор сразу сохраняется, а изменения из других мест подхватываются.</summary>
    private ComboBox Choice(double width, Func<object> get, Action<object> set, params (string Label, object Value)[] options)
    {
        var cb = Combo(width, options);
        cb.SelectedValue = get();
        cb.SelectionChanged += (_, _) =>
        {
            if (cb.SelectedValue is not { } value || Equals(value, get())) return;
            set(value);
            SaveApply();
        };
        _syncers.Add(() => { if (!cb.IsDropDownOpen && !Equals(cb.SelectedValue, get())) cb.SelectedValue = get(); });
        return cb;
    }
    internal static TextBox InputBox(string text, double width = 70) => new() { Text = text, Width = width, Height = 28, Background = CenterStyle.Panel, Foreground = Ink, CaretBrush = Cyan, BorderBrush = Stroke, BorderThickness = new Thickness(1), Padding = new Thickness(7, 3, 7, 3), VerticalContentAlignment = VerticalAlignment.Center };

    // Ввод, который ещё не применён кнопкой, не должен пропадать при смене языка, когда страницы строятся заново.
    private readonly List<Action> _syncers = new();
    private readonly Dictionary<string, Func<object?>> _edits = new();
    private Dictionary<string, object> _keptEdits = new();
    private T Kept<T>(string key, T saved) => _keptEdits.TryGetValue(key, out var value) && value is T kept ? kept : saved;
    /// <summary>Поле, значение которого применяет отдельная кнопка. В Tag — последнее сохранённое значение.</summary>
    private TextBox EditBox(string key, string saved, double width = 70)
    {
        var box = InputBox(Kept(key, saved), width);
        box.Tag = saved;
        _edits[key] = () => box.Text != (string)box.Tag ? box.Text : null;
        return box;
    }
    private static void Commit(TextBox? box, string saved)
    {
        if (box == null) return;
        box.Tag = saved;
        box.Text = saved;
    }
    private void InstallDarkTemplates()
    {
        const string ns = "xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";
        var item = (Style)System.Windows.Markup.XamlReader.Parse($@"
<Style {ns} TargetType='ComboBoxItem'>
  <Setter Property='Foreground' Value='{{DynamicResource CC.Ink}}'/>
  <Setter Property='Background' Value='Transparent'/>
  <Setter Property='Padding' Value='11,7'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ComboBoxItem'>
        <Border x:Name='Bd' Background='{{TemplateBinding Background}}' Padding='{{TemplateBinding Padding}}' CornerRadius='6'>
          <ContentPresenter/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Bd' Property='Background' Value='{{DynamicResource CC.HoverBg}}'/></Trigger>
          <Trigger Property='IsSelected' Value='True'><Setter TargetName='Bd' Property='Background' Value='{{DynamicResource CC.ActiveBg}}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");
        var combo = (Style)System.Windows.Markup.XamlReader.Parse($@"
<Style {ns} TargetType='ComboBox'>
  <Setter Property='Foreground' Value='{{DynamicResource CC.Ink}}'/>
  <Setter Property='Background' Value='{{DynamicResource CC.Panel}}'/>
  <Setter Property='BorderBrush' Value='{{DynamicResource CC.LineStrong}}'/>
  <Setter Property='BorderThickness' Value='1'/>
  <Setter Property='FontSize' Value='12.5'/>
  <Setter Property='ItemContainerStyle' Value='{{x:Null}}'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ComboBox'>
        <Grid>
          <ToggleButton x:Name='ToggleButton' Focusable='False' ClickMode='Press' IsChecked='{{Binding IsDropDownOpen, RelativeSource={{RelativeSource TemplatedParent}}, Mode=TwoWay}}'>
            <ToggleButton.Template>
              <ControlTemplate TargetType='ToggleButton'>
                <Border x:Name='Bd' Background='{{DynamicResource CC.Panel}}' BorderBrush='{{DynamicResource CC.LineStrong}}' BorderThickness='1' CornerRadius='8'>
                                  </Border>
                <ControlTemplate.Triggers>
                  <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='BorderBrush' Value='{{DynamicResource CC.Accent}}'/></Trigger>
                  <Trigger Property='IsChecked' Value='True'><Setter TargetName='Bd' Property='BorderBrush' Value='{{DynamicResource CC.Accent}}'/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </ToggleButton.Template>
          </ToggleButton>
          <ContentPresenter IsHitTestVisible='False' Content='{{TemplateBinding SelectionBoxItem}}' ContentTemplate='{{TemplateBinding SelectionBoxItemTemplate}}' Margin='12,0,32,0' VerticalAlignment='Center' HorizontalAlignment='Left' TextElement.Foreground='{{DynamicResource CC.Ink}}'/>
          <Path Data='M 0 0 L 4.5 4.5 L 9 0' Stroke='{{DynamicResource CC.Accent}}' StrokeThickness='1.8' StrokeStartLineCap='Round' StrokeEndLineCap='Round' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,13,0' IsHitTestVisible='False'/>
          <Popup x:Name='PART_Popup' Placement='Bottom' IsOpen='{{TemplateBinding IsDropDownOpen}}' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>
            <Border Background='{{DynamicResource CC.Panel2}}' BorderBrush='{{DynamicResource CC.Dim}}' BorderThickness='1' CornerRadius='9' MinWidth='{{Binding ActualWidth, ElementName=ToggleButton}}' MaxHeight='330' Padding='4' Margin='0,4,0,0'>
              <Border.Effect><DropShadowEffect BlurRadius='18' ShadowDepth='5' Opacity='0.45' Color='#000000'/></Border.Effect>
              <ScrollViewer VerticalScrollBarVisibility='Auto'><ItemsPresenter/></ScrollViewer>
            </Border>
          </Popup>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");
        var check = (Style)System.Windows.Markup.XamlReader.Parse($@"
<Style {ns} TargetType='CheckBox'>
  <Setter Property='Cursor' Value='Hand'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='CheckBox'>
        <Grid Background='Transparent' SnapsToDevicePixels='True' UseLayoutRounding='True'>
          <Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions>
          <Border x:Name='Box' Width='20' Height='20' CornerRadius='6' Background='{{DynamicResource CC.Panel}}' BorderBrush='{{DynamicResource CC.LineStrong}}' BorderThickness='1.5' VerticalAlignment='Center' SnapsToDevicePixels='True' UseLayoutRounding='True'>
            <Path x:Name='Mark' Width='11' Height='11' HorizontalAlignment='Center' VerticalAlignment='Center' Stretch='Uniform' Data='M 4.2,9.6 L 7.8,13.2 L 13.2,6.4' Stroke='{{DynamicResource CC.OnAccent}}' StrokeThickness='2.1' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' SnapsToDevicePixels='True' Visibility='Collapsed'/>
          </Border>
          <ContentPresenter Grid.Column='1' Margin='10,0,0,0' VerticalAlignment='Center' RecognizesAccessKey='False'/>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsChecked' Value='True'>
            <Setter TargetName='Box' Property='Background' Value='{{DynamicResource CC.Accent}}'/>
            <Setter TargetName='Box' Property='BorderBrush' Value='{{DynamicResource CC.Accent}}'/>
            <Setter TargetName='Mark' Property='Visibility' Value='Visible'/>
          </Trigger>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Box' Property='BorderBrush' Value='{{DynamicResource CC.Accent}}'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Box' Property='BorderBrush' Value='{{DynamicResource CC.Ink}}'/></Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");
        Resources[typeof(ComboBoxItem)] = item;
        Resources[typeof(ComboBox)] = combo;
        Resources[typeof(CheckBox)] = check;
        Resources[typeof(ScrollBar)] = ScrollBarStyle();
        Resources[typeof(TextBox)] = (Style)System.Windows.Markup.XamlReader.Parse($@"
<Style {ns} TargetType='TextBox'>
  <Setter Property='SelectionBrush' Value='{{DynamicResource CC.Accent}}'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='TextBox'>
        <Border x:Name='Bd' Background='{{TemplateBinding Background}}' BorderBrush='{{TemplateBinding BorderBrush}}' BorderThickness='{{TemplateBinding BorderThickness}}' CornerRadius='7'>
          <ScrollViewer x:Name='PART_ContentHost' Focusable='False' Margin='{{TemplateBinding Padding}}' VerticalAlignment='Center' HorizontalScrollBarVisibility='Hidden' VerticalScrollBarVisibility='Hidden'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='BorderBrush' Value='{{DynamicResource CC.LineHover}}'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Bd' Property='BorderBrush' Value='{{DynamicResource CC.Accent}}'/></Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");
        Resources[typeof(Slider)] = (Style)System.Windows.Markup.XamlReader.Parse($@"
<Style {ns} TargetType='Slider'>
  <Setter Property='Height' Value='24'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='Slider'>
        <Grid Background='Transparent'>
          <Border Height='5' CornerRadius='2.5' Background='{{DynamicResource CC.Track}}' VerticalAlignment='Center' Margin='4,0'/>
          <Track x:Name='PART_Track'>
            <Track.DecreaseRepeatButton>
              <RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>
                <RepeatButton.Template>
                  <ControlTemplate TargetType='RepeatButton'>
                    <Grid Background='Transparent'><Border Height='5' CornerRadius='2.5' Background='{{DynamicResource CC.Accent}}' VerticalAlignment='Center' Margin='4,0,0,0'/></Grid>
                  </ControlTemplate>
                </RepeatButton.Template>
              </RepeatButton>
            </Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Focusable='False' Opacity='0'/></Track.IncreaseRepeatButton>
            <Track.Thumb>
              <Thumb Width='18' Height='18' Cursor='Hand'>
                <Thumb.Template>
                  <ControlTemplate TargetType='Thumb'><Ellipse x:Name='Knob' Fill='{{DynamicResource CC.Ink}}' Stroke='{{DynamicResource CC.Accent}}' StrokeThickness='3'/></ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </Grid>
        <ControlTemplate.Triggers><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger></ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");
    }

    /// <summary>Тонкая тёмная полоса прокрутки. Действует и на встроенную вкладку настроек: её стили остались в другом окне.</summary>
    private static Style ScrollBarStyle()
    {
        const string ns = "xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";
        static string Template(bool vertical) => $@"
      <ControlTemplate TargetType='ScrollBar'>
        <Grid Background='Transparent'>
          <Track x:Name='PART_Track' IsDirectionReversed='{(vertical ? "True" : "False")}'>
            <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.{(vertical ? "PageUpCommand" : "PageLeftCommand")}' Focusable='False' Opacity='0'/></Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.{(vertical ? "PageDownCommand" : "PageRightCommand")}' Focusable='False' Opacity='0'/></Track.IncreaseRepeatButton>
            <Track.Thumb>
              <Thumb>
                <Thumb.Template>
                  <ControlTemplate TargetType='Thumb'>
                    <Border x:Name='Body' Background='{{DynamicResource CC.ScrollThumb}}' CornerRadius='3' Margin='{(vertical ? "2,3" : "3,2")}'/>
                    <ControlTemplate.Triggers>
                      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Body' Property='Background' Value='{{DynamicResource CC.Muted}}'/></Trigger>
                      <Trigger Property='IsDragging' Value='True'><Setter TargetName='Body' Property='Background' Value='{{DynamicResource CC.Accent}}'/></Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </Grid>
      </ControlTemplate>";
        return (Style)System.Windows.Markup.XamlReader.Parse($@"
<Style {ns} TargetType='ScrollBar'>
  <Setter Property='Background' Value='Transparent'/>
  <Setter Property='Width' Value='10'/>
  <Setter Property='MinWidth' Value='10'/>
  <Setter Property='Template'><Setter.Value>{Template(true)}</Setter.Value></Setter>
  <Style.Triggers>
    <Trigger Property='Orientation' Value='Horizontal'>
      <Setter Property='Width' Value='Auto'/>
      <Setter Property='Height' Value='10'/>
      <Setter Property='MinHeight' Value='10'/>
      <Setter Property='Template'><Setter.Value>{Template(false)}</Setter.Value></Setter>
    </Trigger>
  </Style.Triggers>
</Style>");
    }

    /// <summary>Кнопка тёмной темы: стандартный шаблон при наведении и в недоступном виде закрашивает её белым.</summary>
    private static readonly ControlTemplate ActionButtonTemplate = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
  <Border x:Name='Bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='8'>
    <Border x:Name='Shade' Background='Transparent' CornerRadius='7' Padding='{TemplateBinding Padding}'>
      <ContentPresenter VerticalAlignment='{TemplateBinding VerticalContentAlignment}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' RecognizesAccessKey='False'/>
    </Border>
  </Border>
  <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'>
      <Setter TargetName='Bd' Property='BorderBrush' Value='{DynamicResource CC.Accent}'/>
      <Setter TargetName='Shade' Property='Background' Value='{DynamicResource CC.HoverFill}'/>
    </Trigger>
    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Bd' Property='BorderBrush' Value='{DynamicResource CC.Accent}'/></Trigger>
    <Trigger Property='IsPressed' Value='True'><Setter TargetName='Shade' Property='Background' Value='{DynamicResource CC.PressFill}'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>");

    private static ControlTemplate NavButtonTemplate()
    {
        const string ns = "xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";
        return (ControlTemplate)System.Windows.Markup.XamlReader.Parse($@"
<ControlTemplate {ns} TargetType='Button'>
  <Border x:Name='Bd' Background='{{TemplateBinding Background}}' BorderBrush='{{TemplateBinding BorderBrush}}' BorderThickness='0' CornerRadius='9' Padding='{{TemplateBinding Padding}}'>
    <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{{TemplateBinding HorizontalContentAlignment}}' RecognizesAccessKey='True'/>
  </Border>
  <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Background' Value='{{DynamicResource CC.HoverBg}}'/></Trigger>
    <Trigger Property='IsPressed' Value='True'><Setter TargetName='Bd' Property='Background' Value='{{DynamicResource CC.PressedBg}}'/></Trigger>
    <Trigger Property='Tag' Value='active'><Setter TargetName='Bd' Property='Background' Value='{{DynamicResource CC.ActiveBg}}'/></Trigger>
    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Bd' Property='BorderBrush' Value='{{DynamicResource CC.Accent}}'/><Setter TargetName='Bd' Property='BorderThickness' Value='1'/></Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>");
    }

    private static readonly ControlTemplate CaptionButtonTemplate = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
  <Border x:Name='Bd' Background='{TemplateBinding Background}' CornerRadius='6'>
    <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/>
  </Border>
  <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Background' Value='{DynamicResource CC.HoverBg}'/></Trigger>
    <Trigger Property='IsPressed' Value='True'><Setter TargetName='Bd' Property='Background' Value='{DynamicResource CC.PressedBg}'/></Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>");

    /// <summary>Круглая цветовая кнопка стиля центра (маленький кружок с градиентом).</summary>
    private static readonly ControlTemplate StyleDotTemplate = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
  <Grid Background='Transparent'>
    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
  </Grid>
  <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter Property='Opacity' Value='0.85'/></Trigger>
    <Trigger Property='IsPressed' Value='True'><Setter Property='Opacity' Value='0.6'/></Trigger>
    <Trigger Property='IsKeyboardFocused' Value='True'><Setter Property='Opacity' Value='0.85'/></Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>");
}
