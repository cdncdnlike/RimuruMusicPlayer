using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using RimuruMusicPlayer.Contracts.Services;
using RimuruMusicPlayer.Helpers;
using Windows.UI;
using Windows.UI.Text;

namespace RimuruMusicPlayer.Models;

public static class Settings
{
    private static readonly ILocalSettingsService _localSettingsService =
        App.GetService<ILocalSettingsService>();

    public static PlayerAppearance Appearance { get; } = new();

    public sealed class PlayerAppearance : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
    {
#if LIQUID_GLASS
        public bool CanSwitch => true;
        internal const string PreferenceKey = "NativeLiquidGlassEnabled";
#else
        public bool CanSwitch => false;
        internal const string PreferenceKey = "LiquidGlass";
#endif
        public bool LiquidGlass
        {
            get;
            set
            {
                if (SetProperty(ref field, value))
                    _ = _localSettingsService.SaveSettingAsync(PreferenceKey, value);
            }
        }
    }

    public static LyricStyle MainLyrics { get; private set; } = LyricStyle.MainDefault;
    public static LyricStyle FloatingLyrics { get; private set; } = LyricStyle.FloatingDefault;
    private static CancellationTokenSource? _pendingStyles;
    public static bool ShowLyricTranslations { get; private set; } = true;
    public static bool OnlyCurrentLyricColored { get; private set; } = true;
    public static string CustomPlayerBackgroundPath { get; private set; } = "";
    public static byte CustomPlayerBackgroundOpacity { get; private set; } = 55;

    public static void SetLyricDisplay(bool translations, bool currentOnly)
    {
        ShowLyricTranslations = translations;
        OnlyCurrentLyricColored = currentOnly;
        Data.LyricManager?.RefreshTranslationVisibility();
        LyricHighlightRefresh();
        _ = _localSettingsService.SaveSettingAsync(nameof(ShowLyricTranslations), translations);
        _ = _localSettingsService.SaveSettingAsync(nameof(OnlyCurrentLyricColored), currentOnly);
    }

    private static void LyricHighlightRefresh() => LyricRenderer.LyricHighlight.RefreshAll(false);

    public static void SetCustomPlayerBackground(string path, byte opacity)
    {
        CustomPlayerBackgroundPath = path;
        CustomPlayerBackgroundOpacity = opacity;
        _ = _localSettingsService.SaveSettingAsync(nameof(CustomPlayerBackgroundPath), path);
        _ = _localSettingsService.SaveSettingAsync(nameof(CustomPlayerBackgroundOpacity), opacity);
        Data.MainWindow?.ApplyCustomBackground();
    }

    public static void UpdateLyrics(bool floating, LyricStyle style)
    {
        if (floating) FloatingLyrics = style;
        else MainLyrics = style;
        _pendingStyles?.Cancel();
        _pendingStyles = new();
        _ = SaveAfterIdleAsync(_pendingStyles);
    }

