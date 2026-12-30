using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using Kit;
using Tavolozza.Core;

namespace Tavolozza;

/// Buttons and switches in the colours of the theme itself.
sealed class Paint(Scheme s)
{
    public readonly Scheme S = s;
    public static SolidColorBrush Brush(Ink i, double opacity = 1) { var b = new SolidColorBrush(Color.FromRgb(i.R, i.G, i.B)) { Opacity = opacity }; b.Freeze(); return b; }

    /// Whatever is inside, with rounded corners, a light veil under the pointer and a ring for the keyboard.
    ControlTemplate Shape(Type t, double radius)
    {
        FrameworkElementFactory Layer(string name, DependencyProperty what, Brush b) { var f = new FrameworkElementFactory(typeof(Border), name); f.SetValue(what, b); f.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius)); f.SetValue(UIElement.IsHitTestVisibleProperty, false); f.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed); return f; }
        var back = new FrameworkElementFactory(typeof(Border)); back.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty)); back.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty)); back.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
        var inside = new FrameworkElementFactory(typeof(ContentPresenter)); inside.SetValue(FrameworkElement.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty)); inside.SetValue(FrameworkElement.VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty)); back.AppendChild(inside);
        var ring = Layer("ring", Border.BorderBrushProperty, Brush(S.Accent)); ring.SetValue(Border.BorderThicknessProperty, new Thickness(2));
        var all = new FrameworkElementFactory(typeof(Grid)); all.AppendChild(back); all.AppendChild(Layer("veil", Border.BackgroundProperty, Brush(S.Text, 0.1))); all.AppendChild(ring);
        var c = new ControlTemplate(t) { VisualTree = all };
        foreach (var (p, name) in new[] { (UIElement.IsMouseOverProperty, "veil"), (UIElement.IsKeyboardFocusedProperty, "ring") }) { var x = new Trigger { Property = p, Value = true }; x.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, name)); c.Triggers.Add(x); }
        var off = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; off.Setters.Add(new Setter(UIElement.OpacityProperty, 0.6)); c.Triggers.Add(off);
        return c;
    }
    T Dress<T>(T b, string name, double radius) where T : ButtonBase
    {
        b.Template = Shape(typeof(T), radius); b.FocusVisualStyle = null; b.BorderThickness = default; b.Foreground = Brush(S.Text); b.Background = Brushes.Transparent; b.Padding = default; b.MinHeight = 0; b.MinWidth = 0;
        b.HorizontalAlignment = HorizontalAlignment.Stretch; b.VerticalAlignment = VerticalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.VerticalContentAlignment = VerticalAlignment.Stretch; AutomationProperties.SetName(b, name); b.Uid = name; return b;
    }
    /// A button that shows only its content.
    public Button Bare(UIElement content, string name, Action a, double radius = 0) { var b = Dress(new Button { Content = content }, name, radius); b.Click += (_, _) => a(); return b; }
    public Button Button(string title, Action a, double size = 13)
    {
        var b = Dress(new Button { Content = Text(title, size) }, title, 6); b.HorizontalAlignment = HorizontalAlignment.Left; b.Background = Brush(S.Text, 0.14); b.Padding = new Thickness(11, 4, 11, 5); b.HorizontalContentAlignment = HorizontalAlignment.Center; b.VerticalAlignment = VerticalAlignment.Center; b.Click += (_, _) => a(); return b;
    }
    public Button Copy(string title, string text)
    {
        Button b = null!; b = Button(title, () => { Put(text); ((TextBlock)b.Content).Text = "Copied"; After(1.5, () => ((TextBlock)b.Content).Text = title); }, 12);
        b.Loaded += (_, _) => b.MinWidth = b.ActualWidth; return b;
    }
    public RadioButton Choice(string title, string group, bool on, Action a)
    {
        var t = Text(title, 13); t.HorizontalAlignment = HorizontalAlignment.Center; var b = Dress(new RadioButton { Content = t, GroupName = group, IsChecked = on }, title, 5);
        b.Padding = new Thickness(13, 3, 13, 4); b.Background = on ? Brush(S.Text, 0.2) : Brushes.Transparent; b.Checked += (_, _) => a(); return b;
    }
    public TextBlock Text(string s, double size = 14, bool bold = false, bool faint = false) { var t = Ui.Text(s, size, bold); t.Foreground = Brush(faint ? S.Subtext : S.Text); return t; }

    public static void Put(string s) { try { Clipboard.SetText(s); } catch (System.Runtime.InteropServices.COMException e) { Host.Log($"clipboard: {e.Message}"); } } // another program has it open
    public static void After(double seconds, Action a) { DispatcherTimer t = null!; t = Host.Every(seconds, () => { t.Stop(); a(); }); }
}

/// A switch as in Windows 11, in the theme's colours.
sealed class Switch : CheckBox
{
    readonly Scheme s;
    public Switch(Scheme s, string name, bool on, Action<bool> set)
    {
        this.s = s; Template = null; FocusVisualStyle = null; Width = 40; Height = 20; MinWidth = 0; MinHeight = 0; Padding = default; IsChecked = on; VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(this, name); Uid = name;
        Click += (_, _) => set(IsChecked == true); IsKeyboardFocusedChanged += (_, _) => InvalidateVisual(); Checked += (_, _) => InvalidateVisual(); Unchecked += (_, _) => InvalidateVisual();
    }
    protected override void OnRender(DrawingContext c)
    {
        bool on = IsChecked == true; var line = new Pen(Paint.Brush(on ? s.Accent : s.Muted), 1);
        c.DrawRoundedRectangle(on ? Paint.Brush(s.Accent) : Paint.Brush(s.Border), line, new Rect(0.5, 0.5, 39, 19), 9.5, 9.5);
        c.DrawEllipse(Paint.Brush(on ? s.OnAccent : s.Text), null, new Point(on ? 30 : 10, 10), 6, 6);
        if (IsKeyboardFocused) c.DrawRoundedRectangle(null, new Pen(Paint.Brush(s.Text), 2), new Rect(-3, -3, 46, 26), 13, 13);
    }
}
