using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace StillCalendar
{
    public sealed partial class MainWindow
    {
        private Grid TimelineBlock(Canvas canvas, DateTime day, Placement placement)
        {
            Block block = placement.Block;
            Grid tile = new Grid { Tag = placement, ClipToBounds = true };
            Button button = EventButton(block, placement.End - placement.Start < 40);
            button.VerticalAlignment = VerticalAlignment.Stretch;
            tile.Children.Add(button);
            SetTimelineBounds(tile, placement.Start, placement.End);

            if (block.LocalStart >= day.Date && block.LocalEnd > block.LocalStart)
                AddResizeHandle(canvas, tile, day, placement, true);
            if (block.LocalEnd <= day.Date.AddDays(1) && block.LocalEnd > block.LocalStart)
                AddResizeHandle(canvas, tile, day, placement, false);
            return tile;
        }

        private static void SetTimelineBounds(Grid tile, double start, double end)
        {
            double top = start / 60 * HourHeight;
            tile.Height = Math.Min(24 * HourHeight - top, Math.Max(18, (end - start) / 60 * HourHeight - 3));
            Canvas.SetTop(tile, top);
        }

        private void AddResizeHandle(Canvas canvas, Grid tile, DateTime day, Placement placement, bool startEdge)
        {
            Block block = placement.Block;
            string label = startEdge ? "Drag to change start time" : "Drag to change end time";
            Thumb handle = new Thumb
            {
                Height = 6, VerticalAlignment = startEdge ? VerticalAlignment.Top : VerticalAlignment.Bottom,
                Cursor = Cursors.SizeNS, Foreground = Theme.BlockInk(block.Color), ToolTip = label, Focusable = false,
                Template = ResizeHandleTemplate
            };
            AutomationProperties.SetName(handle, label);
            tile.Children.Add(handle);

            DateTime original = startEdge ? block.LocalStart : block.LocalEnd;
            DateTime? requested = null;
            double origin = 0;
            int previousZIndex = 0;
            TextBlock previewText = Theme.Text("", 11, Brushes.White, true);
            Border preview = new Border { Child = previewText, Padding = new Thickness(8, 4, 8, 4), Background = Theme.Green, CornerRadius = new CornerRadius(4), IsHitTestVisible = false };
            KeyEventHandler cancel = delegate(object sender, KeyEventArgs args)
            {
                if (args.Key == Key.Escape && handle.IsDragging) { args.Handled = true; handle.CancelDrag(); }
            };
            handle.DragStarted += delegate
            {
                origin = Mouse.GetPosition(canvas).Y;
                requested = null;
                previousZIndex = Panel.GetZIndex(tile);
                Panel.SetZIndex(tile, 3);
                PreviewKeyDown += cancel;
            };
            handle.DragDelta += delegate
            {
                double minutes = (Mouse.GetPosition(canvas).Y - origin) * 60 / HourHeight;
                requested = BlockResize.DragEndpoint(block, day, startEdge, minutes);
                double edge = CalendarMath.Minutes(requested ?? original, day);
                SetTimelineBounds(tile, startEdge ? edge : placement.Start, startEdge ? placement.End : edge);
                if (preview.Parent == null) { Panel.SetZIndex(preview, 4); canvas.Children.Add(preview); }
                previewText.Text = requested.HasValue
                    ? (startEdge ? "Start " : "End ") + requested.Value.ToString("h:mm tt")
                    : "Unavailable time";
                Canvas.SetLeft(preview, Canvas.GetLeft(tile));
                Canvas.SetTop(preview, Math.Min(24 * HourHeight - 25, edge / 60 * HourHeight + 8));
            };
            handle.DragCompleted += delegate(object sender, DragCompletedEventArgs args)
            {
                PreviewKeyDown -= cancel;
                canvas.Children.Remove(preview);
                Panel.SetZIndex(tile, previousZIndex);
                SetTimelineBounds(tile, placement.Start, placement.End);
                if (!args.Canceled && requested.HasValue && requested.Value != original)
                    SaveResizedBlock(block, startEdge, requested.Value);
            };
        }

        private static readonly ControlTemplate ResizeHandleTemplate = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
            "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Thumb'>" +
            "<Border Background='Transparent'><Border Background='{TemplateBinding Foreground}' Opacity='0.55' Width='18' Height='2' CornerRadius='1' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>" +
            "</ControlTemplate>");

        private void SaveResizedBlock(Block block, bool startEdge, DateTime target)
        {
            if (String.IsNullOrEmpty(block.SourceSeriesId))
            {
                try { CommitCalendar(Recurrence.Resize(data, block, startEdge, target, false)); }
                catch (Exception error) { MessageBox.Show(this, error.Message, "Resize could not be saved", MessageBoxButton.OK, MessageBoxImage.Error); }
                return;
            }

            Window dialog = BlockDialog("Resize repeating block");
            StackPanel content = (StackPanel)dialog.Content;
            TextBlock description = Theme.Text((startEdge ? "New start time: " : "New end time: ") + target.ToString("ddd, MMM d, h:mm tt"), 13, Theme.Ink, true);
            content.Children.Add(description);
            TextBlock hint = Theme.Text("Choose where to apply the change. Entire series updates regular occurrences and keeps individually edited blocks.", 12, Theme.Muted);
            hint.Margin = new Thickness(0, 8, 0, 14); content.Children.Add(hint);
            TextBlock errorText = Theme.Text("", 12, Theme.Danger); content.Children.Add(errorText);

            Action<bool> save = entireSeries =>
            {
                try { CommitCalendar(Recurrence.Resize(data, block, startEdge, target, entireSeries)); dialog.DialogResult = true; }
                catch (Exception error) { errorText.Text = error.Message; }
            };
            StackPanel actions = DialogActions(dialog, content);
            Button series = Theme.Button("Entire series", delegate { save(true); }); series.Margin = new Thickness(8, 0, 0, 0); actions.Children.Add(series);
            Button occurrence = Theme.Button("This occurrence", delegate { save(false); }, true); occurrence.IsDefault = true; occurrence.Margin = new Thickness(8, 0, 0, 0); actions.Children.Add(occurrence);
            dialog.ShowDialog();
        }

        private void SetBlockDetails(Button button, Block block, string status)
        {
            string description = block.Title + "\n" + block.TimeLabel + "\n" + status;
            string accessibleName = block.Title + ", " + block.TimeLabel + ", " + status;
            if (block.RepeatWeekly)
            {
                string summary = Theme.RepeatSummary(block);
                description += "\n" + summary;
                accessibleName += ", " + summary;
            }
            if (!String.IsNullOrEmpty(block.Notes)) description += "\n" + block.Notes;
            button.ToolTip = description;
            AutomationProperties.SetName(button, accessibleName);
            button.ContextMenu = RepeatMenu(block);
        }

        private static string RepeatEndConfirmation(DateTime? date)
        {
            return date.HasValue ? "Repeat end date saved · " + date.Value.ToString("MMM d, yyyy") : "Repeat end date cleared";
        }

        private ContextMenu RepeatMenu(Block block)
        {
            if (String.IsNullOrEmpty(block.SourceSeriesId)) return null;
            ContextMenu menu = new ContextMenu();
            MenuItem end = new MenuItem { Header = "Set repeat end date…" };
            end.Click += delegate { EditRepeatEnd(block); };
            menu.Items.Add(end);
            return menu;
        }

        private void EditRepeatEnd(Block block)
        {
            Window dialog = BlockDialog("Repeat end date");
            StackPanel content = (StackPanel)dialog.Content;
            content.Children.Add(Theme.Text(block.Title, 16, Theme.Ink, true));
            TextBlock hint = Theme.Text("The series can start a block on or before this date.", 12, Theme.Muted);
            hint.Margin = new Thickness(0, 8, 0, 15); content.Children.Add(hint);
            DatePicker date = new DatePicker
            {
                SelectedDateFormat = DatePickerFormat.Long, DisplayDate = block.RepeatEndDate ?? block.LocalStart.Date,
                SelectedDate = block.RepeatEndDate,
                DisplayDateStart = new DateTime(1900, 1, 1), DisplayDateEnd = new DateTime(9998, 12, 31),
                Margin = new Thickness(0, 0, 0, 8)
            };
            AutomationProperties.SetName(date, "Repeat end date");
            content.Children.Add(date);
            CheckBox noEnd = new CheckBox { Content = "Repeat indefinitely", Margin = new Thickness(0, 2, 0, 10) };
            noEnd.Checked += delegate { date.IsEnabled = false; };
            noEnd.Unchecked += delegate { date.IsEnabled = true; };
            content.Children.Add(noEnd);
            TextBlock errorText = Theme.Text("", 12, Theme.Danger); content.Children.Add(errorText);
            bool invalidDate = false;
            date.DateValidationError += delegate { invalidDate = true; errorText.Text = "Enter a valid end date."; };
            date.SelectedDateChanged += delegate { invalidDate = false; errorText.Text = ""; };
            StackPanel actions = DialogActions(dialog, content);
            Button save = Theme.Button("Save", delegate
            {
                bool indefinite = noEnd.IsChecked == true;
                if (!indefinite && (invalidDate || !date.SelectedDate.HasValue))
                {
                    errorText.Text = "Choose an end date or select Repeat indefinitely.";
                    return;
                }
                DateTime? selected = indefinite ? null : date.SelectedDate;
                try
                {
                    SaveRepeatEnd(block.SourceSeriesId, selected);
                    dialog.DialogResult = true;
                }
                catch (Exception error) { errorText.Text = error.Message; }
            }, true);
            save.Margin = new Thickness(8, 0, 0, 0); save.IsDefault = true; actions.Children.Add(save);
            dialog.ShowDialog();
        }

        internal void SaveRepeatEnd(string seriesId, DateTime? date)
        {
            CommitCalendar(Recurrence.SetRepeatEnd(data, seriesId, date), RepeatEndConfirmation(date));
        }

        private Window BlockDialog(string title)
        {
            return new Window
            {
                Title = title, Width = 470, Owner = this, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false, Background = Theme.Paper,
                FontFamily = FontFamily, Content = new StackPanel { Margin = new Thickness(24) }
            };
        }

        private static StackPanel DialogActions(Window dialog, StackPanel content)
        {
            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            Button cancel = Theme.Button("Cancel", delegate { dialog.DialogResult = false; }); cancel.IsCancel = true; actions.Children.Add(cancel);
            content.Children.Add(actions); return actions;
        }
    }
}
