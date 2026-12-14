using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ScrollShot.Core;

namespace ScrollShot.App;

/// <summary>
/// Settings window: hotkey, the fixed burst limit (read-only), and the pause thresholds under Advanced.
/// Saves to settings.json. Changes take effect after the app is restarted. Built in code (no XAML) to keep the app small.
/// </summary>
internal sealed class SettingsWindow : Window
{
    private readonly string _path;
    private readonly AppSettings _current;
    private readonly TextBox _hotkey = new() { IsReadOnly = false, MinWidth = 120 };
    private readonly TextBox _burstPause = new() { MinWidth = 80 };
    private readonly TextBox _dragPause = new() { MinWidth = 80 };
    private readonly TextBlock _error = new() { Foreground = System.Windows.Media.Brushes.Firebrick, TextWrapping = TextWrapping.Wrap };

    public SettingsWindow(string path, AppSettings current)
    {
        _path = path;
        _current = current;
        Title = "ScrollShot settings";
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = true;

        _hotkey.Text = current.Hotkey;
        _burstPause.Text = current.BurstPauseMs.ToString();
        _dragPause.Text = current.DragEndPauseMs.ToString();
        // Click the box and press a key to set it; typing the name (F9) also works.
        _hotkey.PreviewKeyDown += OnHotkeyKey;
        _hotkey.ToolTip = "Click and press a function key (F1-F24). It is held to turn camera mode on. No Ctrl, Shift or Alt.";

        var advanced = new Expander
        {
            Header = "Advanced",
            Margin = new Thickness(0, 12, 0, 0),
            Content = new StackPanel
            {
                Margin = new Thickness(0, 6, 0, 0),
                Children =
                {
                    Row("Burst pause (ms)", _burstPause, $"No wheel events for this long ends a scroll burst ({AppSettings.MinBurstPauseMs}-{AppSettings.MaxBurstPauseMs})."),
                    Row("Drag-end pause (ms)", _dragPause, $"Not used since cycle 6: the rectangle stays adjustable until the first wheel movement ({AppSettings.MinDragEndPauseMs}-{AppSettings.MaxDragEndPauseMs})."),
                },
            },
        };

        var save = new Button { Content = "Save", IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 80 };
        save.Click += (_, _) => Save();
        cancel.Click += (_, _) => Close();

        Content = new StackPanel
        {
            Margin = new Thickness(16),
            MinWidth = 380,
            Children =
            {
                Row("Hotkey (held)", _hotkey, "Default F9."),
                Row("Scroll bursts per capture", new TextBlock { Text = AppSettings.BurstLimit.ToString(), VerticalAlignment = VerticalAlignment.Center }, "Fixed for now."),
                advanced,
                new TextBlock { Text = "Changes take effect after ScrollShot is restarted.", Margin = new Thickness(0, 12, 0, 0), Opacity = 0.7 },
                _error,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 12, 0, 0),
                    Children = { save, cancel },
                },
            },
        };
    }

    /// <summary>Raised after a successful save, with the saved settings.</summary>
    public event Action<AppSettings>? Saved;

    private static UIElement Row(string label, UIElement input, string hint)
    {
        var grid = new Grid { Margin = new Thickness(0, 4, 0, 0), ToolTip = hint };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(input, 1);
        grid.Children.Add(text);
        grid.Children.Add(input);
        return grid;
    }

    private void OnHotkeyKey(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is >= Key.F1 and <= Key.F24)
        {
            _hotkey.Text = $"F{key - Key.F1 + 1}";
            e.Handled = true;
        }
        // Other keys fall through so the name can be typed; Validate rejects anything that is not allowed.
    }

    private void Save()
    {
        // Diagnostic keys are not editable here, but saving must not wipe them from the file.
        var candidate = new AppSettings
        {
            Hotkey = _hotkey.Text.Trim(),
            DiagnosticNoOverlay = _current.DiagnosticNoOverlay,
            DiagnosticNoForward = _current.DiagnosticNoForward,
            SampleIntervalMs = _current.SampleIntervalMs, // settings.json only, not in this window
        };
        if (!int.TryParse(_burstPause.Text, out var burst) || !int.TryParse(_dragPause.Text, out var drag))
        {
            _error.Text = "Pauses must be whole numbers of milliseconds.";
            return;
        }
        candidate.BurstPauseMs = burst;
        candidate.DragEndPauseMs = drag;

        var errors = candidate.Validate();
        if (errors.Count > 0)
        {
            _error.Text = string.Join(Environment.NewLine, errors);
            return;
        }
        try
        {
            candidate.Save(_path);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            _error.Text = "Could not save settings: " + ex.Message;
            return;
        }
        Saved?.Invoke(candidate);
        Close();
    }
}
