using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace StillCalendar
{
    internal static class RecurrenceTests
    {
        private static Block Weekly(DateTime day, bool allDay = false)
        {
            return new Block { Id = Guid.NewGuid().ToString("N"), Title = "Weekly study", Start = Block.Encode(allDay ? day.Date : day.Date.AddHours(9), allDay), End = Block.Encode(allDay ? day.Date.AddDays(2) : day.Date.AddHours(11), allDay), AllDay = allDay, Color = "sage", Notes = "", RepeatWeekly = true };
        }
        private static bool Invalid(Block block) { try { block.Validate(); return false; } catch (InvalidDataException) { return true; } }
        public static void Run(Action<bool, string> check, string directory)
        {
            DateTime day = new DateTime(2026, 10, 19, 0, 0, 0, DateTimeKind.Local);
            Block series = Weekly(day); series.Validate(); CalendarFile file = new CalendarFile { Events = new List<Block> { series } };
            List<Block> month = Recurrence.Between(file.Events, day, day.AddDays(28));
            check(month.Count == 4 && month.Select(b => b.LocalStart.Date).SequenceEqual(Enumerable.Range(0, 4).Select(i => day.AddDays(i * 7))), "Weekly series appears once each week without pre-generating stored copies");
            check(file.Events.Count == 1 && month.All(b => b.SourceSeriesId == series.Id), "Visible occurrences retain their parent series identity");
            check(Recurrence.Between(file.Events, day.AddYears(-1), day).Count == 0, "Repeats never appear before the first occurrence");
            DateTime distant = day.AddYears(40); check(Recurrence.Between(file.Events, distant, distant.AddDays(7)).Count == 1, "Never-ending repeats support distant navigation");
            series.RepeatUntil = Recurrence.Key(day.AddDays(14)); check(Recurrence.Between(file.Events, day, day.AddDays(35)).Count == 3, "Repeat-until includes the final occurrence's date"); series.RepeatUntil = null;
            check(month[0].StateAt(day.AddDays(8)) == "Resolved" && month[2].StateAt(day.AddDays(8)) == "Coming up", "Each weekly occurrence resolves independently");
            Block allDay = Weekly(day, true); List<Block> allDays = Recurrence.Between(new[] { allDay }, day.AddDays(7), day.AddDays(14));
            check(allDays.Count == 1 && allDays[0].AllDay && allDays[0].OnDay(day.AddDays(8)) && !allDays[0].OnDay(day.AddDays(9)), "Weekly all-day periods preserve their full date span");
            Block overnight = Weekly(day.AddDays(-1)); overnight.Start = Block.Encode(day.AddDays(-1).AddHours(23), false); overnight.End = Block.Encode(day.AddHours(2), false);
            List<Block> midnight = Recurrence.Between(new[] { overnight }, day.AddDays(7), day.AddDays(8)); check(midnight.Count == 1 && midnight[0].LocalStart.Date == day.AddDays(6), "An overnight repeat from the previous week remains visible after midnight");
            check(Recurrence.Between(file.Events, day.AddDays(7), day.AddDays(14))[0].LocalStart.Hour == 9 && Recurrence.Between(file.Events, day.AddDays(14), day.AddDays(21))[0].LocalStart.Hour == 9, "Weekly repeats keep their local clock time across a DST boundary");
            TimeZoneInfo pacific = TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time");
            check(Recurrence.WeeklyUtc(new DateTime(2026, 3, 8, 2, 30, 0), pacific) == new DateTime(2026, 3, 8, 10, 30, 0, DateTimeKind.Utc), "A nonexistent spring clock time shifts forward by the DST gap");
            check(Recurrence.WeeklyUtc(new DateTime(2026, 10, 26, 9, 0, 0), pacific).Hour == 16 && Recurrence.WeeklyUtc(new DateTime(2026, 11, 2, 9, 0, 0), pacific).Hour == 17, "Weekly wall times use the correct UTC offset before and after DST");
            Block invalid = series.Copy(); invalid.RepeatUntil = Recurrence.Key(day.AddDays(-1)); check(Invalid(invalid), "A repeat end before the first occurrence is rejected");
            invalid = series.Copy(); invalid.ExcludedDates = new List<string> { Recurrence.Key(day.AddDays(1)) }; check(Invalid(invalid), "Skipped dates must correspond to actual weekly occurrences");

            CalendarFile skipped = Recurrence.Change(file, month[1], null, true, false);
            List<Block> afterSkip = Recurrence.Between(skipped.Events, day, day.AddDays(28));
            check(afterSkip.Count == 3 && !afterSkip.Any(b => b.LocalStart.Date == day.AddDays(7)) && afterSkip.Any(b => b.LocalStart.Date == day.AddDays(14)), "Deleting one occurrence preserves the following weeks");
            check(series.ExcludedDates == null && Recurrence.Between(file.Events, day, day.AddDays(28)).Count == 4, "Changes are isolated from the live calendar until successfully saved");

            Block replacement = month[1].Copy(); replacement.Title = "One special session"; replacement.Start = Block.Encode(day.AddDays(17).AddHours(14), false); replacement.End = Block.Encode(day.AddDays(17).AddHours(15), false);
            CalendarFile edited = Recurrence.Change(file, month[1], replacement, false, false);
            List<Block> editedRange = Recurrence.Between(edited.Events, day, day.AddDays(28));
            check(editedRange.Count == 4 && editedRange.Single(b => b.Title == "One special session").LocalStart == day.AddDays(17).AddHours(14), "Editing a single occurrence can move it into a different week");
            check(!Recurrence.Between(edited.Events, day.AddDays(7), day.AddDays(14)).Any(), "A moved occurrence is removed from its original calendar day");
            check(Recurrence.Between(edited.Events, day.AddDays(17), day.AddDays(18)).Count == 1 && edited.Events[0].Title == "Weekly study", "Moved occurrences are found by their new date and leave the series unchanged");
            Block editedInstance = editedRange.Single(b => b.Title == "One special session"); replacement = editedInstance.Copy(); replacement.Title = "Edited again";
            CalendarFile editedAgain = Recurrence.Change(edited, editedInstance, replacement, false, false);
            check(editedAgain.Events[0].Overrides.Count == 1 && Recurrence.Between(editedAgain.Events, day, day.AddDays(28)).Count == 4, "Editing an exception again replaces it without duplicating it");
            CalendarFile removedException = Recurrence.Change(editedAgain, Recurrence.Between(editedAgain.Events, day, day.AddDays(28)).Single(b => b.Title == "Edited again"), null, true, false);
            check(removedException.Events[0].Overrides.Count == 0 && Recurrence.Between(removedException.Events, day, day.AddDays(28)).Count == 3, "Deleting an edited occurrence does not resurrect the original repeat");

            replacement = month[1].Copy(); replacement.Title = "Whole series updated"; replacement.Start = Block.Encode(day.AddDays(8).AddHours(10), false); replacement.End = Block.Encode(day.AddDays(8).AddHours(12), false); replacement.RepeatUntil = Recurrence.Key(day.AddDays(22));
            CalendarFile changedSeries = Recurrence.Change(file, month[1], replacement, false, true);
            List<Block> shifted = Recurrence.Between(changedSeries.Events, day, day.AddDays(35));
            check(shifted.Count == 4 && shifted.All(b => b.Title == "Whole series updated" && b.LocalStart.DayOfWeek == DayOfWeek.Tuesday && b.LocalStart.Hour == 10), "Editing the whole series shifts weekday and time across all weeks");
            replacement = month[2].Copy(); replacement.RepeatUntil = Recurrence.Key(day.AddDays(7));
            CalendarFile ended = Recurrence.Change(file, month[2], replacement, false, true);
            check(Recurrence.Between(ended.Events, day, day.AddDays(35)).Count == 2, "Ending repeats before the selected occurrence preserves earlier history");
            CalendarFile dated = Recurrence.SetRepeatEnd(edited, series.Id, day.AddDays(14));
            List<Block> datedBlocks = Recurrence.Between(dated.Events, day, day.AddDays(35));
            check(datedBlocks.Select(b => b.LocalStart.Date).SequenceEqual(new[] { day, day.AddDays(14) }),
                "Setting a repeat end date removes later occurrences, including blocks moved after the cutoff");
            CalendarFile reopened = Recurrence.SetRepeatEnd(dated, series.Id, null);
            check(Recurrence.Between(reopened.Events, day, day.AddDays(28)).Count == 4,
                "Clearing the end date restores future repeats and individually edited occurrences");
            bool rejectedDeadline = false;
            try { Recurrence.SetRepeatEnd(file, series.Id, day.AddDays(-1)); }
            catch (InvalidDataException) { rejectedDeadline = true; }
            check(rejectedDeadline && file.Events[0].RepeatUntil == null, "Rejecting an end date before the series start preserves the original calendar");

            DateTime later = month[1].LocalStart.AddMinutes(25);
            CalendarFile resizedOccurrence = Recurrence.Resize(file, month[1], true, later, false);
            List<Block> resizedOccurrences = Recurrence.Between(resizedOccurrence.Events, day, day.AddDays(21));
            check(resizedOccurrences[1].LocalStart == later && resizedOccurrences[1].End == month[1].End && resizedOccurrences[2].Start == month[2].Start,
                "Resizing one occurrence changes only the requested edge of that occurrence");
            Block anchor = datedBlocks[1];
            CalendarFile resizedSeries = Recurrence.Resize(dated, anchor, false, anchor.LocalEnd.AddMinutes(20), true);
            Block storedSeries = resizedSeries.Events.Single();
            check(storedSeries.Start == series.Start && storedSeries.LocalEnd == series.LocalEnd.AddMinutes(20) &&
                  storedSeries.RepeatUntil == Recurrence.Key(day.AddDays(14)) && storedSeries.Overrides.Single().Start == editedInstance.Start,
                "Resizing the series keeps its cutoff, the opposite edge, and individual edits");
            CalendarFile removedSeries = Recurrence.Change(edited, editedInstance, null, true, true); check(removedSeries.Events.Count == 0, "Deleting an entire series also removes its individual exceptions");
            replacement = month[1].Copy(); replacement.RepeatWeekly = false;
            CalendarFile single = Recurrence.Change(edited, editedInstance, replacement, false, true);
            check(single.Events.Count == 1 && !single.Events[0].RepeatWeekly && single.Events[0].Overrides == null && single.Events[0].OccurrenceDate == null, "Explicitly replacing a series with a single block clears recurrence metadata");

            CalendarFile persisted = skipped; Block occurrence = Recurrence.Between(persisted.Events, day.AddDays(14), day.AddDays(21)).Single(); replacement = occurrence.Copy(); replacement.Title = "Saved exception";
            persisted = Recurrence.Change(persisted, occurrence, replacement, false, false);
            string folder = Path.Combine(directory, "recurrence"); CalendarStore store = new CalendarStore(folder); store.Save(persisted);
            CalendarFile loaded = new CalendarStore(folder).Load(); List<Block> restored = Recurrence.Between(loaded.Events, day, day.AddDays(28));
            check(loaded.Version == 3 && restored.Count == 3 && restored.Count(b => b.Title == "Saved exception") == 1, "Encrypted storage preserves weekly rules, skipped dates, and edited occurrences");
            string export = Path.Combine(folder, "backup.json"); File.WriteAllBytes(export, CalendarStore.Serialize(loaded)); CalendarFile imported = CalendarStore.Import(export);
            check(imported.Events[0].Id != loaded.Events[0].Id && Recurrence.Between(imported.Events, day, day.AddDays(28)).All(b => b.SourceSeriesId == imported.Events[0].Id), "Backup restore remaps series identity without losing exceptions");
            CalendarFile old = CalendarStore.Deserialize(Encoding.UTF8.GetBytes("{\"format\":\"still-calendar\",\"version\":1,\"events\":[]}")); check(old.Events.Count == 0 && old.Version == 1, "Existing version-one calendar files remain readable");
            Block ordinary = Weekly(day); ordinary.RepeatWeekly = false; CalendarFile legacy = new CalendarFile { Version = 1, Events = new List<Block> { ordinary } };
            old = CalendarStore.Deserialize(CalendarStore.Serialize(legacy)); check(old.Events.Single().Title == ordinary.Title && !old.Events[0].RepeatWeekly && old.Events[0].LocalStart == ordinary.LocalStart, "Existing saved events remain one-time blocks with their original details");
            foreach (string path in Directory.GetFiles(folder)) File.Delete(path); Directory.Delete(folder);
        }
    }
}
