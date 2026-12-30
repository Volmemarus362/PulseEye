using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using PulseEye.Services.Fans;
using Color = System.Windows.Media.Color;
using Brush = System.Windows.Media.Brush;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using FontWeights = System.Windows.FontWeights;

namespace PulseEye.Controls;

/// <summary>
/// Интерактивный визуальный редактор кривой вентиляторов (°C → %).
/// ЛКМ — перетащить точку; двойной клик — добавить точку; ПКМ по точке — удалить.
/// Отображает текущую температуру выбранного датчика и расчётную цель % в реальном времени.
/// </summary>
public sealed class FanCurveEditor : FrameworkElement
{
    private const double MinTemp = 20;
    private const double MaxTemp = 95;
    private const double PadL = 44;
    private const double PadR = 16;
    private const double PadT = 18;
    private const double PadB = 28;
    private const int MaxPoints = 10;

    private List<FanCurvePointDto> _points = AppSettings.DefaultCustomFanCurve();
    private double? _liveTempC;
    private string _liveSourceLabel = "GPU";
    private int _dragIndex = -1;
    private int _hoverIndex = -1;
    private int _selIndex = -1;
    private bool _editable = true;

    public event Action<List<FanCurvePointDto>>? CurveChanged;

    public FanCurveEditor()
    {
        Height = 230;
        Cursor = Cursors.Hand;
        Focusable = true;
        AutomationProperties.SetName(this, Loc.T("Кривая вентиляторов"));
    }

    public IReadOnlyList<FanCurvePointDto> Points => _points;
    public bool IsEditable => _editable;

    /// <summary>Редактировать можно только свою кривую. Пресет и «Авто» показываются как предпросмотр.</summary>
    public void SetEditable(bool editable)
    {
        if (_editable == editable) return;
        _editable = editable;
        _hoverIndex = -1;
        Focusable = editable;
        if (!editable)
        {
            _dragIndex = -1;
            _selIndex = -1;
            if (IsMouseCaptured) ReleaseMouseCapture();
        }
        Cursor = editable ? Cursors.Hand : Cursors.Arrow;
        InvalidateVisual();
    }

    public void SetPoints(IEnumerable<FanCurvePointDto> points)
    {
        var next = points
            .Select(p => new FanCurvePointDto { TempC = Math.Clamp(Math.Round(p.TempC), MinTemp, MaxTemp), Percent = Math.Clamp(Math.Round(p.Percent), 0, 100) })
            .GroupBy(p => (int)p.TempC).Select(g => g.First())
            .OrderBy(p => p.TempC)
            .ToList();
        if (next.Count < 2) next = AppSettings.DefaultCustomFanCurve();
        _points = next;
        if (_selIndex >= _points.Count) _selIndex = _points.Count - 1;
        InvalidateVisual();
    }

    public void SetLiveTemperature(double? tempC, string sourceLabel)
    {
        _liveTempC = tempC;
        _liveSourceLabel = sourceLabel;
        InvalidateVisual();
    }

    private Rect PlotRect => new(PadL, PadT, Math.Max(40, ActualWidth - PadL - PadR), Math.Max(40, ActualHeight - PadT - PadB));

    private Point ToScreen(double tempC, double pct)
    {
        var r = PlotRect;
        double x = r.X + (Math.Clamp(tempC, MinTemp, MaxTemp) - MinTemp) / (MaxTemp - MinTemp) * r.Width;
        double y = r.Y + (1.0 - Math.Clamp(pct, 0, 100) / 100.0) * r.Height;
        return new Point(x, y);
    }

    private (double TempC, double Percent) FromScreen(Point pt)
    {
        var r = PlotRect;
        double t = MinTemp + Math.Clamp((pt.X - r.X) / r.Width, 0, 1) * (MaxTemp - MinTemp);
        double p = (1.0 - Math.Clamp((pt.Y - r.Y) / r.Height, 0, 1)) * 100.0;
        return (Math.Round(t), Math.Round(p));
    }

