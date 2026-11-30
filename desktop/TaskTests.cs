using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace StillCalendar
{
    internal static class TaskTests
    {
        private static DeadlineTask Make(DateTime due, bool completed = false) { return new DeadlineTask { Id = Guid.NewGuid().ToString("N"), Title = "Assignment", DueDate = Recurrence.Key(due), Completed = completed }; }
        public static void Run(Action<bool, string> check, string directory)
        {
            DateTime due = new DateTime(2026, 11, 27);
            DeadlineTask pending = Make(due), done = Make(due, true);
            check(pending.StateAt(due.AddDays(-1)) == "Upcoming", "A task before its due date is upcoming");
            check(pending.StateAt(due.AddHours(23).AddMinutes(59).AddSeconds(59)) == "Due today", "An unfinished task is not late during any part of its due date");
            check(pending.StateAt(due.AddDays(1)) == "Late", "An unfinished task becomes late at the next local midnight");
            check(!pending.ShouldDelete(due.AddYears(10)), "An unfinished task is retained even years after its deadline");
            check(!done.ShouldDelete(due.AddDays(-1)) && !done.ShouldDelete(due.AddHours(23).AddMinutes(59)), "Completing a task early keeps it until the whole due date has passed");
            check(done.ShouldDelete(due.AddDays(1)), "A completed task is eligible for deletion exactly after its due date");
            CalendarFile file = new CalendarFile { Tasks = new List<DeadlineTask> { pending.Copy(), done.Copy(), Make(due.AddDays(2), true) } };
            int removed = TaskLifecycle.RemoveExpiredCompleted(file, due.AddDays(1));
            check(removed == 1 && file.Tasks.Any(task => task.Id == pending.Id) && file.Tasks.Count == 2, "Cleanup removes only completed tasks whose due date has passed");
            check(TaskLifecycle.RemoveExpiredCompleted(file, due.AddDays(1)) == 0, "Repeating the same cleanup is idempotent");
            CalendarFile original = new CalendarFile { Tasks = new List<DeadlineTask> { pending.Copy() } };
            CalendarFile lateCompleted = TaskLifecycle.Change(original, pending.Id, done.Copy(), due.AddDays(1));
            check(lateCompleted.Tasks.Count == 0 && original.Tasks.Count == 1 && !original.Tasks[0].Completed, "Completing a late task deletes it while leaving the unsaved source model intact");
            CalendarFile earlyCompleted = TaskLifecycle.Change(original, pending.Id, done.Copy(), due);
            check(earlyCompleted.Tasks.Count == 1 && earlyCompleted.Tasks[0].Completed, "Completing a task on its due date retains its checked state");
            CalendarFile reopened = TaskLifecycle.Change(earlyCompleted, pending.Id, pending.Copy(), due);
            check(!reopened.Tasks[0].Completed, "A retained completed task can be marked unfinished again");
            DeadlineTask invalid = Make(due); invalid.Title = " "; bool rejected = false; try { invalid.Validate(); } catch (InvalidDataException) { rejected = true; } check(rejected, "Blank task names are rejected");
            invalid = Make(due); invalid.DueDate = "2026-02-30"; rejected = false; try { invalid.Validate(); } catch (InvalidDataException) { rejected = true; } check(rejected, "Invalid task due dates are rejected");
            CalendarFile legacy = CalendarStore.Deserialize(Encoding.UTF8.GetBytes("{\"format\":\"still-calendar\",\"version\":2,\"events\":[]}"));
            check(legacy.Tasks != null && legacy.Tasks.Count == 0, "Existing calendar files migrate to an empty task list without losing events");
            CalendarFile copied = original.Copy(); copied.Tasks[0].Title = "Other title"; check(original.Tasks[0].Title == "Assignment", "Task drafts are deep copied and do not mutate unsaved data");
            Block block = new Block { Id = "calendar-with-tasks", Title = "Lecture", Start = Block.Encode(due.AddHours(9), false), End = Block.Encode(due.AddHours(10), false), Color = "blue", Notes = "", RepeatWeekly = true };
            original.Events.Add(block); Block instance = Recurrence.Between(original.Events, due, due.AddDays(7)).Single(); Block replacement = instance.Copy(); replacement.Title = "Updated lecture";
            CalendarFile calendarEdit = Recurrence.Change(original, instance, replacement, false, true);
            check(calendarEdit.Tasks.Count == 1 && calendarEdit.Tasks[0].Id == pending.Id, "Editing a recurring calendar series preserves deadline tasks");

            string folder = Path.Combine(directory, "task-storage"); CalendarStore store = new CalendarStore(folder);
            try
            {
                CalendarFile stored = new CalendarFile { Events = new List<Block> { block.Copy() }, Tasks = new List<DeadlineTask> { Make(DateTime.Today.AddDays(-1), true), Make(DateTime.Today.AddDays(-1)), Make(DateTime.Today, true), Make(DateTime.Today.AddDays(2)) } };
                store.Save(stored); string revision = store.Revision();
                check(store.Load().Tasks.Count == 4 && store.Revision() == revision, "Loading storage alone never runs cleanup or writes updates while the app is closed");
                string export = Path.Combine(folder, "tasks-backup.json"); File.WriteAllBytes(export, CalendarStore.Serialize(stored)); CalendarFile imported = CalendarStore.Import(export);
                check(imported.Tasks.Count == 4 && imported.Tasks[0].Id != stored.Tasks[0].Id && imported.Tasks[0].Completed && imported.Tasks[0].DueDate == stored.Tasks[0].DueDate, "Backups preserve task deadlines and completion and restore independent identifiers");
                MainWindow preview = new MainWindow(store, null, true, false);
                try { check(preview.LoadedTaskCount == 4 && preview.ProcessTaskDeadlines(DateTime.Today.AddYears(1)) == 0 && store.Revision() == revision, "Read-only previews do not run task cleanup or change saved data"); }
                finally { preview.Close(); }
                MainWindow window = new MainWindow(store, null);
                try
                {
                    check(window.LoadedTaskCount == 3 && store.Load().Tasks.Count == 3 && window.LoadedBlockCount == 1, "Opening the real app removes expired completed tasks, keeps late unfinished tasks, and preserves calendar events");
                    window.SetView("Tasks");
                    DeadlineTask lateTask = store.Load().Tasks.Single(task => !task.Completed && task.DueDay < DateTime.Today);
                    window.SetTaskCompleted(lateTask.Id, true, DateTime.Now);
                    check(window.LoadedTaskCount == 2 && !store.Load().Tasks.Any(task => task.Id == lateTask.Id), "The task checkbox persists completion and immediately removes an already-late task");
                    DeadlineTask future = store.Load().Tasks.Single(task => !task.Completed);
                    window.SetTaskCompleted(future.Id, true, DateTime.Now);
                    check(store.Load().Tasks.Single(task => task.Id == future.Id).Completed && window.LoadedTaskCount == 2, "Completing a future task saves it without deleting it early");
                    check(window.ProcessTaskDeadlines(DateTime.Today.AddDays(1)) == 1 && window.LoadedTaskCount == 1 && store.Load().Tasks.Single().Id == future.Id, "An open window crossing midnight cleans up completed due-today tasks");
                    window.Close(); string closedRevision = store.Revision();
                    check(window.ProcessTaskDeadlines(DateTime.Today.AddYears(1)) == 0 && store.Revision() == closedRevision, "A closed window cannot run queued cleanup or update the saved file");
                }
                finally { window.Close(); }
                check(store.Load().Version == 3 && store.Load().Events.Count == 1, "Task saves use the upgraded file format and retain the class schedule");
            }
            finally { if (Directory.Exists(folder)) { foreach (string path in Directory.GetFiles(folder)) File.Delete(path); Directory.Delete(folder); } }
        }
    }
}
