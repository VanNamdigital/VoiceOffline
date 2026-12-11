using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Speech.Synthesis;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Linq;

[assembly: System.Reflection.AssemblyTitle("Voice Offline")]
[assembly: System.Reflection.AssemblyProduct("Voice Offline")]
[assembly: System.Reflection.AssemblyVersion("2.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("2.0.0.0")]

namespace VoiceOffline
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Native.SetProcessDPIAware();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length > 0 && args[0] == "--self-test")
            { SelfTest(args.Length > 1 ? args[1] : AppDomain.CurrentDomain.BaseDirectory); return; }
            string testDir = args.Length > 1 && args[0] == "--test-mode" ? Path.GetFullPath(args[1]) : null;
            string windowTitle = testDir == null ? "Voice Offline" : "Voice Offline Test " + System.Diagnostics.Process.GetCurrentProcess().Id;
            bool created;
            using (Mutex mutex = new Mutex(true, "Local\\VNAM.VoiceOffline" + (testDir == null ? "" : ".Test." + System.Diagnostics.Process.GetCurrentProcess().Id), out created))
            {
                if (!created)
                {
                    IntPtr window = Native.FindWindow(null, "Voice Offline");
                    if (window != IntPtr.Zero) Native.PostMessage(window, Native.ShowToolbarMessage, IntPtr.Zero, IntPtr.Zero);
                    return;
                }
                try { Application.Run(new ReaderForm(testDir, windowTitle)); }
                catch (Exception ex)
                {
                    if (testDir != null) { Directory.CreateDirectory(testDir); File.WriteAllText(Path.Combine(testDir, "error.txt"), ex.ToString()); Environment.ExitCode = 1; }
                    else MessageBox.Show("Không thể mở Voice Offline.\n" + ex.Message, "Voice Offline", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
        private static void SelfTest(string directory)
        {
            Directory.CreateDirectory(directory);
            List<string> report = new List<string>();
            using (SpeechSynthesizer synth = new SpeechSynthesizer())
            {
                var voices = synth.GetInstalledVoices().Where(v => v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName == "en").ToList();
                if (voices.Count == 0) throw new InvalidOperationException("No installed English voice.");
                foreach (var voice in voices)
                {
                    string path = Path.Combine(directory, voice.VoiceInfo.Name.Replace(' ', '_') + ".wav");
                    synth.SelectVoice(voice.VoiceInfo.Name); synth.SetOutputToWaveFile(path);
                    synth.Speak("Hello. Copy some English text and I will read it aloud.");
                    synth.SetOutputToNull();
                    if (new FileInfo(path).Length <= 1000) throw new InvalidOperationException("Empty speech output.");
                    report.Add(voice.VoiceInfo.Name + " | " + new FileInfo(path).Length + " bytes | PASS");
                }
            }
            File.WriteAllLines(Path.Combine(directory, "self-test.txt"), report);
        }
    }

    internal static class AtomicFile
    {
        internal static void Save(XElement xml, string path, bool backup)
        {
            string temporary = path + ".tmp";
            try
            {
                xml.Save(temporary);
                if (File.Exists(path)) File.Replace(temporary, path, backup ? path + ".bak" : null);
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }

    internal sealed class Settings
    {
        public string Voice = "Microsoft Zira Desktop";
        public int Rate = -1, Volume = 100, X = -1, Y = -1;
        public bool AutoRead = true, CleanText = true;
        private readonly string path;
        public Settings(string directory)
        {
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "settings.xml");
            XElement xml = Load(path) ?? Load(path + ".bak");
            if (xml == null) return;
            Voice = (string)xml.Element("Voice") ?? Voice;
            Rate = ReadInt(xml, "Rate", Rate, -10, 10);
            Volume = ReadInt(xml, "Volume", Volume, 0, 100);
            X = ReadInt(xml, "X", X, -100000, 100000); Y = ReadInt(xml, "Y", Y, -100000, 100000);
            bool value;
            if (Boolean.TryParse((string)xml.Element("AutoRead"), out value)) AutoRead = value;
            if (Boolean.TryParse((string)xml.Element("CleanText"), out value)) CleanText = value;
        }
        private static XElement Load(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    XElement xml = XElement.Load(stream);
                    return xml.Name == "VoiceOffline" ? xml : null;
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (System.Xml.XmlException) { return null; }
        }
        private static int ReadInt(XElement xml, string name, int fallback, int min, int max)
        { int value; return Int32.TryParse((string)xml.Element(name), out value) ? Math.Max(min, Math.Min(max, value)) : fallback; }
        public bool Save()
        {
            try
            {
                // Do not replace a valid backup with a corrupt file during recovery.
                AtomicFile.Save(new XElement("VoiceOffline", new XElement("Voice", Voice), new XElement("Rate", Rate), new XElement("Volume", Volume), new XElement("AutoRead", AutoRead), new XElement("CleanText", CleanText), new XElement("X", X), new XElement("Y", Y)), path, Load(path) != null);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }

    internal static class ReadingText
    {
        internal const int MaximumLength = 100000;
        internal static string Prepare(string text, bool clean)
        {
            if (!clean) return text.Trim();
            text = text.Replace("\r\n", "\n").Replace('\r', '\n').Replace('\u00a0', ' ').Replace("\u200b", "");
            text = Regex.Replace(text, @"(?m)^\s{0,3}(#{1,6}\s+|>\s?|[-*+]\s+)", "");
            text = Regex.Replace(text, @"\[([^\]\n]+)\]\(https?://[^)\s]+\)", "$1");
            text = Regex.Replace(text, @"(?m)^\s*```[^\n]*$", "");
            text = text.Replace("**", "").Replace("__", "").Replace("`", "");
            text = Regex.Replace(text, @"[ \t]+", " ");
            text = Regex.Replace(text, @"\n{3,}", "\n\n");
            return text.Trim();
        }
    }

    internal sealed class ToolbarButton : Button
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Enabled ? ForeColor : Color.FromArgb(135, 152, 171), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(0, 0, Width - 1, Height - 1), ForeColor, BackColor);
        }
    }

    internal sealed class ReaderForm : Form
    {
        private static readonly Color Background = Color.FromArgb(21, 29, 40);
        private static readonly Color Surface = Color.FromArgb(38, 49, 64);
        private static readonly Color Accent = Color.FromArgb(105, 232, 187);
        private static readonly Color Muted = Color.FromArgb(160, 177, 195);
        private readonly SpeechSynthesizer synth = new SpeechSynthesizer();
        private readonly Settings settings;
        private readonly string testDirectory;
        private readonly NotifyIcon tray;
        private readonly Icon enabledIcon, disabledIcon;
        private readonly Button auto, read, stop;
        private readonly Label status, percentage;
        private readonly Panel progress;
        private readonly ToolStripMenuItem autoMenu, pauseMenu;
        private readonly ContextMenuStrip menu;
        private readonly ToolTip tips = new ToolTip { AutoPopDelay = 7000, InitialDelay = 450, ReshowDelay = 150 };
        private readonly System.Windows.Forms.Timer clipboardTimer = new System.Windows.Forms.Timer { Interval = 180 };
        private readonly System.Windows.Forms.Timer settingsTimer = new System.Windows.Forms.Timer { Interval = 650 };
        private readonly string[] voiceNames;
        private uint lastSequence;
        private int attempts, generation, percent, characterCount;
        private bool listener, closing, ready, retryManual, cancelling, paused, disposed;
        private Prompt activePrompt;
        private string activeText, pendingText;
        private string currentState = "ready";
        private Form options;

        public ReaderForm(string testDir, string windowTitle)
        {
            testDirectory = testDir;
            settings = new Settings(testDir ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VoiceOffline"));
            voiceNames = synth.GetInstalledVoices().Where(v => v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName == "en").Select(v => v.VoiceInfo.Name).ToArray();
            if (voiceNames.Length == 0) throw new InvalidOperationException("Máy chưa có giọng tiếng Anh offline. Hãy thêm giọng English trong cài đặt Speech của Windows.");
            if (!voiceNames.Contains(settings.Voice)) settings.Voice = voiceNames[0];
            enabledIcon = MakeIcon(Accent); disabledIcon = MakeIcon(Color.FromArgb(114, 127, 145));
            SuspendLayout();
            Text = windowTitle; Icon = enabledIcon;
            FormBorderStyle = FormBorderStyle.None; TopMost = true; ShowInTaskbar = false;
            AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(60, 18); BackColor = Background; ForeColor = Color.White;
            Font = new Font("Segoe UI", 7); DoubleBuffered = true; KeyPreview = true;
            StartPosition = FormStartPosition.Manual;
            Label grip = new Label { Text = "⋮", AccessibleName = "Kéo để di chuyển", Location = new Point(0, 0), Size = new Size(6, 16), ForeColor = Muted, Font = new Font("Segoe UI", 7), TextAlign = ContentAlignment.MiddleCenter, Cursor = Cursors.SizeAll };
            MouseEventHandler drag = delegate(object sender, MouseEventArgs e)
            { if (e.Button == MouseButtons.Left) { Native.ReleaseCapture(); Native.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); } };
            grip.MouseDown += drag; Controls.Add(grip);
            auto = MakeButton("●", "Tự đọc khi copy", 36, 1, 10, 15, Background, Accent);
            auto.Click += delegate { SetAuto(!settings.AutoRead); };
            Button config = MakeButton("⚙", "Cài đặt", 47, 1, 12, 15, Background, Muted);
            config.Click += delegate { ShowOptions(); };
            read = MakeButton("▶", "Đọc, tạm dừng hoặc tiếp tục", 6, 1, 15, 15, Accent, Background);
            read.Click += delegate { if (activePrompt != null && !cancelling) TogglePause(); else RequestClipboard(true); };
            stop = MakeButton("■", "Dừng đọc", 22, 1, 13, 15, Surface, Color.White);
            stop.Click += delegate { Stop(); };
            status = new Label { Text = IdleLabel, Visible = false, AccessibleName = "Trạng thái đọc" };
            percentage = new Label { Visible = false, AccessibleName = "Tiến độ đọc" };
            Panel track = new Panel { Location = new Point(1, 17), Size = new Size(58, 1), BackColor = Surface, Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom };
            progress = new Panel { Dock = DockStyle.Left, Width = 0, BackColor = Accent };
            track.Controls.Add(progress); Controls.Add(track); Controls.Add(status); Controls.Add(percentage);
            tips.SetToolTip(grip, "Kéo để di chuyển · Chuột phải để ẩn hoặc thoát");
            tips.SetToolTip(read, "Đọc văn bản vừa copy, kể cả khi Tự đọc đang tắt");
            tips.SetToolTip(stop, "Dừng và hủy lượt đang chờ · Esc khi thanh có tiêu điểm");
            tips.SetToolTip(auto, "Bật / tắt tự đọc khi copy · Xanh = bật");
            tips.SetToolTip(config, "Giọng, tốc độ, âm lượng và cách đọc");
            menu = new ContextMenuStrip();
            autoMenu = new ToolStripMenuItem("Tự đọc khi copy");
            autoMenu.Click += delegate { SetAuto(!settings.AutoRead); };
            pauseMenu = new ToolStripMenuItem("Tạm dừng"); pauseMenu.Click += delegate { TogglePause(); };
            menu.Items.Add("Hiện thanh đọc", null, delegate { ShowToolbar(); });
            menu.Items.Add("Ẩn thanh đọc", null, delegate { Hide(); });
            menu.Items.Add("Đọc lại clipboard", null, delegate { RequestClipboard(true); });
            menu.Items.Add(autoMenu); menu.Items.Add(pauseMenu);
            menu.Items.Add("Dừng đọc", null, delegate { Stop(); });
            menu.Items.Add("Cài đặt…", null, delegate { ShowOptions(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Thoát", null, delegate { closing = true; Close(); });
            ContextMenuStrip = menu;
            tray = new NotifyIcon { Icon = enabledIcon, Visible = testDir == null, ContextMenuStrip = menu };
            tray.MouseClick += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) SetAuto(!settings.AutoRead); };
            UpdateAutoControls(); UpdatePlaybackControls();
            clipboardTimer.Tick += delegate { clipboardTimer.Stop(); if (settings.AutoRead || retryManual) ReadClipboard(retryManual); };
            settingsTimer.Tick += delegate { settingsTimer.Stop(); SaveSettings(); };
            Move += delegate { if (ready && WindowState == FormWindowState.Normal) QueueSettingsSave(); };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (!closing && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
                else SaveSettings();
            };
            synth.SpeakProgress += OnSpeechProgress; synth.SpeakCompleted += OnSpeechCompleted;
            ResumeLayout(false); PerformLayout();
        }
        private string IdleLabel { get { return settings.AutoRead ? "Sẵn sàng · Copy chữ tiếng Anh để nghe" : "Tự đọc đã tắt · Bấm Đọc để nghe"; } }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        { get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x80; return cp; } }
        private Button MakeButton(string text, string accessibleName, int x, int y, int width, int height, Color background, Color foreground)
        {
            Button button = new ToolbarButton { Text = text, AccessibleName = accessibleName, Location = new Point(x, y), Size = new Size(width, height), FlatStyle = FlatStyle.Flat, BackColor = background, ForeColor = foreground, Cursor = Cursors.Hand, UseVisualStyleBackColor = false };
            button.FlatAppearance.BorderSize = 0; button.FlatAppearance.MouseOverBackColor = background == Accent ? Color.FromArgb(149, 245, 210) : Color.FromArgb(55, 70, 88);
            Controls.Add(button); return button;
        }
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.Right - Width - 24, area.Top + 85);
            if (settings.X != -1 || settings.Y != -1) Location = new Point(settings.X, settings.Y);
            KeepOnScreen();
            lastSequence = Native.GetClipboardSequenceNumber();
            listener = Native.AddClipboardFormatListener(Handle);
            if (!listener) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            ready = true; SaveSettings();
            if (testDirectory != null) File.WriteAllText(Path.Combine(testDirectory, "ready.txt"), Handle.ToInt64().ToString());
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x031D)
            {
                uint sequence = Native.GetClipboardSequenceNumber();
                if (sequence != lastSequence)
                {
                    lastSequence = sequence; attempts = 0; retryManual = false; clipboardTimer.Stop();
                    if (settings.AutoRead) clipboardTimer.Start();
                }
            }
            else if (m.Msg == Native.ShowToolbarMessage) ShowToolbar();
            else if (m.Msg == Native.ExitMessage) { closing = true; Close(); return; }
            else if (m.Msg == 0x0010 && !closing) { Hide(); return; }
            else if (m.Msg == 0x007E && ready) PostToUi(KeepOnScreen);
            else if (m.Msg == Native.TestCaptureMessage && testDirectory != null) CapturePreviews();
            base.WndProc(ref m);
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Stop(); return true; }
            if (keyData == Keys.Space && activePrompt != null) { TogglePause(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        private void KeepOnScreen()
        {
            Rectangle area = Screen.FromRectangle(Bounds).WorkingArea;
            Location = new Point(Math.Max(area.Left, Math.Min(Left, area.Right - Width)), Math.Max(area.Top, Math.Min(Top, area.Bottom - Height)));
        }
        private void ShowToolbar() { KeepOnScreen(); Show(); WindowState = FormWindowState.Normal; Activate(); }
        private void QueueSettingsSave() { settingsTimer.Stop(); settingsTimer.Start(); }
        private void SaveSettings()
        {
            settings.X = Left; settings.Y = Top;
            if (!settings.Save()) tips.SetToolTip(status, "Chưa lưu được cài đặt. Kiểm tra dung lượng và quyền ghi thư mục cá nhân.");
        }
        private void UpdateAutoControls()
        {
            auto.ForeColor = settings.AutoRead ? Accent : Muted;
            auto.AccessibleDescription = settings.AutoRead ? "Đang bật" : "Đang tắt";
            autoMenu.Checked = settings.AutoRead;
            tray.Icon = settings.AutoRead ? enabledIcon : disabledIcon;
            tray.Text = "Voice Offline · Tự đọc " + (settings.AutoRead ? "BẬT" : "TẮT");
        }
        private void SetAuto(bool enabled)
        {
            settings.AutoRead = enabled; UpdateAutoControls();
            clipboardTimer.Stop(); retryManual = false; attempts = 0; lastSequence = Native.GetClipboardSequenceNumber();
            if (!enabled) Stop();
            QueueSettingsSave();
            if (activePrompt == null || cancelling) SetStatus(IdleLabel, enabled ? "enabled" : "disabled", 0);
        }
        private void RequestClipboard(bool manual) { attempts = 0; retryManual = manual; ReadClipboard(manual); }
        private void ReadClipboard(bool manual)
        {
            clipboardTimer.Stop();
            try
            {
                // Never write or clear clipboard. Unicode text only; file copies are ignored.
                if (!Clipboard.ContainsText(TextDataFormat.UnicodeText) || Clipboard.ContainsFileDropList())
                { retryManual = false; if (manual) { Stop(); SetStatus("Hãy copy văn bản tiếng Anh trước", "no-text", 0); } return; }
                string text = Clipboard.GetText(TextDataFormat.UnicodeText);
                lastSequence = Native.GetClipboardSequenceNumber(); retryManual = false; attempts = 0;
                if (text.Length > ReadingText.MaximumLength)
                { Stop(); SetStatus("Đoạn quá dài · Hãy copy dưới 100.000 ký tự", "too-long", 0); return; }
                text = ReadingText.Prepare(text, settings.CleanText);
                if (text.Length == 0) { if (manual) { Stop(); SetStatus("Hãy copy văn bản tiếng Anh trước", "no-text", 0); } return; }
                Speak(text);
            }
            catch (ExternalException)
            {
                retryManual = manual;
                if (++attempts < 10 && (settings.AutoRead || manual)) clipboardTimer.Start();
                else { retryManual = false; SetStatus("Clipboard đang bận · Bấm Đọc để thử lại", "busy", 0); }
            }
            catch (Exception) { Stop(); SetStatus("Không đọc được clipboard · Hãy copy lại", "error", 0); }
        }
        private void Speak(string text)
        {
            // Only the latest request survives. Wait for cancellation before changing voice/output.
            pendingText = text; percent = 0; RenderProgress();
            SetStatus("Đang chuẩn bị đọc…", "queued", text.Length);
            if (activePrompt != null) CancelActive(); else StartPending();
            UpdatePlaybackControls();
        }
        private void StartPending()
        {
            if (pendingText == null || disposed) return;
            activeText = pendingText; pendingText = null; cancelling = false; paused = false; percent = 0;
            try
            {
                synth.SelectVoice(settings.Voice); synth.Rate = settings.Rate; synth.Volume = settings.Volume;
                ++generation;
                if (testDirectory != null) synth.SetOutputToWaveFile(Path.Combine(testDirectory, "speech-" + generation + ".wav"));
                else synth.SetOutputToDefaultAudioDevice();
                activePrompt = new Prompt(activeText); synth.SpeakAsync(activePrompt);
                SetStatus("Đang đọc · " + activeText.Length.ToString("N0") + " ký tự", "speaking", activeText.Length);
            }
            catch (Exception)
            { activePrompt = null; activeText = null; SetStatus("Không phát được · Kiểm tra giọng hoặc loa", "error", 0); }
            UpdatePlaybackControls(); RenderProgress();
        }
        private void CancelActive()
        {
            if (activePrompt == null || cancelling) return;
            cancelling = true; synth.SpeakAsyncCancelAll();
            if (synth.State == SynthesizerState.Paused) synth.Resume();
            paused = false;
        }
        private void TogglePause()
        {
            if (activePrompt == null || cancelling) return;
            try
            {
                if (paused) { synth.Resume(); paused = false; SetStatus("Đang đọc · " + activeText.Length.ToString("N0") + " ký tự", "speaking", activeText.Length); }
                else { synth.Pause(); paused = true; SetStatus("Đã tạm dừng · Bấm Tiếp tục để nghe", "paused", activeText.Length); }
                UpdatePlaybackControls();
            }
            catch (InvalidOperationException) { Stop(); SetStatus("Chưa thể tạm dừng · Bấm Đọc để thử lại", "error", 0); }
        }
        private void Stop()
        {
            clipboardTimer.Stop(); retryManual = false; attempts = 0; pendingText = null;
            lastSequence = Native.GetClipboardSequenceNumber();
            CancelActive(); percent = 0;
            SetStatus("Đã dừng · Sẵn sàng cho đoạn tiếp theo", "stopped", 0);
            UpdatePlaybackControls(); RenderProgress();
        }
        private void OnSpeechProgress(object sender, SpeakProgressEventArgs e)
        {
            PostToUi(delegate
            {
                if (e.Prompt != activePrompt || cancelling || paused || String.IsNullOrEmpty(activeText)) return;
                int next = Math.Min(99, (int)(100L * (e.CharacterPosition + e.CharacterCount) / activeText.Length));
                if (next <= percent) return;
                percent = next; RenderProgress(); WriteTestState();
            });
        }
        private void OnSpeechCompleted(object sender, SpeakCompletedEventArgs e)
        {
            PostToUi(delegate
            {
                if (e.Prompt != activePrompt) return;
                bool wasCancelled = cancelling || e.Cancelled;
                int count = activeText == null ? 0 : activeText.Length;
                activePrompt = null; activeText = null; cancelling = false; paused = false;
                if (testDirectory != null) synth.SetOutputToNull();
                if (pendingText != null) { StartPending(); return; }
                if (!wasCancelled)
                {
                    percent = e.Error == null ? 100 : 0;
                    SetStatus(e.Error == null ? "Đọc xong · Copy đoạn mới để nghe tiếp" : "Lỗi âm thanh · Kiểm tra thiết bị phát", e.Error == null ? "completed" : "error", count);
                }
                UpdatePlaybackControls(); RenderProgress();
            });
        }
        private void PostToUi(Action action)
        {
            if (disposed || IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)delegate { if (!disposed && !IsDisposed) action(); }); }
            catch (InvalidOperationException) { }
        }
        private void UpdatePlaybackControls()
        {
            bool active = activePrompt != null && !cancelling;
            read.Text = active ? (paused ? "▷" : "Ⅱ") : "▶";
            read.AccessibleName = active ? (paused ? "Tiếp tục đọc" : "Tạm dừng đọc") : "Đọc clipboard";
            tips.SetToolTip(read, active ? (paused ? "Tiếp tục tại vị trí đang nghe · Space" : "Tạm dừng · Space khi thanh có tiêu điểm") : status.Text + "\nĐọc clipboard");
            pauseMenu.Enabled = active; pauseMenu.Text = paused ? "Tiếp tục" : "Tạm dừng";
            // Stop remains available during the clipboard debounce, before speech starts.
            stop.Enabled = true;
        }
        private void RenderProgress()
        {
            progress.Width = (int)(progress.Parent.ClientSize.Width * percent / 100.0);
            percentage.Text = percent > 0 || currentState == "speaking" || currentState == "paused" ? percent + "%" : "";
            progress.BackColor = paused ? Color.FromArgb(255, 206, 120) : Accent;
        }
        private void SetStatus(string label, string state, int count)
        {
            currentState = state; characterCount = count; status.Text = label;
            status.ForeColor = state == "error" || state == "busy" || state == "too-long" ? Color.FromArgb(255, 192, 137) : Muted;
            tips.SetToolTip(read, label + "\nBấm để đọc clipboard"); tips.SetToolTip(this, label);
            string trayLabel = "Voice Offline · " + label;
            tray.Text = trayLabel.Length > 63 ? trayLabel.Substring(0, 63) : trayLabel;
            RenderProgress(); WriteTestState();
        }
        private void WriteTestState()
        {
            if (testDirectory == null) return;
            // The observer retries partial snapshots. Avoid replacing an open Windows file
            // hundreds of times per second when rendering speech to a WAV in test mode.
            using (FileStream stream = new FileStream(Path.Combine(testDirectory, "state.xml"), FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                new XElement("State", new XAttribute("status", currentState), new XAttribute("characters", characterCount), new XAttribute("voice", settings.Voice), new XAttribute("progress", percent), new XAttribute("generation", generation), new XAttribute("auto", settings.AutoRead)).Save(stream);
        }
        private void ShowOptions()
        {
            if (options != null && !options.IsDisposed) { options.Show(); options.Activate(); return; }
            options = new Form { Text = "Voice Offline — Cài đặt", Icon = enabledIcon, ClientSize = new Size(448, 440), Font = new Font("Segoe UI", 10), BackColor = Color.FromArgb(248, 250, 252), ForeColor = Color.FromArgb(32, 47, 63), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen, TopMost = true, AutoScaleDimensions = new SizeF(96, 96), AutoScaleMode = AutoScaleMode.Dpi };
            options.Controls.Add(new Label { Text = "Nghe theo cách của bạn", Location = new Point(22, 18), AutoSize = true, Font = new Font("Segoe UI", 15, FontStyle.Bold) });
            options.Controls.Add(new Label { Text = "Tiếng Anh · Giọng có sẵn trên máy · Hoàn toàn offline", Location = new Point(23, 53), AutoSize = true, ForeColor = Color.FromArgb(92, 108, 126), Font = new Font("Segoe UI", 9) });
            options.Controls.Add(new Label { Text = "Giọng đọc", Location = new Point(22, 91), AutoSize = true });
            ComboBox voices = new ComboBox { Name = "Voice", AccessibleName = "Giọng tiếng Anh offline", Location = new Point(22, 117), Width = 403, DropDownStyle = ComboBoxStyle.DropDownList };
            voices.Items.AddRange(voiceNames); voices.SelectedItem = settings.Voice;
            voices.SelectedIndexChanged += delegate { settings.Voice = (string)voices.SelectedItem; QueueSettingsSave(); };
            options.Controls.Add(voices);
            Label rateLabel = new Label { Text = RateLabel(settings.Rate), Location = new Point(22, 164), AutoSize = true };
            TrackBar rate = new TrackBar { Name = "Rate", AccessibleName = "Tốc độ đọc", Location = new Point(17, 190), Width = 410, Minimum = -10, Maximum = 10, Value = settings.Rate, TickFrequency = 2, Height = 40 };
            rate.ValueChanged += delegate { settings.Rate = rate.Value; synth.Rate = rate.Value; rateLabel.Text = RateLabel(settings.Rate); QueueSettingsSave(); };
            options.Controls.Add(rateLabel); options.Controls.Add(rate);
            Label volumeLabel = new Label { Text = "Âm lượng: " + settings.Volume + "%", Location = new Point(22, 238), AutoSize = true };
            TrackBar volume = new TrackBar { Name = "Volume", AccessibleName = "Âm lượng", Location = new Point(17, 264), Width = 410, Minimum = 0, Maximum = 100, Value = settings.Volume, TickFrequency = 10, LargeChange = 10, Height = 40 };
            volume.ValueChanged += delegate { settings.Volume = volume.Value; synth.Volume = volume.Value; volumeLabel.Text = "Âm lượng: " + settings.Volume + "%"; QueueSettingsSave(); };
            options.Controls.Add(volumeLabel); options.Controls.Add(volume);
            CheckBox clean = new CheckBox { Name = "CleanText", Text = "Bỏ ký hiệu Markdown khi đọc", Location = new Point(24, 311), Size = new Size(385, 27), Checked = settings.CleanText };
            clean.CheckedChanged += delegate { settings.CleanText = clean.Checked; QueueSettingsSave(); }; options.Controls.Add(clean);
            options.Controls.Add(new Label { Text = "Dễ nghe hơn khi copy từ ChatGPT. Clipboard giữ nguyên.", Location = new Point(24, 340), Size = new Size(402, 23), Font = new Font("Segoe UI", 8), ForeColor = Color.FromArgb(92, 108, 126) });
            Button sample = new Button { Text = "▶ Nghe thử", Location = new Point(22, 383), Size = new Size(120, 36), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(21, 92, 72), ForeColor = Color.White };
            sample.FlatAppearance.BorderSize = 0;
            sample.Click += delegate { clipboardTimer.Stop(); retryManual = false; Speak("Hello! Take your time. Copy some English text, and I will read it aloud for you."); };
            Button reset = new Button { Text = "Mặc định", Location = new Point(153, 383), Size = new Size(120, 36) };
            reset.Click += delegate { rate.Value = -1; volume.Value = 100; clean.Checked = true; voices.SelectedItem = voiceNames.Contains("Microsoft Zira Desktop") ? "Microsoft Zira Desktop" : voiceNames[0]; };
            Button done = new Button { Text = "Xong", Location = new Point(307, 383), Size = new Size(118, 36), DialogResult = DialogResult.OK };
            done.Click += delegate { options.Close(); };
            options.Controls.Add(sample); options.Controls.Add(reset); options.Controls.Add(done);
            options.AcceptButton = done; options.CancelButton = done;
            options.FormClosed += delegate { settingsTimer.Stop(); SaveSettings(); };
            tips.SetToolTip(voices, "Giọng mới áp dụng từ lượt đọc tiếp theo"); options.Show();
        }
        private static string RateLabel(int value)
        { return "Tốc độ: " + (value > 0 ? "+" : "") + value + (value == 0 ? " · Bình thường" : value < 0 ? " · Chậm hơn" : " · Nhanh hơn"); }
        private void CapturePreviews()
        {
            using (Bitmap bitmap = new Bitmap(Width, Height))
            { DrawToBitmap(bitmap, new Rectangle(Point.Empty, Size)); bitmap.Save(Path.Combine(testDirectory, "toolbar-preview.png")); }
            if (options != null && !options.IsDisposed)
                using (Bitmap bitmap = new Bitmap(options.Width, options.Height))
                { options.DrawToBitmap(bitmap, new Rectangle(Point.Empty, options.Size)); bitmap.Save(Path.Combine(testDirectory, "settings-preview.png")); }
        }
        private static Icon MakeIcon(Color color)
        {
            using (Bitmap image = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(image))
            using (SolidBrush background = new SolidBrush(color))
            using (Pen pen = new Pen(Background, 2.4f))
            using (SolidBrush foreground = new SolidBrush(Background))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.Transparent); g.FillEllipse(background, 1, 1, 30, 30);
                g.FillPolygon(foreground, new[] { new Point(6, 12), new Point(11, 12), new Point(17, 7), new Point(17, 25), new Point(11, 20), new Point(6, 20) });
                g.DrawArc(pen, 14, 10, 10, 12, -65, 130); g.DrawArc(pen, 15, 6, 14, 20, -65, 130);
                IntPtr handle = image.GetHicon();
                try { return (Icon)Icon.FromHandle(handle).Clone(); } finally { Native.DestroyIcon(handle); }
            }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing && !disposed)
            {
                disposed = true; pendingText = null;
                if (listener) { Native.RemoveClipboardFormatListener(Handle); listener = false; }
                clipboardTimer.Dispose(); settingsTimer.Dispose();
                if (options != null) options.Dispose();
                if (tray != null) { tray.Visible = false; tray.Dispose(); }
                synth.SpeakProgress -= OnSpeechProgress; synth.SpeakCompleted -= OnSpeechCompleted;
                synth.SpeakAsyncCancelAll(); if (synth.State == SynthesizerState.Paused) synth.Resume(); synth.Dispose();
                tips.Dispose(); if (menu != null) menu.Dispose();
                if (enabledIcon != null) enabledIcon.Dispose(); if (disabledIcon != null) disabledIcon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
    internal static class Native
    {
        internal const int ShowToolbarMessage = 0x8001, ExitMessage = 0x8002, TestCaptureMessage = 0x8003;
        [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
        [DllImport("user32.dll", SetLastError = true)] internal static extern bool AddClipboardFormatListener(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool RemoveClipboardFormatListener(IntPtr window);
        [DllImport("user32.dll")] internal static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")] internal static extern bool ReleaseCapture();
        [DllImport("user32.dll")] internal static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr icon);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr FindWindow(string cls, string title);
    }
}
