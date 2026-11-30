using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;

namespace StillCalendar
{
    [DataContract]
    public sealed class DeadlineTask
    {
        [DataMember(Name = "id")] public string Id { get; set; }
        [DataMember(Name = "title")] public string Title { get; set; }
        [DataMember(Name = "dueDate")] public string DueDate { get; set; }
        [DataMember(Name = "completed")] public bool Completed { get; set; }
        public DateTime DueDay { get { return DateTime.ParseExact(DueDate, "yyyy-MM-dd", CultureInfo.InvariantCulture); } }
        public string StateAt(DateTime now) { return Completed ? "Completed" : DueDay < now.Date ? "Late" : DueDay == now.Date ? "Due today" : "Upcoming"; }
        public bool ShouldDelete(DateTime now) { return Completed && DueDay < now.Date; }
        public DeadlineTask Copy() { return (DeadlineTask)MemberwiseClone(); }
        public void Validate()
        {
            if (String.IsNullOrWhiteSpace(Title) || Title.Length > 160) throw new InvalidDataException("Give your task a name of up to 160 characters.");
            DateTime due;
            if (!DateTime.TryParseExact(DueDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out due) || due.Year < 1900 || due.Year > 9998) throw new InvalidDataException("Choose a valid due date between 1900 and 9998.");
            Title = Title.Trim(); if (String.IsNullOrWhiteSpace(Id)) Id = Guid.NewGuid().ToString("N");
        }
    }

    public static class TaskLifecycle
    {
        // Due dates include the entire local calendar day. No timers or disk writes live here.
        // The open window calls this policy at startup and while running.
        public static int RemoveExpiredCompleted(CalendarFile calendar, DateTime now)
        {
            return calendar.Tasks.RemoveAll(task => task.ShouldDelete(now));
        }
        public static CalendarFile Change(CalendarFile calendar, string originalId, DeadlineTask replacement, DateTime now)
        {
            CalendarFile next = calendar.Copy();
            if (originalId != null && !next.Tasks.Any(task => task.Id == originalId)) throw new InvalidDataException("This task no longer exists. Reopen the task list and try again.");
            if (originalId != null) next.Tasks.RemoveAll(task => task.Id == originalId);
            if (replacement != null) { DeadlineTask saved = replacement.Copy(); if (originalId != null) saved.Id = originalId; saved.Validate(); next.Tasks.Add(saved); }
            next.Validate(); RemoveExpiredCompleted(next, now); return next;
        }
    }
}
