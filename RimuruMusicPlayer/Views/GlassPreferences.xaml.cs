using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI.ViewManagement;

namespace RimuruMusicPlayer.Views;

// Only the layout changes. Each category keeps its original bindings, validators,
// dialogs and controls alive when the user switches between sections.
public sealed partial class GlassPreferences : UserControl
{
    private readonly List<(Button Button, TextBlock Label, StackPanel Group, string Glyph)> _sections = [];
    private readonly UISettings _ui = new();
    private readonly Style _normal;
    private readonly Style _selected;

    internal GlassPreferences(StackPanel content, string version)
    {
        InitializeComponent();
        Version.Text = version;
        _normal = (Style)Resources["SectionButton"];
        _selected = (Style)Resources["Chosen"];
        GlassMaterial.Connect(Categories, 26, 20);
        GlassMaterial.Connect(Details, 26, 22);
        string[] icons = ["\uE8B7", "\uE768", "\uE8D2", "\uE790", "\uE90F", "\uE946"];
        var groups = content.Children.OfType<StackPanel>().Where(s => s.Children.Count > 0).ToArray();
        foreach (var group in groups)
        {
            if (group.Children[0] is not TextBlock title) continue;
            content.Children.Remove(group);
            title.Visibility = Visibility.Collapsed;
            group.Spacing = 9;
            group.Visibility = Visibility.Collapsed;
            Groups.Children.Add(group);
            var glyph = icons[_sections.Count];
            var label = new TextBlock { Text = title.Text, TextTrimming = TextTrimming.CharacterEllipsis };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
            row.Children.Add(new FontIcon { Glyph = glyph, FontSize = 16, Width = 18 });
            row.Children.Add(label);
            var button = new Button { Style = _normal, Content = row };
            AutomationProperties.SetName(button, title.Text);
            ToolTipService.SetToolTip(button, title.Text);
            int index = _sections.Count;
            button.Click += (_, _) => SelectSection(index);
            Sections.Children.Add(button);
            _sections.Add((button, label, group, glyph));
        }
        SelectSection(0);
    }

    private void SelectSection(int index)
    {
        if (index >= _sections.Count) return;
        var active = _sections[index];
        Heading.Text = active.Label.Text;
        SectionIcon.Glyph = active.Glyph;
        for (int i = 0; i < _sections.Count; i++)
        {
            var entry = _sections[i];
            entry.Button.Style = i == index ? _selected : _normal;
            entry.Group.Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;
        }
        Scroll.ChangeView(null, 0, null, true);
        if (IsLoaded && _ui.AnimationsEnabled)
        {
            var fade = new DoubleAnimation { From = .2, To = 1, Duration = TimeSpan.FromMilliseconds(210) };
            Storyboard.SetTarget(fade, active.Group);
            Storyboard.SetTargetProperty(fade, "Opacity");
            var story = new Storyboard();
            story.Children.Add(fade);
            story.Begin();
        }
    }

    private void Resize(object sender, SizeChangedEventArgs e)
    {
        bool narrow = e.NewSize.Width < 875;
        SidebarWidth.Width = new GridLength(narrow ? 68 : 216);
        PageHeading.Visibility = Signature.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        Sheet.Padding = narrow ? new Thickness(10,14,8,6) : new Thickness(24,20,24,12);
        foreach (var entry in _sections)
            entry.Label.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
    }
}