    private int HitTestPoint(Point pos)
    {
        for (int i = 0; i < _points.Count; i++)
        {
            var sp = ToScreen(_points[i].TempC, _points[i].Percent);
            if ((sp - pos).Length <= 11) return i;
        }
        return -1;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (!_editable) return;
        Focus();
        var pos = e.GetPosition(this);
        if (e.ClickCount == 2)
        {
            if (_points.Count < MaxPoints && PlotRect.Contains(pos))
            {
                var (t, p) = FromScreen(pos);
                if (!_points.Any(x => Math.Abs(x.TempC - t) < 2))
                {
                    var added = new FanCurvePointDto { TempC = t, Percent = p };
                    _points.Add(added);
                    _points = _points.OrderBy(x => x.TempC).ToList();
                    _selIndex = _points.IndexOf(added);
                    InvalidateVisual();
                    RaiseChanged();
                }
            }
            return;
        }

        int hit = HitTestPoint(pos);
        if (hit >= 0)
        {
            _dragIndex = hit;
            _selIndex = hit;
            CaptureMouse();
            InvalidateVisual();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_editable) return;
        var pos = e.GetPosition(this);
        if (_dragIndex >= 0 && e.LeftButton != MouseButtonState.Pressed)
        {
            EndDrag();
            return;
        }
        if (_dragIndex >= 0 && _dragIndex < _points.Count)
        {
            var (t, p) = FromScreen(pos);
            double minT = _dragIndex > 0 ? _points[_dragIndex - 1].TempC + 2 : MinTemp;
            double maxT = _dragIndex < _points.Count - 1 ? _points[_dragIndex + 1].TempC - 2 : MaxTemp;
            // Между соседями ближе 4 °C сдвигать точку некуда — меняется только процент.
            if (maxT >= minT) _points[_dragIndex].TempC = Math.Clamp(t, minT, maxT);
            _points[_dragIndex].Percent = Math.Clamp(p, 0, 100);
            InvalidateVisual();
            return;
        }
        int hover = HitTestPoint(pos);
        if (hover != _hoverIndex)
        {
            _hoverIndex = hover;
            InvalidateVisual();
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        EndDrag();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        EndDrag();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverIndex < 0) return;
        _hoverIndex = -1;
        InvalidateVisual();
    }

