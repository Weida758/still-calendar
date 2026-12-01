using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace StillCalendar
{
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                string dataDirectory = Option(args, "--data-dir") ?? CalendarStore.DefaultDirectory(Path.GetDirectoryName(typeof(Program).Assembly.Location));
                bool render = false;
#if CALENDAR_DEVELOPMENT
                string preview = Option(args, "--render-preview");
                render = preview != null;
                if (args.Contains("--self-test")) return SelfTests.Run(dataDirectory);
#endif
                Application app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                app.DispatcherUnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs e)
                {
                    MessageBox.Show("Still could not complete that action. Your saved calendar has been kept.\n\n" + e.Exception.Message, "Still Calendar", MessageBoxButton.OK, MessageBoxImage.Error); e.Handled = true;
                };
                string fullPath = Path.GetFullPath(dataDirectory).ToUpperInvariant(); string hash;
                using (SHA256 sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(fullPath))).Replace("-", "").Substring(0, 24);
                bool first;
                using (Mutex single = new Mutex(true, "Local\\StillCalendar." + hash + (render ? ".Preview" : ""), out first))
                {
                    if (!first) { MessageBox.Show("Still Calendar is already open. Look for its window in your taskbar.", "Still Calendar", MessageBoxButton.OK, MessageBoxImage.Information); return 0; }
                    try
                    {
                        CalendarStore store = new CalendarStore(dataDirectory);
                        bool readSavedData = !render || args.Contains("--saved-data");
                        MainWindow window = new MainWindow(store, null, readSavedData, !render);
                        using (Stream icon = typeof(Program).Assembly.GetManifestResourceStream("StillCalendar.app.ico")) if (icon != null) window.Icon = BitmapFrame.Create(icon, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                        Window runWindow = window;
#if CALENDAR_DEVELOPMENT
                        if (render)
                        {
                            if (args.Contains("--demo")) window.SetPreviewData(Demo());
                            string view = Option(args, "--view"); if (new[] { "Month", "Week", "Day", "Planner", "Tasks" }.Contains(view)) window.SetView(view);
                            if (view == "Editor") runWindow = new EditorWindow(null, null, DateTime.Today.AddHours(9), DateTime.Today.AddHours(10), false);
                            if (view == "TaskEditor") runWindow = new TaskEditorWindow(null, null);
                            if (view == "RecurringEditor")
                            {
                                Block sample = Recurrence.Between(Demo().Events, CalendarMath.WeekStart(DateTime.Today), CalendarMath.WeekStart(DateTime.Today).AddDays(7)).First(b => b.SourceSeriesId != null);
                                runWindow = new EditorWindow(null, sample, sample.LocalStart, sample.LocalEnd, sample.AllDay);
                            }
                            runWindow.WindowStartupLocation = WindowStartupLocation.Manual; runWindow.Left = -20000; runWindow.Top = -20000; runWindow.ShowInTaskbar = false;
                            runWindow.Loaded += delegate
                            {
                                runWindow.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate
                                {
                                    try
                                    {
                                        FrameworkElement content = (FrameworkElement)runWindow.Content;
                                        content.UpdateLayout();
                                        RenderTargetBitmap image = new RenderTargetBitmap((int)content.ActualWidth, (int)content.ActualHeight, 96, 96, PixelFormats.Pbgra32); image.Render(content);
                                        PngBitmapEncoder encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(image));
                                        using (FileStream file = File.Create(preview)) encoder.Save(file);
                                    }
                                    finally { runWindow.Close(); }
                                }));
                            };
                        }
                        else
#endif
                        if (store.Recovered) window.Loaded += delegate { MessageBox.Show(window, "Still recovered the previous save. Export a backup to keep a copy of the recovered calendar.", "Calendar recovered", MessageBoxButton.OK, MessageBoxImage.Information); };
                        string selectedView = Option(args, "--view");
                        if (!render && new[] { "Month", "Week", "Day", "Planner", "Tasks" }.Contains(selectedView)) window.SetView(selectedView);
