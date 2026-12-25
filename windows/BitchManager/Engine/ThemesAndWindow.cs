using BitchManager.Models;
using BitchManager.Platform;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BitchManager.Engine;

/// <summary>UI scale / always-on-top settings and the custom chassis theme studio.</summary>
public sealed partial class BitchBoyEngine
{
    public const double MinZoom = 0.5;
    public const double MaxZoom = 2.0;

    [ObservableProperty] private List<CustomChassisTheme> _customThemes = new();
    [ObservableProperty] private CustomChassisTheme _activeCustomTheme = CustomChassisTheme.DefaultCustom();
    [ObservableProperty] private bool _showCustomThemeStudio;
    private const string CustomThemesKey = "BitchBoy_CustomThemes_v1";
    private const string ActiveCustomThemeIDKey = "BitchBoy_ActiveCustomThemeID_v1";
    private const string ThemeKey = "BitchBoy_ChassisTheme_v2";

    /// <summary>Raised whenever any colour the chassis uses may have changed.</summary>
    public event Action? ThemeChanged;

    partial void OnActiveCustomThemeChanged(CustomChassisTheme value)
    {
        ChassisThemeExt.ActiveCustom = value;
        ThemeChanged?.Invoke();
    }

    partial void OnCurrentThemeChanged(ChassisTheme value) => ThemeChanged?.Invoke();

    public System.Windows.Media.Color Accent => CurrentTheme.AccentPrimary();

    private void LoadUISettings()
    {
        if (Prefs.Has(UiAutoFitStorageKey)) AutoFitWindow = Prefs.Bool(UiAutoFitStorageKey);
        if (Prefs.Has(UiScaleStorageKey))
        {
            var saved = Prefs.Double(UiScaleStorageKey);
            if (saved >= MinZoom && saved <= MaxZoom) UiScale = saved;
            else AutoFitWindow = true;
        }
        if (Prefs.Has(AlwaysOnTopStorageKey)) IsWindowAlwaysOnTop = Prefs.Bool(AlwaysOnTopStorageKey);

        var themes = Prefs.Get<List<CustomChassisTheme>>(CustomThemesKey);
        CustomThemes = themes is { Count: > 0 } ? themes : CustomChassisTheme.StarterThemes();
        var savedID = Prefs.String(ActiveCustomThemeIDKey);
        ActiveCustomTheme = CustomThemes.FirstOrDefault(t => t.Id.ToString().Equals(savedID, StringComparison.OrdinalIgnoreCase)) ?? CustomThemes[0];
        ChassisThemeExt.ActiveCustom = ActiveCustomTheme;
        if (Prefs.String(ThemeKey) is { } name && ChassisThemeExt.FromStoredName(name) is { } th) CurrentTheme = th;
    }

    public void SetTheme(ChassisTheme theme)
    {
        CurrentTheme = theme;
        Prefs.Set(ThemeKey, theme.RawValue());
        Play(SoundEffect.PresetSwitch);
        Log($"Chassis Theme: {theme.RawValue()}");
    }

    public void ToggleWindowAlwaysOnTop()
    {
        IsWindowAlwaysOnTop = !IsWindowAlwaysOnTop;
        Prefs.Set(AlwaysOnTopStorageKey, IsWindowAlwaysOnTop);
        Play(SoundEffect.KnobTick);
        Log(IsWindowAlwaysOnTop ? "Window pinned Always On Top" : "Window unpinned (normal level)");
    }

    public void SetZoom(double scale, bool autoFit)
    {
        AutoFitWindow = autoFit;
        if (!autoFit) UiScale = Math.Clamp(scale, MinZoom, MaxZoom);
        Prefs.Set(UiAutoFitStorageKey, AutoFitWindow);
        Prefs.Set(UiScaleStorageKey, UiScale);
    }

    // --- Custom themes ------------------------------------------------------------------------

    private void SaveCustomThemes() => Prefs.Set(CustomThemesKey, CustomThemes);

    public void ApplyCustomTheme(CustomChassisTheme theme)
    {
        ActiveCustomTheme = theme;
        CurrentTheme = ChassisTheme.CustomUser;
        Prefs.Set(ActiveCustomThemeIDKey, theme.Id.ToString().ToUpperInvariant());
        Prefs.Set(ThemeKey, CurrentTheme.RawValue());
        Play(SoundEffect.PresetSwitch);
        Log($"Applied Custom Theme: '{theme.Name}'");
    }

    public void SaveAndApplyActiveCustomTheme()
    {
        var list = new List<CustomChassisTheme>(CustomThemes);
        var idx = list.FindIndex(t => t.Id == ActiveCustomTheme.Id);
        if (idx >= 0) list[idx] = ActiveCustomTheme;
        else list.Add(ActiveCustomTheme);
        CustomThemes = list;
        SaveCustomThemes();
        ChassisThemeExt.ActiveCustom = ActiveCustomTheme;
        ThemeChanged?.Invoke();
    }

    public void CreateNewCustomTheme()
    {
        var t = CustomChassisTheme.DefaultCustom();
        t.Id = Guid.NewGuid();
        t.Name = $"CUSTOM THEME #{CustomThemes.Count + 1}";
        CustomThemes = new List<CustomChassisTheme>(CustomThemes) { t };
        SaveCustomThemes();
        ApplyCustomTheme(t);
    }

    public void DuplicateActiveCustomTheme()
    {
        var copy = ActiveCustomTheme.Clone();
        copy.Id = Guid.NewGuid();
        copy.Name = $"{ActiveCustomTheme.Name} (COPY)";
        CustomThemes = new List<CustomChassisTheme>(CustomThemes) { copy };
        SaveCustomThemes();
        ApplyCustomTheme(copy);
    }

    public void DeleteActiveCustomTheme()
    {
        var doomed = ActiveCustomTheme.Id;
        var list = CustomThemes.Where(t => t.Id != doomed).ToList();
        if (list.Count == 0) list = CustomChassisTheme.StarterThemes();
        CustomThemes = list;
        SaveCustomThemes();
        ApplyCustomTheme(list[0]);
    }

    public void UpdateCustomThemeName(string name)
    {
        var t = ActiveCustomTheme.Clone();
        t.Name = name;
        ActiveCustomTheme = t;
        SaveAndApplyActiveCustomTheme();
    }

    public void UpdateCustomThemeColor(Action<CustomChassisTheme> change)
    {
        var t = ActiveCustomTheme.Clone();
        change(t);
        ActiveCustomTheme = t;
        SaveAndApplyActiveCustomTheme();
    }

    public void LoadPresetToActiveTheme(int starterIndex)
    {
        var template = CustomChassisTheme.StarterThemes()[Math.Clamp(starterIndex, 0, 3)];
        UpdateCustomThemeColor(t =>
        {
            t.PcbHex = template.PcbHex;
            t.BezelStartHex = template.BezelStartHex;
            t.BezelEndHex = template.BezelEndHex;
            t.AccentGlowHex = template.AccentGlowHex;
            t.OutlineHex = template.OutlineHex;
            t.HeaderTextHex = template.HeaderTextHex;
        });
        Play(SoundEffect.PresetSwitch);
    }
}
