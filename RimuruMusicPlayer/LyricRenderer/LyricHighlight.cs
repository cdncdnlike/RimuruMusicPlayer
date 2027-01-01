using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using System.Collections.Generic;
using RimuruMusicPlayer.Models;
using System.Linq;

namespace RimuruMusicPlayer.LyricRenderer;

// Completed glyphs use native text ranges. A clipped, identically laid out copy
// paints the fractional glyph without reflowing the line or splitting a grapheme.
public sealed class LyricHighlight : DependencyObject
{
    public const double Upcoming = -1;
    public const double Completed = -2;
    public static readonly DependencyProperty LengthProperty = DependencyProperty.RegisterAttached(
        "Length", typeof(double), typeof(LyricHighlight), new PropertyMetadata(double.MinValue, OnLengthChanged));
    private static readonly HashSet<Sweep> Painters = [];
    public static void RefreshAll(bool floating)
    {
        foreach (var painter in Painters.ToArray())
            if (painter.Floating == floating) painter.Refresh();
    }
    private static readonly DependencyProperty PainterProperty = DependencyProperty.RegisterAttached(
        "Painter", typeof(object), typeof(LyricHighlight), new PropertyMetadata(null));

    public static double GetLength(DependencyObject owner) => (double)owner.GetValue(LengthProperty);
    public static void SetLength(DependencyObject owner, double value) => owner.SetValue(LengthProperty, value);

