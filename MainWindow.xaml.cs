using System.Diagnostics;
using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using static HitStream.NativeMethods;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using Cursors = System.Windows.Input.Cursors;
using FontFamily = System.Windows.Media.FontFamily;
using Forms = System.Windows.Forms;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Panel = System.Windows.Controls.Panel;
using Point = System.Windows.Point;

namespace HitStream;

public partial class MainWindow : Window
{
    private const double CellPitch = 36.0;
    private const double TileSize = 32.0;
    private const double HoldDelaySeconds = 0.065;
    private const double TapBarHeight = 6.0;

    private static readonly SolidColorBrush TileIdleBg = Freeze(new SolidColorBrush(Color.FromArgb(0xCC, 0x1E, 0x24, 0x30)));
    private static readonly SolidColorBrush TileIdleBorder = Freeze(new SolidColorBrush(Color.FromArgb(0x55, 0x94, 0xA3, 0xB8)));
    private static readonly SolidColorBrush TileIdleText = Freeze(new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)));
    private static readonly SolidColorBrush TileActiveText = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF)));
    private static readonly SolidColorBrush TileRebindBg = Freeze(new SolidColorBrush(Color.FromArgb(0xCC, 0xB4, 0x53, 0x09)));
    private static readonly SolidColorBrush TileRebindBorder = Freeze(new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24)));
    private static readonly SolidColorBrush TileRebindText = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xFB, 0xEB)));
    private static readonly SolidColorBrush StatTileBg = Freeze(new SolidColorBrush(Color.FromArgb(0xB8, 0x14, 0x19, 0x23)));
    private static readonly SolidColorBrush StatTileBorder = Freeze(new SolidColorBrush(Color.FromArgb(0x38, 0x94, 0xA3, 0xB8)));
    private static readonly SolidColorBrush StatCapMutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)));
    private static readonly SolidColorBrush DropSlotBg = Freeze(new SolidColorBrush(Color.FromArgb(0x28, 0x00, 0x00, 0x00)));
    private static readonly SolidColorBrush DropSlotBorder = Freeze(new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)));
    private static readonly SolidColorBrush DropSlotHoverBg = Freeze(new SolidColorBrush(Color.FromArgb(0x45, 0x38, 0xBD, 0xF8)));
    private static readonly SolidColorBrush DropSlotHoverBorder = Freeze(new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)));
    private static readonly FontFamily UiFont = new("Segoe UI");

    private readonly OverlaySettings _settings;
    private readonly KpsTracker _tracker = new();
    private readonly GlobalKeyboardHook _hook;
    private readonly DispatcherTimer _rpcTimer;
    private readonly DiscordRpcClient _discordRpc = new();
    private readonly object _rpcLock = new();
    private readonly List<KeyTile> _keyTiles = new();
    private readonly Dictionary<(int Col, int Row), Border> _dropSlots = new();
    private readonly List<WaterfallBar> _waterfallBars = new();
    private readonly Stopwatch _frameClock = Stopwatch.StartNew();
    private readonly CancellationTokenSource _renderCts = new();

    private Thread? _renderThread;
    private volatile bool _framePending;
    private double _lastFrameSeconds;
    private double _fpsSampleStartSeconds;
    private int _fpsFrameCount;

    private Color _accentColor = Color.FromRgb(0x38, 0xBD, 0xF8);
    private SolidColorBrush _accentBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)));
    private SolidColorBrush _tileActiveBg = Freeze(new SolidColorBrush(Color.FromArgb(0xE0, 0x0E, 0xA5, 0xE9)));
    private SolidColorBrush _tileActiveBorder = Freeze(new SolidColorBrush(Color.FromRgb(0x7D, 0xD3, 0xFC)));
    private SolidColorBrush _waterfallBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)));

    private TextBlock? _kpsValText;
    private TextBlock? _maxValText;
    private TextBlock? _totValText;
    private TextBlock? _sMaxValText;
    private TextBlock? _sTotValText;

    private Forms.NotifyIcon? _trayIcon;
    private Forms.ToolStripMenuItem? _trayLockItem;
    private Forms.ToolStripMenuItem? _trayLargeTotalItem;
    private Forms.ToolStripMenuItem? _trayEditLayoutItem;
    private Forms.ToolStripMenuItem? _trayWaterfallItem;
    private Forms.ToolStripMenuItem? _trayDebugFpsItem;

    private SettingsWindow? _settingsWindow;
    private Action<int>? _settingsRebindCallback;
    private int? _rebindingIndex;
    private bool _isEditLayout;
    private bool _cleanedUp;

    private string? _dragElementId;
    private Border? _dragTileBorder;
    private Point _dragStartMouse;
    private (int Col, int Row)? _hoveredCell;
    private int _gridMinCol;
    private int _gridMinRow;

    private int _lastKps = -1;
    private int _lastAllMax = -1;
    private long _lastAllTot = -1;
    private int _lastSesMax = -1;
    private long _lastSesTot = -1;

    public bool IsEditLayout => _isEditLayout;

    public MainWindow()
    {
        InitializeComponent();

        _settings = OverlaySettings.Load();
        _tracker.InitializeAllTime(_settings.AllTimeMaxKps, _settings.AllTimeTotalHits);
        Left = _settings.WindowLeft;
        Top = _settings.WindowTop;
        Opacity = _settings.Opacity;

        ApplyScaleVisual();
        ApplyThemeVisuals();
        BuildLayoutGrid();
        BuildContextMenu();
        BuildTrayIcon();

        _hook = new GlobalKeyboardHook();
        _hook.KeyDown += OnGlobalKeyDown;
        _hook.KeyUp += OnGlobalKeyUp;

        _lastFrameSeconds = _frameClock.Elapsed.TotalSeconds;
        _fpsSampleStartSeconds = _lastFrameSeconds;
        DebugFpsBadge.Visibility = _settings.ShowDebugFps ? Visibility.Visible : Visibility.Collapsed;
        StartRenderLoop();

        _rpcTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _rpcTimer.Tick += (_, _) =>
        {
            PersistAllTimeStatsIfChanged();
            PushDiscordRpcAsync();
        };
        _rpcTimer.Start();
        PushDiscordRpcAsync();

        SourceInitialized += (_, _) => ApplyWindowStyles();
        Loaded += (_, _) => ClampWindowToScreen();
        SizeChanged += (_, _) => ClampWindowToScreen();
    }

    private void ApplyWindowStyles()
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_TOOLWINDOW;
        exStyle = (_settings.IsLocked && !_isEditLayout)
            ? (exStyle | WS_EX_TRANSPARENT)
            : (exStyle & ~WS_EX_TRANSPARENT);
        SetWindowLong(hwnd, GWL_EXSTYLE, exStyle);
    }

    private List<string> GetVisibleElementIds()
    {
        var ids = new List<string>();
        int count = Math.Clamp(_settings.KeyCount, 1, 10);
        for (int i = 0; i < count; i++)
            ids.Add($"key:{i}");

        ids.Add("stat:kps");
        if (_settings.ShowMaxKps) ids.Add("stat:max");
        if (_settings.ShowTotalHits) ids.Add("stat:tot");
        if (_settings.ShowSessionMax) ids.Add("stat:smax");
        if (_settings.ShowSessionTotal) ids.Add("stat:stot");
        return ids;
    }

    private void BuildLayoutGrid()
    {
        LayoutGrid.Children.Clear();
        LayoutGrid.ColumnDefinitions.Clear();
        LayoutGrid.RowDefinitions.Clear();
        _keyTiles.Clear();
        _dropSlots.Clear();
        _kpsValText = _maxValText = _totValText = _sMaxValText = _sTotValText = null;
        _lastKps = _lastAllMax = _lastSesMax = -1;
        _lastAllTot = _lastSesTot = -1;

        EditHeader.Visibility = _isEditLayout ? Visibility.Visible : Visibility.Collapsed;

        var layout = _settings.GetActiveLayout();
        var visibleIds = GetVisibleElementIds();

        int minCol = visibleIds.Min(id => layout[id].Col);
        int minRow = visibleIds.Min(id => layout[id].Row);
        int maxCol = visibleIds.Max(id => layout[id].Col);
        int maxRow = visibleIds.Max(id => layout[id].Row);

        if (_isEditLayout)
        {
            minCol--;
            minRow--;
            maxCol++;
            maxRow++;
        }

        _gridMinCol = minCol;
        _gridMinRow = minRow;

        int cols = Math.Max(1, maxCol - minCol + 1);
        int rows = Math.Max(1, maxRow - minRow + 1);

        for (int c = 0; c < cols; c++)
            LayoutGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(CellPitch) });
        for (int r = 0; r < rows; r++)
            LayoutGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(CellPitch) });

        if (_settings.ShowWaterfall && !_isEditLayout)
        {
            WaterfallCanvas.Visibility = Visibility.Visible;
            WaterfallCanvas.Width = cols * CellPitch;
            WaterfallCanvas.Height = _settings.WaterfallHeight;
        }
        else
        {
            WaterfallCanvas.Visibility = Visibility.Collapsed;
            ClearWaterfallBars();
        }

        if (_isEditLayout)
        {
            for (int r = minRow; r <= maxRow; r++)
            {
                for (int c = minCol; c <= maxCol; c++)
                {
                    var slot = new Border
                    {
                        Width = TileSize,
                        Height = TileSize,
                        CornerRadius = new CornerRadius(6),
                        Background = DropSlotBg,
                        BorderBrush = DropSlotBorder,
                        BorderThickness = new Thickness(1),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    Grid.SetColumn(slot, c - minCol);
                    Grid.SetRow(slot, r - minRow);
                    LayoutGrid.Children.Add(slot);
                    _dropSlots[(c, r)] = slot;
                }
            }
        }

        int[] bindings = _settings.GetActiveBindings();
        foreach (string id in visibleIds)
        {
            var pos = layout[id];
            Border tile = id.StartsWith("key:", StringComparison.Ordinal)
                ? CreateKeyTile(int.Parse(id.AsSpan(4)), bindings[int.Parse(id.AsSpan(4))])
                : CreateStatTile(id);

            if (_isEditLayout)
                AttachDragHandlers(id, tile);

            Grid.SetColumn(tile, pos.Col - minCol);
            Grid.SetRow(tile, pos.Row - minRow);
            LayoutGrid.Children.Add(tile);
        }

        UpdateKpsDisplay();
    }

    private Border CreateKeyTile(int keyIndex, int vkCode)
    {
        var label = new TextBlock
        {
            Text = GlobalKeyboardHook.FormatKeyLabel(vkCode),
            FontFamily = UiFont,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = TileIdleText,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        var border = new Border
        {
            Width = TileSize,
            Height = TileSize,
            CornerRadius = new CornerRadius(6),
            Background = TileIdleBg,
            BorderBrush = TileIdleBorder,
            BorderThickness = new Thickness(1),
            Cursor = _isEditLayout ? Cursors.SizeAll : Cursors.Hand,
            ToolTip = _isEditLayout ? "Drag to move" : "Click to rebind key",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = label
        };

        if (!_isEditLayout)
        {
            border.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                StartRebind(keyIndex);
            };
        }

        _keyTiles.Add(new KeyTile(keyIndex, vkCode, border, label));
        return border;
    }

    private Border CreateStatTile(string statId)
    {
        bool isLargeTot = (statId is "stat:tot" or "stat:stot") && _settings.LargeTotal;
        string caption = statId switch
        {
            "stat:kps" => "KPS",
            "stat:max" => "MAX",
            "stat:tot" => "Total",
            "stat:smax" => "S.MAX",
            _ => "S.TOT"
        };

        var valText = new TextBlock
        {
            Text = "0",
            FontFamily = UiFont,
            FontSize = isLargeTot ? 12.5 : 11.5,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        var capText = new TextBlock
        {
            Text = caption,
            FontFamily = UiFont,
            FontSize = 7.5,
            FontWeight = FontWeights.Bold,
            Foreground = (statId == "stat:kps" || isLargeTot) ? _accentBrush : StatCapMutedBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, -1, 0, 0)
        };

        switch (statId)
        {
            case "stat:kps": _kpsValText = valText; break;
            case "stat:max": _maxValText = valText; break;
            case "stat:tot": _totValText = valText; break;
            case "stat:smax": _sMaxValText = valText; break;
            default: _sTotValText = valText; break;
        }

        var stack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        stack.Children.Add(valText);
        stack.Children.Add(capText);

        var highlightBorder = Freeze(new SolidColorBrush(Color.FromArgb(0x99, _accentColor.R, _accentColor.G, _accentColor.B)));

        return new Border
        {
            Width = TileSize,
            Height = TileSize,
            CornerRadius = new CornerRadius(6),
            Background = StatTileBg,
            BorderBrush = isLargeTot ? highlightBorder : StatTileBorder,
            BorderThickness = new Thickness(1),
            Cursor = _isEditLayout ? Cursors.SizeAll : Cursors.Arrow,
            ToolTip = _isEditLayout ? "Drag to move" : null,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = stack
        };
    }

    private void AttachDragHandlers(string elementId, Border tile)
    {
        var translate = new TranslateTransform();
        tile.RenderTransform = translate;

        tile.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            _dragElementId = elementId;
            _dragTileBorder = tile;
            _dragStartMouse = e.GetPosition(LayoutGrid);
            Panel.SetZIndex(tile, 100);
            tile.Opacity = 0.85;
            tile.CaptureMouse();
        };

        tile.MouseMove += (_, e) =>
        {
            if (_dragElementId != elementId || _dragTileBorder != tile) return;

            Point current = e.GetPosition(LayoutGrid);
            translate.X = current.X - _dragStartMouse.X;
            translate.Y = current.Y - _dragStartMouse.Y;

            var orig = _settings.GetActiveLayout()[elementId];
            double cx = (orig.Col - _gridMinCol + 0.5) * CellPitch + translate.X;
            double cy = (orig.Row - _gridMinRow + 0.5) * CellPitch + translate.Y;

            var target = ((int)Math.Floor(cx / CellPitch) + _gridMinCol, (int)Math.Floor(cy / CellPitch) + _gridMinRow);
            UpdateHoveredSlot(_dropSlots.ContainsKey(target) ? target : null);
        };

        tile.MouseLeftButtonUp += (_, e) =>
        {
            if (_dragElementId != elementId || _dragTileBorder != tile) return;

            e.Handled = true;
            tile.ReleaseMouseCapture();
            tile.Opacity = 1.0;
            Panel.SetZIndex(tile, 0);
            translate.X = 0;
            translate.Y = 0;

            var dropTarget = _hoveredCell;
            UpdateHoveredSlot(null);
            _dragElementId = null;
            _dragTileBorder = null;

            if (dropTarget is (int destCol, int destRow))
                MoveOrSwapElement(elementId, destCol, destRow);
        };
    }

    private void UpdateHoveredSlot((int Col, int Row)? cell)
    {
        if (_hoveredCell == cell) return;

        if (_hoveredCell is { } prev && _dropSlots.TryGetValue(prev, out var prevSlot))
        {
            prevSlot.Background = DropSlotBg;
            prevSlot.BorderBrush = DropSlotBorder;
        }

        _hoveredCell = cell;

        if (_hoveredCell is { } next && _dropSlots.TryGetValue(next, out var nextSlot))
        {
            nextSlot.Background = DropSlotHoverBg;
            nextSlot.BorderBrush = DropSlotHoverBorder;
        }
    }

    private void MoveOrSwapElement(string elementId, int destCol, int destRow)
    {
        var layout = _settings.GetActiveLayout();
        var visibleIds = GetVisibleElementIds();
        var oldPos = layout[elementId];
        if (oldPos.Col == destCol && oldPos.Row == destRow) return;

        string? occupant = visibleIds.FirstOrDefault(
            id => id != elementId && layout[id].Col == destCol && layout[id].Row == destRow);

        if (occupant != null)
            layout[occupant] = new GridCellPos(oldPos.Col, oldPos.Row);

        layout[elementId] = new GridCellPos(destCol, destRow);

        int minCol = visibleIds.Min(id => layout[id].Col);
        int minRow = visibleIds.Min(id => layout[id].Row);
        if (minCol != 0 || minRow != 0)
        {
            foreach (string id in layout.Keys.ToList())
                layout[id] = new GridCellPos(layout[id].Col - minCol, layout[id].Row - minRow);
        }

        _settings.Save();
        BuildLayoutGrid();
    }

    private void StartRebind(int index)
    {
        if (_settings.IsLocked || _isEditLayout || index < 0 || index >= _keyTiles.Count) return;

        if (_rebindingIndex is int prev && prev >= 0 && prev < _keyTiles.Count)
            SetTileVisual(_keyTiles[prev], TileState.Idle);

        _rebindingIndex = index;
        _keyTiles[index].Label.Text = "...";
        SetTileVisual(_keyTiles[index], TileState.Rebinding);
    }

    private void OnGlobalKeyDown(int vkCode)
    {
        if (_settingsRebindCallback != null)
        {
            var cb = _settingsRebindCallback;
            _settingsRebindCallback = null;
            cb(vkCode);
            return;
        }

        if (_rebindingIndex is int rebindIdx)
        {
            if (vkCode != 0x1B)
            {
                _settings.GetActiveBindings()[rebindIdx] = vkCode;
                _settings.Save();
                _keyTiles[rebindIdx].VkCode = vkCode;
            }

            _keyTiles[rebindIdx].Label.Text = GlobalKeyboardHook.FormatKeyLabel(_keyTiles[rebindIdx].VkCode);
            SetTileVisual(_keyTiles[rebindIdx], TileState.Idle);
            _rebindingIndex = null;
            return;
        }

        bool matched = false;
        foreach (var tile in _keyTiles)
        {
            if (tile.VkCode == vkCode)
            {
                matched = true;
                SetTileVisual(tile, TileState.Active);
                SpawnWaterfallBar(tile.KeyIndex);
            }
        }

        if (matched)
        {
            _tracker.RecordHit();
            UpdateKpsDisplay();
        }
    }

    private void OnGlobalKeyUp(int vkCode)
    {
        if (_rebindingIndex != null) return;

        foreach (var tile in _keyTiles)
        {
            if (tile.VkCode == vkCode)
            {
                SetTileVisual(tile, TileState.Idle);
                ReleaseWaterfallBar(tile.KeyIndex);
            }
        }
    }

    private void StartRenderLoop()
    {
        timeBeginPeriod(1);
        _renderThread = new Thread(() =>
        {
            var token = _renderCts.Token;
            double nextTarget = _frameClock.Elapsed.TotalSeconds;
            int lastFps = _settings.WaterfallFps;

            while (!token.IsCancellationRequested)
            {
                int targetFps = _settings.WaterfallFps;
                if (targetFps != lastFps)
                {
                    lastFps = targetFps;
                    nextTarget = _frameClock.Elapsed.TotalSeconds;
                }

                if (targetFps > 0)
                {
                    double interval = 1.0 / targetFps;
                    nextTarget += interval;
                    double now = _frameClock.Elapsed.TotalSeconds;
                    if (nextTarget < now - interval)
                        nextTarget = now;

                    while (!token.IsCancellationRequested)
                    {
                        double remaining = nextTarget - _frameClock.Elapsed.TotalSeconds;
                        if (remaining <= 0) break;
                        if (remaining > 0.002) Thread.Sleep(1);
                        else Thread.SpinWait(64);
                    }
                }
                else
                {
                    Thread.Sleep(1);
                }

                if (token.IsCancellationRequested) break;

                if (!_framePending)
                {
                    _framePending = true;
                    try
                    {
                        // Background priority keeps Input/window messages responsive
                        Dispatcher.BeginInvoke(DispatcherPriority.Background, OnRenderFrame);
                    }
                    catch
                    {
                        _framePending = false;
                        break;
                    }
                }
                else
                {
                    Thread.Sleep(1);
                }
            }
        })
        {
            IsBackground = true,
            Name = "HitStreamRenderPacer"
        };
        _renderThread.Start();
    }

    private void OnRenderFrame()
    {
        try
        {
            double now = _frameClock.Elapsed.TotalSeconds;
            double dt = Math.Clamp(now - _lastFrameSeconds, 0.0, 0.1);
            _lastFrameSeconds = now;

            if (_settings.ShowDebugFps)
            {
                _fpsFrameCount++;
                double elapsed = now - _fpsSampleStartSeconds;
                if (elapsed >= 0.5)
                {
                    DebugFpsText.Text = $"{(int)Math.Round(_fpsFrameCount / elapsed)} FPS";
                    _fpsFrameCount = 0;
                    _fpsSampleStartSeconds = now;
                }
            }

            UpdateWaterfallBars(dt);
            UpdateKpsDisplay();
        }
        finally
        {
            _framePending = false;
        }
    }

    private void SpawnWaterfallBar(int keyIndex)
    {
        if (!_settings.ShowWaterfall || _isEditLayout) return;
        if (!_settings.GetActiveLayout().TryGetValue($"key:{keyIndex}", out var pos)) return;

        double barWidth = _settings.WaterfallBarWidth;
        double x = (pos.Col - _gridMinCol) * CellPitch + (CellPitch - barWidth) / 2.0;

        var translate = new TranslateTransform(x, WaterfallCanvas.Height - TapBarHeight);
        var rect = new Border
        {
            Width = barWidth,
            Height = TapBarHeight,
            CornerRadius = new CornerRadius(2),
            Background = _waterfallBrush,
            RenderTransform = translate
        };

        WaterfallCanvas.Children.Add(rect);
        _waterfallBars.Add(new WaterfallBar(keyIndex, rect, translate));
    }

    private void ReleaseWaterfallBar(int keyIndex)
    {
        foreach (var bar in _waterfallBars)
        {
            if (bar.KeyIndex == keyIndex && bar.IsHeld)
            {
                bar.IsHeld = false;
                if (bar.HeightPx < TapBarHeight)
                    bar.HeightPx = TapBarHeight;
            }
        }
    }

    private void UpdateWaterfallBars(double dt)
    {
        if (_waterfallBars.Count == 0) return;

        double speed = _settings.WaterfallSpeed;
        double canvasHeight = WaterfallCanvas.Height;

        for (int i = _waterfallBars.Count - 1; i >= 0; i--)
        {
            var bar = _waterfallBars[i];
            if (bar.IsHeld)
            {
                if (bar.HoldDelayRemaining > 0) bar.HoldDelayRemaining -= dt;
                else bar.HeightPx += speed * dt;
            }
            else
            {
                bar.BottomPx += speed * dt;
            }

            if (bar.BottomPx > canvasHeight)
            {
                WaterfallCanvas.Children.Remove(bar.Visual);
                _waterfallBars.RemoveAt(i);
                continue;
            }

            double h = Math.Max(TapBarHeight, bar.HeightPx);
            if (Math.Abs(bar.Visual.Height - h) > 0.25)
                bar.Visual.Height = h;
            bar.Translate.Y = canvasHeight - bar.BottomPx - h;
        }
    }

    private void ClearWaterfallBars()
    {
        _waterfallBars.Clear();
        WaterfallCanvas.Children.Clear();
    }

    private void UpdateWaterfallBrush()
    {
        string hex = _settings.SyncWaterfallWithAccent ? _settings.AccentColorHex : _settings.WaterfallColorHex;
        try
        {
            _waterfallBrush = Freeze(new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)));
        }
        catch
        {
            _waterfallBrush = _accentBrush;
        }
    }

    private void ApplyThemeVisuals()
    {
        try
        {
            _accentColor = (Color)ColorConverter.ConvertFromString(_settings.AccentColorHex);
        }
        catch
        {
            _accentColor = Color.FromRgb(0x38, 0xBD, 0xF8);
        }

        _accentBrush = Freeze(new SolidColorBrush(_accentColor));
        _tileActiveBg = Freeze(new SolidColorBrush(Color.FromArgb(0xE0, _accentColor.R, _accentColor.G, _accentColor.B)));
        _tileActiveBorder = Freeze(new SolidColorBrush(Color.FromRgb(
            (byte)Math.Min(255, _accentColor.R + 55),
            (byte)Math.Min(255, _accentColor.G + 55),
            (byte)Math.Min(255, _accentColor.B + 55))));

        UpdateWaterfallBrush();

        (RootBorder.Background, RootBorder.BorderBrush) = GetCardBrushes(_settings.CardTheme, _accentColor);

        DebugFpsBadge.Background = RootBorder.Background;
        DebugFpsBadge.BorderBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x55, _accentColor.R, _accentColor.G, _accentColor.B)));
        DebugFpsText.Foreground = _accentBrush;
        EditGridTitle.Foreground = _accentBrush;
        EditDoneBtn.Background = _tileActiveBg;

        _settingsWindow?.ApplyThemeVisuals();
    }

    public static (SolidColorBrush Background, SolidColorBrush Border) GetCardBrushes(string cardTheme, Color accent) => cardTheme switch
    {
        "PureBlack" => (
            Freeze(new SolidColorBrush(Color.FromArgb(0xEB, 0x05, 0x06, 0x08))),
            Freeze(new SolidColorBrush(Color.FromArgb(0x45, accent.R, accent.G, accent.B)))),
        "Midnight" => (
            Freeze(new SolidColorBrush(Color.FromArgb(0xE0, 0x0B, 0x13, 0x26))),
            Freeze(new SolidColorBrush(Color.FromArgb(0x48, accent.R, accent.G, accent.B)))),
        "Glass" => (
            Freeze(new SolidColorBrush(Color.FromArgb(0x88, 0x11, 0x14, 0x1B))),
            Freeze(new SolidColorBrush(Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF)))),
        _ => (
            Freeze(new SolidColorBrush(Color.FromArgb(0xDE, 0x11, 0x14, 0x1B))),
            Freeze(new SolidColorBrush(Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF))))
    };

    private void UpdateKpsDisplay()
    {
        UpdateIntStat(_kpsValText, _tracker.GetCurrentKps(), ref _lastKps, false);
        UpdateIntStat(_maxValText, _tracker.AllTimePeakKps, ref _lastAllMax, false);
        UpdateLongStat(_totValText, _tracker.AllTimeTotalHits, ref _lastAllTot);
        UpdateIntStat(_sMaxValText, _tracker.SessionPeakKps, ref _lastSesMax, false);
        UpdateLongStat(_sTotValText, _tracker.SessionTotalHits, ref _lastSesTot);
    }

    private static void UpdateIntStat(TextBlock? target, int value, ref int cached, bool emphasize)
    {
        if (target == null || value == cached) return;
        cached = value;
        string text = value.ToString();
        target.Text = text;
        target.FontSize = FitStatFontSize(text, emphasize);
    }

    private void UpdateLongStat(TextBlock? target, long value, ref long cached)
    {
        if (target == null || value == cached) return;
        cached = value;
        string text = _settings.LargeTotal ? FormatCompactTotal(value) : FormatCount(value);
        target.Text = text;
        target.FontSize = FitStatFontSize(text, _settings.LargeTotal);
    }

    private static double FitStatFontSize(string text, bool emphasize)
    {
        double baseSize = emphasize ? 13.0 : 11.5;
        return text.Length switch
        {
            <= 3 => baseSize,
            4 => emphasize ? 10.5 : 9.5,
            _ => emphasize ? 9.0 : 8.5
        };
    }

    private static string FormatCount(long count) =>
        count >= 10000 ? $"{count / 1000.0:0.0}k" : count.ToString();

    private static string FormatCompactTotal(long count) => count switch
    {
        >= 1_000_000 => $"{count / 1_000_000.0:0.0}M",
        >= 10_000 => $"{count / 1000.0:0.0}k",
        _ => count.ToString()
    };

    private void SetTileVisual(KeyTile tile, TileState state)
    {
        switch (state)
        {
            case TileState.Active:
                tile.Border.Background = _tileActiveBg;
                tile.Border.BorderBrush = _tileActiveBorder;
                tile.Label.Foreground = TileActiveText;
                break;
            case TileState.Rebinding:
                tile.Border.Background = TileRebindBg;
                tile.Border.BorderBrush = TileRebindBorder;
                tile.Label.Foreground = TileRebindText;
                break;
            default:
                tile.Border.Background = TileIdleBg;
                tile.Border.BorderBrush = TileIdleBorder;
                tile.Label.Foreground = TileIdleText;
                break;
        }
    }

    private void BuildContextMenu()
    {
        var menu = new ContextMenu();
        menu.Items.Add(CreateMenuItem("Settings...", false, false, OpenSettings));
        menu.Items.Add(CreateMenuItem("Edit Layout", true, _isEditLayout, () => SetEditLayout(!_isEditLayout)));
        menu.Items.Add(new Separator());

        var keyCountMenu = new MenuItem { Header = "Key Count" };
        for (int k = 1; k <= 10; k++)
        {
            int count = k;
            keyCountMenu.Items.Add(CreateMenuItem($"{count}K", true, _settings.KeyCount == count, () => SetKeyCount(count)));
        }
        menu.Items.Add(keyCountMenu);

        menu.Items.Add(CreateMenuItem("Lock / Click-through", true, _settings.IsLocked, ToggleLock));
        menu.Items.Add(CreateMenuItem("Large Total Counter", true, _settings.LargeTotal, ToggleLargeTotal));
        menu.Items.Add(CreateMenuItem("Key Waterfall (Notes)", true, _settings.ShowWaterfall, ToggleWaterfall));
        menu.Items.Add(CreateMenuItem("Show Debug FPS", true, _settings.ShowDebugFps, ToggleDebugFps));
        menu.Items.Add(CreateMenuItem("Reset Session Stats", false, false, ResetSessionStats));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateMenuItem("Exit", false, false, () => System.Windows.Application.Current.Shutdown()));

        ContextMenu = menu;
    }

    private static MenuItem CreateMenuItem(string header, bool checkable, bool isChecked, Action onClick)
    {
        var item = new MenuItem { Header = header, IsCheckable = checkable, IsChecked = isChecked };
        item.Click += (_, _) => onClick();
        return item;
    }

    private void BuildTrayIcon()
    {
        var trayMenu = new Forms.ContextMenuStrip();
        trayMenu.Items.Add(CreateTrayItem("Settings...", OpenSettings));
        _trayEditLayoutItem = CreateTrayItem("Edit Layout", () => SetEditLayout(!_isEditLayout), _isEditLayout);
        trayMenu.Items.Add(_trayEditLayoutItem);
        trayMenu.Items.Add(new Forms.ToolStripSeparator());

        var keyCountSub = new Forms.ToolStripMenuItem("Key Count");
        for (int k = 1; k <= 10; k++)
        {
            int count = k;
            keyCountSub.DropDownItems.Add(CreateTrayItem($"{count}K", () =>
            {
                SetKeyCount(count);
                foreach (Forms.ToolStripMenuItem child in keyCountSub.DropDownItems)
                    child.Checked = child.Text == $"{count}K";
            }, _settings.KeyCount == count));
        }
        trayMenu.Items.Add(keyCountSub);

        _trayLockItem = CreateTrayItem("Lock / Click-through", ToggleLock, _settings.IsLocked);
        _trayLargeTotalItem = CreateTrayItem("Large Total Counter", ToggleLargeTotal, _settings.LargeTotal);
        _trayWaterfallItem = CreateTrayItem("Key Waterfall (Notes)", ToggleWaterfall, _settings.ShowWaterfall);
        _trayDebugFpsItem = CreateTrayItem("Show Debug FPS", ToggleDebugFps, _settings.ShowDebugFps);

        trayMenu.Items.Add(_trayLockItem);
        trayMenu.Items.Add(_trayLargeTotalItem);
        trayMenu.Items.Add(_trayWaterfallItem);
        trayMenu.Items.Add(_trayDebugFpsItem);
        trayMenu.Items.Add(CreateTrayItem("Reset Session Stats", ResetSessionStats));
        trayMenu.Items.Add(new Forms.ToolStripSeparator());
        trayMenu.Items.Add(CreateTrayItem("Exit", () => System.Windows.Application.Current.Shutdown()));

        _trayIcon = new Forms.NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "HitStream Overlay",
            Visible = true,
            ContextMenuStrip = trayMenu
        };
    }

    private Forms.ToolStripMenuItem CreateTrayItem(string text, Action action, bool isChecked = false)
    {
        var item = new Forms.ToolStripMenuItem(text) { Checked = isChecked };
        item.Click += (_, _) => Dispatcher.Invoke(action);
        return item;
    }

    public void OpenSettings()
    {
        if (_settingsWindow != null)
        {
            _settingsWindow.SyncControlsFromSettings();
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(this, _settings);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    public void SetEditLayout(bool enabled)
    {
        _rebindingIndex = null;
        _isEditLayout = enabled;
        ApplyWindowStyles();
        BuildLayoutGrid();
        BuildContextMenu();
        SyncTrayChecks();
        _settingsWindow?.SyncControlsFromSettings();
    }

    public void ResetLayout()
    {
        _settings.ResetActiveLayout();
        BuildLayoutGrid();
    }

    public void BeginSettingsRebind(Action<int> callback)
    {
        _rebindingIndex = null;
        _settingsRebindCallback = callback;
    }

    public void CancelSettingsRebind() => _settingsRebindCallback = null;

    public void RefreshKeyTiles() => BuildLayoutGrid();

    public void SetKeyCount(int count)
    {
        _rebindingIndex = null;
        _settings.KeyCount = Math.Clamp(count, 1, 10);
        _settings.Save();
        BuildLayoutGrid();
        BuildContextMenu();
        _settingsWindow?.SyncControlsFromSettings();
    }

    public void SetUiScale(double scale)
    {
        _settings.UiScale = Math.Clamp(scale, 0.6, 2.5);
        _settings.Save();
        ApplyScaleVisual();
    }

    public void ApplyDisplayOptions(
        bool showMaxKps,
        bool showTotalHits,
        bool showSessionMax,
        bool showSessionTotal,
        bool largeTotal,
        bool isLocked,
        bool showDebugFps)
    {
        _settings.ShowMaxKps = showMaxKps;
        _settings.ShowTotalHits = showTotalHits;
        _settings.ShowSessionMax = showSessionMax;
        _settings.ShowSessionTotal = showSessionTotal;
        _settings.LargeTotal = largeTotal;
        _settings.ShowDebugFps = showDebugFps;
        DebugFpsBadge.Visibility = showDebugFps ? Visibility.Visible : Visibility.Collapsed;
        if (_settings.IsLocked != isLocked)
        {
            _settings.IsLocked = isLocked;
            ApplyWindowStyles();
        }
        _settings.Save();
        BuildLayoutGrid();
        BuildContextMenu();
        SyncTrayChecks();
    }

    public void ApplyThemeOptions(string accentHex, string cardTheme)
    {
        _settings.AccentColorHex = accentHex;
        _settings.CardTheme = cardTheme;
        _settings.Save();
        ApplyThemeVisuals();
        BuildLayoutGrid();
    }

    public void ApplyWaterfallOptions(bool showWaterfall, double height, double speed, double barWidth, bool syncWithAccent, string colorHex, int fps)
    {
        _settings.ShowWaterfall = showWaterfall;
        _settings.WaterfallHeight = Math.Clamp(height, 50, 260);
        _settings.WaterfallSpeed = Math.Clamp(speed, 60, 450);
        _settings.WaterfallBarWidth = Math.Clamp(barWidth, 6, 30);
        _settings.SyncWaterfallWithAccent = syncWithAccent;
        _settings.WaterfallColorHex = colorHex;
        _settings.WaterfallFps = fps;
        _settings.Save();
        UpdateWaterfallBrush();
        BuildLayoutGrid();
        BuildContextMenu();
        SyncTrayChecks();
    }

    public void ApplyDiscordRpc(bool enabled, string clientId, string imageKey)
    {
        _settings.DiscordRpcEnabled = enabled;
        _settings.DiscordClientId = (clientId ?? "").Trim();
        _settings.DiscordImageKey = (imageKey ?? "").Trim();
        _settings.Save();
        PushDiscordRpcAsync();
    }

    public string GetDiscordRpcStatus() => _discordRpc.StatusText;

    private void PushDiscordRpcAsync()
    {
        bool enabled = _settings.DiscordRpcEnabled;
        string clientId = _settings.DiscordClientId;
        string imageKey = _settings.DiscordImageKey;
        int keyCount = _settings.KeyCount;
        int currentKps = _tracker.GetCurrentKps();
        int sesPeak = _tracker.SessionPeakKps;
        long sesTotal = _tracker.SessionTotalHits;
        int allPeak = _tracker.AllTimePeakKps;
        long allTotal = _tracker.AllTimeTotalHits;

        Task.Run(() =>
        {
            lock (_rpcLock)
            {
                _discordRpc.UpdateConfig(enabled, clientId);
                if (enabled)
                    _discordRpc.UpdatePresence(keyCount, currentKps, sesPeak, sesTotal, allPeak, allTotal, imageKey);
            }
            Dispatcher.BeginInvoke(() => _settingsWindow?.UpdateDiscordStatus(_discordRpc.StatusText));
        });
    }

    private void PersistAllTimeStatsIfChanged()
    {
        if (_settings.AllTimeMaxKps == _tracker.AllTimePeakKps &&
            _settings.AllTimeTotalHits == _tracker.AllTimeTotalHits)
        {
            return;
        }

        _settings.AllTimeMaxKps = _tracker.AllTimePeakKps;
        _settings.AllTimeTotalHits = _tracker.AllTimeTotalHits;
        _settings.Save();
    }

    public void ResetSessionStats()
    {
        _tracker.ResetSessionStats();
        UpdateKpsDisplay();
    }

    public void ResetAllTimeStats()
    {
        _tracker.ResetAllTimeStats();
        _settings.AllTimeMaxKps = 0;
        _settings.AllTimeTotalHits = 0;
        _settings.Save();
        UpdateKpsDisplay();
    }

    private void ApplyScaleVisual()
    {
        UiScaleTransform.ScaleX = _settings.UiScale;
        UiScaleTransform.ScaleY = _settings.UiScale;
    }

    private void SyncTrayChecks()
    {
        if (_trayLockItem != null) _trayLockItem.Checked = _settings.IsLocked;
        if (_trayLargeTotalItem != null) _trayLargeTotalItem.Checked = _settings.LargeTotal;
        if (_trayEditLayoutItem != null) _trayEditLayoutItem.Checked = _isEditLayout;
        if (_trayWaterfallItem != null) _trayWaterfallItem.Checked = _settings.ShowWaterfall;
        if (_trayDebugFpsItem != null) _trayDebugFpsItem.Checked = _settings.ShowDebugFps;
    }

    private void ToggleLock()
    {
        _rebindingIndex = null;
        _settings.IsLocked = !_settings.IsLocked;
        _settings.Save();
        ApplyWindowStyles();
        BuildContextMenu();
        SyncTrayChecks();
        _settingsWindow?.SyncControlsFromSettings();
    }

    private void ToggleLargeTotal()
    {
        _settings.LargeTotal = !_settings.LargeTotal;
        _settings.Save();
        BuildLayoutGrid();
        BuildContextMenu();
        SyncTrayChecks();
        _settingsWindow?.SyncControlsFromSettings();
    }

    private void ToggleWaterfall()
    {
        _settings.ShowWaterfall = !_settings.ShowWaterfall;
        _settings.Save();
        BuildLayoutGrid();
        BuildContextMenu();
        SyncTrayChecks();
        _settingsWindow?.SyncControlsFromSettings();
    }

    private void ToggleDebugFps()
    {
        _settings.ShowDebugFps = !_settings.ShowDebugFps;
        _settings.Save();
        DebugFpsBadge.Visibility = _settings.ShowDebugFps ? Visibility.Visible : Visibility.Collapsed;
        BuildContextMenu();
        SyncTrayChecks();
        _settingsWindow?.SyncControlsFromSettings();
    }

    private void EditDone_MouseDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        SetEditLayout(false);
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_settings.IsLocked && !_isEditLayout) return;
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_settings.IsLocked && !_isEditLayout) return;
        ClampWindowToScreen();
        _settings.WindowLeft = Left;
        _settings.WindowTop = Top;
        _settings.Save();
    }

    private void ClampWindowToScreen()
    {
        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 0 || h <= 0) return;

        double minX = SystemParameters.VirtualScreenLeft;
        double minY = SystemParameters.VirtualScreenTop;
        double maxX = Math.Max(minX, minX + SystemParameters.VirtualScreenWidth - w);
        double maxY = Math.Max(minY, minY + SystemParameters.VirtualScreenHeight - h);

        double clampedLeft = Math.Clamp(Left, minX, maxX);
        double clampedTop = Math.Clamp(Top, minY, maxY);

        if (Math.Abs(Left - clampedLeft) > 0.5) Left = clampedLeft;
        if (Math.Abs(Top - clampedTop) > 0.5) Top = clampedTop;
    }

    public void Cleanup()
    {
        if (_cleanedUp) return;
        _cleanedUp = true;

        _renderCts.Cancel();
        timeEndPeriod(1);
        _rpcTimer.Stop();
        _discordRpc.Dispose();
        _hook.Dispose();

        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }

        _settings.AllTimeMaxKps = _tracker.AllTimePeakKps;
        _settings.AllTimeTotalHits = _tracker.AllTimeTotalHits;
        _settings.WindowLeft = Left;
        _settings.WindowTop = Top;
        _settings.Save();
    }

    private static SolidColorBrush Freeze(SolidColorBrush brush)
    {
        brush.Freeze();
        return brush;
    }

    private enum TileState { Idle, Active, Rebinding }

    private sealed class KeyTile
    {
        public int KeyIndex { get; }
        public int VkCode { get; set; }
        public Border Border { get; }
        public TextBlock Label { get; }

        public KeyTile(int keyIndex, int vkCode, Border border, TextBlock label)
        {
            KeyIndex = keyIndex;
            VkCode = vkCode;
            Border = border;
            Label = label;
        }
    }

    private sealed class WaterfallBar
    {
        public int KeyIndex { get; }
        public Border Visual { get; }
        public TranslateTransform Translate { get; }
        public double BottomPx { get; set; }
        public double HeightPx { get; set; } = TapBarHeight;
        public double HoldDelayRemaining { get; set; } = HoldDelaySeconds;
        public bool IsHeld { get; set; } = true;

        public WaterfallBar(int keyIndex, Border visual, TranslateTransform translate)
        {
            KeyIndex = keyIndex;
            Visual = visual;
            Translate = translate;
        }
    }
}