    private static async Task SaveAfterIdleAsync(CancellationTokenSource pending)
    {
        try
        {
            await Task.Delay(300, pending.Token);
            if (!pending.IsCancellationRequested) await SaveVisualStylesAsync();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { System.Diagnostics.Trace.TraceError(ex.ToString()); }
        finally
        {
            if (_pendingStyles == pending) _pendingStyles = null;
            pending.Dispose();
        }
    }


    public static bool AppendSelectedOnly
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            _ = _localSettingsService.SaveSettingAsync(nameof(AppendSelectedOnly), value);
        }
    }

    #region 设置属性
    /// <summary>
    /// 是否是第一次使用本软件
    /// </summary>
    public static bool NotFirstUsed
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _localSettingsService.SaveSettingAsync(nameof(NotFirstUsed), true);
            }
        }
    }

    /// <summary>
    /// 是否为独占模式
    /// </summary>
    public static bool IsExclusiveMode
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _localSettingsService.SaveSettingAsync(nameof(IsExclusiveMode), value);
            }
        }
    }

    /// <summary>
    /// 仅添加歌曲所在文件夹
    /// </summary>
    public static bool IsOnlyAddSpecificFolder
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _localSettingsService.SaveSettingAsync(nameof(IsOnlyAddSpecificFolder), value);
            }
        }
    }

    /// <summary>
    /// 歌词字体
    /// </summary>
    public static FontFamily FontFamily
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _localSettingsService.SaveSettingAsync(nameof(FontFamily), value.Source);
            }
        }
    } = null!;

    /// <summary>
    /// 歌词字号
    /// </summary>
    public static double LyricPageCurrentFontSize
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _localSettingsService.SaveSettingAsync(nameof(LyricPageCurrentFontSize), value);
            }
        }
    }

    public static double LyricPageNotCurrentFontSize
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _localSettingsService.SaveSettingAsync(nameof(LyricPageNotCurrentFontSize), value);
            }
        }
    }

    /// <summary>
    /// 歌词字重
    /// </summary>
    public static FontWeight LyricPageFontWeight
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _localSettingsService.SaveSettingAsync(nameof(LyricPageFontWeight), value.Weight);
            }
        }
    }

    /// <summary>
    /// 全局歌词时间偏移
    /// </summary>
    public static int GlobalLyricOffset
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _localSettingsService.SaveSettingAsync(nameof(GlobalLyricOffset), value);
            }
        }
    }

    /// <summary>
    /// 应用主题
    /// </summary>
    public static ElementTheme Theme
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _localSettingsService.SaveSettingAsync(nameof(Theme), $"{value}");
            }
        }
    }

    public static bool PreviousIsDarkTheme
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _localSettingsService.SaveSettingAsync(nameof(PreviousIsDarkTheme), value);
            }
        }
    }

    /// <summary>
    /// 窗口材质
    /// </summary>
    public static MaterialType Material
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _localSettingsService.SaveSettingAsync(nameof(Material), $"{value}");
            }
        }
    }

    /// <summary>
    /// 窗口失焦背景停止更新
    /// </summary>
    public static bool IsFallBack
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _localSettingsService.SaveSettingAsync(nameof(IsFallBack), value);
            }
        }
    }

    /// <summary>
    /// 不透明度
    /// </summary>
    public static byte LuminosityOpacity
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _localSettingsService.SaveSettingAsync(nameof(LuminosityOpacity), value);
            }
        }
    }

    /// <summary>
    /// 窗口背景颜色
    /// </summary>
    public static Color TintColor
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _localSettingsService.SaveSettingAsync(nameof(TintColor), value);
            }
        }
    }

    /// <summary>
    /// 是否显示歌词背景
    /// </summary>
    public static bool IsWindowBackgroundFollowsCover
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _localSettingsService.SaveSettingAsync(
                    nameof(IsWindowBackgroundFollowsCover),
                    value
                );
            }
        }
    }

    /// <summary>
    /// 是否在全屏模式下自动隐藏播放控制栏
    /// </summary>
    public static bool IsAutoHidePlaybackControlBar
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _localSettingsService.SaveSettingAsync(nameof(IsAutoHidePlaybackControlBar), value);
            }
        }
    }

    /// <summary>
    /// 是否启用均衡器
    /// </summary>
    public static bool IsEqualizerOn
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _localSettingsService.SaveSettingAsync(nameof(IsEqualizerOn), value);
            }
        }
    }

    /// <summary>
    /// 使用一起移动附近的滑块
    /// </summary>
    public static bool IsMoveNearby
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                _localSettingsService.SaveSettingAsync(nameof(IsMoveNearby), value);
            }
        }
    }
    #endregion

    public static async Task InitializeAsync()
    {
        try
        {
            MainLyrics = await LoadLyricsAsync(nameof(MainLyrics), LyricStyle.MainDefault);
            if (await _localSettingsService.ContainsSettingAsync(nameof(ShowLyricTranslations)))
                ShowLyricTranslations = await _localSettingsService.ReadSettingAsync<bool>(nameof(ShowLyricTranslations));
            if (await _localSettingsService.ContainsSettingAsync(nameof(OnlyCurrentLyricColored)))
                OnlyCurrentLyricColored = await _localSettingsService.ReadSettingAsync<bool>(nameof(OnlyCurrentLyricColored));
            CustomPlayerBackgroundPath = await _localSettingsService.ReadSettingAsync<string>(nameof(CustomPlayerBackgroundPath)) ?? "";
            if (await _localSettingsService.ContainsSettingAsync(nameof(CustomPlayerBackgroundOpacity)))
                CustomPlayerBackgroundOpacity = await _localSettingsService.ReadSettingAsync<byte>(nameof(CustomPlayerBackgroundOpacity));
            FloatingLyrics = await LoadLyricsAsync(nameof(FloatingLyrics), LyricStyle.FloatingDefault);
            Appearance.LiquidGlass = Appearance.CanSwitch &&
                (!await _localSettingsService.ContainsSettingAsync(PlayerAppearance.PreferenceKey) ||
                 await _localSettingsService.ReadSettingAsync<bool>(PlayerAppearance.PreferenceKey));
            AppendSelectedOnly = await _localSettingsService.ReadSettingAsync<bool>(nameof(AppendSelectedOnly));
            NotFirstUsed = await _localSettingsService.ReadSettingAsync<bool>(nameof(NotFirstUsed));
            IsExclusiveMode = await _localSettingsService.ReadSettingAsync<bool>(
                nameof(IsExclusiveMode)
            );
            IsOnlyAddSpecificFolder = await _localSettingsService.ReadSettingAsync<bool>(
                nameof(IsOnlyAddSpecificFolder)
            );
            FontFamily = new(
                await _localSettingsService.ReadSettingAsync<string>(nameof(FontFamily))
                    ?? "Microsoft YaHei"
            );
            var lyricPageCurrentFontSize = await _localSettingsService.ReadSettingAsync<double>(
                nameof(LyricPageCurrentFontSize)
            );
            LyricPageCurrentFontSize =
                lyricPageCurrentFontSize == 0 ? 50 : lyricPageCurrentFontSize;
            var lyricPageNotCurrentFontSize = await _localSettingsService.ReadSettingAsync<double>(
                nameof(LyricPageNotCurrentFontSize)
            );
            LyricPageNotCurrentFontSize =
                lyricPageNotCurrentFontSize == 0
                    ? LyricPageCurrentFontSize * 0.4
                    : lyricPageNotCurrentFontSize;
            var fontWeight = await _localSettingsService.ReadSettingAsync<ushort>(
                nameof(LyricPageFontWeight)
            );
            LyricPageFontWeight =
                fontWeight == 0 ? FontWeights.Normal : FontHelper.ConvertToFontWeight(fontWeight);
            GlobalLyricOffset = await _localSettingsService.ReadSettingAsync<int>(
                nameof(GlobalLyricOffset)
            );
            var themeName = await _localSettingsService.ReadSettingAsync<string>(nameof(Theme));
            Theme = Enum.TryParse<ElementTheme>(themeName, out var cacheTheme)
                ? cacheTheme
                : ElementTheme.Default;
            var materialName = await _localSettingsService.ReadSettingAsync<string>(
                nameof(Material)
            );
            Material = Enum.TryParse<MaterialType>(materialName, out var cacheMaterial)
                ? cacheMaterial
                : MaterialType.DesktopAcrylic;
            IsWindowBackgroundFollowsCover = await _localSettingsService.ReadSettingAsync<bool>(
                nameof(IsWindowBackgroundFollowsCover)
            );
            IsAutoHidePlaybackControlBar = await _localSettingsService.ReadSettingAsync<bool>(
                nameof(IsAutoHidePlaybackControlBar)
            );

            if (NotFirstUsed)
            {
                PreviousIsDarkTheme = await _localSettingsService.ReadSettingAsync<bool>(
                    nameof(PreviousIsDarkTheme)
                );
                IsFallBack = await _localSettingsService.ReadSettingAsync<bool>(nameof(IsFallBack));
                LuminosityOpacity = await _localSettingsService.ReadSettingAsync<byte>(
                    nameof(LuminosityOpacity)
                );
                TintColor = await _localSettingsService.ReadSettingAsync<Color>(nameof(TintColor));
            }
            else
            {
                IsFallBack = true;
                LuminosityOpacity = 85;
                var darkColor = Color.FromArgb(255, 44, 44, 44);
                var lightColor = Color.FromArgb(255, 252, 252, 252);
                TintColor =
                    App.Current.RequestedTheme == ApplicationTheme.Dark ? darkColor : lightColor;
                IsAutoHidePlaybackControlBar = true;
            }
            IsEqualizerOn = await _localSettingsService.ReadSettingAsync<bool>(nameof(IsEqualizerOn));
            IsMoveNearby = await _localSettingsService.ReadSettingAsync<bool>(nameof(IsMoveNearby));
            var saved = await _localSettingsService.ReadSettingAsync<float[]>(nameof(EqualizerGains));
            if (ValidBands(saved)) EqualizerGains = saved!;
            var custom = await _localSettingsService.ReadSettingAsync<float[]>(nameof(CustomGains));
            if (ValidBands(custom)) CustomGains = custom!;
        }
        catch { }
    }

    public static float[] EqualizerGains { get; set; } = new float[9];
    public static float[] CustomGains { get; set; } = new float[9];

    private static bool ValidBands(float[]? bands) => bands is { Length: 9 }
        && bands.All(value => value is >= -12 and <= 12);

    private static async Task<LyricStyle> LoadLyricsAsync(string key, LyricStyle fallback)
    {
        try
        {
            var value = await _localSettingsService.ReadSettingAsync<LyricStyle>(key);
            return value is null ? fallback : value with
            {
                BackgroundOpacity = Math.Clamp(value.BackgroundOpacity, 0, 100),
                Radius = Math.Clamp(value.Radius, 0, 60),
                Size = Math.Clamp(value.Size, 18, 72),
                Spacing = Math.Clamp(value.Spacing, 0, 200),
                Family = string.IsNullOrWhiteSpace(value.Family) ? fallback.Family : value.Family,
            };
        }
        catch (System.Text.Json.JsonException) { return fallback; }
    }

    public static Task SaveVisualStylesAsync() => Task.WhenAll(
        _localSettingsService.SaveSettingAsync(nameof(MainLyrics), MainLyrics),
        _localSettingsService.SaveSettingAsync(nameof(FloatingLyrics), FloatingLyrics));

    public static Task SaveEqualizerAsync() => Task.WhenAll(
        _localSettingsService.SaveSettingAsync(nameof(EqualizerGains), EqualizerGains),
        _localSettingsService.SaveSettingAsync(nameof(CustomGains), CustomGains));
}
