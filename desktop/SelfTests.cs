using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace StillCalendar
{
    public static class SelfTests
    {
        private static int passed;
        private static void Check(bool result, string label) { if (!result) throw new Exception("FAILED: " + label); passed++; Console.WriteLine("PASS " + label); }
        private static Block Make(DateTime start, DateTime end, bool allDay = false) { return new Block { Id = Guid.NewGuid().ToString("N"), Title = "Focus", Start = Block.Encode(start, allDay), End = Block.Encode(end, allDay), AllDay = allDay, Color = "sage", Notes = "Private test note" }; }
        private static bool Invalid(Block block) { try { block.Validate(); return false; } catch (InvalidDataException) { return true; } }
        public static int Run(string directory)
        {
            string testDirectory = Path.Combine(Path.GetFullPath(directory), "native-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(testDirectory);
            try
            {
                DateTime day = new DateTime(2026, 10, 22, 0, 0, 0, DateTimeKind.Local);
                Check(CalendarMath.WeekStart(new DateTime(2026, 10, 25)) == new DateTime(2026, 10, 19), "Sunday belongs to the preceding Monday-start week");
                Check(CalendarMath.WeekStart(new DateTime(2027, 1, 1)) == new DateTime(2026, 12, 28), "Week navigation crosses year boundaries");
                Check(new DateTime(2026, 1, 31).AddMonths(1) == new DateTime(2026, 2, 28), "Month navigation clamps to the last valid day");
                Block timed = Make(day.AddHours(9), day.AddHours(10)); timed.Validate();
                Check(timed.StateAt(day.AddHours(8)) == "Coming up", "Future periods are upcoming");
                Check(timed.StateAt(day.AddHours(9)) == "Happening now", "A period becomes active exactly at its start");
                Check(timed.StateAt(day.AddHours(10)) == "Resolved", "A period resolves exactly at its end");
                Check(timed.StateAt(day.AddYears(1)) == "Resolved", "Expired periods remain resolved when reopening later");
                Block clockChange = timed.Copy(); clockChange.Start = "2026-11-01T01:30:00-07:00"; clockChange.End = "2026-11-01T01:15:00-08:00"; clockChange.Validate();
                Check(clockChange.StateAt(new DateTime(2026, 11, 1, 8, 45, 0, DateTimeKind.Utc).ToLocalTime()) == "Happening now" && clockChange.StateAt(new DateTime(2026, 11, 1, 9, 15, 0, DateTimeKind.Utc).ToLocalTime()) == "Resolved", "Resolution compares absolute times across a repeated daylight-saving hour");
                Block allDay = Make(day, day.AddDays(2), true); allDay.Validate();
                Check(allDay.OnDay(day) && allDay.OnDay(day.AddDays(1)) && !allDay.OnDay(day.AddDays(2)), "All-day periods have an exclusive storage end date");
                Check(allDay.StateAt(day.AddDays(2)) == "Resolved", "All-day periods resolve at local midnight");
                List<Placement> overlap = CalendarMath.Layout(new[] { Make(day.AddHours(9), day.AddHours(11)), Make(day.AddHours(10), day.AddHours(12)), Make(day.AddHours(12), day.AddHours(13)) }, day);
                Check(overlap[0].Columns == 2 && overlap[1].Column == 1 && overlap[2].Columns == 1, "Overlaps share lanes; adjacent blocks use full width");
                Block overnight = Make(day.AddHours(23), day.AddDays(1).AddHours(2));
                Check(CalendarMath.Layout(new[] { overnight }, day)[0].End == 1440 && CalendarMath.Layout(new[] { overnight }, day.AddDays(1))[0].End == 120, "Overnight periods clip to each calendar day");
                Block resize = Make(day.AddHours(8).AddMinutes(20), day.AddHours(9).AddMinutes(25));
                Check(BlockResize.DragEndpoint(resize, day, true, -13) == resize.LocalStart.AddMinutes(-15) &&
                      BlockResize.DragEndpoint(resize, day, false, 7) == resize.LocalEnd.AddMinutes(5),
                      "Both resize handles snap changes to five-minute steps");
                Check(BlockResize.DragEndpoint(resize, day, false, -600) == resize.LocalStart.AddMinutes(5) &&
                      BlockResize.DragEndpoint(resize, day, true, 600) == resize.LocalEnd.AddMinutes(-5),
                      "Dragging an edge cannot collapse or reverse a block");
                Check(BlockResize.DragEndpoint(overnight, day, false, 20) == null &&
                      BlockResize.DragEndpoint(overnight, day.AddDays(1), false, 20) == overnight.LocalEnd.AddMinutes(20),
                      "Only the column showing an overnight block's actual edge can resize it");
                Block bad = timed.Copy(); bad.Title = " "; Check(Invalid(bad), "Blank names are rejected"); bad = timed.Copy(); bad.End = bad.Start; Check(Invalid(bad), "Zero-duration periods are rejected"); bad = timed.Copy(); bad.Color = "invalid"; Check(Invalid(bad), "Unsupported colors are rejected");
                Check(EditorWindow.ParseTime("17:30").TotalMinutes == 1050 && EditorWindow.ParseTime("9:15 AM").TotalMinutes == 555, "The native editor accepts 24-hour and AM/PM times");
                bool invalidTime = false; try { EditorWindow.ParseTime("25:60"); } catch (FormatException) { invalidTime = true; } Check(invalidTime, "Invalid clock times are rejected");
                CalendarFile file = new CalendarFile { Events = new List<Block> { timed, allDay } }; CalendarStore store = new CalendarStore(testDirectory); store.Save(file);
                Check(File.Exists(store.FilePath) && !Encoding.UTF8.GetString(File.ReadAllBytes(store.FilePath)).Contains("Private test note"), "Data is encrypted on disk with Windows DPAPI");
                CalendarFile loaded = new CalendarStore(testDirectory).Load(); Check(loaded.Events.Count == 2 && loaded.Events[0].Title == "Focus", "A fresh store reopens encrypted saved data");
                string export = Path.Combine(testDirectory, "backup.json"); File.WriteAllBytes(export, CalendarStore.Serialize(file)); CalendarFile imported = CalendarStore.Import(export); Check(imported.Events.Count == 2 && imported.Events[0].Id != timed.Id, "Backups round-trip and receive independent identifiers");
                file.Events[0].Title = "Updated"; store.Save(file); Check(File.Exists(store.BackupPath), "Atomic saves retain the previous encrypted version");
                File.WriteAllText(store.FilePath, "damaged"); CalendarStore recovery = new CalendarStore(testDirectory); CalendarFile recovered = recovery.Load(); Check(recovery.Recovered && recovered.Events[0].Title == "Focus", "A damaged data file recovers the last good save");
                recovery.Save(recovered); Check(new CalendarStore(testDirectory).Load().Events.Count == 2, "Saving after recovery produces a readable encrypted calendar");
                bool badBackup = false; try { CalendarStore.Deserialize(Encoding.UTF8.GetBytes("{\"format\":\"unknown\",\"version\":1,\"events\":[]}")); } catch (InvalidDataException) { badBackup = true; } Check(badBackup, "Invalid backups cannot replace the calendar");
                Check(new CalendarStore(testDirectory).Load().Events.Count == 2, "Rejected backups leave saved data intact");
                CalendarFile editing = store.Load(); editing.Events[0].Title = "Edited task"; store.Save(editing); Check(store.Load().Events[0].Title == "Edited task", "Edited task names persist after reopening");
                editing.Events.RemoveAt(0); store.Save(editing); Check(store.Load().Events.Count == 1, "Deleted blocks stay deleted after reopening");
                RecurrenceTests.Run(Check, testDirectory);
                PersistenceTests.Run(Check, testDirectory);
                TaskTests.Run(Check, testDirectory);
                Console.WriteLine("All " + passed + " native application checks passed."); return 0;
            }
            finally
            {
                // This exact randomly named directory is created by this test; no recursive deletion.
                foreach (string path in Directory.GetFiles(testDirectory)) File.Delete(path);
                Directory.Delete(testDirectory);
            }
        }
    }
}
