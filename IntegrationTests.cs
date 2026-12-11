using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml.Linq;
using VoiceOffline;

internal sealed class IntegrationTests : Form
{
    private string root;
    private Process reader;
    private IntPtr toolbar;
    private int passed;
    private uint ownedSequence;
    private const string Sentence = "Hello. This is an offline English pronunciation test.";
    [STAThread]
    private static void Main(string[] args)
    {
        SetProcessDPIAware(); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new IntegrationTests(args[0], args[1]));
    }
    private IntegrationTests(string exe, string directory)
    {
        root = Path.GetFullPath(directory); Directory.CreateDirectory(root);
        ShowInTaskbar = false; WindowState = FormWindowState.Minimized;
        Shown += async delegate
        {
            DataObject saved = null;
            try
            {
                RunCoreChecks();
                new XElement("VoiceOffline", new XElement("Voice", "Unavailable voice"), new XElement("X", 90000), new XElement("Y", 90000)).Save(Path.Combine(root, "settings.xml"));
                saved = SnapshotClipboard();
                ownedSequence = GetClipboardSequenceNumber();
                reader = Process.Start(new ProcessStartInfo(exe, "--test-mode \"" + root + "\"") { UseShellExecute = false, CreateNoWindow = true });
                await WaitFor(delegate { return File.Exists(Path.Combine(root, "ready.txt")); }, 6000, "Reader startup");
                toolbar = new IntPtr(Int64.Parse(File.ReadAllText(Path.Combine(root, "ready.txt"))));
                Assert(toolbar != IntPtr.Zero, "Compact toolbar is available");
                Assert(new Settings(root).Voice != "Unavailable voice", "A missing saved voice falls back to an installed English voice");
                await Task.Delay(300);
                Assert(!File.Exists(Path.Combine(root, "state.xml")), "Startup does not read old clipboard");
                CopyText(Sentence);
                uint copiedSequence = GetClipboardSequenceNumber();
                await WaitFor(delegate { return ReadCount() == Sentence.Length; }, 5000, "Copy automatically reads selected text");
                Assert(Clipboard.GetText() == Sentence && GetClipboardSequenceNumber() == copiedSequence, "Reader never changes clipboard");
                await WaitFor(delegate { return State("completed"); }, 8000, "Speech completes with a finalized audio file");
                Assert(StateValue("progress") == 100, "Progress reaches 100 percent");
                ClickButton("■");
                await WaitFor(delegate { return State("stopped"); }, 2500, "Stop button");
                Assert(Directory.GetFiles(root, "speech-*.wav").Length == 1, "One copy produces one reading");
                Assert(new FileInfo(Directory.GetFiles(root, "speech-*.wav")[0]).Length > 1000, "Real offline speech output");
                ClickButton("●");
                await WaitFor(delegate { return State("disabled"); }, 2500, "Disable automatic reading");
                CopyText("This copy must remain silent.");
                await Task.Delay(500);
                Assert(State("disabled"), "Copy while disabled stays silent");
                ClickButton("▶");
                await WaitFor(delegate { return ReadCount() == "This copy must remain silent.".Length; }, 5000, "Read button works with automatic reading disabled");
                ClickButton("■");
                ClickButton("●");
                await WaitFor(delegate { return State("enabled"); }, 2500, "Enable automatic reading");
                await Task.Delay(250);
                Assert(State("enabled"), "Enabling does not read stale clipboard");
                CheckClipboardOwnership();
                using (Bitmap image = new Bitmap(8, 8)) Clipboard.SetImage(image);
                ownedSequence = GetClipboardSequenceNumber();
                await Task.Delay(400);
                Assert(State("enabled"), "Images are ignored");
                CopyText("   ");
                await Task.Delay(400);
                Assert(State("enabled"), "Empty text is ignored");
                CheckClipboardOwnership();
                var files = new System.Collections.Specialized.StringCollection(); files.Add(Path.Combine(root, "ready.txt"));
                Clipboard.SetFileDropList(files); ownedSequence = GetClipboardSequenceNumber();
                await Task.Delay(400);
                Assert(State("enabled"), "Copied files are ignored");
                CopyText(Sentence);
                await WaitFor(delegate { return ReadCount() == Sentence.Length; }, 5000, "Reading resumes after enabling");
                ClickButton("■");
                CopyText("A pending clipboard read must be stopped.");
                await Task.Delay(35);
                ClickButton("■");
                await Task.Delay(500);
                Assert(State("stopped"), "Stop cancels a pending automatic read");
                CopyText("Stop immediately, even before a clipboard notification is handled.");
                ClickButton("■");
                await Task.Delay(400);
                Assert(State("stopped"), "Stop also discards an undelivered clipboard notification");
                int beforeBurst = StateValue("generation");
                for (int i = 0; i < 10; i++) { CopyText("Fast copy " + i); await Task.Delay(20); }
                CopyText("Only this final copy should be read.");
                await WaitFor(delegate { return ReadCount() == "Only this final copy should be read.".Length; }, 5000, "Rapid copies select the latest text");
                await WaitFor(delegate { return State("completed"); }, 8000, "Rapid-copy speech completes");
                Assert(StateValue("generation") == beforeBurst + 1, "Rapid copies are debounced into one reading");

                string longText = String.Concat(Enumerable.Repeat("A longer passage lets us pause and continue without losing our place. ", 450));
                CopyText(longText);
                await WaitFor(delegate { return State("speaking"); }, 5000, "Long passage starts asynchronously");
                ClickButton("Ⅱ");
                await WaitFor(delegate { return State("paused"); }, 2500, "Pause button");
                int pausedProgress = StateValue("progress"), pausedGeneration = StateValue("generation");
                await Task.Delay(500);
                Assert(State("paused") && StateValue("progress") == pausedProgress, "Pause holds the reading position");
                ClickButton("▷");
                await WaitFor(delegate { return State("speaking"); }, 2500, "Resume button");
                Assert(StateValue("generation") == pausedGeneration, "Resume does not restart the passage");
                await WaitFor(delegate { return StateValue("progress") > pausedProgress; }, 6000, "Progress advances after resume");
                ClickButton("Ⅱ");
                await WaitFor(delegate { return State("paused"); }, 2500, "Pause before replacement");
                CopyText("A fresh copy replaces the paused passage.");
                await WaitFor(delegate { return ReadCount() == "A fresh copy replaces the paused passage.".Length; }, 6000, "New copy replaces paused speech without hanging");
                await WaitFor(delegate { return State("completed"); }, 8000, "Replacement speech completes");
                Assert(StateValue("generation") == pausedGeneration + 1, "Replacement creates only one new reading");

                CopyText(longText);
                await WaitFor(delegate { return State("speaking"); }, 5000, "Start speech for stop-from-pause");
                ClickButton("Ⅱ");
                await WaitFor(delegate { return State("paused"); }, 2500, "Pause before stop");
                ClickButton("■");
                await Task.Delay(400);
                Assert(State("stopped"), "Stop while paused remains stopped after cancellation");
                CopyText(Sentence);
                await WaitFor(delegate { return State("completed") && ReadCount() == Sentence.Length; }, 8000, "Read again after stopping paused speech");

                CopyText("# Hello\n**Welcome** to [English](https://example.com).");
                await WaitFor(delegate { return ReadCount() == "Hello\nWelcome to English.".Length; }, 5000, "Markdown is cleaned for speech");
                Assert(Clipboard.GetText().StartsWith("# Hello\n**Welcome**"), "Markdown cleaning preserves the original clipboard");
                await WaitFor(delegate { return State("completed"); }, 8000, "Cleaned speech completes");
                CopyText(new String('x', ReadingText.MaximumLength + 1));
                await WaitFor(delegate { return State("too-long"); }, 2500, "Oversized text is rejected with visible feedback");
                CopyText(Sentence);
                await WaitFor(delegate { return State("completed") && ReadCount() == Sentence.Length; }, 8000, "Normal reading recovers after oversized input");
                ClickButton("⚙");
                await WaitFor(delegate { return FindWindow(null, "Voice Offline — Cài đặt") != IntPtr.Zero; }, 2500, "Settings window opens");
                IntPtr settingsWindow = FindWindow(null, "Voice Offline — Cài đặt");
                var sliders = new System.Collections.Generic.List<IntPtr>();
                EnumChildWindows(settingsWindow, delegate(IntPtr child, IntPtr parameter)
                {
                    var className = new System.Text.StringBuilder(256); GetClassName(child, className, className.Capacity);
                    if (className.ToString().IndexOf("trackbar", StringComparison.OrdinalIgnoreCase) >= 0) sliders.Add(child);
                    return true;
                }, IntPtr.Zero);
                sliders = sliders.OrderBy(h => { Rect r; GetWindowRect(h, out r); return r.top; }).ToList();
                Assert(sliders.Count == 2, "Speed and volume sliders are available");
                SendMessage(sliders[0], 0x0405, (IntPtr)1, (IntPtr)2);
                SendMessage(settingsWindow, 0x0114, (IntPtr)5, sliders[0]);
                SendMessage(sliders[1], 0x0405, (IntPtr)1, (IntPtr)37);
                SendMessage(settingsWindow, 0x0114, (IntPtr)5, sliders[1]);
                await WaitFor(delegate { var s = new Settings(root); return s.Rate == 2 && s.Volume == 37; }, 2500, "Speed and volume controls save the chosen values");
                ClickChild(settingsWindow, "Mặc định");
                await WaitFor(delegate { var s = new Settings(root); return s.Rate == -1 && s.Volume == 100; }, 2500, "Defaults button restores listening preferences");
                ClickChild(settingsWindow, "Bỏ ký hiệu Markdown khi đọc");
                CopyText("**Read this literally**");
                await WaitFor(delegate { return ReadCount() == "**Read this literally**".Length; }, 5000, "Markdown cleaning can be disabled");
                ClickChild(settingsWindow, "Bỏ ký hiệu Markdown khi đọc");
                ClickButton("■");
                SendMessage(toolbar, 0x8003, IntPtr.Zero, IntPtr.Zero);
                Assert(File.Exists(Path.Combine(root, "toolbar-preview.png")) && File.Exists(Path.Combine(root, "settings-preview.png")), "Toolbar and settings render successfully");
                ClickChild(settingsWindow, "Xong");
                SendMessage(toolbar, 0x0010, IntPtr.Zero, IntPtr.Zero);
                Assert(!IsWindowVisible(toolbar), "Toolbar can hide to tray");
                SendMessage(toolbar, 0x8001, IntPtr.Zero, IntPtr.Zero);
                await WaitFor(delegate
                {
                    toolbar = FindWindow(null, "Voice Offline Test " + reader.Id);
                    return toolbar != IntPtr.Zero && IsWindowVisible(toolbar);
                }, 2500, "Toolbar can be restored");
                CopyText("The compact reader still works after being hidden and restored.");
                await WaitFor(delegate { return State("completed") && ReadCount() == "The compact reader still works after being hidden and restored.".Length; }, 8000, "Automatic reading works after restoring the toolbar");
                Rect bounds; GetWindowRect(toolbar, out bounds);
                Assert(Screen.AllScreens.Any(s => s.WorkingArea.Contains(Rectangle.FromLTRB(bounds.left, bounds.top, bounds.right, bounds.bottom))), "Toolbar remains inside a monitor working area");
                SendMessage(toolbar, 0x8002, IntPtr.Zero, IntPtr.Zero);
                await WaitFor(delegate { return reader.HasExited; }, 4000, "Graceful shutdown");
                Assert(reader.ExitCode == 0, "Application exits without errors");
                Settings persisted = new Settings(root);
                Assert(persisted.AutoRead && persisted.CleanText, "Settings persist after shutdown");
                File.AppendAllText(Path.Combine(root, "results.txt"), "ALL " + passed + " CHECKS PASSED\r\n");
                Environment.ExitCode = 0;
            }
            catch (Exception ex) { File.AppendAllText(Path.Combine(root, "results.txt"), "FAIL: " + ex + "\r\n"); Environment.ExitCode = 1; }
            finally
            {
                if (reader != null && !reader.HasExited) { reader.Kill(); reader.WaitForExit(); }
                try
                {
                    if (saved != null && GetClipboardSequenceNumber() == ownedSequence)
                    { if (saved.GetFormats(false).Length > 0) Clipboard.SetDataObject(saved, true); else Clipboard.Clear(); }
                }
                catch { }
                Close();
            }
        };
    }
    private void ClickButton(string title)
    { ClickChild(toolbar, title); }
    private void ClickChild(IntPtr parent, string title)
    {
        IntPtr child = FindWindowEx(parent, IntPtr.Zero, null, title);
        if (child == IntPtr.Zero) throw new Exception("Control not found: " + title);
        SendMessage(child, 0x00F5, IntPtr.Zero, IntPtr.Zero);
    }
    private DataObject SnapshotClipboard()
    {
        DataObject snapshot = new DataObject();
        IDataObject original = Clipboard.GetDataObject();
        if (original != null)
            foreach (string format in original.GetFormats(false))
            {
                object value = original.GetData(format, false);
                if (value != null) snapshot.SetData(format, false, value);
            }
        return snapshot;
    }
    private void CheckClipboardOwnership()
    { if (GetClipboardSequenceNumber() != ownedSequence) throw new InvalidOperationException("Clipboard changed outside the test. Tests stopped to preserve the new copy."); }
    private void CopyText(string text)
    { CheckClipboardOwnership(); Clipboard.SetText(text); ownedSequence = GetClipboardSequenceNumber(); }
    private XElement ReadState()
    {
        using (var stream = new FileStream(Path.Combine(root, "state.xml"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            return XElement.Load(stream);
    }
    private int StateValue(string name)
    { try { return (int)ReadState().Attribute(name); } catch { return -1; } }
    private void RunCoreChecks()
    {
        string directory = Path.Combine(root, "settings-checks"); Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "settings.xml"), "<VoiceOffline><Rate>broken</Rate><Volume>35</Volume><AutoRead>false</AutoRead><X>-1500</X></VoiceOffline>");
        Settings settings = new Settings(directory);
        Assert(settings.Rate == -1 && settings.Volume == 35 && !settings.AutoRead && settings.X == -1500, "One invalid setting does not discard other preferences");
        settings.Rate = 4; settings.CleanText = false; Assert(settings.Save(), "Settings save atomically");
        settings.Volume = 64; settings.Save();
        File.WriteAllText(Path.Combine(directory, "settings.xml"), "<broken");
        settings = new Settings(directory);
        Assert(settings.Rate == 4 && settings.Volume == 35 && !settings.CleanText, "Corrupted settings recover from backup");
        settings.Save();
        File.WriteAllText(Path.Combine(directory, "settings.xml"), "<broken-again");
        settings = new Settings(directory);
        Assert(settings.Rate == 4 && settings.Volume == 35, "Recovery preserves the last valid backup");
        File.WriteAllText(Path.Combine(directory, "settings.xml"), "<VoiceOffline><Rate>99</Rate><Volume>-50</Volume></VoiceOffline>");
        settings = new Settings(directory);
        Assert(settings.Rate == 10 && settings.Volume == 0, "Out-of-range settings are clamped");
        Assert(ReadingText.Prepare("# Heading\r\n- **Hello** [world](https://example.com).", true) == "Heading\nHello world.", "Common copied Markdown becomes readable text");
        Assert(ReadingText.Prepare("  `value` **bold**  ", false) == "`value` **bold**", "Literal reading keeps formatting when disabled");
        Assert(ReadingText.Prepare("```csharp\nhello\n```", true) == "hello", "Code contents survive removal of Markdown fences");
        Assert(ReadingText.Prepare("Don't change 3.14, C#, or -5!", true) == "Don't change 3.14, C#, or -5!", "Ordinary punctuation and negative numbers are preserved");
    }
    private bool State(string expected)
    { try { return (string)ReadState().Attribute("status") == expected; } catch { return false; } }
    private int ReadCount()
    {
        try
        {
            XElement state = ReadState();
            string status = (string)state.Attribute("status");
            return status == "speaking" || status == "completed" ? (int)state.Attribute("characters") : -1;
        }
        catch { return -1; }
    }
    private void Assert(bool condition, string name)
    { if (!condition) throw new Exception(name); passed++; File.AppendAllText(Path.Combine(root, "results.txt"), "PASS: " + name + "\r\n"); }
    private async Task WaitFor(Func<bool> check, int timeout, string name)
    {
        Stopwatch watch = Stopwatch.StartNew();
        while (!check() && watch.ElapsedMilliseconds < timeout)
        {
            if (File.Exists(Path.Combine(root, "error.txt"))) throw new Exception(File.ReadAllText(Path.Combine(root, "error.txt")));
            await Task.Delay(40);
        }
        Assert(check(), name);
    }
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int left, top, right, bottom; }
    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window, int msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    private delegate bool EnumWindowProc(IntPtr window, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumWindowProc callback, IntPtr parameter);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, System.Text.StringBuilder name, int maxCount);
}
