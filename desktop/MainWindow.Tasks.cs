using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace StillCalendar
{
    public sealed partial class MainWindow
    {
        private readonly bool enableTaskMaintenance;
        public int LoadedTaskCount { get { return data.Tasks.Count; } }
        private void CommitCalendar(CalendarFile candidate, string confirmation = null)
        {
            if (watchSavedData && store.Revision() != diskRevision) throw new IOException("The saved calendar changed. Close this editor and reopen it to avoid overwriting those changes.");
            TaskLifecycle.RemoveExpiredCompleted(candidate, DateTime.Now);
            store.Save(candidate);
            diskRevision = store.Revision();
            data = candidate;
            storageError = null;
            saveConfirmation = confirmation;
            Render();
            if (confirmation != null)
            {
                var peer = System.Windows.Automation.Peers.UIElementAutomationPeer.FromElement(saveStatus);
                if (peer != null) peer.RaiseAutomationEvent(System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged);
            }
        }
        public int ProcessTaskDeadlines(DateTime now)
        {
            if (windowClosed || !enableTaskMaintenance || !watchSavedData || !data.Tasks.Any(task => task.ShouldDelete(now))) return 0;
            CalendarFile candidate = data.Copy(); int removed = TaskLifecycle.RemoveExpiredCompleted(candidate, now);
            try { CommitCalendar(candidate); return removed; }
            catch (Exception error) { SetStorageError("Task cleanup could not be saved", error.Message); return 0; }
        }
        public void SaveTask(string originalId, DeadlineTask replacement, DateTime now)
        {
            CommitCalendar(TaskLifecycle.Change(data, originalId, replacement, now));
        }
        public void SetTaskCompleted(string id, bool completed, DateTime now)
        {
            DeadlineTask existing = data.Tasks.SingleOrDefault(task => task.Id == id);
            if (existing == null) throw new InvalidDataException("This task no longer exists.");
            DeadlineTask updated = existing.Copy(); updated.Completed = completed; SaveTask(id, updated, now);
        }
        private void EditTask(DeadlineTask task)
        {
            TaskEditorWindow editor = new TaskEditorWindow(this, task);
            editor.Commit = delegate(DeadlineTask replacement) { SaveTask(task == null ? null : task.Id, replacement, DateTime.Now); return true; };
            editor.ShowDialog();
        }
        private void RenderTaskStatistics()
        {
            int open = data.Tasks.Count(task => !task.Completed), late = data.Tasks.Count(task => task.StateAt(DateTime.Now) == "Late");
            statistics.Children.Clear(); statistics.Children.Add(Theme.Divider()); statistics.Children.Add(Theme.Eyebrow("Task summary"));
            TextBlock count = Theme.Text(open + " open", 15, Theme.Ink, true); count.Margin = new Thickness(0, 0, 0, 8); statistics.Children.Add(count);
            if (late > 0) statistics.Children.Add(Theme.Text(late + " late", 12, Theme.Danger));
        }
        private UIElement RenderTasks()
        {
            StackPanel panel = new StackPanel { Margin = new Thickness(24, 23, 24, 23) };
            if (data.Tasks.Count == 0)
            {
                StackPanel empty = new StackPanel { Margin = new Thickness(15, 55, 15, 55), HorizontalAlignment = HorizontalAlignment.Center };
                TextBlock heading = Theme.Text("No tasks", 17, Theme.Ink, true); heading.HorizontalAlignment = HorizontalAlignment.Center; empty.Children.Add(heading);
                TextBlock hint = Theme.Text("Select New task to add a deadline.", 12, Theme.Muted); hint.Margin = new Thickness(0, 8, 0, 0); empty.Children.Add(hint);
                panel.Children.Add(empty);
            }
            foreach (DeadlineTask task in data.Tasks.OrderBy(item => item.Completed).ThenBy(item => item.DueDay).ThenBy(item => item.Title))
            {
                string state = task.StateAt(DateTime.Now); bool late = state == "Late";
                Grid row = new Grid(); row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) }); row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                string action = task.Completed ? "Mark unfinished" : "Mark complete";
                string tooltip = late ? "Mark complete and remove this late task" : action;
                CheckBox check = new CheckBox { IsChecked = task.Completed, VerticalAlignment = VerticalAlignment.Center, ToolTip = tooltip };
                System.Windows.Automation.AutomationProperties.SetName(check, action + " " + task.Title);
                check.Click += delegate
                {
                    try { SetTaskCompleted(task.Id, check.IsChecked == true, DateTime.Now); }
                    catch (Exception error) { check.IsChecked = task.Completed; MessageBox.Show(this, error.Message, "Task could not be saved", MessageBoxButton.OK, MessageBoxImage.Error); }
                };
                Theme.Place(row, check, 0);
                StackPanel label = new StackPanel(); TextBlock title = Theme.Text(task.Title, 14, task.Completed ? Theme.Muted : Theme.Ink, true); if (task.Completed) title.TextDecorations = TextDecorations.Strikethrough; label.Children.Add(title);
                TextBlock due = Theme.Text("Due " + task.DueDay.ToString("ddd, MMM d, yyyy"), 11, Theme.Muted); due.Margin = new Thickness(0, 6, 0, 0); label.Children.Add(due);
                Button edit = Theme.Button(label, delegate { EditTask(task); }); edit.BorderThickness = new Thickness(0); edit.Background = Brushes.Transparent; edit.Padding = new Thickness(0, 4, 12, 4); edit.HorizontalContentAlignment = HorizontalAlignment.Stretch; System.Windows.Automation.AutomationProperties.SetName(edit, "Edit task: " + task.Title); Theme.Place(row, edit, 0, 1);
                if (state != "Upcoming")
                {
                    TextBlock status = Theme.Text(state, 11, late ? Theme.Danger : Theme.Green, true);
                    Border badge = new Border { Child = status, Padding = new Thickness(10, 6, 10, 6), CornerRadius = new CornerRadius(6), Background = late ? Theme.Brush("#F8E8E3") : Theme.Side, VerticalAlignment = VerticalAlignment.Center };
                    if (task.Completed) badge.ToolTip = "Removed after the due date";
                    Theme.Place(row, badge, 0, 2);
                }
                Border card = Theme.Card(row, new Thickness(15, 12, 15, 12), task.Completed ? Theme.Brush("#FAFCF6") : Brushes.White); card.Margin = new Thickness(0, 0, 0, 10); panel.Children.Add(card);
            }
            listScroll = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            return listScroll;
        }
    }
}
