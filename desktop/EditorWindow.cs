using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace StillCalendar
{
    public sealed class EditorWindow : Window
    {
        private readonly TextBox title, startTime, endTime, notes;
        private readonly DatePicker startDate, endDate;
        private readonly CheckBox allDay, repeatWeekly;
        private readonly DatePicker repeatUntil;
        private readonly ComboBox editScope;
        private readonly TextBlock error;
        private readonly Block original;
        private readonly StackPanel colorButtons;
        private string color;
        public Block Result { get; private set; }
        public bool DeleteRequested { get; private set; }
        public Func<Block, bool, bool, bool> Commit { get; set; }
        public void ShowSaveError(string message) { error.Text = message; }

        public EditorWindow(Window owner, Block block, DateTime start, DateTime end, bool isAllDay)
        {
            Owner = owner; original = block; color = block == null ? "sage" : block.Color;
            Title = block == null ? "New block" : "Edit block";
            Width = 535; SizeToContent = SizeToContent.Height; MaxHeight = SystemParameters.WorkArea.Height - 40; MinWidth = 480; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Theme.Paper; Foreground = Theme.Ink; FontFamily = new FontFamily("Segoe UI"); ShowInTaskbar = false;
            if (block != null) { start = block.LocalStart; end = block.LocalEnd; isAllDay = block.AllDay; }
            StackPanel form = new StackPanel { Margin = new Thickness(28, 24, 28, 24) };
            bool occurrence = block != null && !String.IsNullOrEmpty(block.SourceSeriesId);
            if (occurrence)
            {
                TextBlock repeatSummary = Theme.Text(Theme.RepeatSummary(block), 13, Theme.Muted);
                form.Children.Add(repeatSummary);
                form.Children.Add(Label("Apply changes to", 13));
                editScope = new ComboBox { ItemsSource = new[] { "Only this occurrence", "Entire series" }, SelectedIndex = 0, Padding = new Thickness(8), FontSize = 12 };
                System.Windows.Automation.AutomationProperties.SetName(editScope, "Apply changes to"); form.Children.Add(editScope);
            }
            form.Children.Add(Label("Block name", occurrence ? 17 : 0));
            title = Input(block == null ? "" : block.Title); title.FontSize = 16; title.MaxLength = 160; System.Windows.Automation.AutomationProperties.SetName(title, "Block name"); form.Children.Add(title);
            allDay = new CheckBox { Content = "All day", IsChecked = isAllDay, Margin = new Thickness(0, 18, 0, 6), Foreground = Theme.Muted, FontSize = 12 }; form.Children.Add(allDay);
            Grid dates = new Grid(); dates.ColumnDefinitions.Add(new ColumnDefinition()); dates.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) }); dates.ColumnDefinitions.Add(new ColumnDefinition());
            StackPanel first = new StackPanel(), last = new StackPanel();
            first.Children.Add(Label("Start", 8)); TextBlock endLabel = Label("End", 8); last.Children.Add(endLabel);
            startDate = Picker(start.Date, "Start date"); endDate = Picker(isAllDay ? end.Date.AddDays(-1) : end.Date, "End date");
            startTime = Input(start.ToString("HH:mm")); endTime = Input(end.ToString("HH:mm")); startTime.Margin = endTime.Margin = new Thickness(0, 7, 0, 0);
            System.Windows.Automation.AutomationProperties.SetName(startTime, "Start time (24 hour)"); System.Windows.Automation.AutomationProperties.SetName(endTime, "End time (24 hour)");
            startTime.ToolTip = endTime.ToolTip = "24-hour time, for example 09:00 or 17:30";
            first.Children.Add(startDate); first.Children.Add(startTime); last.Children.Add(endDate); last.Children.Add(endTime); Theme.Place(dates, first, 0); Theme.Place(dates, last, 0, 2); form.Children.Add(dates);
            Action toggleTime = delegate
            {
                bool allDaySelected = allDay.IsChecked == true;
                startTime.Visibility = endTime.Visibility = allDaySelected ? Visibility.Collapsed : Visibility.Visible;
                endLabel.Text = allDaySelected ? "End date (inclusive)" : "End";
            };
            allDay.Checked += delegate { toggleTime(); }; allDay.Unchecked += delegate { toggleTime(); }; toggleTime();
            Grid recurrence = new Grid { Margin = new Thickness(0, 17, 0, 0) }; recurrence.ColumnDefinitions.Add(new ColumnDefinition()); recurrence.ColumnDefinitions.Add(new ColumnDefinition());
            repeatWeekly = new CheckBox { Content = "Repeat weekly", IsChecked = block != null && block.RepeatWeekly, VerticalAlignment = VerticalAlignment.Center, Foreground = Theme.Ink, FontSize = 12 };
            System.Windows.Automation.AutomationProperties.SetName(repeatWeekly, "Repeat weekly"); Theme.Place(recurrence, repeatWeekly, 0);
            StackPanel untilGroup = new StackPanel { Margin = new Thickness(12, 0, 0, 0) }; untilGroup.Children.Add(Label("Repeat end date (optional)", 0));
            repeatUntil = new DatePicker { Padding = new Thickness(4), FontSize = 12, DisplayDateStart = new DateTime(1900, 1, 1), DisplayDateEnd = new DateTime(9998, 12, 31), ToolTip = "Leave empty to repeat indefinitely. This date is included." };
            System.Windows.Automation.AutomationProperties.SetName(repeatUntil, "Repeat end date (optional)");
            if (block != null) repeatUntil.SelectedDate = block.RepeatEndDate;
            untilGroup.Children.Add(repeatUntil); Theme.Place(recurrence, untilGroup, 0, 1); form.Children.Add(recurrence);
            Action updateRepeat = delegate
            {
                bool editable = !occurrence || editScope.SelectedIndex == 1;
                recurrence.Visibility = editable ? Visibility.Visible : Visibility.Collapsed;
                untilGroup.Visibility = repeatWeekly.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            };
            repeatWeekly.Checked += delegate { updateRepeat(); }; repeatWeekly.Unchecked += delegate { updateRepeat(); };
            if (editScope != null) editScope.SelectionChanged += delegate { if (editScope.SelectedIndex == 0) repeatWeekly.IsChecked = true; updateRepeat(); };
            updateRepeat();
            form.Children.Add(Label("Notes (optional)", 19));
            notes = Input(block == null ? "" : block.Notes); notes.AcceptsReturn = true; notes.Height = 77; notes.TextWrapping = TextWrapping.Wrap; notes.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; notes.MaxLength = 4000; System.Windows.Automation.AutomationProperties.SetName(notes, "Notes"); form.Children.Add(notes);
            form.Children.Add(Label("Block color", 17)); colorButtons = new StackPanel { Orientation = Orientation.Horizontal }; form.Children.Add(colorButtons); RenderColors();
            error = Theme.Text("", 12, Theme.Danger); error.Margin = new Thickness(0, 8, 0, 0); form.Children.Add(error);
            Grid actions = new Grid { Margin = new Thickness(0, 19, 0, 0) }; actions.ColumnDefinitions.Add(new ColumnDefinition()); actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            if (block != null)
            {
                Button delete = Theme.Button("Delete block", delegate
                {
                    bool entire = editScope != null && editScope.SelectedIndex == 1;
                    string message = occurrence ? entire ? "Delete the entire weekly series? All past and future occurrences, including individual edits, will be removed." : "Delete only this occurrence of “" + block.Title + "”? Other weeks will stay scheduled." : "Delete “" + block.Title + "”? This cannot be undone.";
                    if (MessageBox.Show(this, message, "Delete block", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes) { if (Commit != null && !Commit(null, true, entire)) return; DeleteRequested = true; DialogResult = true; }
                }); delete.Foreground = Theme.Danger; delete.BorderThickness = new Thickness(0); delete.Background = Brushes.Transparent; delete.HorizontalAlignment = HorizontalAlignment.Left; delete.Padding = new Thickness(0, 9, 0, 9); Theme.Place(actions, delete, 0);
            }
            Button cancel = Theme.Button("Cancel", delegate { DialogResult = false; }); cancel.IsCancel = true; cancel.Margin = new Thickness(0, 0, 8, 0); Theme.Place(actions, cancel, 0, 1);
            Button save = Theme.Button("Save block", Save, true); save.IsDefault = true; Theme.Place(actions, save, 0, 2); form.Children.Add(actions);
            Content = new ScrollViewer { Content = form, Background = Theme.Paper, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            Loaded += delegate { title.Focus(); title.SelectAll(); };
        }
        private TextBlock Label(string text, double top) { TextBlock label = Theme.Text(text, 12, Theme.Ink, true); label.Margin = new Thickness(0, top, 0, 7); return label; }
        private TextBox Input(string text) { return new TextBox { Text = text ?? "", Padding = new Thickness(10, 9, 10, 9), BorderBrush = Theme.Line, BorderThickness = new Thickness(1), FontSize = 13, Foreground = Theme.Ink, Background = Brushes.White }; }
        private DatePicker Picker(DateTime date, string name) { DatePicker picker = new DatePicker { SelectedDate = date, SelectedDateFormat = DatePickerFormat.Short, Padding = new Thickness(5), FontSize = 12, DisplayDateStart = new DateTime(1900, 1, 1), DisplayDateEnd = new DateTime(9998, 12, 31), BorderBrush = Theme.Line }; System.Windows.Automation.AutomationProperties.SetName(picker, name); return picker; }
        private void RenderColors()
        {
            colorButtons.Children.Clear();
            foreach (string value in CalendarMath.Colors)
            {
                string selected = value;
                Button button = Theme.Button(value == color ? "✓" : "", delegate { color = selected; RenderColors(); }); button.Width = 33; button.Height = 28; button.Padding = new Thickness(0); button.Margin = new Thickness(0, 0, 9, 0); button.Background = Theme.BlockBackground(value); button.Foreground = Theme.BlockInk(value); button.BorderBrush = value == color ? Theme.BlockInk(value) : Theme.Line; button.ToolTip = value; System.Windows.Automation.AutomationProperties.SetName(button, value + " color"); colorButtons.Children.Add(button);
            }
        }
        private void Save()
        {
            try
            {
                if (!startDate.SelectedDate.HasValue || !endDate.SelectedDate.HasValue) throw new FormatException("Choose a start and end date.");
                bool isAllDay = allDay.IsChecked == true;
                DateTime first = startDate.SelectedDate.Value.Date, last = endDate.SelectedDate.Value.Date;
                if (isAllDay) last = last.AddDays(1);
                else
                {
                    first = first.Add(ParseTime(startTime.Text)); last = last.Add(ParseTime(endTime.Text));
                    if (TimeZoneInfo.Local.IsInvalidTime(first) || TimeZoneInfo.Local.IsInvalidTime(last)) throw new FormatException("That time does not exist because the clocks move forward. Choose another time.");
                }
                bool entire = editScope != null && editScope.SelectedIndex == 1;
                if (repeatWeekly.IsChecked == true && !String.IsNullOrWhiteSpace(repeatUntil.Text) && !repeatUntil.SelectedDate.HasValue) throw new FormatException("Choose a valid repeat end date, or clear it to repeat indefinitely.");
                if (entire && repeatWeekly.IsChecked != true && MessageBox.Show(this, "Turning repeat off will replace the entire series, including its history, with this one block. To keep earlier weeks and stop future repeats, keep Repeat weekly checked and set Until instead. Continue?", "Replace weekly series", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                Block candidate = new Block { Id = original == null ? Guid.NewGuid().ToString("N") : original.Id, Title = title.Text, Notes = notes.Text, AllDay = isAllDay, Color = color, Start = Block.Encode(first, isAllDay), End = Block.Encode(last, isAllDay), RepeatWeekly = repeatWeekly.IsChecked == true, RepeatUntil = repeatWeekly.IsChecked == true && repeatUntil.SelectedDate.HasValue ? Recurrence.Key(repeatUntil.SelectedDate.Value) : null };
                if (Commit != null) { if (!Commit(candidate, false, entire)) return; } else candidate.Validate();
                Result = candidate; DialogResult = true;
            }
            catch (Exception problem) when (problem is FormatException || problem is System.IO.InvalidDataException || problem is ArgumentException) { error.Text = problem.Message; }
        }
        public static TimeSpan ParseTime(string value)
        {
            DateTime time;
            if (!DateTime.TryParseExact(value.Trim(), new[] { "H:mm", "HH:mm", "h:mm tt", "h tt" }, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out time)) throw new FormatException("Enter a valid time, such as 09:00 or 17:30.");
            return time.TimeOfDay;
        }
    }
}
