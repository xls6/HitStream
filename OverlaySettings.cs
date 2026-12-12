using System.IO;
using System.Text.Json;

namespace HitStream;

public sealed class GridCellPos
{
    public int Col { get; set; }
    public int Row { get; set; }

    public GridCellPos() { }

    public GridCellPos(int col, int row)
    {
        Col = col;
        Row = row;
    }
}

public sealed class OverlaySettings
{
    private static readonly int[] ValidFps = { 0, 15, 30, 60, 120, 240 };
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static string SettingsPath => Path.Combine(AppContext.BaseDirectory, "settings.json");

    public int KeyCount { get; set; } = 4;
    public Dictionary<int, int[]> BindingsByCount { get; set; } = CreateDefaultBindings();
    public Dictionary<int, Dictionary<string, GridCellPos>> LayoutsByCount { get; set; } = new();
    public double WindowLeft { get; set; } = 40;
    public double WindowTop { get; set; } = 40;
    public bool IsLocked { get; set; }
    public bool ShowMaxKps { get; set; } = true;
    public bool ShowTotalHits { get; set; } = true;
    public bool ShowSessionMax { get; set; } = true;
    public bool ShowSessionTotal { get; set; } = true;
    public long AllTimeTotalHits { get; set; }
    public int AllTimeMaxKps { get; set; }
    public bool LargeTotal { get; set; }
    public bool ShowDebugFps { get; set; }
    public double UiScale { get; set; } = 1.0;
    public double Opacity { get; set; } = 0.92;
    public string AccentColorHex { get; set; } = "#38BDF8";
    public string CardTheme { get; set; } = "DarkSlate";
    public bool ShowWaterfall { get; set; } = true;
    public double WaterfallHeight { get; set; } = 110;
    public double WaterfallSpeed { get; set; } = 180;
    public double WaterfallBarWidth { get; set; } = 18;
    public int WaterfallFps { get; set; } = 60;
    public string WaterfallColorHex { get; set; } = "#38BDF8";
    public bool SyncWaterfallWithAccent { get; set; } = true;
    public bool DiscordRpcEnabled { get; set; }
    public string DiscordClientId { get; set; } = "";
    public string DiscordImageKey { get; set; } = "";

    public int[] GetActiveBindings()
    {
        int count = Math.Clamp(KeyCount, 1, 10);
        if (BindingsByCount.TryGetValue(count, out var bindings) && bindings.Length == count)
            return bindings;

        bindings = CreateDefaultBindings()[count];
        BindingsByCount[count] = bindings;
        return bindings;
    }

    public Dictionary<string, GridCellPos> GetActiveLayout()
    {
        int count = Math.Clamp(KeyCount, 1, 10);
        if (LayoutsByCount.TryGetValue(count, out var layout) && layout.Count > 0)
        {
            EnsureLayoutElements(layout, count);
            return layout;
        }

        layout = CreateDefaultLayout(count);
        LayoutsByCount[count] = layout;
        return layout;
    }

    public void ResetActiveLayout()
    {
        int count = Math.Clamp(KeyCount, 1, 10);
        LayoutsByCount[count] = CreateDefaultLayout(count);
        Save();
    }

    private static void EnsureLayoutElements(Dictionary<string, GridCellPos> layout, int count)
    {
        foreach (var (key, pos) in CreateDefaultLayout(count))
        {
            if (!layout.ContainsKey(key))
                layout[key] = FindNextFreeCell(layout, pos);
        }

        var staleKeys = layout.Keys
            .Where(k => k.StartsWith("key:", StringComparison.Ordinal) &&
                        int.TryParse(k.AsSpan(4), out int idx) &&
                        idx >= count)
            .ToList();

        foreach (var key in staleKeys)
            layout.Remove(key);
    }

