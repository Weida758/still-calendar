using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

namespace StillCalendar
{
    [DataContract]
    public sealed class Block
    {
        [DataMember(Name = "id")] public string Id { get; set; }
        [DataMember(Name = "title")] public string Title { get; set; }
        [DataMember(Name = "start")] public string Start { get; set; }
        [DataMember(Name = "end")] public string End { get; set; }
        [DataMember(Name = "allDay")] public bool AllDay { get; set; }
        [DataMember(Name = "color")] public string Color { get; set; }
        [DataMember(Name = "notes")] public string Notes { get; set; }
        [DataMember(Name = "repeatWeekly", EmitDefaultValue = false)] public bool RepeatWeekly { get; set; }
        [DataMember(Name = "repeatUntil", EmitDefaultValue = false)] public string RepeatUntil { get; set; }
        [DataMember(Name = "excludedDates", EmitDefaultValue = false)] public List<string> ExcludedDates { get; set; }
        [DataMember(Name = "overrides", EmitDefaultValue = false)] public List<Block> Overrides { get; set; }
        [DataMember(Name = "occurrenceDate", EmitDefaultValue = false)] public string OccurrenceDate { get; set; }
        [IgnoreDataMember] public string SourceSeriesId { get; set; }

        public DateTime LocalStart { get { return Decode(Start, AllDay); } }
        public DateTime LocalEnd { get { return Decode(End, AllDay); } }
        public DateTime? RepeatEndDate
        {
            get
            {
                return String.IsNullOrEmpty(RepeatUntil)
                    ? (DateTime?)null
                    : DateTime.ParseExact(RepeatUntil, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
        }

        public static DateTime Decode(string value, bool allDay)
        {
            if (allDay) return DateTime.SpecifyKind(DateTime.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture), DateTimeKind.Local);
            DateTimeOffset instant;
            if (String.IsNullOrEmpty(value) || !(value.EndsWith("Z", StringComparison.OrdinalIgnoreCase) || System.Text.RegularExpressions.Regex.IsMatch(value, @"[+-]\d\d:\d\d$")) ||
                !DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out instant))
                throw new InvalidDataException("A timed block must include its time zone.");
            return instant.LocalDateTime;
        }

        public static string Encode(DateTime value, bool allDay)
        {
            return allDay ? value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : DateTime.SpecifyKind(value, DateTimeKind.Local).ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);
        }

        public string StateAt(DateTime now)
        {
            // Absolute instants preserve resolution correctly across daylight-saving transitions.
            DateTime comparison = AllDay ? now : now.ToUniversalTime();
            DateTime first = AllDay ? LocalStart : DateTimeOffset.Parse(Start, CultureInfo.InvariantCulture).UtcDateTime;
            DateTime last = AllDay ? LocalEnd : DateTimeOffset.Parse(End, CultureInfo.InvariantCulture).UtcDateTime;
            return last <= comparison ? "Resolved" : first <= comparison ? "Happening now" : "Coming up";
        }

        public bool OnDay(DateTime date) { return LocalStart < date.Date.AddDays(1) && LocalEnd > date.Date; }
        public string TimeLabel { get { return AllDay ? "All day" : LocalStart.ToString("h:mm tt") + " – " + LocalEnd.ToString("h:mm tt"); } }
        public Block Copy()
        {
            Block copy = (Block)MemberwiseClone();
            copy.ExcludedDates = ExcludedDates == null ? null : new List<string>(ExcludedDates);
            copy.Overrides = Overrides == null ? null : Overrides.Select(b => b.Copy()).ToList();
            return copy;
        }