    private static void OnLengthChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var block = (TextBlock)sender;
        if (block.GetValue(PainterProperty) is not Sweep sweep)
        {
            sweep = new Sweep(block);
            block.SetValue(PainterProperty, sweep);
            if (block.IsLoaded) Painters.Add(sweep);
        }
        sweep.Paint();
    }

    private sealed class Sweep
    {
        private readonly TextBlock _block;
        private readonly RectangleGeometry _clip = new();
        private readonly RectangleGeometry _translationClip = new();
        private TextBlock? _overlay;
        private TextBlock? _translationOverlay;
        private (int Main, int Translation, SolidColorBrush? Brush) _painted;
        private string? _text;
        private int[] _boundaries = [];
        private int[] _translationBoundaries = [];
        private int _translationStart;

        public bool Floating => _block.Name == "DesktopLyricContent";
        private LyricStyle? _palette;
        private SolidColorBrush? _activeBrush, _pastBrush, _upcomingBrush;
        private TextBlock[] _outlines = [];
        private LyricStyle? _outlineStyle;
        // A 24-point ring gives the outline a continuous silhouette at larger widths.
        private static readonly (double X, double Y)[] OutlineOffsets = Enumerable.Range(0, 24)
            .Select(index =>
            {
                var angle = 2 * Math.PI * index / 24;
                return (Math.Cos(angle), Math.Sin(angle));
            })
            .ToArray();

        public Sweep(TextBlock block)
        {
            _block = block;
            block.Loaded += (_, _) => { Painters.Add(this); Refresh(); };
            block.SizeChanged += (_, _) => Refresh();
            block.ActualThemeChanged += (_, _) => Refresh();
            block.Unloaded += (_, _) => { Painters.Remove(this); _overlay = null; _translationOverlay = null; };
            block.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) => Refresh());
            block.RegisterPropertyChangedCallback(TextBlock.TextAlignmentProperty, (_, _) => Refresh());
            block.RegisterPropertyChangedCallback(TextBlock.FontFamilyProperty, (_, _) => Refresh());
            block.RegisterPropertyChangedCallback(TextBlock.FontSizeProperty, (_, _) => Refresh());
            block.RegisterPropertyChangedCallback(TextBlock.FontWeightProperty, (_, _) => Refresh());
            block.RegisterPropertyChangedCallback(TextBlock.FontStyleProperty, (_, _) => Refresh());
            block.RegisterPropertyChangedCallback(TextBlock.CharacterSpacingProperty, (_, _) => Refresh());
            block.RegisterPropertyChangedCallback(TextBlock.TextWrappingProperty, (_, _) => Refresh());
            block.RegisterPropertyChangedCallback(TextBlock.MarginProperty, (_, _) => Refresh());
            block.RegisterPropertyChangedCallback(TextBlock.OpacityProperty, (_, _) => Refresh());
        }

        public void Refresh()
        {
            _outlineStyle = null;
            _text = null;
            _painted = default;
            Paint();
        }

        public void Paint()
        {
            if (!_block.IsLoaded || _block.ActualWidth <= 0) return;
            if (_overlay is null && VisualTreeHelper.GetParent(_block) is Grid grid)
            {
                foreach (var child in grid.Children)
                {
                    if (child is not TextBlock textBlock) continue;
                    if (textBlock.Name == "SweepOverlay") _overlay = textBlock;
                    else if (textBlock.Name == "TranslationSweepOverlay") _translationOverlay = textBlock;
                }
            }
            if (_overlay is null) return;
            var progress = GetLength(_block);
            var style = Floating ? Settings.FloatingLyrics : Settings.MainLyrics;
            if (_palette != style)
            {
                _palette = style;
                _activeBrush = new(LyricStyle.Decode(style.Active));
                _pastBrush = new(LyricStyle.Decode(style.Past));
                _upcomingBrush = new(LyricStyle.Decode(style.Upcoming));
            }
            UpdateOutlines(style);

            if (progress < 0 || string.IsNullOrEmpty(_block.Text) || _block.Text[0] == '\n')
            {
                var usePast = progress == Completed && (Floating || !Settings.OnlyCurrentLyricColored);
                _block.Foreground = usePast ? _pastBrush : _upcomingBrush;
                ClearPrefix();
                _overlay.Opacity = 0;
                if (_translationOverlay is not null) _translationOverlay.Opacity = 0;
                return;
            }
            if (_text != _block.Text)
            {
                _text = _block.Text ?? "";
                var newline = _text.IndexOf('\n');
                var main = newline < 0 ? _text : _text[..newline];
                _boundaries = [.. StringInfo.ParseCombiningCharacters(main), main.Length];
                _translationStart = newline < 0 ? _text.Length : newline + 1;
                var translation = _translationStart < _text.Length ? _text[_translationStart..] : "";
                _translationBoundaries = [.. StringInfo.ParseCombiningCharacters(translation)
                    .Select(index => index + _translationStart), _translationStart + translation.Length];
            }

            var end = _boundaries[^1];

            if (_overlay.Clip != _clip) _overlay.Clip = _clip;
            if (_translationOverlay is not null && _translationOverlay.Clip != _translationClip)
                _translationOverlay.Clip = _translationClip;
            var position = Math.Clamp(progress, 0, end);
            var mainIndex = Array.BinarySearch(_boundaries, (int)Math.Floor(position));
            if (mainIndex < 0) mainIndex = ~mainIndex - 1;
            mainIndex = Math.Clamp(mainIndex, 0, _boundaries.Length - 1);
            var sung = Floating ? _pastBrush! : _activeBrush!;
            if (position >= end)
            {
                // Keep the entire line colored until the playback cursor leaves it.
                ClearPrefix();
                _block.Foreground = sung;
                _overlay.Opacity = 0;
                if (_translationOverlay is not null) _translationOverlay.Opacity = 0;
                return;
            }

            if (_block.Foreground != _upcomingBrush) _block.Foreground = _upcomingBrush;
            var translationPrefix = PaintTranslation(position / end);
            SetPrefix(_boundaries[mainIndex], translationPrefix, sung);

            var left = _boundaries[mainIndex];
            var right = _boundaries[mainIndex + 1];
            var fraction = Math.Clamp((position - left) / (right - left), 0, 1);
            _overlay.Foreground = _activeBrush;
            _overlay.Opacity = 1;
            var glyph = Bounds(left, right, _overlay);
            _clip.Rect = SweepRect(glyph, fraction);
        }

        // On the main page keep the swept pixels covered from the start of this visual
        // row. Earlier wrapped rows are retained by the text ranges below.
        private Rect SweepRect(Rect glyph, double fraction)
        {
            var start = Floating ? glyph.X : Math.Min(0, glyph.X);
            return new Rect(start, glyph.Y, glyph.X - start + glyph.Width * fraction, glyph.Height);
        }

        private int PaintTranslation(double progress)
        {
            if (_translationOverlay is null || !Settings.ShowLyricTranslations || _translationBoundaries.Length < 2)
            {
                if (_translationOverlay is not null) _translationOverlay.Opacity = 0;
                return 0;
            }
            var position = progress * (_translationBoundaries.Length - 1);
            var index = Math.Min((int)position, _translationBoundaries.Length - 2);
            var left = _translationBoundaries[index];
            var glyph = Bounds(left, _translationBoundaries[index + 1], _translationOverlay);
            _translationOverlay.Foreground = _activeBrush;
            _translationOverlay.Opacity = 1;
            _translationClip.Rect = SweepRect(glyph, position - index);
            return left - _translationStart;
        }

        private Rect Bounds(int start, int end, TextBlock overlay)
        {
            var origin = _block.Inlines.FirstOrDefault()?.ContentStart ?? _block.ContentStart;
            var left = origin.GetPositionAtOffset(start, LogicalDirection.Forward)?.GetCharacterRect(LogicalDirection.Forward);
            var right = origin.GetPositionAtOffset(end, LogicalDirection.Backward)?.GetCharacterRect(LogicalDirection.Backward);
            if (left is not { } a || right is not { } b || a.Height <= 0) return new Rect();
            var source = new Rect(Math.Min(a.X, b.X), a.Y, Math.Max(a.Width, Math.Abs(b.X - a.X)), a.Height);
            var transform = _block.TransformToVisual(overlay);
            var top = transform.TransformPoint(new Point(source.X, source.Y));
            var bottom = transform.TransformPoint(new Point(source.Right, source.Bottom));
            return new Rect(top.X, top.Y, Math.Max(0, bottom.X - top.X), Math.Max(0, bottom.Y - top.Y));
        }

        private void ClearPrefix()
        {
            if (_block.TextHighlighters.Count != 0) _block.TextHighlighters.Clear();
            _painted = default;
        }

        private void SetPrefix(int main, int translation, SolidColorBrush brush)
        {
            if (_painted == (main, translation, brush) && _block.TextHighlighters.Count == 1) return;
            ClearPrefix();
            if (main == 0 && translation == 0) return;

            // Attach complete ranges together on character boundaries. Mutating an
            // attached range in place may leave a recycled TextBlock's draw stale.
            var completed = new TextHighlighter
            {
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                Foreground = brush,
            };
            if (main > 0) completed.Ranges.Add(new TextRange { StartIndex = 0, Length = main });
            if (translation > 0) completed.Ranges.Add(new TextRange { StartIndex = _translationStart, Length = translation });
            _block.TextHighlighters.Add(completed);
            _painted = (main, translation, brush);
        }

        private void EnsureOutlines()
        {
            if (_outlines.Length > 0 || VisualTreeHelper.GetParent(_block) is not Grid grid) return;
            _outlines = new TextBlock[OutlineOffsets.Length];
            for (var i = 0; i < OutlineOffsets.Length; i++)
            {
                var outline = new TextBlock
                {
                    IsHitTestVisible = false,
                };
                _outlines[i] = outline;
                grid.Children.Insert(0, outline);
            }
        }

        private void SyncOutlineLayout()
        {
            foreach (var outline in _outlines)
            {
                outline.Text = _block.Text;
                outline.Width = _block.Width;
                outline.Height = _block.Height;
                outline.MinWidth = _block.MinWidth;
                outline.MinHeight = _block.MinHeight;
                outline.MaxWidth = _block.MaxWidth;
                outline.MaxHeight = _block.MaxHeight;
                outline.Margin = _block.Margin;
                outline.Padding = _block.Padding;
                outline.HorizontalAlignment = _block.HorizontalAlignment;
                outline.VerticalAlignment = _block.VerticalAlignment;
                outline.HorizontalTextAlignment = _block.HorizontalTextAlignment;
                outline.TextAlignment = _block.TextAlignment;
                outline.TextWrapping = _block.TextWrapping;
                outline.TextTrimming = _block.TextTrimming;
                outline.MaxLines = _block.MaxLines;
                outline.LineHeight = _block.LineHeight;
                outline.LineStackingStrategy = _block.LineStackingStrategy;
                outline.FontFamily = _block.FontFamily;
                outline.FontSize = _block.FontSize;
                outline.FontWeight = _block.FontWeight;
                outline.FontStyle = _block.FontStyle;
                outline.CharacterSpacing = _block.CharacterSpacing;
                outline.Opacity = _block.Opacity;
                outline.RequestedTheme = _block.RequestedTheme;
            }
        }

        private void UpdateOutlines(LyricStyle style)
        {
            if (_outlineStyle == style) return;
            if (style.OutlineThickness <= 0)
            {
                foreach (var layer in _outlines) layer.Visibility = Visibility.Collapsed;
                _outlineStyle = style;
                return;
            }
            EnsureOutlines();
            SyncOutlineLayout();
            _outlineStyle = style;
            var thickness = style.OutlineThickness;
            for (var i = 0; i < _outlines.Length; i++)
            {
                var (x, y) = OutlineOffsets[i];
                var outline = _outlines[i];
                outline.Visibility = thickness > 0 ? Visibility.Visible : Visibility.Collapsed;
                outline.Margin = new Thickness(_block.Margin.Left + x * thickness,
                    _block.Margin.Top + y * thickness, _block.Margin.Right - x * thickness,
                    _block.Margin.Bottom - y * thickness);
                outline.Foreground = new SolidColorBrush(LyricStyle.Decode(style.OutlineColor));
            }
        }



    }
}
