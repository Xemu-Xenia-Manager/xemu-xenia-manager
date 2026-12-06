using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using XeniaManager.Logging;
using XeniaManager.Xemu;

namespace XeniaManager.Views;

public partial class XemuGameSettingsWindow : Window
{
    private readonly GameEntry _game;
    private readonly XemuBackend _backend;

    public XemuGameSettingsWindow(GameEntry game)
    {
        InitializeComponent();
        _game = game;
        _backend = App.Services.GetRequiredService<XemuBackend>();
        GameTitle.Text = game.Name;

        _ = LoadSettingsAsync();
    }

    private async Task LoadSettingsAsync()
    {
        try
        {
            Dictionary<string, object> config = await _backend.ReadPerGameConfigAsync(_game);

            if (config.TryGetValue("display.quality.surface_scale", out object? scale))
            {
                ResolutionScale.SelectedItem = scale?.ToString();
            }
            else
            {
                ResolutionScale.SelectedItem = "2";
            }

            if (config.TryGetValue("perf.hard_fpu", out object? fpu))
            {
                HardFpu.IsChecked = fpu is bool b && b;
            }
            else
            {
                HardFpu.IsChecked = true;
            }

            if (config.TryGetValue("display.window.fullscreen_on_startup", out object? fs))
            {
                Fullscreen.IsChecked = fs is bool b && b;
            }
            else
            {
                Fullscreen.IsChecked = false;
            }

            if (config.TryGetValue("display.window.vsync", out object? vs))
            {
                VSync.IsChecked = vs is bool b && b;
            }
            else
            {
                VSync.IsChecked = true;
            }

            if (config.TryGetValue("display.filtering", out object? filt))
            {
                Filtering.SelectedItem = filt?.ToString();
            }
            else
            {
                Filtering.SelectedItem = "linear";
            }

            if (config.TryGetValue("audio.volume_limit", out object? vol))
            {
                VolumeLimit.SelectedItem = vol?.ToString();
            }
            else
            {
                VolumeLimit.SelectedItem = "1.0";
            }

            TitleId.Text = _game.TitleId ?? "";
        }
        catch (Exception ex)
        {
            Logger.Error<XemuGameSettingsWindow>("Failed to load per-game settings");
            Logger.LogExceptionDetails<XemuGameSettingsWindow>(ex);
        }
    }

    private async void OnSaveClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            _game.TitleId = TitleId.Text?.Trim() ?? "";

            Dictionary<string, object> settings = new Dictionary<string, object>
            {
                ["display.quality.surface_scale"] = int.Parse(ResolutionScale.SelectedItem?.ToString() ?? "2"),
                ["perf.hard_fpu"] = HardFpu.IsChecked ?? true,
                ["display.window.fullscreen_on_startup"] = Fullscreen.IsChecked ?? false,
                ["display.window.vsync"] = VSync.IsChecked ?? true,
                ["display.filtering"] = Filtering.SelectedItem?.ToString() ?? "linear",
                ["audio.volume_limit"] = float.Parse(VolumeLimit.SelectedItem?.ToString() ?? "1.0")
            };

            await _backend.WritePerGameConfigAsync(_game, settings);
            Logger.Info<XemuGameSettingsWindow>($"Saved per-game settings for '{_game.Name}'");
        }
        catch (Exception ex)
        {
            Logger.Error<XemuGameSettingsWindow>("Failed to save per-game settings");
            Logger.LogExceptionDetails<XemuGameSettingsWindow>(ex);
        }

        Close();
    }

    private void OnCancelClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Close();
}