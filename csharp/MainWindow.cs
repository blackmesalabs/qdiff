using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace QDiff;

public sealed class MainWindow : Window
{
    private static readonly IBrush ReplaceBrush = Brush("#fff0bd");
    private static readonly IBrush DeleteBrush = Brush("#ffd9d9");
    private static readonly IBrush InsertBrush = Brush("#d9f2d9");
    private readonly TextBlock _leftPath = new() { Text = "Choose a file…", TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _rightPath = new() { Text = "Choose a file…", TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _status = new() { Text = "Select two files to compare", VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
    private readonly TextBlock _fontSizeLabel = new() { Text = "11", Width = 24, TextAlignment = TextAlignment.Center };
    private readonly StackPanel[] _rows = [new() { Spacing = 0 }, new() { Spacing = 0 }];
    private readonly ScrollViewer[] _scrollers = new ScrollViewer[2];
    private string?[] _paths = new string?[2];
    private string[] _contents = ["", ""];
    private string[][] _lines = [[], []];
    private bool[] _binary = [false, false];
    private List<(int Left, int Right)> _blocks = [];
    private int _current = -1;
    private int _fontSize = 11;
    private bool _syncing;

    public MainWindow(string[] args)
    {
        Title = "QDiff (C)2026 BlackMesaLabs";
        Width = 1200;
        Height = 760;
        MinWidth = 720;
        MinHeight = 420;
        Content = BuildLayout();
        KeyDown += OnKeyDown;
        if (args.Length > 0) Load(0, args[0]);
        if (args.Length > 1) Load(1, args[1]);
        if (_paths.All(path => path is not null)) Compare();
    }

    private Control BuildLayout()
    {
        var leftButton = new Button { Content = "Left file…", Margin = new Thickness(3) };
        leftButton.Click += async (_, _) => await Choose(0);
        var rightButton = new Button { Content = "Right file…", Margin = new Thickness(3) };
        rightButton.Click += async (_, _) => await Choose(1);
        var compare = Button("Compare", (_, _) => Compare());
        var previous = Button("◀ Previous", (_, _) => Navigate(-1));
        var next = Button("Next ▶", (_, _) => Navigate(1));
        var smaller = Button("A−", (_, _) => ChangeFont(-1));
        var larger = Button("A+", (_, _) => ChangeFont(1));

        var toolbar = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,*,Auto,Auto,Auto,Auto,Auto,Auto,Auto,Auto,*,Auto") };
        Add(toolbar, leftButton, 0); Add(toolbar, _leftPath, 1); Add(toolbar, rightButton, 2); Add(toolbar, _rightPath, 3);
        Add(toolbar, compare, 4); Add(toolbar, previous, 5); Add(toolbar, next, 6); Add(toolbar, smaller, 7);
        Add(toolbar, _fontSizeLabel, 8); Add(toolbar, larger, 9); Add(toolbar, _status, 13);
        Grid.SetColumnSpan(_leftPath, 1); Grid.SetColumnSpan(_rightPath, 1);

        var panes = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        for (var side = 0; side < 2; side++)
        {
            var paneSide = side;
            var title = new TextBlock { Text = side == 0 ? "Left" : "Right", Margin = new Thickness(5), FontWeight = FontWeight.SemiBold };
            _scrollers[side] = new ScrollViewer { Content = _rows[side], HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
            _scrollers[side].ScrollChanged += (_, e) => SyncScroll(paneSide, e);
            var pane = new DockPanel();
            DockPanel.SetDock(title, Dock.Top);
            pane.Children.Add(title);
            pane.Children.Add(_scrollers[side]);
            Grid.SetColumn(pane, side);
            panes.Children.Add(pane);
        }

        var root = new DockPanel { Margin = new Thickness(8) };
        DockPanel.SetDock(toolbar, Dock.Top);
        root.Children.Add(toolbar);
        root.Children.Add(panes);
        return root;
    }

    private static void Add(Grid grid, Control control, int column)
    {
        Grid.SetColumn(control, column);
        control.Margin = new Thickness(3);
        control.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        grid.Children.Add(control);
    }

    private static Button Button(string text, EventHandler<RoutedEventArgs> click)
    {
        var button = new Button { Content = text, Margin = new Thickness(3) };
        button.Click += click;
        return button;
    }

    private async Task Choose(int side)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Choose file", AllowMultiple = false });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path) Load(side, path);
    }

    private void Load(int side, string path)
    {
        try
        {
            var bytes = File.ReadAllBytes(path);
            string decoded;
            var binary = bytes.Contains((byte)0);
            try { decoded = new UTF8Encoding(false, true).GetString(bytes); }
            catch (DecoderFallbackException) { decoded = ""; binary = true; }
            _binary[side] = binary;
            _contents[side] = binary ? HexDump(bytes) : decoded;
            _lines[side] = SplitLines(_contents[side]);
            _paths[side] = path;
            if (_paths.All(item => item is not null)) Compare(); else RenderUncompared(side);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _status.Text = $"Could not open {Path.GetFileName(path)}: {ex.Message}";
        }
    }

    private void RenderUncompared(int side) => RenderSide(side, _lines[side].Select((line, i) => (line, (int?)(i + 1), (string?)null)).ToList());

    private void Compare()
    {
        if (_paths.Any(path => path is null)) { _status.Text = "Choose both files first"; return; }
        var left = _lines[0]; var right = _lines[1];
        var operations = BuildDiff(left, right);
        var rows = new List<(int? Left, int? Right, string? Kind)>();
        _blocks = [];
        for (var i = 0; i < operations.Count;)
        {
            if (operations[i].Kind == '=') { rows.Add((operations[i].Left, operations[i].Right, null)); i++; continue; }
            var start = i;
            while (i < operations.Count && operations[i].Kind != '=') i++;
            var changes = operations.GetRange(start, i - start);
            var deletes = changes.Where(op => op.Kind == '-').ToList();
            var inserts = changes.Where(op => op.Kind == '+').ToList();
            _blocks.Add((deletes.FirstOrDefault().Left, inserts.FirstOrDefault().Right));
            var pairCount = Math.Max(deletes.Count, inserts.Count);
            for (var j = 0; j < pairCount; j++)
                rows.Add((j < deletes.Count ? deletes[j].Left : null, j < inserts.Count ? inserts[j].Right : null,
                    j < deletes.Count && j < inserts.Count ? "replace" : j < deletes.Count ? "delete" : "insert"));
        }
        RenderSide(0, rows.Select(row => (row.Left is int n ? left[n] : "", row.Left is int li ? li + 1 : (int?)null, row.Kind)).ToList());
        RenderSide(1, rows.Select(row => (row.Right is int n ? right[n] : "", row.Right is int ri ? ri + 1 : (int?)null, row.Kind)).ToList());
        _current = -1;
        var modes = string.Join("  ·  ", Enumerable.Range(0, 2).Where(i => _binary[i]).Select(i => $"{(i == 0 ? "Left" : "Right")}: HEX"));
        _status.Text = (_blocks.Count == 0 ? "Files are identical" : $"{_blocks.Count} change block(s)") + (modes.Length == 0 ? "" : "  ·  " + modes);
    }

    private void RenderSide(int side, List<(string Text, int? Number, string? Kind)> items)
    {
        _rows[side].Children.Clear();
        foreach (var item in items)
        {
            var line = new TextBlock { Text = item.Text.Length == 0 ? " " : item.Text, FontFamily = new FontFamily("monospace"),
                FontSize = _fontSize, TextWrapping = TextWrapping.NoWrap };
            var number = new TextBlock { Text = item.Number?.ToString() ?? "", Width = 48, TextAlignment = TextAlignment.Right,
                Foreground = Brushes.Gray, FontFamily = new FontFamily("monospace"), FontSize = _fontSize, Margin = new Thickness(0, 0, 8, 0) };
            var content = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { number, line } };
            var background = item.Kind switch { "replace" => ReplaceBrush, "delete" => side == 0 ? DeleteBrush : InsertBrush,
                "insert" => InsertBrush, _ => Brushes.Transparent };
            _rows[side].Children.Add(new Border { Background = background, Child = content, Padding = new Thickness(5, 1) });
        }
    }

    private void Navigate(int direction)
    {
        if (_blocks.Count == 0) return;
        _current = (_current + direction + _blocks.Count) % _blocks.Count;
        var row = Math.Max(_blocks[_current].Left, _blocks[_current].Right);
        _scrollers[0].Offset = new Vector(0, Math.Max(0, (row - 2) * (_fontSize + 5)));
        _scrollers[1].Offset = _scrollers[0].Offset;
        _status.Text = $"Change {_current + 1} of {_blocks.Count}";
    }

    private void ChangeFont(int amount)
    {
        _fontSize = Math.Clamp(_fontSize + amount, 6, 32);
        _fontSizeLabel.Text = _fontSize.ToString();
        if (_paths.All(path => path is not null)) Compare();
        else for (var side = 0; side < 2; side++) if (_paths[side] is not null) RenderUncompared(side);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F7) { Navigate(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1); e.Handled = true; }
        else if (e.Key == Key.O && e.KeyModifiers.HasFlag(KeyModifiers.Control)) { _ = Choose(0); e.Handled = true; }
        else if (e.Key == Key.Enter && e.KeyModifiers.HasFlag(KeyModifiers.Control)) { Compare(); e.Handled = true; }
    }

    private void SyncScroll(int side, ScrollChangedEventArgs e)
    {
        if (_syncing) return;
        _syncing = true;
        _scrollers[1 - side].Offset = _scrollers[side].Offset;
        _syncing = false;
    }

    private static List<(char Kind, int Left, int Right)> BuildDiff(string[] left, string[] right)
    {
        var n = left.Length; var m = right.Length;
        if ((long)n * m > 4_000_000)
        {
            var rough = new List<(char, int, int)>();
            var common = Math.Min(n, m);
            for (var i = 0; i < common; i++) rough.Add((left[i] == right[i] ? '=' : '-', i, i));
            for (var i = common; i < n; i++) rough.Add(('-', i, m));
            for (var i = common; i < m; i++) rough.Add(('+', n, i));
            return rough;
        }
        var lcs = new int[n + 1, m + 1];
        for (var i = n - 1; i >= 0; i--)
            for (var j = m - 1; j >= 0; j--)
                lcs[i, j] = left[i] == right[j] ? lcs[i + 1, j + 1] + 1 : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);
        var result = new List<(char, int, int)>(); var a = 0; var b = 0;
        while (a < n && b < m)
        {
            if (left[a] == right[b]) result.Add(('=', a++, b++));
            else if (lcs[a + 1, b] >= lcs[a, b + 1]) result.Add(('-', a++, b));
            else result.Add(('+', a, b++));
        }
        while (a < n) result.Add(('-', a++, b));
        while (b < m) result.Add(('+', a, b++));
        return result;
    }

    private static string[] SplitLines(string text)
    {
        if (text.Length == 0) return [];
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        return lines[^1].Length == 0 ? lines[..^1] : lines;
    }

    private static string HexDump(byte[] data)
    {
        var output = new StringBuilder();
        for (var offset = 0; offset < data.Length; offset += 16)
        {
            var count = Math.Min(16, data.Length - offset);
            output.Append(offset.ToString("x8")).Append("  ");
            for (var i = 0; i < 16; i++) output.Append(i < count ? data[offset + i].ToString("x2") : "  ").Append(i == 7 ? "  " : " ");
            output.Append(" | ");
            for (var i = 0; i < count; i++) output.Append(data[offset + i] is >= 32 and < 127 ? (char)data[offset + i] : '.');
            output.AppendLine("|");
        }
        return output.ToString();
    }

    private static IBrush Brush(string color) => new SolidColorBrush(Color.Parse(color));
}
