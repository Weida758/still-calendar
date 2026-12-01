using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace StillCalendar
{
    internal static class PersistenceTests
    {
        public static void Run(Action<bool, string> check, string directory)
        {
            string folder = Path.Combine(directory, "window-persistence");
            CalendarStore store = new CalendarStore(folder); DateTime day = new DateTime(2026, 10, 22);
            CalendarFile saved = new CalendarFile { Events = new List<Block> { new Block { Id = "saved-class", Title = "Saved class", Start = Block.Encode(day.AddHours(8), false), End = Block.Encode(day.AddHours(9), false), Color = "blue", Notes = "", RepeatWeekly = true } } };
            store.Save(saved);
            MainWindow window = new MainWindow(store, new CalendarFile());
            try
            {
                window.SetDate(day);
                check(window.LoadedBlockCount == 1 && window.VisibleOccurrenceCount == 1, "A normal calendar window loads the saved file rather than a stale empty model");
                Block another = saved.Events[0].Copy(); another.Id = "second-class"; another.Title = "Second saved class"; saved.Events.Add(another); store.Save(saved);
                check(window.RefreshSavedData() && window.LoadedBlockCount == 2 && window.VisibleOccurrenceCount == 2, "An open window reloads changes made to its saved calendar");
                check(!window.RefreshSavedData(), "Unchanged saved data does not rebuild the window");
                foreach (string view in new[] { "Month", "Week", "Day", "Planner" }) { window.SetView(view); check(window.VisibleOccurrenceCount >= 2, "Saved classes appear in the native " + view + " view"); }
                TextBlock saveStatus = (TextBlock)LogicalTreeHelper.FindLogicalNode(window, "SaveStatus");
                DateTime endDate = day.AddDays(14);
                window.SaveRepeatEnd(saved.Events[0].Id, endDate);
                check(new CalendarStore(folder).Load().Events[0].RepeatEndDate == endDate &&
                      saveStatus.Text.Contains(endDate.ToString("MMM d, yyyy")),
                      "Saving a repeat end date persists the date and shows it in the confirmation");
                window.SaveRepeatEnd(saved.Events[0].Id, null);
                check(!store.Load().Events[0].RepeatEndDate.HasValue && saveStatus.Text == "Repeat end date cleared",
                      "Clearing the repeat end date persists the change and confirms it");
                File.Delete(store.FilePath); check(!window.RefreshSavedData() && window.LoadedBlockCount == 2, "A missing file does not silently replace a populated window with an empty calendar");
                store.Save(saved);
            }
            finally { window.Close(); foreach (string path in Directory.GetFiles(folder)) File.Delete(path); Directory.Delete(folder); }
            string deniedFolder = Path.Combine(directory, "unreadable-file"); Directory.CreateDirectory(Path.Combine(deniedFolder, "calendar.dat"));
            try
            {
                bool rejected = false;
                try { new CalendarStore(deniedFolder).Load(); } catch (InvalidDataException) { rejected = true; }
                check(rejected, "An unreadable data path reports an error instead of pretending the saved calendar is empty");
            }
            finally { Directory.Delete(Path.Combine(deniedFolder, "calendar.dat")); Directory.Delete(deniedFolder); }
            check(CalendarStore.DefaultDirectory(Path.Combine(directory, "app")) == Path.Combine(directory, "app", "data"), "The default calendar path consistently uses the application's data folder");

            EditorWindow editor = new EditorWindow(null, null, day, day.AddDays(1), true);
            try
            {
                ScrollViewer form = (ScrollViewer)editor.Content;
                DatePicker end = ((StackPanel)form.Content).Children.OfType<Grid>()
                    .SelectMany(grid => grid.Children.OfType<StackPanel>())
                    .SelectMany(column => column.Children.OfType<DatePicker>())
                    .Single(picker => AutomationProperties.GetName(picker) == "End date");
                check(end.SelectedDate == day, "A new all-day block defaults to the selected day only");
            }
            finally { editor.Close(); }
        }
    }
}
