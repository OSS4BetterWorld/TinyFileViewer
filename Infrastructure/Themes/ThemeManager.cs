using System.IO;
using System.Windows;
using System.Windows.Markup;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.Themes;

/// <summary>
/// Manages Dark, Light, and user-registered custom XAML themes.
/// </summary>
public sealed class ThemeManager : IThemeManager
{
    private readonly List<ThemeInfo> _themes =
    [
        new("Dark", "Dark", "Presentation/Themes/DarkTheme.xaml", true),
        new("Light", "Light", "Presentation/Themes/LightTheme.xaml", true)
    ];

    public IReadOnlyList<ThemeInfo> AvailableThemes => _themes.AsReadOnly();
    public ThemeInfo CurrentTheme { get; private set; }

    public event EventHandler<ThemeInfo>? ThemeChanged;

    public ThemeManager()
    {
        CurrentTheme = _themes[0];
    }

    public void ApplyTheme(string themeName)
    {
        var target = _themes.FirstOrDefault(t => string.Equals(t.Name, themeName, StringComparison.OrdinalIgnoreCase));
        if (target is null)
        {
            throw new ArgumentException($"Theme '{themeName}' is not registered.", nameof(themeName));
        }

        if (System.Windows.Application.Current is null)
        {
            CurrentTheme = target;
            ThemeChanged?.Invoke(this, target);
            return;
        }

        ResourceDictionary dict;
        if (target.IsBuiltIn)
        {
            dict = new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/TinyFileViewer;component/{target.SourceUriOrPath}", UriKind.Absolute)
            };
        }
        else
        {
            using var fs = File.OpenRead(target.SourceUriOrPath);
            dict = (ResourceDictionary)XamlReader.Load(fs);
        }

        var merged = System.Windows.Application.Current.Resources.MergedDictionaries;
        // Replace the first theme dictionary if present, otherwise insert at index 0
        if (merged.Count > 0)
        {
            merged[0] = dict;
        }
        else
        {
            merged.Add(dict);
        }

        CurrentTheme = target;
        ThemeChanged?.Invoke(this, target);
    }

    public ThemeInfo RegisterCustomTheme(string name, string displayName, string xamlFilePath)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Theme name is required.", nameof(name));
        }
        if (!File.Exists(xamlFilePath))
        {
            throw new FileNotFoundException("Custom theme XAML file not found.", xamlFilePath);
        }

        var info = new ThemeInfo(name, string.IsNullOrWhiteSpace(displayName) ? name : displayName, Path.GetFullPath(xamlFilePath), false);
        _themes.RemoveAll(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
        _themes.Add(info);
        return info;
    }
}
