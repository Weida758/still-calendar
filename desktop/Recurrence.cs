using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace StillCalendar
{
    public static class Recurrence
    {
        public static string Key(DateTime date) { return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
        private static DateTime ParseKey(string value)
        {
            DateTime date;
            if (!DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date) || date.Year < 1900 || date.Year > 9998) throw new InvalidDataException("Choose a valid repeat end date between 1900 and 9998.");
            return date;
        }
        private static bool IsAnchor(Block series, string key)
        {
            DateTime day = ParseKey(key); return day >= series.LocalStart.Date && (day - series.LocalStart.Date).Days % 7 == 0;
        }
        public static void Validate(Block block, bool isOverride)
        {
            if (isOverride && (block.RepeatWeekly || !String.IsNullOrEmpty(block.RepeatUntil) || (block.ExcludedDates != null && block.ExcludedDates.Count > 0) || (block.Overrides != null && block.Overrides.Count > 0))) throw new InvalidDataException("An edited occurrence cannot contain another repeating series.");
            if (!isOverride && !String.IsNullOrEmpty(block.OccurrenceDate)) throw new InvalidDataException("An occurrence must belong to a weekly series.");
            if (!block.RepeatWeekly)
            {
                if (!String.IsNullOrEmpty(block.RepeatUntil) || (block.ExcludedDates != null && block.ExcludedDates.Count > 0) || (block.Overrides != null && block.Overrides.Count > 0)) throw new InvalidDataException("Only weekly blocks can contain recurrence settings.");
                return;
            }
            if (!String.IsNullOrEmpty(block.RepeatUntil) && ParseKey(block.RepeatUntil) < block.LocalStart.Date) throw new InvalidDataException("Repeat until must be on or after the first occurrence.");
            if ((block.ExcludedDates == null ? 0 : block.ExcludedDates.Count) > 10000 || (block.Overrides == null ? 0 : block.Overrides.Count) > 10000) throw new InvalidDataException("This series has too many exceptions.");
            HashSet<string> anchors = new HashSet<string>();
            foreach (string date in block.ExcludedDates ?? new List<string>()) if (!IsAnchor(block, date) || !anchors.Add(date)) throw new InvalidDataException("This weekly series contains an invalid or duplicate skipped date.");
            foreach (Block exception in block.Overrides ?? new List<Block>())
            {
                if (exception == null || !IsAnchor(block, exception.OccurrenceDate) || !anchors.Add(exception.OccurrenceDate)) throw new InvalidDataException("This weekly series contains an invalid or duplicate edited occurrence.");
                exception.Validate(true);
            }
        }

        // Expand only the visible range. A never-ending weekly series is stored as one block.
        public static List<Block> Between(IEnumerable<Block> stored, DateTime from, DateTime until)
        {
            List<Block> result = new List<Block>();
            foreach (Block series in stored)
            {
                if (!series.RepeatWeekly) { if (series.LocalStart < until && series.LocalEnd > from) result.Add(series); continue; }
                DateTime first = series.LocalStart, last = series.LocalEnd;
                DateTime endDate = String.IsNullOrEmpty(series.RepeatUntil) ? new DateTime(9998, 12, 31) : ParseKey(series.RepeatUntil);
                HashSet<string> skip = new HashSet<string>(series.ExcludedDates ?? new List<string>());
                foreach (Block exception in series.Overrides ?? new List<Block>())
                {
                    skip.Add(exception.OccurrenceDate);
                    if (ParseKey(exception.OccurrenceDate) <= endDate && exception.LocalStart.Date <= endDate && exception.LocalStart < until && exception.LocalEnd > from)
                    {
                        Block instance = exception.Copy(); instance.SourceSeriesId = series.Id; instance.RepeatWeekly = true; instance.RepeatUntil = series.RepeatUntil; result.Add(instance);
                    }
                }
                double lookback = Math.Max(1, Math.Ceiling((last - first).TotalDays));
                int index = (int)Math.Max(0, Math.Floor(((from.Date - first.Date).TotalDays - lookback) / 7));
                while (true)
                {
                    DateTime start, end;
                    try { start = first.AddDays(index * 7d); end = last.AddDays(index * 7d); } catch (ArgumentOutOfRangeException) { break; }
                    if (start >= until || start.Date > endDate || start.Year > 9998 || end.Year > 9998) break;
                    string key = Key(start);
                    if (end > from && !skip.Contains(key))
                    {
                        Block instance = new Block { Id = series.Id + "@" + key, Title = series.Title, Notes = series.Notes, Color = series.Color, AllDay = series.AllDay, Start = series.Start, End = series.End, RepeatWeekly = true, RepeatUntil = series.RepeatUntil, SourceSeriesId = series.Id, OccurrenceDate = key };
                        if (series.AllDay) { instance.Start = Block.Encode(start, true); instance.End = Block.Encode(end, true); }
                        else if (index != 0)
                        {
                            DateTime startUtc = WeeklyUtc(start, TimeZoneInfo.Local), endUtc = WeeklyUtc(end, TimeZoneInfo.Local);
                            if (endUtc <= startUtc) endUtc = startUtc.Add(last > first ? last - first : DateTimeOffset.Parse(series.End).UtcDateTime - DateTimeOffset.Parse(series.Start).UtcDateTime);
                            instance.Start = startUtc.ToString("o", CultureInfo.InvariantCulture); instance.End = endUtc.ToString("o", CultureInfo.InvariantCulture);
                        }
                        result.Add(instance);
                    }
                    index++;
                }
            }
            return result.OrderBy(b => b.LocalStart).ToList();
        }

        // Keep the local clock time across DST. If a clock jump removes that time,
        // move just that occurrence forward by the gap; later weeks keep the original time.
        internal static DateTime WeeklyUtc(DateTime wallTime, TimeZoneInfo zone)
        {
            DateTime local = DateTime.SpecifyKind(wallTime, DateTimeKind.Unspecified);
            if (zone.IsInvalidTime(local))
            {
                DateTime before = local, after = local;
                do { before = before.AddMinutes(-1); } while (zone.IsInvalidTime(before));
                do { after = after.AddMinutes(1); } while (zone.IsInvalidTime(after));
                local = local.Add(zone.GetUtcOffset(after) - zone.GetUtcOffset(before));
            }
            return TimeZoneInfo.ConvertTimeToUtc(local, zone);
        }

        public static CalendarFile SetRepeatEnd(CalendarFile current, string seriesId, DateTime? lastDate)
        {
            CalendarFile next = current.Copy();
            FindSeries(next, seriesId).RepeatUntil = lastDate.HasValue ? Key(lastDate.Value) : null;
            next.Validate();
            return next;
        }

        public static CalendarFile Resize(CalendarFile current, Block occurrence, bool startEdge, DateTime target, bool entireSeries)
        {
            if (!entireSeries)
            {
                Block replacement = occurrence.Copy();
                BlockResize.SetEndpoint(replacement, startEdge, target);
                return Change(current, occurrence, replacement, false, false);
            }

            CalendarFile next = current.Copy();
            Block series = FindSeries(next, occurrence.SourceSeriesId);
            DateTime originalEdge = startEdge ? occurrence.LocalStart : occurrence.LocalEnd;
            DateTime seriesEdge = startEdge ? series.LocalStart : series.LocalEnd;
            DateTime seriesTarget = seriesEdge.Date.AddDays((target.Date - originalEdge.Date).Days).Add(target.TimeOfDay);
            BlockResize.SetEndpoint(series, startEdge, seriesTarget);
            next.Validate();
            return next;
        }

        private static Block FindSeries(CalendarFile calendar, string id)
        {
            Block series = calendar.Events.SingleOrDefault(block => block.Id == id && block.RepeatWeekly);
            if (series == null) throw new InvalidDataException("This series no longer exists. Reopen the block and try again.");
            return series;
        }

        public static CalendarFile Change(CalendarFile current, Block original, Block replacement, bool deleting, bool entireSeries)
        {
            CalendarFile next = current.Copy();
            if (original == null || String.IsNullOrEmpty(original.SourceSeriesId))
            {
                if (original != null) next.Events.RemoveAll(b => b.Id == original.Id);
                if (!deleting) next.Events.Add(replacement.Copy());
            }
            else
            {
                Block series = FindSeries(next, original.SourceSeriesId);
                if (entireSeries)
                {
                    if (deleting) next.Events.Remove(series);
                    else if (!replacement.RepeatWeekly)
                    {
                        next.Events.Remove(series); Block single = Standalone(replacement); single.Id = series.Id; next.Events.Add(single);
                    }
                    else
                    {
                        int shift = (replacement.LocalStart.Date - original.LocalStart.Date).Days;
                        DateTime first = series.LocalStart.Date.AddDays(shift).Add(replacement.LocalStart.TimeOfDay);
                        DateTime last = first.Date.AddDays((replacement.LocalEnd.Date - replacement.LocalStart.Date).Days).Add(replacement.LocalEnd.TimeOfDay);
                        series.Start = Block.Encode(first, replacement.AllDay); series.End = Block.Encode(last, replacement.AllDay); series.AllDay = replacement.AllDay; series.Title = replacement.Title; series.Notes = replacement.Notes; series.Color = replacement.Color; series.RepeatUntil = replacement.RepeatUntil;
                        if (series.ExcludedDates != null) series.ExcludedDates = series.ExcludedDates.Select(key => Key(ParseKey(key).AddDays(shift))).ToList();
                        if (series.Overrides != null) foreach (Block exception in series.Overrides) exception.OccurrenceDate = Key(ParseKey(exception.OccurrenceDate).AddDays(shift));
                    }
                }
                else
                {
                    string key = original.OccurrenceDate;
                    if (series.ExcludedDates == null) series.ExcludedDates = new List<string>();
                    if (series.Overrides == null) series.Overrides = new List<Block>();
                    series.ExcludedDates.Remove(key); series.Overrides.RemoveAll(b => b.OccurrenceDate == key);
                    if (deleting) series.ExcludedDates.Add(key);
                    else { Block exception = Standalone(replacement); exception.OccurrenceDate = key; exception.Id = Guid.NewGuid().ToString("N"); series.Overrides.Add(exception); }
                }
            }
            next.Validate(); return next;
        }
        private static Block Standalone(Block source)
        {
            Block result = source.Copy(); result.RepeatWeekly = false; result.RepeatUntil = null; result.ExcludedDates = null; result.Overrides = null; result.SourceSeriesId = null; result.OccurrenceDate = null; return result;
        }
    }
}
