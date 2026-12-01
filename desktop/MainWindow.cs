using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace StillCalendar
{
    public sealed partial class MainWindow : Window
    {
        private readonly CalendarStore store;
        private CalendarFile data;
        private List<Block> visibleEvents = new List<Block>();
        private DateTime selectedDate = DateTime.Today;
        private string view = "Week";
        private readonly Grid root, sidebar;
        private readonly StackPanel viewButtons, statistics;
        private readonly StackPanel dateControls;
        private readonly Button createButton;
        private readonly TextBlock heading, period, saveStatus;
        private string storageError;
        private string saveConfirmation;
        private readonly Border calendarHost;
        private readonly System.Windows.Controls.Calendar picker;
        private readonly DispatcherTimer timer;
        private ScrollViewer timeScroll;
        private ScrollViewer listScroll;
        private double scrollOffset = 7.5 * 64;
        private string signature = "";
        private string diskRevision;
        private bool watchSavedData;
        private bool windowClosed;
        public int LoadedBlockCount { get { return data.Events.Count; } }
        public int VisibleOccurrenceCount { get { return visibleEvents.Count; } }
        public DateTime DisplayedDate { get { return selectedDate; } }
        public const double HourHeight = 64;

        public MainWindow(CalendarStore calendarStore, CalendarFile initial, bool watchDisk = true, bool maintainTasks = true)
        {
            store = calendarStore; watchSavedData = watchDisk; enableTaskMaintenance = maintainTasks;
            data = watchDisk ? store.Load() : initial ?? new CalendarFile();
            diskRevision = watchDisk ? store.Revision() : "";
            Title = "Still Calendar"; Width = 1280; Height = 850; MinWidth = 900; MinHeight = 630; WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = Theme.Paper; Foreground = Theme.Ink; FontFamily = new FontFamily("Segoe UI");
            root = new Grid { Background = Theme.Paper }; root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(245) }); root.ColumnDefinitions.Add(new ColumnDefinition()); Content = root;
            sidebar = new Grid { Background = Theme.Side, Margin = new Thickness(0) }; Theme.Row(sidebar, 0); Theme.Row(sidebar, 0); Theme.Row(sidebar, 0); Theme.Row(sidebar, -1); Theme.Row(sidebar, 0);
            Border sideBorder = new Border { BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 1, 0), Child = sidebar }; Theme.Place(root, sideBorder, 0);
            StackPanel brand = new StackPanel { Margin = new Thickness(20, 21, 20, 0) };
            StackPanel logo = new StackPanel { Orientation = Orientation.Horizontal };
            Canvas logoBars = new Canvas();
            for (int bar = 0; bar < 3; bar++) { Rectangle stroke = new Rectangle { Width = 3, Height = bar == 1 ? 21 : bar == 0 ? 15 : 10, RadiusX = 1.5, RadiusY = 1.5, Fill = Brushes.White }; Canvas.SetLeft(stroke, 9 + bar * 7); Canvas.SetTop(stroke, 25 - stroke.Height); logoBars.Children.Add(stroke); }
            Border mark = new Border { Width = 35, Height = 35, CornerRadius = new CornerRadius(10), Background = Theme.Green, Child = logoBars, Margin = new Thickness(0, 0, 10, 0) };
            logo.Children.Add(mark); logo.Children.Add(Theme.Text("Still Calendar", 19, Theme.Ink, true)); brand.Children.Add(logo);
            createButton = Theme.Button("New block", CreateCurrentItem, true);
            createButton.Margin = new Thickness(0, 23, 0, 0); createButton.Padding = new Thickness(10, 12, 10, 12);
            brand.Children.Add(createButton); Theme.Place(sidebar, brand, 0);
            picker = new System.Windows.Controls.Calendar { SelectionMode = CalendarSelectionMode.SingleDate, SelectedDate = selectedDate, FirstDayOfWeek = DayOfWeek.Monday, BorderThickness = new Thickness(0), Background = Theme.Side, Margin = new Thickness(13, 25, 13, 0), HorizontalAlignment = HorizontalAlignment.Stretch, DisplayDateStart = new DateTime(1900, 1, 1), DisplayDateEnd = new DateTime(9998, 12, 31) };
            picker.SelectedDatesChanged += delegate { if (picker.SelectedDate.HasValue && picker.SelectedDate.Value.Date != selectedDate) { selectedDate = picker.SelectedDate.Value.Date; Render(); } }; Theme.Place(sidebar, picker, 1);
            statistics = new StackPanel { Margin = new Thickness(24, 0, 24, 0) }; Theme.Place(sidebar, statistics, 2);
            StackPanel bottom = new StackPanel { Margin = new Thickness(24, 18, 24, 22) };
            Button backup = Theme.Button("Backup & restore…", BackupDialog); backup.HorizontalContentAlignment = HorizontalAlignment.Left; bottom.Children.Add(backup);
            Button help = Theme.Button("Help & shortcuts", Help); help.Margin = new Thickness(0, 8, 0, 0); help.HorizontalContentAlignment = HorizontalAlignment.Left; help.ToolTip = "Help and shortcuts (F1)"; bottom.Children.Add(help); Theme.Place(sidebar, bottom, 4);
            Grid main = new Grid { Margin = new Thickness(24, 0, 24, 0) }; Theme.Row(main, 68); Theme.Row(main, 55); Theme.Row(main, -1); Theme.Row(main, 34); Theme.Place(root, main, 0, 1);
            Grid top = new Grid(); top.ColumnDefinitions.Add(new ColumnDefinition()); top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            heading = Theme.Text("", 27, Theme.Ink, true); Theme.Place(top, heading, 0);
            Border topBorder = new Border { BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 0, 1), Child = top }; Theme.Place(main, topBorder, 0);
            Grid toolbar = new Grid { Margin = new Thickness(0, 8, 0, 8) }; toolbar.ColumnDefinitions.Add(new ColumnDefinition()); toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            dateControls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button today = Theme.Button("Today", Today); dateControls.Children.Add(today);
            Button previous = Theme.Button("‹", delegate { Navigate(-1); }), next = Theme.Button("›", delegate { Navigate(1); }); previous.ToolTip = "Previous period (Left arrow)"; next.ToolTip = "Next period (Right arrow)";
            System.Windows.Automation.AutomationProperties.SetName(previous, "Previous period");
            System.Windows.Automation.AutomationProperties.SetName(next, "Next period");
            foreach (Button arrow in new[] { previous, next }) { arrow.BorderThickness = new Thickness(0); arrow.Background = Brushes.Transparent; arrow.Padding = new Thickness(8, 0, 8, 0); arrow.FontSize = 25; arrow.Margin = new Thickness(4, 0, 0, 0); dateControls.Children.Add(arrow); }
            period = Theme.Text("", 11, Theme.Muted); period.Margin = new Thickness(12, 0, 0, 0); dateControls.Children.Add(period); Theme.Place(toolbar, dateControls, 0);
            viewButtons = new StackPanel { Orientation = Orientation.Horizontal }; Border switcher = Theme.Card(viewButtons, new Thickness(3), Theme.Brush("#F0F3EB")); switcher.CornerRadius = new CornerRadius(7); Theme.Place(toolbar, switcher, 0, 1); Theme.Place(main, toolbar, 1);
            calendarHost = Theme.Card(null, new Thickness(0)); calendarHost.ClipToBounds = true; Theme.Place(main, calendarHost, 2);
            saveStatus = Theme.Text("", 11, Theme.Muted);
            saveStatus.Name = "SaveStatus";
            saveStatus.HorizontalAlignment = HorizontalAlignment.Right;
            System.Windows.Automation.AutomationProperties.SetLiveSetting(saveStatus, System.Windows.Automation.AutomationLiveSetting.Polite);
            Theme.Place(main, saveStatus, 3);
            PreviewKeyDown += Shortcuts;
            timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) }; timer.Tick += delegate { if (OwnedWindows.Count == 0 && Mouse.Captured == null) RunOpenChecks(); }; timer.Start();
            Activated += delegate { if (OwnedWindows.Count == 0) RunOpenChecks(); };
            Closed += delegate { windowClosed = true; timer.Stop(); };
            Render();
            ProcessTaskDeadlines(DateTime.Now);
        }

        private string CurrentSignature() { DateTime now = DateTime.Now; return now.ToString("yyyyMMddHHmm") + String.Join("|", data.Events.Select(b => b.StateAt(now))) + String.Join("|", data.Tasks.Select(task => task.StateAt(now))); }
        private void RunOpenChecks() { if (windowClosed) return; RefreshSavedData(); ProcessTaskDeadlines(DateTime.Now); if (CurrentSignature() != signature) Render(); }
        private void SetStorageError(string message, string details)
        {
            storageError = message;
            saveStatus.Text = message;
            saveStatus.Foreground = Theme.Danger;
            saveStatus.ToolTip = details;
        }
        public bool RefreshSavedData()
        {
            if (!watchSavedData) return false;
            try
            {
                string revision = store.Revision();
                if (revision == diskRevision) return false;
                if (revision == "missing" && (data.Events.Count > 0 || data.Tasks.Count > 0)) throw new IOException("The saved calendar file is missing. The current schedule and tasks have been kept in this window.");
                CalendarFile saved = store.Load(); data = saved; diskRevision = revision; storageError = null; saveConfirmation = null; Render(); return true;
            }
            catch (Exception error)
            {
                SetStorageError("Calendar could not be refreshed", error.Message); return false;
            }
        }
        private DateTime DefaultStart(DateTime day) { DateTime now = DateTime.Now; return day.Date == now.Date ? now.Date.AddHours(Math.Min(23, now.Hour + 1)) : day.Date.AddHours(9); }
        public void SetView(string name) { if (view != name) listScroll = null; view = name; Render(); }
        public void SetDate(DateTime date) { selectedDate = date.Date; Render(); }
        public void SetPreviewData(CalendarFile file) { watchSavedData = false; data = file; Render(); }
        private void Today() { selectedDate = DateTime.Today; Render(); }
        private void CreateCurrentItem()
        {
            if (view == "Tasks") EditTask(null);
            else Edit(null, DefaultStart(selectedDate), null, false);
        }
        private void Navigate(int amount)
        {
            try { selectedDate = view == "Month" ? selectedDate.AddMonths(amount) : selectedDate.AddDays(amount * (view == "Day" ? 1 : 7)); if (selectedDate.Year < 1900 || selectedDate.Year > 9998) selectedDate = DateTime.Today; Render(); }
            catch (ArgumentOutOfRangeException) { selectedDate = DateTime.Today; Render(); }
        }
        private void Shortcuts(object sender, KeyEventArgs e)
        {
            if (Mouse.Captured is System.Windows.Controls.Primitives.Thumb) return;
            if (Keyboard.Modifiers != ModifierKeys.None || e.OriginalSource is TextBox) return;
            if (e.Key == Key.F1) { Help(); e.Handled = true; }
            if (e.Key == Key.N) { CreateCurrentItem(); e.Handled = true; }
            if (e.Key == Key.T && view != "Tasks") { Today(); e.Handled = true; }
            if (e.Key == Key.Left && view != "Tasks") { Navigate(-1); e.Handled = true; }
            if (e.Key == Key.Right && view != "Tasks") { Navigate(1); e.Handled = true; }
        }

        private void Render()
        {
            double listOffset = listScroll == null ? 0 : listScroll.VerticalOffset;
            listScroll = null;
            if (timeScroll != null && timeScroll.IsLoaded) scrollOffset = timeScroll.VerticalOffset;
            timeScroll = null;
            if (picker.SelectedDate != selectedDate) picker.SelectedDate = selectedDate;
            picker.DisplayDate = selectedDate;
            DateTime monday = CalendarMath.WeekStart(selectedDate), sunday = monday.AddDays(6);
            DateTime rangeStart = view == "Month" ? CalendarMath.WeekStart(new DateTime(selectedDate.Year, selectedDate.Month, 1)) : view == "Day" ? selectedDate.Date : monday;
            visibleEvents = Recurrence.Between(data.Events, rangeStart, rangeStart.AddDays(view == "Month" ? 42 : view == "Day" ? 1 : 7));
            heading.Text = view == "Tasks" ? "Tasks" : view == "Day" ? selectedDate.ToString("dddd, MMM d, yyyy") : selectedDate.ToString("MMMM yyyy");
            period.Text = view == "Month" || view == "Day" ? "" : monday.ToString("MMM d") + " – " + sunday.ToString("MMM d");
            viewButtons.Children.Clear();
            dateControls.Visibility = view == "Tasks" ? Visibility.Collapsed : Visibility.Visible;
            picker.Visibility = view == "Tasks" ? Visibility.Collapsed : Visibility.Visible;
            createButton.Content = view == "Tasks" ? "New task" : "New block";
            createButton.ToolTip = createButton.Content + " (N)";
            foreach (string name in new[] { "Month", "Week", "Day", "Planner", "Tasks" })
            {
                string selected = name;
                Button button = Theme.Button(name, delegate { SetView(selected); });
                button.Padding = new Thickness(12, 7, 12, 7); button.Margin = new Thickness(1, 0, 1, 0); button.BorderThickness = new Thickness(0);
                bool active = name == view;
                button.Background = active ? Theme.Green : Brushes.Transparent;
                button.Foreground = active ? Brushes.White : Theme.Ink;
                System.Windows.Automation.AutomationProperties.SetName(button, name + (active ? " (selected)" : ""));
                viewButtons.Children.Add(button);
            }
            if (view == "Tasks") RenderTaskStatistics(); else RenderStatistics(monday);
            calendarHost.Child = view == "Tasks" ? RenderTasks() : view == "Month" ? RenderMonth() : view == "Planner" ? RenderPlanner(monday) : RenderTime(view == "Day" ? new[] { selectedDate } : Enumerable.Range(0, 7).Select(i => monday.AddDays(i)).ToArray());
            if (listScroll != null && listOffset > 0)
            {
                ScrollViewer current = listScroll;
                current.Loaded += delegate { current.ScrollToVerticalOffset(listOffset); };
            }
            signature = CurrentSignature();
            if (storageError == null)
            {
                saveStatus.Text = saveConfirmation ?? (!watchSavedData ? "Preview" : diskRevision == "missing" ? "Local calendar" : "Saved locally");
                saveStatus.Foreground = Theme.Muted;
                saveStatus.ToolTip = store.FilePath;
            }
        }
        private void RenderStatistics(DateTime monday)
        {
            List<Block> week = Recurrence.Between(data.Events, monday, monday.AddDays(7)); int resolved = week.Count(b => b.StateAt(DateTime.Now) == "Resolved");
            double hours = week.Where(b => !b.AllDay).Sum(b => (new DateTime(Math.Min(b.LocalEnd.Ticks, monday.AddDays(7).Ticks)) - new DateTime(Math.Max(b.LocalStart.Ticks, monday.Ticks))).TotalHours);
            statistics.Children.Clear(); statistics.Children.Add(Theme.Divider()); statistics.Children.Add(Theme.Eyebrow("Selected week"));
            string scheduled = week.Count == 0 ? "No blocks scheduled" : hours == 0 ? "All-day blocks only" : hours.ToString("0.#") + " hours scheduled";
            statistics.Children.Add(Theme.Text(scheduled, 13, Theme.Ink, true));
            if (week.Count > 0)
            {
                TextBlock summary = Theme.Text(resolved + " of " + week.Count + " blocks resolved", 12, Theme.Muted);
                summary.Margin = new Thickness(0, 8, 0, 0); statistics.Children.Add(summary);
            }
        }
        private Button EventButton(Block block, bool compact)
        {
            string status = block.StateAt(DateTime.Now); StackPanel content = new StackPanel();
            string prefix = status == "Resolved" ? "✓ " : String.IsNullOrEmpty(block.SourceSeriesId) ? "" : "↻ ";
            TextBlock title = Theme.Text(prefix + block.Title, compact ? 11 : 12, Theme.BlockInk(block.Color), true);
            title.TextTrimming = TextTrimming.CharacterEllipsis; title.MaxHeight = compact ? 18 : 35;
            if (compact) title.TextWrapping = TextWrapping.NoWrap;
            content.Children.Add(title);
            if (!compact) { TextBlock time = Theme.Text(block.TimeLabel, 10, Theme.BlockInk(block.Color)); time.Margin = new Thickness(0, 5, 0, 0); content.Children.Add(time); }
            Button button = Theme.Button(content, delegate { Edit(block, block.LocalStart, block.LocalEnd, block.AllDay); });
            button.Background = Theme.BlockBackground(block.Color); button.Foreground = Theme.BlockInk(block.Color);
            button.BorderThickness = new Thickness(0); button.Padding = new Thickness(8, compact ? 4 : 7, 6, 4);
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch; button.VerticalContentAlignment = VerticalAlignment.Top; button.ClipToBounds = true;
            SetBlockDetails(button, block, status);
            return button;
        }
        private UIElement RenderMonth()
        {
            Grid panel = new Grid(); Theme.Row(panel, 38); Theme.Row(panel, -1);
            UniformGridEx weekdays = new UniformGridEx(7) { Margin = new Thickness(0, 0, SystemParameters.VerticalScrollBarWidth, 0) };
            for (int i = 0; i < 7; i++)
            {
                string name = CalendarMath.WeekStart(selectedDate).AddDays(i).ToString("ddd");
                TextBlock text = Theme.Text(name, 11, Theme.Muted); text.Margin = new Thickness(12, 0, 0, 0); weekdays.Children.Add(text);
            }
            Theme.Place(panel, weekdays, 0);
            Grid days = new Grid(); for (int i = 0; i < 7; i++) days.ColumnDefinitions.Add(new ColumnDefinition());
            for (int i = 0; i < 6; i++) days.RowDefinitions.Add(new RowDefinition { MinHeight = 103 });
            DateTime start = CalendarMath.WeekStart(new DateTime(selectedDate.Year, selectedDate.Month, 1));
            for (int i = 0; i < 42; i++)
            {
                DateTime date = start.AddDays(i); StackPanel content = new StackPanel { Margin = new Thickness(5) };
                Button day = Theme.Button(date.Day.ToString(), delegate { selectedDate = date; SetView("Day"); }); day.HorizontalAlignment = HorizontalAlignment.Left; day.Padding = new Thickness(7, 4, 7, 4); day.BorderThickness = new Thickness(0); day.Background = date == DateTime.Today ? Theme.Green : Brushes.Transparent; day.Foreground = date == DateTime.Today ? Brushes.White : Theme.Muted; day.FontSize = 11; content.Children.Add(day);
                day.ToolTip = "Open " + date.ToString("D");
                System.Windows.Automation.AutomationProperties.SetName(day, (string)day.ToolTip);
                List<Block> blocks = CalendarMath.OnDay(visibleEvents, date);
                foreach (Block block in blocks.Take(2)) { Button button = EventButton(block, true); button.Margin = new Thickness(0, 3, 0, 0); button.MaxHeight = 26; content.Children.Add(button); }
                if (blocks.Count > 2) { Button more = Theme.Button("+ " + (blocks.Count - 2) + " more", delegate { selectedDate = date; SetView("Day"); }); more.Padding = new Thickness(3, 2, 3, 2); more.FontSize = 10; more.BorderThickness = new Thickness(0); content.Children.Add(more); }
                Border cell = new Border { Child = content, BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 1, i % 7 == 6 ? 0 : 1, 0), Background = date.Month == selectedDate.Month ? Brushes.White : Theme.Brush("#FAFBF7"), ClipToBounds = true };
                cell.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) { if (e.OriginalSource == cell) Edit(null, DefaultStart(date), null, false); };
                Theme.Place(days, cell, i / 7, i % 7);
            }
            listScroll = new ScrollViewer { Content = days, VerticalScrollBarVisibility = ScrollBarVisibility.Visible, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            Theme.Place(panel, listScroll, 1); return panel;
        }
        private UIElement RenderPlanner(DateTime monday)
        {
            StackPanel panel = new StackPanel { Margin = new Thickness(20, 5, 20, 14) };
            for (int i = 0; i < 7; i++)
            {
                DateTime day = monday.AddDays(i); Grid row = new Grid { Margin = new Thickness(0, 15, 0, 15) }; row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(109) }); row.ColumnDefinitions.Add(new ColumnDefinition());
                StackPanel date = new StackPanel(); date.Children.Add(Theme.Eyebrow(day.ToString("dddd").ToUpperInvariant())); date.Children.Add(Theme.Text(day.ToString("MMM d"), 22, day == DateTime.Today ? Theme.Green : Theme.Muted)); if (day == DateTime.Today) { TextBlock today = Theme.Text("TODAY", 9, Theme.Green); today.Margin = new Thickness(0, 9, 0, 0); date.Children.Add(today); } Theme.Place(row, date, 0);
                StackPanel blocks = new StackPanel(); List<Block> events = CalendarMath.OnDay(visibleEvents, day);
                foreach (Block block in events)
                {
                    Grid card = new Grid(); card.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(132) }); card.ColumnDefinitions.Add(new ColumnDefinition()); card.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
                    Theme.Place(card, Theme.Text(block.TimeLabel, 11, Theme.BlockInk(block.Color)), 0);
                    StackPanel text = new StackPanel();
                    text.Children.Add(Theme.Text((String.IsNullOrEmpty(block.SourceSeriesId) ? "" : "↻ ") + block.Title, 12, Theme.BlockInk(block.Color), true));
                    if (block.RepeatEndDate.HasValue)
                    {
                        TextBlock repeat = Theme.Text(Theme.RepeatSummary(block), 11, Theme.BlockInk(block.Color));
                        repeat.Margin = new Thickness(0, 4, 0, 0);
                        text.Children.Add(repeat);
                    }
                    if (!String.IsNullOrWhiteSpace(block.Notes))
                    {
                        TextBlock note = Theme.Text(block.Notes, 10, Theme.BlockInk(block.Color));
                        note.MaxHeight = 28; note.Margin = new Thickness(0, 5, 0, 0); text.Children.Add(note);
                    }
                    Theme.Place(card, text, 0, 1);
                    string status = block.StateAt(DateTime.Now); TextBlock tag = Theme.Text(status == "Resolved" ? "✓ Resolved" : status, 10, Theme.BlockInk(block.Color)); tag.HorizontalAlignment = HorizontalAlignment.Right; Theme.Place(card, tag, 0, 2);
                    Button button = Theme.Button(card, delegate { Edit(block, block.LocalStart, block.LocalEnd, block.AllDay); }); button.Background = Theme.BlockBackground(block.Color); button.BorderThickness = new Thickness(0); button.HorizontalContentAlignment = HorizontalAlignment.Stretch; button.Margin = new Thickness(0, 0, 0, 7); button.Padding = new Thickness(13, 12, 13, 12);
                    SetBlockDetails(button, block, status);
                    blocks.Children.Add(button);
                }
                Button add = Theme.Button("Add block", delegate { Edit(null, DefaultStart(day), null, false); });
                add.HorizontalAlignment = HorizontalAlignment.Left; add.Padding = new Thickness(11, 6, 11, 6);
                System.Windows.Automation.AutomationProperties.SetName(add, "Add block on " + day.ToString("D"));
                blocks.Children.Add(add); Theme.Place(row, blocks, 0, 1);
                Border separator = new Border { BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = row }; panel.Children.Add(separator);
            }
            listScroll = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            return listScroll;
        }
        private UIElement RenderTime(DateTime[] days)
        {
            Grid panel = new Grid(); Theme.Row(panel, 77); Theme.Row(panel, 0); Theme.Row(panel, -1);
            Grid headers = Columns(days.Length, 52); headers.Margin = new Thickness(0, 0, SystemParameters.VerticalScrollBarWidth, 0);
            Grid allDay = Columns(days.Length, 52); allDay.Margin = headers.Margin; TextBlock allDayLabel = Theme.Text("all day", 9, Theme.Muted); allDayLabel.HorizontalAlignment = HorizontalAlignment.Center; Theme.Place(allDay, allDayLabel, 0);
            for (int i = 0; i < days.Length; i++)
            {
                DateTime day = days[i]; StackPanel label = new StackPanel(); label.Children.Add(Theme.Text(day.ToString("ddd").ToUpperInvariant(), 10, Theme.Muted)); TextBlock number = Theme.Text(day.Day.ToString(), 23, day == DateTime.Today ? Theme.Green : Theme.Muted); number.Margin = new Thickness(0, 7, 0, 0); label.Children.Add(number);
                Button header = Theme.Button(label, delegate { selectedDate = day; SetView("Day"); }); header.Padding = new Thickness(11, 11, 8, 11); header.Background = day == DateTime.Today ? Theme.Brush("#F2F7EA") : Brushes.White; header.BorderThickness = new Thickness(1, 0, 0, 1); header.HorizontalContentAlignment = HorizontalAlignment.Left; Theme.Place(headers, header, 0, i + 1);
                System.Windows.Automation.AutomationProperties.SetName(header, "Open " + day.ToString("D"));
                StackPanel items = new StackPanel { MinHeight = 29 };
                foreach (Block block in CalendarMath.OnDay(visibleEvents, day).Where(b => b.AllDay)) { Button chip = EventButton(block, true); chip.Margin = new Thickness(3); items.Children.Add(chip); }
                if (items.Children.Count == 0)
                {
                    Button empty = Theme.Button("", delegate { Edit(null, day, day.AddDays(1), true); });
                    empty.ToolTip = "Add an all-day block";
                    System.Windows.Automation.AutomationProperties.SetName(empty, "Add all-day block on " + day.ToString("D"));
                    empty.Height = 27; empty.BorderThickness = new Thickness(0); empty.Background = Brushes.Transparent; items.Children.Add(empty);
                }
                ScrollViewer allDayItems = new ScrollViewer { Content = items, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, MaxHeight = 90 };
                Border cell = new Border { Child = allDayItems, BorderBrush = Theme.Line, BorderThickness = new Thickness(1, 0, 0, 1), Background = Theme.Brush("#FDFEFA") }; Theme.Place(allDay, cell, 0, i + 1);
            }
            Theme.Place(panel, headers, 0); Theme.Place(panel, allDay, 1);
            Grid grid = Columns(days.Length, 52); grid.Height = HourHeight * 24;
            Canvas gutter = new Canvas();
            for (int hour = 0; hour < 24; hour++) { TextBlock text = Theme.Text(DateTime.Today.AddHours(hour).ToString("h tt"), 9, Theme.Muted); text.Width = 48; text.TextAlignment = TextAlignment.Center; Canvas.SetTop(text, hour * HourHeight + 3); gutter.Children.Add(text); } Theme.Place(grid, gutter, 0);
            for (int i = 0; i < days.Length; i++)
            {
                DateTime day = days[i]; Canvas canvas = new Canvas { Background = day == DateTime.Today ? Theme.Brush("#FAFCF5") : (day.DayOfWeek == DayOfWeek.Saturday || day.DayOfWeek == DayOfWeek.Sunday) ? Theme.Brush("#FCFDF9") : Brushes.White, ClipToBounds = true };
                List<Placement> layout = CalendarMath.Layout(visibleEvents, day);
                for (int half = 0; half < 48; half++) { Border line = new Border { Height = 1, Background = half % 2 == 0 ? Theme.Line : Theme.Brush("#F1F4EC"), IsHitTestVisible = false }; Canvas.SetTop(line, half * HourHeight / 2); canvas.Children.Add(line); }
                foreach (Placement placement in layout)
                {
                    canvas.Children.Add(TimelineBlock(canvas, day, placement));
                }
                if (day == DateTime.Today)
                {
                    Border now = new Border { Height = 1, Background = Theme.Brush("#AF8457"), IsHitTestVisible = false }; Canvas.SetTop(now, DateTime.Now.TimeOfDay.TotalHours * HourHeight); Panel.SetZIndex(now, 2); canvas.Children.Add(now);
                }
                Action size = delegate
                {
                    foreach (UIElement element in canvas.Children)
                    {
                        Grid tile = element as Grid;
                        if (tile != null)
                        {
                            Placement placement = (Placement)tile.Tag;
                            tile.Width = Math.Max(12, canvas.ActualWidth / placement.Columns - 7);
                            Canvas.SetLeft(tile, canvas.ActualWidth * placement.Column / placement.Columns + 4);
                        }
                        else if (Panel.GetZIndex(element) < 4 && element is FrameworkElement line) line.Width = canvas.ActualWidth;
                    }
                };
                canvas.SizeChanged += delegate { size(); };
                InstallSelection(canvas, day);
                Border outline = new Border { Child = canvas, BorderBrush = Theme.Line, BorderThickness = new Thickness(1, 0, 0, 0) }; Theme.Place(grid, outline, 0, i + 1);
            }
            timeScroll = new ScrollViewer { Content = grid, VerticalScrollBarVisibility = ScrollBarVisibility.Visible, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, CanContentScroll = false };
            ScrollViewer current = timeScroll; double offset = scrollOffset; current.Loaded += delegate { current.ScrollToVerticalOffset(offset); }; Theme.Place(panel, timeScroll, 2); return panel;
        }
        private Grid Columns(int count, double gutter)
        {
            Grid grid = new Grid(); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(gutter) }); for (int i = 0; i < count; i++) grid.ColumnDefinitions.Add(new ColumnDefinition()); return grid;
        }
        private void InstallSelection(Canvas canvas, DateTime day)
        {
            double first = 0, last = 0; Border selection = null;
            Func<double, double> minutes = y => Math.Min(1425, Math.Max(0, Math.Floor(y / HourHeight * 60 / 15) * 15));
            canvas.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                DependencyObject source = e.OriginalSource as DependencyObject;
                if (e.Handled || FindParent<Button>(source) != null || FindParent<System.Windows.Controls.Primitives.Thumb>(source) != null) return;
                first = last = minutes(e.GetPosition(canvas).Y); selection = new Border { Background = Theme.Brush("#DCE9CF"), BorderBrush = Theme.Brush("#7C9B6D"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Width = Math.Max(10, canvas.ActualWidth - 6), Height = HourHeight / 4, IsHitTestVisible = false }; Canvas.SetLeft(selection, 3); Canvas.SetTop(selection, first / 60 * HourHeight); Panel.SetZIndex(selection, 3); canvas.Children.Add(selection); canvas.CaptureMouse(); e.Handled = true;
            };
            canvas.MouseMove += delegate(object sender, MouseEventArgs e)
            {
                if (selection == null || !canvas.IsMouseCaptured) return;
                last = minutes(e.GetPosition(canvas).Y); Canvas.SetTop(selection, Math.Min(first, last) / 60 * HourHeight); selection.Height = (Math.Abs(last - first) + 15) / 60 * HourHeight;
                if (timeScroll != null) { double y = e.GetPosition(timeScroll).Y; if (y > timeScroll.ViewportHeight - 25) timeScroll.ScrollToVerticalOffset(timeScroll.VerticalOffset + 15); if (y < 25) timeScroll.ScrollToVerticalOffset(timeScroll.VerticalOffset - 15); }
            };
            canvas.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                if (selection == null) return;
                canvas.Children.Remove(selection); selection = null; canvas.ReleaseMouseCapture(); e.Handled = true; DateTime start = day.Date.AddMinutes(Math.Min(first, last)), end = day.Date.AddMinutes(first == last ? Math.Min(1440, first + 60) : Math.Max(first, last) + 15); Edit(null, start, end, false);
            };
            canvas.LostMouseCapture += delegate { if (selection != null) { canvas.Children.Remove(selection); selection = null; } };
        }
        private static T FindParent<T>(DependencyObject child) where T : DependencyObject
        {
            while (child != null) { T found = child as T; if (found != null) return found; child = child is Visual || child is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(child) : LogicalTreeHelper.GetParent(child); } return null;
        }
        private void Edit(Block original, DateTime start, DateTime? end, bool allDay)
        {
            EditorWindow editor = new EditorWindow(this, original, start, end ?? start.AddHours(1), allDay);
            editor.Commit = delegate(Block replacement, bool deleting, bool entireSeries)
            {
                try
                {
                    CalendarFile candidate = Recurrence.Change(data, original, replacement, deleting, entireSeries);
                    string confirmation = null;
                    if (!deleting && replacement.RepeatWeekly &&
                        (original == null || String.IsNullOrEmpty(original.SourceSeriesId) || entireSeries) &&
                        !String.Equals(original?.RepeatUntil, replacement.RepeatUntil, StringComparison.Ordinal))
                    {
                        confirmation = RepeatEndConfirmation(replacement.RepeatEndDate);
                    }
                    CommitCalendar(candidate, confirmation);
                    return true;
                }
                catch (Exception error) { SetStorageError("Changes were not saved", error.Message); editor.ShowSaveError("Could not save. Your draft is still here. " + error.Message); return false; }
            };
            editor.ShowDialog();
        }
        private void BackupDialog()
        {
            Window dialog = new Window { Title = "Backup & restore — Still", Owner = this, Width = 470, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Theme.Paper, FontFamily = FontFamily, ShowInTaskbar = false };
            StackPanel content = new StackPanel { Margin = new Thickness(27) };
            TextBlock copy = Theme.Text("Export a copy of your calendar and tasks. The exported JSON file contains your data in plain text.", 13, Theme.Muted);
            copy.Margin = new Thickness(0, 0, 0, 20); content.Children.Add(copy);
            Button export = Theme.Button("Export backup…", delegate
            {
                SaveFileDialog picker = new SaveFileDialog { Title = "Export Still Calendar backup", FileName = "still-calendar-" + DateTime.Today.ToString("yyyy-MM-dd") + ".json", Filter = "Calendar backup (*.json)|*.json", AddExtension = true, DefaultExt = ".json" };
                if (picker.ShowDialog(dialog) == true) { try { File.WriteAllBytes(picker.FileName, CalendarStore.Serialize(data)); MessageBox.Show(dialog, "Backup saved to " + picker.FileName, "Backup saved"); } catch (Exception error) { MessageBox.Show(dialog, error.Message, "Could not export backup", MessageBoxButton.OK, MessageBoxImage.Error); } }
            }, true); export.Margin = new Thickness(0, 0, 0, 10); content.Children.Add(export);
            content.Children.Add(Theme.Button("Restore backup…", delegate
            {
                OpenFileDialog picker = new OpenFileDialog { Title = "Restore Still Calendar backup", Filter = "Calendar backup (*.json)|*.json" };
                if (picker.ShowDialog(dialog) != true) return;
                try
                {
                    CalendarFile candidate = CalendarStore.Import(picker.FileName);
                    if (MessageBox.Show(dialog, "Replace your current calendar and tasks with " + candidate.Events.Count + " blocks and " + candidate.Tasks.Count + " tasks from this backup? Export your current calendar first if you want to keep it.", "Restore calendar", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                    CommitCalendar(candidate); dialog.Close();
                }
                catch (Exception error) { MessageBox.Show(dialog, error.Message, "Could not restore backup", MessageBoxButton.OK, MessageBoxImage.Error); }
            }));
            Button close = Theme.Button("Close", delegate { dialog.Close(); }); close.IsCancel = true; close.HorizontalAlignment = HorizontalAlignment.Right; close.Margin = new Thickness(0, 12, 0, 0); content.Children.Add(close); dialog.Content = content; dialog.ShowDialog();
        }
        private void Help()
        {
            MessageBox.Show(this,
                "N    New block or task\nT    Today\n← / →    Previous or next calendar period\nEsc    Close an editor\nF1    Help\n\n" +
                "Select or drag an empty time slot to create a block. In Week or Day, drag a timed block's top or bottom edge to resize it. Press Esc to cancel a drag.\n\n" +
                "Right-click a repeating block to set its repeat end date.\n\n" +
                "Tasks are due at the end of their selected day. Still keeps unfinished tasks and marks them Late. It removes completed tasks after their due date, while open or at the next launch.\n\n" +
                "Data file\n" + store.FilePath,
                "Still Calendar " + typeof(MainWindow).Assembly.GetName().Version.ToString(3), MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    public sealed class UniformGridEx : System.Windows.Controls.Primitives.UniformGrid
    {
        public UniformGridEx(int columns) { Columns = columns; Rows = 1; }
    }
}