    private void EndDrag()
    {
        if (_dragIndex < 0) return;
        _dragIndex = -1;
        ReleaseMouseCapture();
        InvalidateVisual();
        RaiseChanged();
    }

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonDown(e);
        if (!_editable) return;
        if (_dragIndex >= 0 || _points.Count <= 2) return;
        int hit = HitTestPoint(e.GetPosition(this));
        if (hit >= 0)
        {
            _points.RemoveAt(hit);
            if (_selIndex >= _points.Count) _selIndex = _points.Count - 1;
            else if (_selIndex > hit) _selIndex--;
            _hoverIndex = -1;
            InvalidateVisual();
            RaiseChanged();
        }
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (_editable && _selIndex < 0 && _points.Count > 0) _selIndex = 0;
        InvalidateVisual();
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        InvalidateVisual();
    }

    /// <summary>
    /// Клавиатурное редактирование: PageUp/PageDown — выбрать точку, ←/→ — температура,
    /// ↑/↓ — обороты (с Shift шаг больше/меньше), Insert — добавить, Delete — удалить.
    /// </summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (ApplyKey(e.Key, (Keyboard.Modifiers & ModifierKeys.Shift) != 0)) e.Handled = true;
    }

    /// <summary>
    /// Обработка клавиши редактирования (без проверки фокуса): true — клавиша использована.
    /// Используется OnKeyDown и тестами.
    /// </summary>
    internal bool ApplyKey(Key key, bool shift)
    {
        if (!_editable || _points.Count < 2) return false;
        switch (key)
        {
            case Key.Left: MoveTemp(-(shift ? 5 : 1)); return true;
            case Key.Right: MoveTemp(shift ? 5 : 1); return true;
            case Key.Up: MovePercent(shift ? 1 : 5); return true;
            case Key.Down: MovePercent(shift ? -1 : -5); return true;
            case Key.PageUp:
                SelectPoint(_selIndex <= 0 ? _points.Count - 1 : _selIndex - 1);
                return true;
            case Key.PageDown:
                SelectPoint(_selIndex < 0 || _selIndex >= _points.Count - 1 ? 0 : _selIndex + 1);
                return true;
            case Key.Home: SelectPoint(0); return true;
            case Key.End: SelectPoint(_points.Count - 1); return true;
            case Key.Insert:
            case Key.Add: InsertPoint(); return true;
            case Key.Delete:
            case Key.Subtract: DeletePoint(); return true;
        }
        return false;
    }

    private void SelectPoint(int index)
    {
        if (_points.Count == 0) return;
        _selIndex = Math.Clamp(index, 0, _points.Count - 1);
        InvalidateVisual();
    }

    private void MoveTemp(double delta)
    {
        if (_selIndex < 0 || _selIndex >= _points.Count) { SelectPoint(0); return; }
        int i = _selIndex;
        double min = i > 0 ? _points[i - 1].TempC + 2 : MinTemp;
        double max = i < _points.Count - 1 ? _points[i + 1].TempC - 2 : MaxTemp;
        if (max < min) return;
        double next = Math.Clamp(_points[i].TempC + delta, min, max);
        if (Math.Abs(next - _points[i].TempC) < 0.001) return;
        _points[i].TempC = next;
        InvalidateVisual();
        RaiseChanged();
    }

    private void MovePercent(double delta)
    {
        if (_selIndex < 0 || _selIndex >= _points.Count) { SelectPoint(0); return; }
        double next = Math.Clamp(_points[_selIndex].Percent + delta, 0, 100);
        if (Math.Abs(next - _points[_selIndex].Percent) < 0.001) return;
        _points[_selIndex].Percent = next;
        InvalidateVisual();
        RaiseChanged();
    }

    private void InsertPoint()
    {
        if (_points.Count >= MaxPoints) return;
        int sel = _selIndex < 0 ? _points.Count - 1 : Math.Min(_selIndex, _points.Count - 1);
        int left = sel < _points.Count - 1 ? sel : sel - 1;
        if (left < 0 || left >= _points.Count - 1) return;
        double a = _points[left].TempC, b = _points[left + 1].TempC;
        if (b - a < 4) return;
        double t = Math.Round((a + b) / 2);
        if (t - a < 2 || b - t < 2) return;
        var added = new FanCurvePointDto
        {
            TempC = t,
            Percent = Math.Clamp(Math.Round((_points[left].Percent + _points[left + 1].Percent) / 2), 0, 100),
        };
        _points.Add(added);
        _points = _points.OrderBy(x => x.TempC).ToList();
        _selIndex = _points.IndexOf(added);
        InvalidateVisual();
        RaiseChanged();
    }

    private void DeletePoint()
    {
        if (_points.Count <= 2 || _selIndex < 0 || _selIndex >= _points.Count) return;
        _points.RemoveAt(_selIndex);
        _selIndex = Math.Min(_selIndex, _points.Count - 1);
        _hoverIndex = -1;
        InvalidateVisual();
        RaiseChanged();
    }

    private void RaiseChanged()
    {
        CurveChanged?.Invoke(_points.Select(p => new FanCurvePointDto { TempC = p.TempC, Percent = p.Percent }).ToList());
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 80 || h < 80) return;
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        var bg = new LinearGradientBrush(Color.FromRgb(20, 22, 27), Color.FromRgb(15, 16, 20), 90);
        var stroke = new SolidColorBrush(Color.FromRgb(42, 44, 50));
        dc.DrawRoundedRectangle(bg, new Pen(stroke, 1), new Rect(0, 0, w, h), 12, 12);
        // Видимый контур фокуса для клавиатурного редактирования.
        if (IsKeyboardFocused && _editable)
            dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromRgb(255, 177, 92)), 2), new Rect(1, 1, Math.Max(0, w - 2), Math.Max(0, h - 2)), 12, 12);

        var r = PlotRect;
        var gridPen = new Pen(new SolidColorBrush(Color.FromRgb(35, 37, 44)), 1) { DashStyle = new DashStyle(new double[] { 3, 4 }, 0) };
        var axisBrush = new SolidColorBrush(Color.FromRgb(142, 138, 131));
        var cyan = new SolidColorBrush(Color.FromRgb(255, 177, 92));
        var amber = new SolidColorBrush(Color.FromRgb(126, 217, 160));
        var ink = new SolidColorBrush(Color.FromRgb(240, 235, 227));

        // Горизонтальная сетка (% оборотов)
        for (int pct = 0; pct <= 100; pct += 20)
        {
            var pt = ToScreen(MinTemp, pct);
            dc.DrawLine(gridPen, new Point(r.Left, pt.Y), new Point(r.Right, pt.Y));
            var ft = new FormattedText($"{pct}%", Loc.Culture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10.5, axisBrush, dpi);
            dc.DrawText(ft, new Point(r.Left - ft.Width - 6, pt.Y - ft.Height / 2));
        }
        // Вертикальная сетка (°C)
        for (int t = 20; t <= 90; t += 10)
        {
            var pt = ToScreen(t, 0);
            dc.DrawLine(gridPen, new Point(pt.X, r.Top), new Point(pt.X, r.Bottom));
            var ft = new FormattedText($"{t}°", Loc.Culture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10.5, axisBrush, dpi);
            dc.DrawText(ft, new Point(pt.X - ft.Width / 2, r.Bottom + 6));
        }

        if (_points.Count >= 2)
        {
            var line = new StreamGeometry();
            var area = new StreamGeometry();
            using (var lg = line.Open())
            using (var ag = area.Open())
            {
                var pFirst = ToScreen(MinTemp, _points[0].Percent);
                lg.BeginFigure(pFirst, false, false);
                ag.BeginFigure(new Point(r.Left, r.Bottom), true, true);
                ag.LineTo(pFirst, true, false);
                foreach (var pt in _points)
                {
                    var sp = ToScreen(pt.TempC, pt.Percent);
                    lg.LineTo(sp, true, true);
                    ag.LineTo(sp, true, true);
                }
                var pLast = ToScreen(MaxTemp, _points[^1].Percent);
                lg.LineTo(pLast, true, true);
                ag.LineTo(pLast, true, true);
                ag.LineTo(new Point(r.Right, r.Bottom), true, false);
            }
            area.Freeze();
            line.Freeze();
            var fill = new LinearGradientBrush(Color.FromArgb(95, 255, 177, 92), Color.FromArgb(5, 255, 177, 92), 90);
            dc.DrawGeometry(fill, null, area);
            dc.DrawGeometry(null, new Pen(cyan, 2.2) { LineJoin = PenLineJoin.Round }, line);
        }

        // Текущая живая температура и целевой % на кривой
        if (_liveTempC is double lt && double.IsFinite(lt) && _points.Count >= 2)
        {
            var curve = new FanCurve(_points.Select(p => new FanCurvePoint(p.TempC, p.Percent)));
            double targetPct = curve.Evaluate(lt);
            var cur = ToScreen(lt, targetPct);
            var livePen = new Pen(amber, 1.3) { DashStyle = new DashStyle(new double[] { 4, 3 }, 0) };
            dc.DrawLine(livePen, new Point(cur.X, r.Top), new Point(cur.X, r.Bottom));
            dc.DrawEllipse(amber, new Pen(ink, 1.5), cur, 5, 5);
            var badge = new FormattedText($"{Loc.T(_liveSourceLabel)} {Fmt.N(lt)}°C → {Fmt.N(targetPct)}%", Loc.Culture,
                FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 10.5, amber, dpi);
            double bx = Math.Max(r.Left + 2, Math.Min(cur.X - badge.Width / 2, r.Right - badge.Width - 2));
            dc.DrawText(badge, new Point(bx, r.Top - 15));
        }

        // Точки управления
        for (int i = 0; i < _points.Count; i++)
        {
            var pt = _points[i];
            var sp = ToScreen(pt.TempC, pt.Percent);
            bool selected = _editable && i == _selIndex && IsKeyboardFocused;
            bool active = _editable && (i == _dragIndex || i == _hoverIndex || selected);
            double rad = active ? 6.5 : 5.0;
            if (_editable)
                dc.DrawEllipse(active ? cyan : ink, new Pen(cyan, active ? 2.2 : 1.6), sp, rad, rad);
            else
                dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(20, 22, 27)), new Pen(cyan, 1.8), sp, rad, rad);
            if (active)
            {
                string tip = $"{Fmt.N(pt.TempC)}°C · {Fmt.N(pt.Percent)}%";
                var ft = new FormattedText(tip, Loc.Culture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 10.5, ink, dpi);
                double tx = Math.Max(r.Left + 2, Math.Min(sp.X - ft.Width / 2, r.Right - ft.Width - 2));
                double ty = sp.Y - ft.Height - 10;
                if (ty < r.Top + 2) ty = sp.Y + 10;
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(220, 20, 22, 27)), new Pen(cyan, 1), new Rect(tx - 5, ty - 2, ft.Width + 10, ft.Height + 4), 5, 5);
                dc.DrawText(ft, new Point(tx, ty));
            }
        }
    }
}