    private static GridCellPos FindNextFreeCell(Dictionary<string, GridCellPos> layout, GridCellPos preferred)
    {
        bool Occupied(int c, int r) => layout.Values.Any(p => p.Col == c && p.Row == r);

        if (!Occupied(preferred.Col, preferred.Row))
            return new GridCellPos(preferred.Col, preferred.Row);

        for (int r = 0; r < 10; r++)
            for (int c = 0; c < 12; c++)
                if (!Occupied(c, r))
                    return new GridCellPos(c, r);

        return new GridCellPos(0, 0);
    }

    public static Dictionary<string, GridCellPos> CreateDefaultLayout(int count)
    {
        var layout = new Dictionary<string, GridCellPos>();
        for (int i = 0; i < count; i++)
            layout[$"key:{i}"] = new GridCellPos(i, 0);

        layout["stat:kps"] = new GridCellPos(0, 1);
        layout["stat:max"] = new GridCellPos(1, 1);
        layout["stat:tot"] = new GridCellPos(2, 1);
        layout["stat:smax"] = new GridCellPos(3, 1);
        layout["stat:stot"] = new GridCellPos(4, 1);
        return layout;
    }

    public static OverlaySettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return new OverlaySettings();

            var loaded = JsonSerializer.Deserialize<OverlaySettings>(File.ReadAllText(SettingsPath));
            if (loaded == null)
                return new OverlaySettings();

            loaded.KeyCount = Math.Clamp(loaded.KeyCount, 1, 10);
            loaded.UiScale = Math.Clamp(loaded.UiScale, 0.6, 2.5);
            loaded.Opacity = Math.Clamp(loaded.Opacity, 0.35, 1.0);
            loaded.WaterfallHeight = Math.Clamp(loaded.WaterfallHeight, 50, 260);
            loaded.WaterfallSpeed = Math.Clamp(loaded.WaterfallSpeed, 60, 450);
            loaded.WaterfallBarWidth = Math.Clamp(loaded.WaterfallBarWidth, 6, 30);
            if (!ValidFps.Contains(loaded.WaterfallFps))
                loaded.WaterfallFps = 60;

            loaded.BindingsByCount ??= CreateDefaultBindings();
            loaded.LayoutsByCount ??= new Dictionary<int, Dictionary<string, GridCellPos>>();
            if (string.IsNullOrWhiteSpace(loaded.WaterfallColorHex)) loaded.WaterfallColorHex = "#38BDF8";
            if (string.IsNullOrWhiteSpace(loaded.AccentColorHex)) loaded.AccentColorHex = "#38BDF8";
            if (string.IsNullOrWhiteSpace(loaded.CardTheme)) loaded.CardTheme = "DarkSlate";
            loaded.DiscordClientId ??= "";
            loaded.DiscordImageKey ??= "";
            loaded.AllTimeTotalHits = Math.Max(0, loaded.AllTimeTotalHits);
            loaded.AllTimeMaxKps = Math.Max(0, loaded.AllTimeMaxKps);
            return loaded;
        }
        catch
        {
            return new OverlaySettings();
        }
    }

    public void Save()
    {
        try
        {
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch { }
    }

    public static Dictionary<int, int[]> CreateDefaultBindings() => new()
    {
        [1] = new[] { 0x20 },
        [2] = new[] { 0x46, 0x4A },
        [3] = new[] { 0x44, 0x20, 0x4B },
        [4] = new[] { 0x44, 0x46, 0x4A, 0x4B },
        [5] = new[] { 0x44, 0x46, 0x20, 0x4A, 0x4B },
        [6] = new[] { 0x53, 0x44, 0x46, 0x4A, 0x4B, 0x4C },
        [7] = new[] { 0x53, 0x44, 0x46, 0x20, 0x4A, 0x4B, 0x4C },
        [8] = new[] { 0x41, 0x53, 0x44, 0x46, 0x4A, 0x4B, 0x4C, 0xBA },
        [9] = new[] { 0x41, 0x53, 0x44, 0x46, 0x20, 0x4A, 0x4B, 0x4C, 0xBA },
        [10] = new[] { 0x41, 0x53, 0x44, 0x46, 0x56, 0x4E, 0x4A, 0x4B, 0x4C, 0xBA }
    };
}
