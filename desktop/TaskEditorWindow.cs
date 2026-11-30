using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace StillCalendar
{
    public sealed class TaskEditorWindow : Window
    {
        private readonly DeadlineTask original;
        private readonly TextBox title;
        private readonly DatePicker dueDate;
        private readonly CheckBox completed;
        private readonly TextBlock error;
        public Func<DeadlineTask, bool> Commit { get; set; }

        public TaskEditorWindow(Window owner, DeadlineTask task)
        {
            Owner = owner; original = task;
            Title = task == null ? "New task" : "Edit task";
            Width = 500; SizeToContent = SizeToContent.Height; MaxHeight = SystemParameters.WorkArea.Height - 40; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Theme.Paper; Foreground = Theme.Ink; FontFamily = new FontFamily("Segoe UI"); ShowInTaskbar = false;
            StackPanel form = new StackPanel { Margin = new Thickness(28) };
            TextBlock nameLabel = Theme.Text("Task name", 13, Theme.Ink, true); nameLabel.Margin = new Thickness(0, 0, 0, 8); form.Children.Add(nameLabel);
            title = new TextBox { Text = task == null ? "" : task.Title, MaxLength = 160, FontSize = 15, Padding = new Thickness(10), BorderBrush = Theme.Line }; System.Windows.Automation.AutomationProperties.SetName(title, "Task name"); form.Children.Add(title);
            TextBlock dateLabel = Theme.Text("Due date", 13, Theme.Ink, true); dateLabel.Margin = new Thickness(0, 19, 0, 8); form.Children.Add(dateLabel);
            dueDate = new DatePicker { SelectedDate = task == null ? DateTime.Today : task.DueDay, DisplayDateStart = new DateTime(1900, 1, 1), DisplayDateEnd = new DateTime(9998, 12, 31), SelectedDateFormat = DatePickerFormat.Long, Padding = new Thickness(6), FontSize = 13, BorderBrush = Theme.Line }; System.Windows.Automation.AutomationProperties.SetName(dueDate, "Task due date"); form.Children.Add(dueDate);
            completed = new CheckBox { Content = "Completed", IsChecked = task != null && task.Completed, FontSize = 13, Margin = new Thickness(0, 20, 0, 17) }; System.Windows.Automation.AutomationProperties.SetName(completed, "Task completed"); form.Children.Add(completed);
            TextBlock policy = Theme.Text("The deadline is the end of the selected day. Completed tasks are removed after that date.", 12, Theme.Muted);
            policy.LineHeight = 19; form.Children.Add(policy);
            error = Theme.Text("", 12, Theme.Danger); error.Margin = new Thickness(0, 8, 0, 0); form.Children.Add(error);
            Grid actions = new Grid { Margin = new Thickness(0, 18, 0, 0) }; actions.ColumnDefinitions.Add(new ColumnDefinition()); actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            if (task != null)
            {
                Button delete = Theme.Button("Delete task", delegate { if (MessageBox.Show(this, "Delete this task? This cannot be undone.", "Delete task", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes) TryCommit(null); }); delete.Foreground = Theme.Danger; delete.Background = Brushes.Transparent; delete.BorderThickness = new Thickness(0); delete.HorizontalAlignment = HorizontalAlignment.Left; delete.Padding = new Thickness(0, 9, 0, 9); Theme.Place(actions, delete, 0);
            }
            Button cancel = Theme.Button("Cancel", delegate { DialogResult = false; }); cancel.IsCancel = true; cancel.Margin = new Thickness(0, 0, 8, 0); Theme.Place(actions, cancel, 0, 1);
            Button save = Theme.Button("Save task", Save, true); save.IsDefault = true; Theme.Place(actions, save, 0, 2); form.Children.Add(actions);
            Content = new ScrollViewer { Content = form, Background = Theme.Paper, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Loaded += delegate { title.Focus(); title.SelectAll(); };
        }
        private void Save()
        {
            try
            {
                if (!dueDate.SelectedDate.HasValue) throw new System.IO.InvalidDataException("Choose a due date.");
                DeadlineTask task = new DeadlineTask { Id = original == null ? Guid.NewGuid().ToString("N") : original.Id, Title = title.Text, DueDate = dueDate.SelectedDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Completed = completed.IsChecked == true };
                task.Validate(); TryCommit(task);
            }
            catch (Exception problem) { error.Text = problem.Message; }
        }
        private void TryCommit(DeadlineTask task)
        {
            try { if (Commit == null || Commit(task)) DialogResult = true; }
            catch (Exception problem) { error.Text = "Could not save. Your draft is still here. " + problem.Message; }
        }
    }
}