        public void Validate() { Validate(false); }
        internal void Validate(bool isOverride)
        {
            if (String.IsNullOrWhiteSpace(Title) || Title.Length > 160) throw new InvalidDataException("Give your block a name of up to 160 characters.");
            if ((Notes ?? "").Length > 4000) throw new InvalidDataException("Notes can contain up to 4,000 characters.");
            if (!CalendarMath.Colors.Contains(Color)) throw new InvalidDataException("Choose a valid block color.");
            DateTime first, last;
            try { first = LocalStart; last = LocalEnd; }
            catch (Exception error) when (error is FormatException || error is ArgumentException) { throw new InvalidDataException("Choose valid start and end dates."); }
            bool forward = AllDay ? last > first : DateTimeOffset.Parse(End, CultureInfo.InvariantCulture) > DateTimeOffset.Parse(Start, CultureInfo.InvariantCulture);
            if (first.Year < 1900 || last.Year > 9998 || !forward) throw new InvalidDataException("Choose dates between 1900 and 9998, with an end after the start.");
            Title = Title.Trim(); Notes = (Notes ?? "").Trim();
            if (String.IsNullOrWhiteSpace(Id)) Id = Guid.NewGuid().ToString("N");
            Recurrence.Validate(this, isOverride);
        }
    }

    [DataContract]
    public sealed class CalendarFile
    {
        [DataMember(Name = "format")] public string Format { get; set; }
        [DataMember(Name = "version")] public int Version { get; set; }
        [DataMember(Name = "events")] public List<Block> Events { get; set; }
        [DataMember(Name = "tasks", EmitDefaultValue = false)] public List<DeadlineTask> Tasks { get; set; }
        public CalendarFile() { Format = "still-calendar"; Version = 3; Events = new List<Block>(); Tasks = new List<DeadlineTask>(); }
        public CalendarFile Copy() { return new CalendarFile { Events = Events.Select(block => block.Copy()).ToList(), Tasks = (Tasks ?? new List<DeadlineTask>()).Select(task => task.Copy()).ToList() }; }
        public void Validate()
        {
            if (Format != "still-calendar" || Version < 1 || Version > 3 || Events == null || Events.Count > 10000) throw new InvalidDataException("Choose a valid Still Calendar backup (up to 10,000 blocks).");
            if (Tasks == null) Tasks = new List<DeadlineTask>();
            if (Tasks.Count > 10000) throw new InvalidDataException("The calendar can contain up to 10,000 tasks.");
            foreach (DeadlineTask task in Tasks) { if (task == null) throw new InvalidDataException("The backup contains an invalid task."); task.Validate(); }
            if (Tasks.Select(task => task.Id).Distinct().Count() != Tasks.Count) throw new InvalidDataException("The backup contains duplicate task identifiers.");
            foreach (Block block in Events) { if (block == null) throw new InvalidDataException("The backup contains an invalid block."); block.Validate(); }
            if (Events.Sum(b => 1 + (b.Overrides == null ? 0 : b.Overrides.Count)) > 10000) throw new InvalidDataException("The calendar can contain up to 10,000 blocks and edited occurrences.");
            if (Events.Select(b => b.Id).Distinct().Count() != Events.Count) throw new InvalidDataException("The backup contains duplicate block identifiers.");
        }
    }

    public sealed class Placement
    {
        public Block Block;
        public double Start, End;
        public int Column, Columns;
    }

    public static class CalendarMath
    {
        public static readonly string[] Colors = { "sage", "blue", "peach", "lavender", "rose" };
        public static DateTime WeekStart(DateTime date) { return date.Date.AddDays(-(((int)date.DayOfWeek + 6) % 7)); }
        public static List<Block> OnDay(IEnumerable<Block> blocks, DateTime date) { return blocks.Where(b => b.OnDay(date)).OrderByDescending(b => b.AllDay).ThenBy(b => b.LocalStart).ToList(); }
        public static double Minutes(DateTime value, DateTime day) { return value <= day.Date ? 0 : value >= day.Date.AddDays(1) ? 1440 : value.TimeOfDay.TotalMinutes; }
        public static List<Placement> Layout(IEnumerable<Block> blocks, DateTime day)
        {
            List<Placement> items = blocks.Where(b => !b.AllDay && b.OnDay(day)).Select(b => new Placement { Block = b, Start = Minutes(b.LocalStart, day), End = Minutes(b.LocalEnd, day) }).OrderBy(p => p.Start).ThenByDescending(p => p.End).ToList();
            List<Placement> group = new List<Placement>(); List<double> columns = new List<double>(); double last = -1;
            foreach (Placement item in items)
            {
                if (item.Start >= last) { foreach (Placement p in group) p.Columns = columns.Count; group.Clear(); columns.Clear(); }
                int column = columns.FindIndex(end => end <= item.Start);
                if (column < 0) { column = columns.Count; columns.Add(item.End); } else columns[column] = item.End;
                item.Column = column; group.Add(item); last = group.Max(p => p.End);
            }
            foreach (Placement p in group) p.Columns = columns.Count;
            return items;
        }
    }

    public sealed class CalendarStore
    {
        private readonly string directory;
        public string FilePath { get { return Path.Combine(directory, "calendar.dat"); } }
        public string BackupPath { get { return Path.Combine(directory, "calendar.previous.dat"); } }
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("StillCalendar.LocalData.v1");
        public bool Recovered { get; private set; }
        public CalendarStore(string folder) { directory = Path.GetFullPath(folder); }
        public static string DefaultDirectory(string executableDirectory) { return Path.Combine(Path.GetFullPath(executableDirectory), "data"); }
        public string Revision()
        {
            // Opening the file distinguishes a missing calendar from denied access.
            // File.Exists returns false for both and must not choose the empty-calendar path.
            try
            {
                using (FileStream stream = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (SHA256 hash = SHA256.Create()) return Convert.ToBase64String(hash.ComputeHash(stream));
            }
            catch (FileNotFoundException) { return "missing"; }
            catch (DirectoryNotFoundException) { return "missing"; }
        }

        public static byte[] Serialize(CalendarFile data)
        {
            using (MemoryStream stream = new MemoryStream()) { new DataContractJsonSerializer(typeof(CalendarFile)).WriteObject(stream, data); return stream.ToArray(); }
        }
        public static CalendarFile Deserialize(byte[] raw)
        {
            if (raw.Length > 8000000) throw new InvalidDataException("This backup is too large (maximum 8 MB).");
            try
            {
                using (MemoryStream stream = new MemoryStream(raw))
                {
                    CalendarFile file = (CalendarFile)new DataContractJsonSerializer(typeof(CalendarFile)).ReadObject(stream); if (file == null) throw new InvalidDataException("This file is empty."); file.Validate(); return file;
                }
            }
            catch (Exception error) when (error is SerializationException || error is System.Xml.XmlException) { throw new InvalidDataException("This is not a valid Still Calendar backup.", error); }
        }
        public CalendarFile Load()
        {
            try { return DecodeFile(FilePath); }
            catch (FileNotFoundException) { return new CalendarFile(); }
            catch (DirectoryNotFoundException) { return new CalendarFile(); }
            catch (UnauthorizedAccessException error) { throw new InvalidDataException("Still cannot read the saved calendar at " + FilePath + ". Your files have not been changed. Check this folder's access permissions.", error); }
            catch (Exception error) when (error is CryptographicException || error is InvalidDataException || error is IOException)
            {
                if (File.Exists(BackupPath)) { CalendarFile backup = DecodeFile(BackupPath); Recovered = true; return backup; }
                throw new InvalidDataException("Your calendar could not be opened. It may belong to another Windows account or be damaged. Your files have been kept intact. Restore an exported JSON backup, or choose another data folder with --data-dir.", error);
            }
        }
        private CalendarFile DecodeFile(string path) { return Deserialize(ProtectedData.Unprotect(File.ReadAllBytes(path), Entropy, DataProtectionScope.CurrentUser)); }
        public void Save(CalendarFile data)
        {
            data.Validate(); data.Version = 3; Directory.CreateDirectory(directory);
            byte[] encrypted = ProtectedData.Protect(Serialize(data), Entropy, DataProtectionScope.CurrentUser);
            string temporary = Path.Combine(directory, "calendar." + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (FileStream output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { output.Write(encrypted, 0, encrypted.Length); output.Flush(true); }
                // Keep the last known-good save. If recovering, do not replace it with the damaged file.
                if (File.Exists(FilePath)) File.Replace(temporary, FilePath, Recovered ? null : BackupPath);
                else File.Move(temporary, FilePath);
                Recovered = false;
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        public static CalendarFile Import(string path)
        {
            if (new FileInfo(path).Length > 8000000) throw new InvalidDataException("Choose a backup smaller than 8 MB.");
            CalendarFile data = Deserialize(File.ReadAllBytes(path));
            // Browser-prototype backups used the same format; missing identifiers are assigned during validation.
            foreach (Block block in data.Events) block.Id = Guid.NewGuid().ToString("N");
            foreach (DeadlineTask task in data.Tasks) task.Id = Guid.NewGuid().ToString("N");
            return data;
        }
    }
}
