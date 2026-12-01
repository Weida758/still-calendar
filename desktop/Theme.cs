using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace StillCalendar
{
    public static class Theme
    {
        public static readonly Brush Ink = Brush("#243730"), Muted = Brush("#53665B"), Green = Brush("#285C49"), Line = Brush("#DBE3DA"), Paper = Brush("#FAFBF9"), Side = Brush("#F0F4EF"), Danger = Brush("#8C3528");
        public static Brush Brush(string value) { return (Brush)new BrushConverter().ConvertFromString(value); }
        public static Brush BlockBackground(string color) { return Brush(color == "blue" ? "#E6EDF6" : color == "peach" ? "#F9ECDF" : color == "lavender" ? "#EEEBF6" : color == "rose" ? "#F8E8E7" : "#E5EEE2"); }
        public static Brush BlockInk(string color) { return Brush(color == "blue" ? "#345375" : color == "peach" ? "#704825" : color == "lavender" ? "#584577" : color == "rose" ? "#753F47" : "#345435"); }
        public static string RepeatSummary(Block block)
        {
            DateTime? endDate = block.RepeatEndDate;
            return endDate.HasValue ? "Repeats weekly through " + endDate.Value.ToString("MMM d, yyyy") : "Repeats weekly · No end date";
        }
        public static TextBlock Text(string value, double size, Brush color = null, bool bold = false)
        {
            return new TextBlock { Text = value, FontSize = size, Foreground = color ?? Ink, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        }
        public static TextBlock Eyebrow(string value) { TextBlock text = Text(value, 10, Muted, true); text.Margin = new Thickness(0, 0, 0, 10); return text; }
        public static Button Button(object label, Action click, bool primary = false)
        {
            Button button = new Button { Content = label, Background = primary ? Green : Brushes.White, Foreground = primary ? Brushes.White : Ink, BorderBrush = primary ? Green : Line, BorderThickness = new Thickness(1), Padding = new Thickness(14, 9, 14, 9), FontSize = 12, Cursor = System.Windows.Input.Cursors.Hand, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
            button.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border x:Name='surface' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='7' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='{TemplateBinding VerticalContentAlignment}' /></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='surface' Property='Opacity' Value='0.8'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='surface' Property='Opacity' Value='0.5'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='surface' Property='BorderBrush' Value='#87A377'/><Setter TargetName='surface' Property='BorderThickness' Value='2'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
            if (click != null) button.Click += delegate { click(); };
            return button;
        }
        public static Border Card(UIElement content, Thickness padding, Brush background = null)
        {
            return new Border { Child = content, Padding = padding, Background = background ?? Brushes.White, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10) };
        }
        public static void Row(Grid grid, double height) { grid.RowDefinitions.Add(new RowDefinition { Height = height < 0 ? new GridLength(1, GridUnitType.Star) : height == 0 ? GridLength.Auto : new GridLength(height) }); }
        public static void Place(Grid grid, UIElement element, int row, int column = 0) { Grid.SetRow(element, row); Grid.SetColumn(element, column); grid.Children.Add(element); }
        public static Border Divider() { return new Border { Height = 1, Background = Line, Margin = new Thickness(0, 22, 0, 22) }; }
    }
}