#if CALENDAR_DEVELOPMENT
                        string capture = Option(args, "--capture-once");
                        if (!render && capture != null) window.Loaded += delegate
                        {
                            window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate
                            {
                                FrameworkElement content = (FrameworkElement)window.Content; content.UpdateLayout();
                                RenderTargetBitmap image = new RenderTargetBitmap((int)content.ActualWidth, (int)content.ActualHeight, 96, 96, PixelFormats.Pbgra32); image.Render(content);
                                PngBitmapEncoder encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(image));
                                using (FileStream output = File.Create(capture)) encoder.Save(output);
                                File.WriteAllText(capture + ".txt", "Data file: " + store.FilePath + "\r\nLoaded saved blocks: " + window.LoadedBlockCount + "\r\nLoaded tasks: " + window.LoadedTaskCount + "\r\nVisible occurrences: " + window.VisibleOccurrenceCount + "\r\nDisplayed date: " + window.DisplayedDate.ToString("yyyy-MM-dd") + "\r\nProcess: " + System.Diagnostics.Process.GetCurrentProcess().Id);
                            }));
                        };
#endif
                        app.MainWindow = runWindow;
                        app.Run(runWindow);
                        return 0;
                    }
                    finally { single.ReleaseMutex(); }
                }
            }
            catch (Exception error)
            {
#if CALENDAR_DEVELOPMENT
                if (args.Contains("--render-preview") || args.Contains("--self-test") || args.Contains("--capture-once")) { Console.Error.WriteLine(error.ToString()); return 1; }
#endif
                MessageBox.Show(error.Message, "Still Calendar could not open", MessageBoxButton.OK, MessageBoxImage.Error); return 1;
            }
        }
        public static string Option(string[] args, string name)
        {
            int index = Array.IndexOf(args, name); if (index < 0) return null;
            if (index + 1 >= args.Length || args[index + 1].StartsWith("--")) throw new ArgumentException("Provide a value after " + name + ".");
            return args[index + 1];
        }
#if CALENDAR_DEVELOPMENT
        private static CalendarFile Demo()
        {
            CalendarFile data = new CalendarFile(); DateTime monday = CalendarMath.WeekStart(DateTime.Today);
            string[] titles = { "Plan the week", "Deep work", "A little fresh air", "Focus time", "Read & reflect", "Make something", "A slow morning" };
            for (int i = 0; i < 7; i++)
            {
                DateTime start = monday.AddDays(i).AddHours(i % 2 == 0 ? 9 : 10);
                data.Events.Add(new Block { Id = Guid.NewGuid().ToString("N"), Title = titles[i], Start = Block.Encode(start, false), End = Block.Encode(start.AddMinutes(i % 2 == 0 ? 90 : 120), false), AllDay = false, Color = CalendarMath.Colors[i % 5], Notes = "" });
            }
            data.Events[1].RepeatWeekly = true;
            data.Events[1].Start = Block.Encode(monday.AddDays(-13).AddHours(10), false);
            data.Events[1].End = Block.Encode(monday.AddDays(-13).AddHours(12), false);
            data.Events[1].RepeatUntil = Recurrence.Key(monday.AddDays(15));
            data.Tasks.Add(new DeadlineTask { Id = "demo-late", Title = "Review lecture notes", DueDate = Recurrence.Key(DateTime.Today.AddDays(-1)) });
            data.Tasks.Add(new DeadlineTask { Id = "demo-today", Title = "Submit the assignment", DueDate = Recurrence.Key(DateTime.Today) });
            data.Tasks.Add(new DeadlineTask { Id = "demo-next", Title = "Finish the reading", DueDate = Recurrence.Key(DateTime.Today.AddDays(2)) });
            data.Tasks.Add(new DeadlineTask { Id = "demo-done", Title = "Send the project update", DueDate = Recurrence.Key(DateTime.Today.AddDays(1)), Completed = true });
            return data;
        }
#endif
    }
}
