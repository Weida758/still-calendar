using System;
using System.Globalization;
using System.IO;

namespace StillCalendar
{
    internal static class BlockResize
    {
        private const int StepMinutes = 5;

        public static DateTime? DragEndpoint(Block block, DateTime day, bool startEdge, double minutes)
        {
            DateTime start = block.LocalStart, end = block.LocalEnd;
            DateTime edge = startEdge ? start : end;
            if (block.AllDay || end <= start || edge < day.Date || edge > day.Date.AddDays(1)) return null;

            double delta = Math.Round(minutes / StepMinutes, MidpointRounding.AwayFromZero) * StepMinutes;
            TimeSpan minimum = TimeSpan.FromMinutes(Math.Min(StepMinutes, (end - start).TotalMinutes));
            DateTime earliest = startEdge || start < day.Date ? day.Date : start + minimum;
            DateTime latest = !startEdge || end > day.Date.AddDays(1) ? day.Date.AddDays(1) : end - minimum;
            DateTime target = edge.AddMinutes(delta);
            if (target < earliest) target = earliest;
            if (target > latest) target = latest;
            if (target == edge) return edge;
            if (TimeZoneInfo.Local.IsInvalidTime(DateTime.SpecifyKind(target, DateTimeKind.Unspecified))) return null;

            DateTimeOffset instant = DateTimeOffset.Parse(Block.Encode(target, false), CultureInfo.InvariantCulture);
            DateTimeOffset other = DateTimeOffset.Parse(startEdge ? block.End : block.Start, CultureInfo.InvariantCulture);
            return (startEdge ? instant < other : instant > other) ? target : (DateTime?)null;
        }

        public static void SetEndpoint(Block block, bool startEdge, DateTime target)
        {
            if (block.AllDay) throw new InvalidDataException("Open the block editor to change an all-day block.");
            if (TimeZoneInfo.Local.IsInvalidTime(DateTime.SpecifyKind(target, DateTimeKind.Unspecified)))
                throw new InvalidDataException("That time falls inside a daylight-saving clock change.");
            string value = Block.Encode(target, false);
            if (startEdge) block.Start = value;
            else block.End = value;
        }
    }
}
