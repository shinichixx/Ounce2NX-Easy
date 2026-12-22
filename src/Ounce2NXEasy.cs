// Ounce2NX Easy - a one-window Windows front end for Ounce2NX
// (https://github.com/traumzip/Ounce2NX). It sets up WSL2 + Ubuntu, installs
// the official Ounce2NX release inside it, and runs every step (NUP -> dump ->
// title NSP -> shader pack -> movie pack -> copy to the SD card) with
// Ounce2NX's own engine. Build: see build.sh. Targets .NET Framework 4.x,
// which ships with Windows 10 and 11.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("Ounce2NX Easy")]
[assembly: AssemblyProduct("Ounce2NX Easy")]
[assembly: AssemblyDescription("Windows front end for Ounce2NX")]
[assembly: AssemblyVersion("1.1.1.0")]
[assembly: AssemblyFileVersion("1.1.1.0")]

namespace Ounce2NXEasy
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            try { if (Environment.OSVersion.Version.Major >= 6) SetProcessDPIAware(); } catch { }
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => Crash.Report(e.Exception, false);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Crash.Report(e.ExceptionObject as Exception, true);
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
            catch (Exception e) { Crash.Report(e, true); }
        }
    }

    // ------------------------------------------------------------------ crashes
    static class Crash
    {
        public static string Dir
        {
            get
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ounce2NX-Easy");
                try { Directory.CreateDirectory(d); } catch { }
                return d;
            }
        }
        static int shown;
        public static void Report(Exception e, bool fatal)
        {
            string text = "Ounce2NX Easy 1.1.1 - " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" +
                          Environment.OSVersion + ", .NET " + Environment.Version + ", " + (Environment.Is64BitProcess ? "64" : "32") + "-bit\r\n" +
                          (fatal ? "FATAL\r\n" : "") + (e == null ? "(no exception)" : e.ToString()) + "\r\n\r\n";
            string file = Path.Combine(Dir, "crash.txt");
            try { File.AppendAllText(file, text); } catch { }
            if (Interlocked.Increment(ref shown) > 3) return;
            try
            {
                MessageBox.Show("Ounce2NX Easy hit an error" + (fatal ? " and must close" : " (it keeps running)") + ":\n\n" +
                                (e == null ? "?" : e.GetType().Name + ": " + e.Message) + "\n\nDetails saved to:\n" + file +
                                "\n\nPlease send that file (or a screenshot of this box) to Claude.",
                                "Ounce2NX Easy", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }
    }

    // ---------------------------------------------------------------- settings
    class Settings
    {
        readonly string path;
        readonly Dictionary<string, string> v = new Dictionary<string, string>();
        public Settings(string path)
        {
            this.path = path;
            try
            {
                foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) v[line.Substring(0, i)] = line.Substring(i + 1);
                }
            }
            catch { }
        }
        public string this[string k]
        {
            get { string s; return v.TryGetValue(k, out s) ? s : ""; }
            set { v[k] = value ?? ""; }
        }
        public void Save()
        {
            try
            {
                var sb = new StringBuilder();
                foreach (var kv in v) sb.Append(kv.Key).Append('=').Append(kv.Value).Append('\n');
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }
    }

    // --------------------------------------------------------------------- WSL
    static class Wsl
    {
        public static string Exe
        {
            get
            {
                string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                string a = Path.Combine(win, "Sysnative", "wsl.exe");      // a 32-bit process
                if (File.Exists(a)) return a;
                return Path.Combine(Environment.SystemDirectory, "wsl.exe");
            }
        }

        // Windows command-line quoting (CommandLineToArgvW rules).
        public static string Quote(string a)
        {
            if (a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '"', '\n' }) < 0) return a;
            var sb = new StringBuilder("\"");
            int bs = 0;
            foreach (char c in a)
            {
                if (c == '\\') { bs++; continue; }
                if (c == '"') { sb.Append('\\', bs * 2 + 1).Append('"'); bs = 0; continue; }
                sb.Append('\\', bs).Append(c); bs = 0;
            }
            sb.Append('\\', bs * 2).Append('"');
            return sb.ToString();
        }

        public static string Join(IEnumerable<string> args)
        {
            var parts = new List<string>();
            foreach (var a in args) parts.Add(Quote(a));
            return string.Join(" ", parts.ToArray());
        }

        // Runs wsl.exe and returns (exit code, output), for quick queries.
        public static int Query(string args, out string output, int timeoutMs = 20000)
        {
            output = "";
            try
            {
                var psi = new ProcessStartInfo(Exe, args)
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
                };
                psi.EnvironmentVariables["WSL_UTF8"] = "1";
                using (var p = Process.Start(psi))
                {
                    var err = p.StandardError.ReadToEndAsync();
                    string o = p.StandardOutput.ReadToEnd();
                    if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } return -1; }
                    output = (o + err.Result).Replace("\0", "");
                    return p.ExitCode;
                }
            }
            catch (Exception e) { output = e.Message; return -2; }
        }

        public class Distro { public string Name; public int Version; public bool Default; }

        public static List<Distro> List(out bool wslPresent)
        {
            var list = new List<Distro>();
            wslPresent = File.Exists(Exe);
            if (!wslPresent) return list;
            string o;
            int rc = Query("-l -v", out o);
            if (rc != 0) { wslPresent = !o.ToLower().Contains("--install"); return list; }
            foreach (var raw in o.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("NAME")) continue;
                bool def = line.StartsWith("*");
                if (def) line = line.Substring(1).Trim();
                var cols = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (cols.Length < 3) continue;
                int ver; int.TryParse(cols[cols.Length - 1], out ver);
                string name = string.Join(" ", cols, 0, cols.Length - 2);
                list.Add(new Distro { Name = name, Version = ver, Default = def });
            }
            return list;
        }
    }

    // A wsl.exe run with its output streamed line by line to the UI thread.
    class Run
    {
        Process p;
        public bool Running { get { return p != null && !p.HasExited; } }

        public void Start(Control ui, string distro, bool root, string script, IList<string> args,
                          Action<string> onLine, Action<int> onExit)
        {
            var a = new List<string> { "-d", distro };
            if (root) { a.Add("-u"); a.Add("root"); }
            a.AddRange(new[] { "--cd", "~", "--exec", "bash", "-c",
                               "exec bash \"$(wslpath -a \"$0\")\" \"$@\"", script });
            a.AddRange(args);
            var psi = new ProcessStartInfo(Wsl.Exe, Wsl.Join(a))
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            psi.EnvironmentVariables["WSL_UTF8"] = "1";
            p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            Action<string> safeLine = l => { try { onLine(l); } catch (Exception x) { Crash.Report(x, false); } };
            Action<int> safeExit = c => { try { onExit(c); } catch (Exception x) { Crash.Report(x, false); } };
            DataReceivedEventHandler h = (s, e) =>
            {
                if (e.Data == null) return;
                string line = e.Data.Replace("\0", "");
                try { ui.BeginInvoke(safeLine, line); } catch { }
            };
            p.OutputDataReceived += h;
            p.ErrorDataReceived += h;
            var proc = p;
            p.Exited += (s, e) =>
            {
                int code = -1;
                try { proc.WaitForExit(); code = proc.ExitCode; } catch { }   // drains the output first
                try { ui.BeginInvoke(safeExit, code); } catch { }
            };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
        }

        public void Kill() { try { if (Running) p.Kill(); } catch { } }
    }

    // ----------------------------------------------------------------- the UI
    class MainForm : Form
    {
        static readonly Color Red = Color.FromArgb(230, 0, 18);
        static readonly Color Ink = Color.FromArgb(32, 33, 36);
        static readonly Color Muted = Color.FromArgb(95, 99, 104);
        static readonly Color Panel = Color.FromArgb(248, 249, 250);
        static readonly Color Ok = Color.FromArgb(24, 128, 56);
        static readonly Color Warn = Color.FromArgb(178, 106, 0);
        static readonly Color Bad = Color.FromArgb(197, 34, 31);

        readonly string appDir, scriptPath;
        readonly Settings cfg;
        readonly Run run = new Run();
        readonly JavaScriptSerializer json = new JavaScriptSerializer();

        string distro = "";
        bool wslOk, appOk, busy;
        string installedTag = "", lastNspWindows = "", lastError = "";
        double wslMemGib;

        Label setupStatus, stepLabel, detailLabel, gameNote;
        Button btnSetup, btnInstallWsl, btnMemory, btnGui, btnConvert, btnStop, btnOpen;
        ComboBox cmbGame, cmbDrive;
        TextBox txtNup, txtKeys, txtIcon, txtFolder, txtFtp, log;
        RadioButton rbCard, rbFolder, rbFtp;
        CheckBox chkMovies;
        ProgressBar barSteps, barTask;
        readonly List<GameItem> games = new List<GameItem>();

        class GameItem
        {
            public string Folder, Name, Versions; public bool Modules, Experimental, Overclock;
            public override string ToString()
            {
                var s = Name;
                if (Versions.Length > 0) s += "   (update " + Versions + ")";
                if (Experimental) s += "   [experimental]";
                return s;
            }
        }

        public MainForm()
        {
            appDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ounce2NX-Easy");
            Directory.CreateDirectory(appDir);
            scriptPath = Path.Combine(appDir, "o2n-easy.sh");
            cfg = new Settings(Path.Combine(appDir, "settings.ini"));
            try { File.AppendAllText(Path.Combine(appDir, "activity.log"), "\r\n=== started " + DateTime.Now + " (1.1.1) ===\r\n"); } catch { }
            WriteScript();
            BuildUi();
            Load += (s, e) => { var wa = Screen.FromControl(this).WorkingArea; if (Height > wa.Height - 20) { Height = wa.Height - 20; Top = wa.Top + 10; } };
            Shown += (s, e) => Detect(true);
            FormClosing += OnClosing;
        }

        void WriteScript()
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("o2n-easy.sh"))
            using (var r = new StreamReader(s, Encoding.UTF8))
            {
                string text = r.ReadToEnd().Replace("\r\n", "\n");
                File.WriteAllText(scriptPath, text, new UTF8Encoding(false));
            }
        }

        // ------------------------------------------------------------ layout
        Font F(float size, FontStyle st = FontStyle.Regular) { return new Font("Segoe UI", size, st); }

        void BuildUi()
        {
            Text = "Ounce2NX Easy";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Font = F(9.5f);
            BackColor = Color.White;
            ForeColor = Ink;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            ClientSize = new Size(800, 860);
            MinimumSize = new Size(760, 700);
            StartPosition = FormStartPosition.CenterScreen;

            header = new Smooth { Dock = DockStyle.Top, Height = 78 };
            header.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var r = header.ClientRectangle;
                if (r.Width < 1 || r.Height < 1) return;
                using (var br = new LinearGradientBrush(r, Red, Color.FromArgb(150, 0, 12), 0f))
                    g.FillRectangle(br, r);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                float k = r.Height / 78f;
                float x = colLeft + 4 * k;
                using (var f1 = F(17f, FontStyle.Bold)) g.DrawString("Ounce2NX Easy", f1, Brushes.White, x, 12 * k);
                using (var f2 = F(9.5f))
                using (var b2 = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
                    g.DrawString("Your Switch 2 game dump (.nup)  \u2192  a title for your modded Switch 1. No terminal needed.",
                                 f2, b2, x + 2 * k, 46 * k);
            };

            body = new Smooth { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White };
            int W = 736;

            // 1. PC setup
            var g1 = Card("1   PC setup", W, 128);
            setupStatus = new Label { Left = 16, Top = 34, Width = W - 32, Height = 54, ForeColor = Muted, Text = "Checking this PC\u2026" };
            btnSetup = Btn("Set up / Update", 16, 90, 150, true);
            btnSetup.Click += (s, e) => DoSetup(false);
            btnInstallWsl = Btn("Install WSL + Ubuntu", 174, 90, 170, false);
            btnInstallWsl.Click += (s, e) => InstallWsl();
            btnMemory = Btn("More memory for WSL", 352, 90, 170, false);
            btnMemory.Click += (s, e) => MoreMemory();
            btnGui = Btn("Open official app", 530, 90, 150, false);
            btnGui.Click += (s, e) => OpenGui();
            g1.Controls.AddRange(new Control[] { setupStatus, btnSetup, btnInstallWsl, btnMemory, btnGui });

            // 2. Files
            var g2 = Card("2   Your files", W, 232);
            g2.Controls.Add(Lbl("Game", 16, 38));
            cmbGame = new ComboBox { Left = 120, Top = 34, Width = W - 136, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbGame.SelectedIndexChanged += (s, e) => GameChanged();
            gameNote = new Label { Left = 120, Top = 62, Width = W - 136, Height = 20, ForeColor = Muted, Font = F(8.5f) };
            g2.Controls.Add(Lbl("NUP file", 16, 92));
            txtNup = new TextBox { Left = 120, Top = 88, Width = W - 236, Text = cfg["nup"] };
            var bNup = Btn("Browse\u2026", W - 106, 86, 90, false);
            bNup.Click += (s, e) => Pick(txtNup, "Switch 2 NUP dump (*.nup)|*.nup|All files (*.*)|*.*");
            g2.Controls.Add(Lbl("prod.keys", 16, 130));
            txtKeys = new TextBox { Left = 120, Top = 126, Width = W - 236, Text = cfg["keys"] };
            var bKeys = Btn("Browse\u2026", W - 106, 124, 90, false);
            bKeys.Click += (s, e) => Pick(txtKeys, "Keys (*.keys;*.txt)|*.keys;*.txt|All files (*.*)|*.*");
            g2.Controls.Add(Lbl("Icon", 16, 168));
            txtIcon = new TextBox { Left = 120, Top = 164, Width = W - 336, Text = cfg["icon"] };
            var bIcon = Btn("Picture\u2026", W - 206, 162, 90, false);
            bIcon.Click += (s, e) => Pick(txtIcon, "Pictures (*.png;*.jpg;*.jpeg;*.bmp;*.webp)|*.png;*.jpg;*.jpeg;*.bmp;*.webp|All files (*.*)|*.*");
            var bIconOwn = Btn("Game's own", W - 106, 162, 90, false);
            bIconOwn.Click += (s, e) => txtIcon.Text = "";
            var iconHint = new Label { Left = 120, Top = 192, Width = W - 136, Height = 34, ForeColor = Muted, Font = F(8.5f),
                Text = "HOME menu picture. Leave it empty to use the game's own icon from the NUP, or pick any picture (it is cropped to a square)." };
            g2.Controls.AddRange(new Control[] { cmbGame, gameNote, txtNup, bNup, txtKeys, bKeys, txtIcon, bIcon, bIconOwn, iconHint });

            // 3. Destination
            var g3 = Card("3   Send to the Switch", W, 196);
            rbCard = new RadioButton { Left = 16, Top = 36, Width = 180, Text = "SD card in a card reader" };
            cmbDrive = new ComboBox { Left = 220, Top = 34, Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
            var bRefresh = Btn("Refresh", 490, 32, 80, false);
            bRefresh.Click += (s, e) => FillDrives();
            rbFolder = new RadioButton { Left = 16, Top = 72, Width = 200, Text = "A folder (copy to SD later)" };
            txtFolder = new TextBox { Left = 220, Top = 70, Width = W - 336, Text = cfg["folder"] };
            var bFolder = Btn("Browse\u2026", W - 106, 68, 90, false);
            bFolder.Click += (s, e) => PickFolder(txtFolder);
            rbFtp = new RadioButton { Left = 16, Top = 108, Width = 200, Text = "Wi-Fi (FTP app on Switch)" };
            txtFtp = new TextBox { Left = 220, Top = 106, Width = 260, Text = cfg["ftp"] };
            var ftpHint = new Label { Left = 490, Top = 109, Width = 250, ForeColor = Muted, Font = F(8.5f), Text = "IP:port, e.g. 192.168.1.50:5000" };
            chkMovies = new CheckBox { Left = 16, Top = 146, Width = W - 32, Checked = cfg["movies"] != "0",
                Text = "Re-encode the game's movies for the Switch 1 (recommended; uses ffmpeg)" };
            g3.Controls.AddRange(new Control[] { rbCard, cmbDrive, bRefresh, rbFolder, txtFolder, bFolder, rbFtp, txtFtp, ftpHint, chkMovies });
            switch (cfg["via"]) { case "folder": rbFolder.Checked = true; break; case "ftp": rbFtp.Checked = true; break; default: rbCard.Checked = true; break; }
            FillDrives();

            // 4. Convert
            var g4 = Card("4   Convert", W, 150);
            btnConvert = new Button
            {
                Left = 16, Top = 34, Width = 200, Height = 44, Text = "Convert", Font = F(12f, FontStyle.Bold),
                BackColor = Red, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand
            };
            btnConvert.FlatAppearance.BorderSize = 0;
            btnConvert.Click += (s, e) => DoConvert();
            btnStop = Btn("Stop", 226, 40, 90, false);
            btnStop.Enabled = false;
            btnStop.Click += (s, e) => DoStop();
            btnOpen = Btn("Open NSP folder", 326, 40, 140, false);
            btnOpen.Enabled = false;
            btnOpen.Click += (s, e) => OpenNspFolder();
            stepLabel = new Label { Left = 16, Top = 86, Width = W - 32, Height = 20, Font = F(9.5f, FontStyle.Bold), Text = "Ready." };
            barSteps = new ProgressBar { Left = 16, Top = 108, Width = (W - 40) / 3, Height = 10, Maximum = 8 };
            barTask = new ProgressBar { Left = 24 + (W - 40) / 3, Top = 108, Width = (W - 40) * 2 / 3, Height = 10, Maximum = 1000 };
            detailLabel = new Label { Left = 16, Top = 122, Width = W - 32, Height = 20, ForeColor = Muted, Font = F(8.5f) };
            g4.Controls.AddRange(new Control[] { btnConvert, btnStop, btnOpen, stepLabel, barSteps, barTask, detailLabel });

            // Log
            var g5 = Card("Activity", W, 200);
            log = new TextBox
            {
                Left = 12, Top = 30, Width = W - 24, Height = 158, Multiline = true, ReadOnly = true,
                ScrollBars = ScrollBars.Vertical, Font = new Font("Consolas", 8.5f),
                BackColor = Color.FromArgb(30, 31, 34), ForeColor = Color.FromArgb(220, 220, 220), BorderStyle = BorderStyle.None
            };
            var copy = new LinkLabel { Left = W - 84, Top = 9, AutoSize = true, Text = "Copy log" };
            copy.Click += (s, e) => { if (log.Text.Length > 0) Clipboard.SetText(log.Text); };
            g5.Controls.AddRange(new Control[] { log, copy });

            log.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            foot = new Label
            {
                AutoSize = false, Width = W, Height = 40, ForeColor = Muted, Font = F(8f),
                Text = "Use only dumps of games you own, on a console you own. Your keys stay on this PC.\n" +
                       "Ounce2NX by traumzip (MIT) - github.com/traumzip/Ounce2NX. This app only automates it."
            };

            cards = new Control[] { g1, g2, g3, g4 };
            logCard = g5;
            body.Controls.AddRange(new Control[] { g1, g2, g3, g4, g5, foot });
            Controls.Add(body);
            Controls.Add(header);
            body.Resize += (s, e) => Relayout();
            Shown += (s, e) => Relayout();
        }

        // A panel that paints without flicker and repaints all of itself when resized.
        class Smooth : Panel
        {
            public Smooth() { DoubleBuffered = true; ResizeRedraw = true; }
        }

        Panel header, body;
        Control[] cards;
        Control logCard;
        Label foot;
        int colLeft = 20, logMin = -1;
        bool laying;

        // The column of cards: centred in a wide window, the Activity card
        // taking the height left over, and a margin under the footer so the
        // last line is never under the window's edge.
        void Relayout()
        {
            if (laying || cards == null || body.ClientSize.Width < 50) return;
            laying = true;
            try
            {
                int colW = cards[0].Width;                       // already scaled for the screen's DPI
                float k = colW / 736f;
                int gap = (int)(10 * k), edge = (int)(16 * k);
                if (logMin < 0) logMin = logCard.Height;
                // The footer's own height holds the bottom margin: blank space under its text.
                int footH = TextRenderer.MeasureText(foot.Text, foot.Font, new Size(colW, 0), TextFormatFlags.WordBreak).Height + (int)(24 * k);
                foot.Size = new Size(colW, footH);

                int fixedH = gap;
                foreach (var c in cards) fixedH += c.Height + gap;
                fixedH += footH;
                // The height the log can have without a scroll bar, never less than at first.
                logCard.Height = Math.Max(logMin, body.ClientSize.Height - fixedH - gap);

                int left = Math.Max(edge, (body.ClientSize.Width - colW) / 2);
                int y = gap + body.AutoScrollPosition.Y;
                foreach (var c in cards) { c.Location = new Point(left, y); y += c.Height + gap; }
                logCard.Location = new Point(left, y); y += logCard.Height + gap;
                foot.Location = new Point(left, y);
                body.AutoScrollMargin = Size.Empty;
                if (colLeft != left) { colLeft = left; header.Invalidate(); }
            }
            finally { laying = false; }
        }

        Panel Card(string title, int w, int h)
        {
            var p = new Panel { Width = w, Height = h, BackColor = Panel, Margin = new Padding(0, 0, 0, 10) };
            p.Paint += (s, e) =>
            {
                using (var pen = new Pen(Color.FromArgb(218, 220, 224))) e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
                using (var br = new SolidBrush(Red)) e.Graphics.FillRectangle(br, 0, 0, 4, p.Height);
            };
            p.Controls.Add(new Label { Left = 14, Top = 8, AutoSize = true, Text = title, Font = F(10.5f, FontStyle.Bold), ForeColor = Ink });
            return p;
        }

        Label Lbl(string t, int x, int y) { return new Label { Left = x, Top = y, AutoSize = true, Text = t }; }

        Button Btn(string t, int x, int y, int w, bool primary)
        {
            var b = new Button { Left = x, Top = y, Width = w, Height = 30, Text = t, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                                 BackColor = primary ? Ink : Color.White, ForeColor = primary ? Color.White : Ink };
            b.FlatAppearance.BorderColor = primary ? Ink : Color.FromArgb(200, 203, 208);
            return b;
        }

        void Pick(TextBox box, string filter)
        {
            using (var d = new OpenFileDialog { Filter = filter })
            {
                try { if (box.Text.Length > 0) d.InitialDirectory = Path.GetDirectoryName(box.Text); } catch { }
                if (d.ShowDialog(this) == DialogResult.OK) box.Text = d.FileName;
            }
        }

        void PickFolder(TextBox box)
        {
            using (var d = new FolderBrowserDialog { SelectedPath = box.Text, Description = "Folder that stands for the SD card's root" })
                if (d.ShowDialog(this) == DialogResult.OK) box.Text = d.SelectedPath;
        }

        void FillDrives()
        {
            string want = cfg["drive"];
            cmbDrive.Items.Clear();
            foreach (var d in DriveInfo.GetDrives())
            {
                if (d.DriveType != DriveType.Removable || !d.IsReady) continue;
                string label = "";
                try { label = d.VolumeLabel; } catch { }
                string item = d.Name.Substring(0, 2) + "  " + (label.Length > 0 ? label + "  " : "") +
                              "(" + (d.TotalSize / 1e9).ToString("0") + " GB, " + d.DriveFormat + ")";
                cmbDrive.Items.Add(item);
                if (want.Length > 0 && item.StartsWith(want)) cmbDrive.SelectedIndex = cmbDrive.Items.Count - 1;
            }
            if (cmbDrive.SelectedIndex < 0 && cmbDrive.Items.Count > 0) cmbDrive.SelectedIndex = 0;
            if (cmbDrive.Items.Count == 0) { cmbDrive.Items.Add("(no SD card found - insert it, then Refresh)"); cmbDrive.SelectedIndex = 0; }
        }

        // ---------------------------------------------------------- logging
        void Log(string s)
        {
            try { File.AppendAllText(Path.Combine(appDir, "activity.log"), DateTime.Now.ToString("HH:mm:ss ") + s + "\r\n"); } catch { }
            if (log.TextLength > 400000) log.Text = log.Text.Substring(200000);
            log.AppendText(s + Environment.NewLine);
        }

        void SetBusy(bool b)
        {
            busy = b;
            btnSetup.Enabled = !b; btnInstallWsl.Enabled = !b; btnMemory.Enabled = !b;
            btnConvert.Enabled = !b && wslOk && appOk;
            btnStop.Enabled = b;
            btnConvert.BackColor = btnConvert.Enabled ? Red : Color.FromArgb(240, 150, 155);
            UseWaitCursor = false;
        }

        // ---------------------------------------------------- detecting state
        void Detect(bool firstTime)
        {
            setupStatus.Text = "Checking this PC\u2026";
            new Thread(() =>
            {
              try
              {
                bool present;
                var list = Wsl.List(out present);
                Wsl.Distro pick = null;
                string saved = cfg["distro"];
                foreach (var d in list) if (d.Name == saved) pick = d;
                if (pick == null) foreach (var d in list) if (d.Default && d.Name.StartsWith("Ubuntu", StringComparison.OrdinalIgnoreCase)) pick = d;
                if (pick == null) foreach (var d in list) if (d.Name.StartsWith("Ubuntu", StringComparison.OrdinalIgnoreCase)) { pick = d; break; }

                var kv = new Dictionary<string, string>();
                if (pick != null)
                {
                    string o;
                    var a = new List<string> { "-d", pick.Name, "--cd", "~", "--exec", "bash", "-c",
                        "exec bash \"$(wslpath -a \"$0\")\" \"$@\"", scriptPath, "check" };
                    Wsl.Query(Wsl.Join(a), out o, 120000);
                    foreach (var line in o.Split('\n'))
                    {
                        var t = line.Trim();
                        if (!t.StartsWith("@@KV|")) continue;
                        var parts = t.Split(new[] { '|' }, 3);
                        if (parts.Length == 3) kv[parts[1]] = parts[2];
                    }
                }
                BeginInvoke((Action)(() => ShowDetect(present, list, pick, kv, firstTime)));
              }
              catch (Exception e) { Crash.Report(e, false); }
            }) { IsBackground = true }.Start();
        }

        void ShowDetect(bool present, List<Wsl.Distro> list, Wsl.Distro pick, Dictionary<string, string> kv, bool firstTime)
        {
            var lines = new List<string>();
            wslOk = false; appOk = false;
            Func<string, string> get = k => { string sv; return kv.TryGetValue(k, out sv) ? sv : ""; };

            if (!present || list.Count == 0 && pick == null)
            {
                lines.Add(present ? "\u2716  WSL has no Linux installed yet." : "\u2716  WSL is not installed.");
                lines.Add("    Press \u201cInstall WSL + Ubuntu\u201d (one time: admin prompt, then restart the PC).");
                setupStatus.ForeColor = Bad;
                btnInstallWsl.Visible = true;
            }
            else if (pick == null)
            {
                lines.Add("\u2716  WSL is here, but no Ubuntu: press \u201cInstall WSL + Ubuntu\u201d.");
                setupStatus.ForeColor = Bad;
                btnInstallWsl.Visible = true;
            }
            else
            {
                distro = pick.Name;
                cfg["distro"] = distro;
                btnInstallWsl.Visible = false;
                string glibc = get("glibc");
                string dline = "\u2714  " + get("distro").Replace("\u2714", "") + " in WSL " + pick.Version;
                if (pick.Version == 1) dline = "\u26A0  " + pick.Name + " runs as WSL 1: run  wsl --set-version " + pick.Name + " 2  once.";
                if (get("distro").Length == 0) dline = "\u26A0  " + pick.Name + " did not answer. Open Ubuntu from the Start menu once to finish its first setup (it asks for a user name).";
                lines.Add(dline);
                wslOk = pick.Version == 2 && get("distro").Length > 0;
                double g; double.TryParse(get("mem_gib"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out g);
                wslMemGib = g;
                installedTag = get("installed");
                appOk = wslOk && installedTag.Length > 0;
                string mem = g > 0 ? "   \u2022   WSL memory " + g.ToString("0") + " GB" + (g < 15 ? " (16 GB+ recommended for shader packs)" : "") : "";
                string free = get("free_gib").Length > 0 ? "   \u2022   " + get("free_gib") + " GB free" : "";
                lines.Add((appOk ? "\u2714  Ounce2NX " + installedTag : "\u2716  Ounce2NX not installed yet: press \u201cSet up / Update\u201d.") + mem + free);
                if (glibc.Length > 0 && string.CompareOrdinal(glibc, "2.35") < 0 && glibc.Length == 4)
                    lines.Add("\u26A0  This Ubuntu is too old (glibc " + glibc + "): Ubuntu 22.04 or newer is needed.");
                setupStatus.ForeColor = appOk ? Ok : (wslOk ? Warn : Bad);
            }
            setupStatus.Text = string.Join("\n", lines.ToArray());
            btnMemory.Enabled = wslOk;
            btnGui.Enabled = appOk;
            SetBusy(false);
            if (appOk && games.Count == 0) LoadGames();
            if (firstTime && wslOk && !appOk)
                Log("Next: press \u201cSet up / Update\u201d to install Ounce2NX inside Ubuntu (about 110 MB download).");
        }

        // ------------------------------------------------------------ setup
        void InstallWsl()
        {
            var r = MessageBox.Show(this,
                "This installs WSL 2 with Ubuntu (Microsoft's own installer).\n\n" +
                "\u2022 Windows asks for administrator permission.\n" +
                "\u2022 Restart the PC when it asks.\n" +
                "\u2022 After the restart an Ubuntu window opens: pick a user name and password (any, just remember the password).\n" +
                "\u2022 Then open Ounce2NX Easy again and press \u201cSet up / Update\u201d.\n\nContinue?",
                "Install WSL", MessageBoxButtons.OKCancel, MessageBoxIcon.Information);
            if (r != DialogResult.OK) return;
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe",
                    "/k echo Installing WSL + Ubuntu... && \"" + Wsl.Exe + "\" --install -d Ubuntu && echo. && echo Done. Restart the PC if Windows asked for it, then open Ubuntu once from the Start menu.")
                    { UseShellExecute = true, Verb = "runas" });
            }
            catch (Exception e) { Log("Could not start the installer: " + e.Message); }
        }

        void DoSetup(bool force)
        {
            if (!wslOk) { Detect(false); if (!wslOk) { Log("WSL 2 with Ubuntu is needed first."); return; } }
            SetBusy(true);
            Log("\u2500\u2500 Set up \u2500\u2500");
            stepLabel.Text = "Installing Linux packages (curl, ffmpeg)\u2026";
            Script(true, new[] { "setup-root" }, ok1 =>
            {
                if (!ok1) Log("Package install did not finish; trying the rest anyway.");
                stepLabel.Text = "Installing Ounce2NX\u2026";
                Script(false, force ? new[] { "install", "force" } : new[] { "install" }, ok2 =>
                {
                    stepLabel.Text = ok2 ? "Set up done." : "Set up failed: see Activity.";
                    games.Clear();
                    Detect(false);
                });
            });
        }

        void MoreMemory()
        {
            ulong total = TotalRamGib();
            if (total == 0) { Log("Could not read this PC's memory."); return; }
            int give = (int)Math.Max(total - 4, total * 3 / 4);
            string cfgPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".wslconfig");
            var r = MessageBox.Show(this,
                "This PC has " + total + " GB of memory; WSL has " + wslMemGib.ToString("0") + " GB now.\n\n" +
                "Give WSL up to " + give + " GB? (Writes " + cfgPath + " and restarts WSL; nothing runs in it right now.)\n\n" +
                "Shader pack builds want 16 GB or more.",
                "More memory for WSL", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
            if (r != DialogResult.OK) return;
            try
            {
                var lines = new List<string>(File.Exists(cfgPath) ? File.ReadAllLines(cfgPath) : new string[0]);
                int sec = lines.FindIndex(l => l.Trim().Equals("[wsl2]", StringComparison.OrdinalIgnoreCase));
                if (sec < 0) { lines.Add("[wsl2]"); sec = lines.Count - 1; }
                int end = sec + 1;
                while (end < lines.Count && !lines[end].Trim().StartsWith("[")) end++;
                int mem = -1;
                for (int i = sec + 1; i < end; i++) if (lines[i].Trim().StartsWith("memory", StringComparison.OrdinalIgnoreCase)) mem = i;
                if (mem >= 0) lines[mem] = "memory=" + give + "GB"; else lines.Insert(sec + 1, "memory=" + give + "GB");
                File.WriteAllLines(cfgPath, lines.ToArray());
                string o; Wsl.Query("--shutdown", out o);
                Log("WSL memory set to " + give + " GB (" + cfgPath + ").");
                Detect(false);
            }
            catch (Exception e) { Log("Could not write .wslconfig: " + e.Message); }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MEMORYSTATUSEX { public uint dwLength, dwMemoryLoad; public ulong ullTotalPhys, a, b, c, d, e, f; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
        static ulong TotalRamGib()
        {
            var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
            return GlobalMemoryStatusEx(ref m) ? (m.ullTotalPhys + (1UL << 29)) >> 30 : 0;
        }

        void OpenGui()
        {
            Log("Opening the official Ounce2NX app (it appears as a Linux window)\u2026");
            new Run().Start(this, distro, false, scriptPath, new[] { "gui" }, l => { }, c => { });
        }

        void LoadGames()
        {
            var sb = new StringBuilder();
            Script(false, new[] { "games" }, ok =>
            {
                games.Clear(); cmbGame.Items.Clear();
                foreach (var line in sb.ToString().Split('\n'))
                {
                    if (!line.StartsWith("{\"t\": \"result\"")) continue;
                    try
                    {
                        var o = json.Deserialize<Dictionary<string, object>>(line);
                        var data = (Dictionary<string, object>)o["data"];
                        foreach (var x in (System.Collections.ArrayList)data["games"])
                        {
                            var g = (Dictionary<string, object>)x;
                            if (g.ContainsKey("error")) continue;
                            var gi = new GameItem
                            {
                                Folder = (string)g["folder"], Name = g.ContainsKey("name") ? (string)g["name"] : (string)g["folder"],
                                Modules = g.ContainsKey("loads_modules") && Equals(g["loads_modules"], true),
                                Experimental = g.ContainsKey("experimental") && Equals(g["experimental"], true),
                                Overclock = g.ContainsKey("overclocking") && Equals(g["overclocking"], true), Versions = ""
                            };
                            object vn;
                            if (g.TryGetValue("version_names", out vn) && vn is Dictionary<string, object>)
                            {
                                var names = new List<string>();
                                foreach (var v in ((Dictionary<string, object>)vn).Values) names.Add(Convert.ToString(v));
                                gi.Versions = string.Join(" or ", names.ToArray());
                            }
                            games.Add(gi);
                        }
                    }
                    catch (Exception e) { Log("Could not read the game list: " + e.Message); }
                }
                foreach (var g in games)
                {
                    cmbGame.Items.Add(g);
                    if (g.Folder == (cfg["game"].Length > 0 ? cfg["game"] : "pokopia")) cmbGame.SelectedItem = g;
                }
                if (cmbGame.SelectedIndex < 0 && cmbGame.Items.Count > 0) cmbGame.SelectedIndex = 0;
            }, raw => sb.Append(raw).Append('\n'), quiet: true);
        }

        void GameChanged()
        {
            var g = cmbGame.SelectedItem as GameItem;
            if (g == null) { gameNote.Text = ""; return; }
            var notes = new List<string>();
            if (g.Versions.Length > 0) notes.Add("Your NUP must hold update " + g.Versions + ".");
            if (g.Overclock) notes.Add("Needs overclocking on the Switch.");
            if (g.Modules) notes.Add("Needs a first run on the console to fetch its modules: use \u201cOpen official app\u201d for that step.");
            gameNote.Text = string.Join("  ", notes.ToArray());
            gameNote.ForeColor = g.Modules || g.Overclock ? Warn : Muted;
        }

        // ------------------------------------------------- running the script
        // Runs o2n-easy.sh in WSL; the "@@" lines and the engine's JSON drive the UI.
        void Script(bool root, IList<string> args, Action<bool> then, Action<string> raw = null, bool quiet = false)
        {
            bool done = false;
            lastError = "";
            run.Start(this, distro, root, scriptPath, args, line =>
            {
                if (raw != null) raw(line);
                if (line.StartsWith("@@DONE|")) done = line.EndsWith("|1");
                if (!quiet || line.StartsWith("@@ERR")) HandleLine(line);
            }, code => then(done && code == 0));
        }

        void HandleLine(string line)
        {
            if (line.StartsWith("@@"))
            {
                var p = line.Substring(2).Split('|');
                switch (p[0])
                {
                    case "STEP":
                        int n, N;
                        if (p.Length >= 4 && int.TryParse(p[1], out n) && int.TryParse(p[2], out N))
                        {
                            barSteps.Maximum = Math.Max(N, 1); barSteps.Value = Math.Min(n, N);
                            stepLabel.Text = "Step " + n + " of " + N + ":  " + p[3];
                            barTask.Value = 0; detailLabel.Text = "";
                            Log("\u25B6 " + p[3]);
                        }
                        return;
                    case "PCT":
                        double pct;
                        if (double.TryParse(p[1].TrimEnd('%'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out pct))
                        { barTask.Value = (int)Math.Min(1000, pct * 10); detailLabel.Text = p[1]; }
                        return;
                    case "INFO": Log("  " + p[1]); return;
                    case "WARN": Log("  \u26A0 " + p[1]); return;
                    case "ERR":
                        lastError = p[1] + (p.Length > 2 && p[2].Length > 0 ? "\n\n" + p[2] : "");
                        Log("  \u2716 " + p[1] + (p.Length > 2 && p[2].Length > 0 ? "  \u2192 " + p[2] : ""));
                        return;
                    case "KV":
                        if (p.Length >= 3 && p[1] == "nsp_windows") lastNspWindows = p[2];
                        return;
                    case "CHECK":
                        if (p.Length >= 5)
                        {
                            string mark = p[2] == "ok" ? "\u2714" : p[2] == "warn" ? "\u26A0" : p[2] == "optional" ? "\u2022" : "\u2716";
                            Log("  " + mark + " " + p[3] + ": " + p[4]);
                        }
                        return;
                    case "DONE": return;
                }
            }
            if (line.StartsWith("{"))
            {
                Dictionary<string, object> o = null;
                try { o = json.Deserialize<Dictionary<string, object>>(line); } catch { }
                if (o != null && o.ContainsKey("t"))
                {
                    string t = Convert.ToString(o["t"]);
                    if (t == "progress")
                    {
                        double d = ToD(o, "done"), tot = ToD(o, "total");
                        string text = o.ContainsKey("text") ? Convert.ToString(o["text"]) : "";
                        if (tot > 0) barTask.Value = (int)Math.Min(1000, d / tot * 1000);
                        string left = o.ContainsKey("left") ? Convert.ToString(o["left"]) : "";
                        string count = tot > 0 ? "  (" + d.ToString("0") + " / " + tot.ToString("0") + " " + (o.ContainsKey("unit") ? Convert.ToString(o["unit"]) : "") + ")" : "";
                        detailLabel.Text = text + count + (left.Length > 0 ? "  \u2022  " + left : "");
                    }
                    else if (t == "log") Log("    " + Convert.ToString(o["text"]));
                    else if (t == "error")
                        Log("    \u2716 " + Convert.ToString(o["text"]) + (o.ContainsKey("fix") ? "  \u2192 " + Convert.ToString(o["fix"]) : ""));
                    return;     // hello / result / end
                }
            }
            if (line.Trim().Length > 0) Log("    " + line);
        }

        static double ToD(Dictionary<string, object> o, string k)
        {
            object v; if (!o.TryGetValue(k, out v) || v == null) return 0;
            try { return Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture); } catch { return 0; }
        }

        // ---------------------------------------------------------- convert
        void DoConvert()
        {
            var g = cmbGame.SelectedItem as GameItem;
            if (g == null) { MessageBox.Show(this, "No game profiles yet. Press \u201cSet up / Update\u201d first.", "Ounce2NX Easy"); return; }
            if (!File.Exists(txtNup.Text)) { MessageBox.Show(this, "Choose your game's .nup file.", "Ounce2NX Easy"); return; }
            if (!File.Exists(txtKeys.Text)) { MessageBox.Show(this, "Choose your console's prod.keys file.", "Ounce2NX Easy"); return; }
            string iconPic = txtIcon.Text.Trim();
            if (iconPic.Length > 0 && !File.Exists(iconPic)) { MessageBox.Show(this, "The icon picture is not there. Pick another, or press \u201cGame's own\u201d.", "Ounce2NX Easy"); return; }
            string via, arg;
            if (rbCard.Checked)
            {
                string d = Convert.ToString(cmbDrive.SelectedItem);
                if (d.Length < 2 || d[1] != ':') { MessageBox.Show(this, "Insert the Switch's SD card in a card reader, then press Refresh.", "Ounce2NX Easy"); return; }
                via = "card"; arg = d.Substring(0, 1);
                if (!Directory.Exists(arg + ":\\atmosphere") &&
                    MessageBox.Show(this, arg + ": has no atmosphere folder. Is it really the Switch's SD card?", "Ounce2NX Easy",
                                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                cfg["drive"] = arg + ":";
            }
            else if (rbFolder.Checked)
            {
                if (txtFolder.Text.Trim().Length == 0) { MessageBox.Show(this, "Choose a folder.", "Ounce2NX Easy"); return; }
                via = "folder"; arg = txtFolder.Text.Trim();
            }
            else
            {
                if (txtFtp.Text.Trim().Length == 0) { MessageBox.Show(this, "Type the Switch's FTP address, e.g. 192.168.1.50:5000", "Ounce2NX Easy"); return; }
                via = "ftp"; arg = txtFtp.Text.Trim();
            }
            cfg["game"] = g.Folder; cfg["nup"] = txtNup.Text; cfg["keys"] = txtKeys.Text; cfg["via"] = via; cfg["icon"] = iconPic;
            cfg["folder"] = txtFolder.Text; cfg["ftp"] = txtFtp.Text; cfg["movies"] = chkMovies.Checked ? "1" : "0";
            cfg.Save();

            string winOut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Ounce2NX");
            var args = new[] { "convert", g.Folder, txtNup.Text, txtKeys.Text, via, arg, chkMovies.Checked ? "1" : "0", winOut, iconPic };
            SetBusy(true);
            lastNspWindows = "";
            btnOpen.Enabled = false;
            Log("\u2500\u2500 Convert " + g.Name + " \u2500\u2500");
            Action go = () => Script(false, args, ok =>
            {
                SetBusy(false);
                barTask.Value = ok ? 1000 : barTask.Value;
                btnOpen.Enabled = lastNspWindows.Length > 0;
                if (ok) Finished(g);
                else
                {
                    stepLabel.Text = "Stopped: " + (lastError.Length > 0 ? lastError.Split('\n')[0] : "see Activity.");
                    if (lastError.Length > 0) MessageBox.Show(this, lastError, "Ounce2NX Easy", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            });
            if (via == "card")
                Script(true, new[] { "mount", arg }, ok => { if (ok) go(); else SetBusy(false); });
            else go();
        }

        void Finished(GameItem g)
        {
            barSteps.Value = barSteps.Maximum;
            stepLabel.Text = "Done! " + g.Name + " is ready.";
            detailLabel.Text = lastNspWindows.Length > 0 ? "A copy of the title: " + lastNspWindows : "";
            string where = rbFolder.Checked ? "Copy everything inside \u201c" + txtFolder.Text + "\u201d to the root of the SD card. Then:\n" : "";
            MessageBox.Show(this,
                "Everything is built and copied.\n\n" + where +
                "On the Switch:\n" +
                "1. Install  sdmc:/switch/ounce2nx/install/" + g.Name + ".nsp  with your NSP installer (DBI, Tinfoil, Goldleaf\u2026).\n" +
                "2. Start " + g.Name + " from the HOME menu.\n" +
                "3. Optional: the Ounce2NX app in the homebrew menu changes its graphics settings.\n\n" +
                "Icon still blank or old? The HOME menu caches it, even across a reinstall: open the Ounce2NX app " +
                "in the homebrew menu \u2192 System \u2192 HOME menu cache \u2192 Check cache, empty it, then restart the console.\n\n" +
                "Note: the NSP is only the launcher. The game's data, code and shader pack live in sdmc:/switch/ounce2nx/games/ - keep them there.",
                "Ounce2NX Easy", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void DoStop()
        {
            run.Kill();
            var g = cmbGame.SelectedItem as GameItem;
            if (g != null && distro.Length > 0)
                new Run().Start(this, distro, false, scriptPath, new[] { "stop", g.Folder }, HandleLine, c => { });
            stepLabel.Text = "Stopped. Press Convert to continue where it stopped.";
            SetBusy(false);
        }

        void OpenNspFolder()
        {
            try { Process.Start("explorer.exe", "/select,\"" + lastNspWindows + "\""); } catch { }
        }

        void OnClosing(object s, FormClosingEventArgs e)
        {
            cfg["nup"] = txtNup.Text; cfg["keys"] = txtKeys.Text; cfg["icon"] = txtIcon.Text; cfg["folder"] = txtFolder.Text; cfg["ftp"] = txtFtp.Text;
            cfg.Save();
            if (busy && MessageBox.Show(this, "Work is still running. Close anyway?\n\nA shader pack build continues where it stopped next time.",
                    "Ounce2NX Easy", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            { e.Cancel = true; return; }
            run.Kill();
        }
    }
}
