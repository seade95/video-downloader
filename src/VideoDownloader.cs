using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace VideoDownloader
{
    static class UpdateChecker
    {
        public static string GetYtDlpVersion(string exe)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, "--version");
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.CreateNoWindow = true;
                using (var p = Process.Start(psi))
                {
                    string v = p.StandardOutput.ReadToEnd().Trim();
                    p.WaitForExit(10000);
                    return v.Length > 0 ? v : null;
                }
            }
            catch { return null; }
        }

        public static string GetLatestVersion()
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/yt-dlp/yt-dlp/releases/latest");
                req.Timeout = 10000;
                req.UserAgent = "VideoDownloader/1.0";
                req.Accept = "application/vnd.github+json";
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream()))
                {
                    string json = sr.ReadToEnd();
                    var m = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                    return m.Success ? m.Groups[1].Value.TrimStart('v') : null;
                }
            }
            catch { return null; }
        }

        public static bool IsNewer(string latest, string current)
        {
            if (string.IsNullOrEmpty(latest) || string.IsNullOrEmpty(current)) return false;
            var a = latest.Split('.');
            var b = current.Split('.');
            int n = Math.Max(a.Length, b.Length);
            for (int i = 0; i < n; i++)
            {
                int x, y;
                if (!int.TryParse(i < a.Length ? a[i] : "0", out x)) x = 0;
                if (!int.TryParse(i < b.Length ? b[i] : "0", out y)) y = 0;
                if (x != y) return x > y;
            }
            return false;
        }
    }

    static class AppPaths
    {
        public static readonly string AppDir = Path.GetDirectoryName(Application.ExecutablePath);

        public static string YtDlp
        {
            get
            {
                string local = Path.Combine(AppDir, "yt-dlp.exe");
                if (File.Exists(local)) return local;
                return "yt-dlp.exe"; // resolved via PATH
            }
        }

        public static string FfmpegDir
        {
            get
            {
                string local = Path.Combine(AppDir, "ffmpeg");
                if (Directory.Exists(local)) return local;
                return null; // let yt-dlp find ffmpeg on PATH
            }
        }

        public static string DefaultOutputFolder()
        {
            try
            {
                string videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
                var di = new DriveInfo(Path.GetPathRoot(videos));
                if (di.AvailableFreeSpace > 2L * 1024 * 1024 * 1024) return Path.Combine(videos, "VideoDownloader");
            }
            catch { }
            return Path.Combine(Path.GetPathRoot(AppDir), "Downloads\\Videos");
        }

        public static string TempDir
        {
            get
            {
                try
                {
                    string t = Path.Combine(AppDir, "tmp");
                    Directory.CreateDirectory(t);
                    return t;
                }
                catch { return Path.GetTempPath(); }
            }
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length > 1 && args[0] == "--check-update")
            {
                string current = UpdateChecker.GetYtDlpVersion(AppPaths.YtDlp);
                string latest = args.Length > 2 ? args[2] : UpdateChecker.GetLatestVersion();
                bool newer = UpdateChecker.IsNewer(latest, current);
                File.WriteAllText(args[1], "current=" + current + "\nlatest=" + latest + "\nnewer=" + newer);
                return;
            }
            if (args.Length > 0 && args[0] == "--serve")
            {
                var srv = new WebServer(AppPaths.YtDlp, AppPaths.FfmpegDir, AppPaths.DefaultOutputFolder());
                srv.Start(8080);
                Thread.Sleep(Timeout.Infinite);
                return;
            }
            var form = new MainForm();
            if (args.Length > 0 && args[0] == "--smoke")
            {
                File.WriteAllText(Path.Combine(Path.GetTempPath(), "vd_smoke.txt"), "form constructed OK");
                return;
            }
            if (args.Length > 1 && args[0] == "--render")
            {
                try
                {
                    form.StartPosition = FormStartPosition.Manual;
                    form.Location = new Point(-4000, -4000);
                    form.ShowInTaskbar = false;
                    form.Show();
                    Application.DoEvents();
                    var bmp = new Bitmap(form.Width, form.Height);
                    form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
                    bmp.Save(args[1], System.Drawing.Imaging.ImageFormat.Png);
                    bmp.Dispose();
                    form.Close();
                }
                catch (Exception ex)
                {
                    File.WriteAllText(args[1] + ".err.txt", ex.ToString());
                }
                return;
            }
            Application.Run(form);
        }
    }

    class MainForm : Form
    {
        // ---- palette ----
        static readonly Color colBg = Color.FromArgb(227, 242, 229);
        static readonly Color colCard = Color.FromArgb(253, 251, 243);
        static readonly Color colCardEdge = Color.FromArgb(203, 227, 207);
        static readonly Color colInput = Color.White;
        static readonly Color colAccent = Color.FromArgb(46, 158, 91);
        static readonly Color colAccentHi = Color.FromArgb(61, 186, 108);
        static readonly Color colAccentDn = Color.FromArgb(30, 132, 73);
        static readonly Color colMilk = Color.FromArgb(245, 238, 220);
        static readonly Color colText = Color.FromArgb(16, 36, 26);
        static readonly Color colTextDim = Color.FromArgb(93, 122, 102);
        static readonly Color colDanger = Color.FromArgb(192, 57, 43);
        static readonly Color colDeepGreen = Color.FromArgb(20, 83, 45);
        static readonly Color colWarn = Color.FromArgb(245, 158, 11);

        // ---- paths ----
        string ytDlp = AppPaths.YtDlp;
        string ffmpegDir = AppPaths.FfmpegDir;
        string defaultFolder = AppPaths.DefaultOutputFolder();
        WebServer web;

        // ---- controls ----
        TextBox txtUrl, txtFolder, txtExtra;
        ComboBox cmbFormat, cmbContainer, cmbCookies;
        CheckBox chkPlaylist, chkSubs, chkThumb, chkMeta, chkFast, chkCompat, chkFallback;
        Button btnDownload, btnOpen, btnUpdate, btnLoad, btnWeb;
        Label lblStatus, lblDone;
        Panel track;

        // ---- state ----
        readonly Dictionary<string, Font> fontCache = new Dictionary<string, Font>();
        readonly object logLock = new object();
        readonly StringBuilder logText = new StringBuilder();
        readonly Queue<string> cookieQueue = new Queue<string>();
        readonly List<string> lastUrls = new List<string>();
        Process proc;
        Button activeBtn;
        string actionKind = "download";
        string lastFullArg;
        string argHead = "";
        string argTail = "";
        int netRetries;
        double pct;
        bool fallbackTried;
        System.Windows.Forms.Timer clearTimer;

        public MainForm()
        {
            Directory.CreateDirectory(defaultFolder);
            string appTemp = AppPaths.TempDir;
            Environment.SetEnvironmentVariable("TEMP", appTemp);
            Environment.SetEnvironmentVariable("TMP", appTemp);

            Text = "Video Downloader";
            ClientSize = new Size(764, 571);
            MinimumSize = new Size(720, 610);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = colBg;
            ForeColor = colText;
            Font = F(9, FontStyle.Regular);
            AllowDrop = true;
            KeyPreview = true;

            clearTimer = new System.Windows.Forms.Timer();
            clearTimer.Interval = 3000;
            clearTimer.Tick += (s, e) => { clearTimer.Stop(); pct = 0; track.Invalidate(); };

            BuildUI();
            WireEvents();
            try { web = new WebServer(ytDlp, ffmpegDir, defaultFolder); web.Start(8080); } catch { web = null; }
            txtFolder.TextChanged += (s2, e2) => { if (web != null) web.DownloadDir = txtFolder.Text; };
        }

        Font F(double size, FontStyle style)
        {
            string key = size.ToString(CultureInfo.InvariantCulture) + "|" + style;
            Font f;
            if (!fontCache.TryGetValue(key, out f))
            {
                f = new Font("Segoe UI", (float)size, style);
                fontCache[key] = f;
            }
            return f;
        }

        // ================= UI helpers =================
        static GraphicsPath RoundPath(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            if (radius <= 0) { p.AddRectangle(r); return p; }
            int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        static void SetRounded(Control c, int radius)
        {
            Action apply = () =>
            {
                if (c.Width > 2 && c.Height > 2)
                {
                    var old = c.Region;
                    using (var p = RoundPath(c.ClientRectangle, radius))
                        c.Region = new Region(p);
                    if (old != null) old.Dispose();
                }
            };
            c.Resize += (s, e) => apply();
            apply();
        }

        static void DrawSpiral(Graphics g, double cx, double cy, double maxR, double turns, Pen pen)
        {
            int steps = (int)(turns * 60);
            var pts = new List<PointF>();
            for (int i = 0; i <= steps; i++)
            {
                double t = i / 60.0 * 2 * Math.PI;
                double r = maxR * (i / (double)steps);
                pts.Add(new PointF((float)(cx + r * Math.Cos(t)), (float)(cy + r * Math.Sin(t))));
            }
            if (pts.Count > 1) g.DrawLines(pen, pts.ToArray());
        }

        Label AddLabel(Control parent, string text, int x, int y, int w, int h, Color color, bool bold, double size, ContentAlignment align)
        {
            var l = new Label();
            l.Text = text;
            l.Location = new Point(x, y);
            l.Size = new Size(w, h);
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            l.Font = F(size, bold ? FontStyle.Bold : FontStyle.Regular);
            l.TextAlign = align;
            parent.Controls.Add(l);
            return l;
        }

        Panel AddCard(int x, int y, int w, int h)
        {
            var c = new Panel();
            c.Location = new Point(x, y);
            c.Size = new Size(w, h);
            c.BackColor = colCard;
            SetRounded(c, 14);
            c.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = RoundPath(new Rectangle(0, 0, c.Width - 1, c.Height - 1), 14))
                using (var pen = new Pen(colCardEdge, 1))
                    e.Graphics.DrawPath(pen, path);
            };
            Controls.Add(c);
            return c;
        }

        TextBox AddInput(Control parent, int x, int y, int w, int h, bool multiline)
        {
            var p = new Panel();
            p.Location = new Point(x, y);
            p.Size = new Size(w, h);
            p.BackColor = colInput;
            p.Padding = new Padding(9, 7, 9, 7);
            SetRounded(p, 10);
            p.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = RoundPath(new Rectangle(0, 0, p.Width - 1, p.Height - 1), 10))
                using (var pen = new Pen(colCardEdge, 1))
                    e.Graphics.DrawPath(pen, path);
            };
            var t = new TextBox();
            t.BorderStyle = BorderStyle.None;
            t.BackColor = colInput;
            t.ForeColor = colText;
            t.Font = F(10, FontStyle.Regular);
            t.Multiline = multiline;
            if (multiline) t.ScrollBars = ScrollBars.Vertical;
            t.Dock = DockStyle.Fill;
            p.Controls.Add(t);
            parent.Controls.Add(p);
            return t;
        }

        Button AddButton(Control parent, string text, int x, int y, int w, int h, bool primary, double size)
        {
            var b = new Button();
            b.Text = text;
            b.Location = new Point(x, y);
            b.Size = new Size(w, h);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.Cursor = Cursors.Hand;
            b.Font = F(size, FontStyle.Bold);
            if (primary)
            {
                b.BackColor = colAccent;
                b.ForeColor = Color.White;
                b.FlatAppearance.MouseOverBackColor = colAccentHi;
                b.FlatAppearance.MouseDownBackColor = colAccentDn;
            }
            else
            {
                b.BackColor = Color.FromArgb(240, 247, 241);
                b.ForeColor = colDeepGreen;
                b.FlatAppearance.MouseOverBackColor = Color.FromArgb(224, 240, 227);
                b.FlatAppearance.MouseDownBackColor = Color.FromArgb(210, 231, 214);
                b.FlatAppearance.BorderSize = 1;
                b.FlatAppearance.BorderColor = colCardEdge;
            }
            SetRounded(b, 9);
            parent.Controls.Add(b);
            return b;
        }

        CheckBox AddCheck(Control parent, string text)
        {
            var c = new CheckBox();
            c.Text = text;
            c.AutoSize = true;
            c.ForeColor = colText;
            c.BackColor = colCard;
            c.FlatStyle = FlatStyle.Flat;
            c.Font = F(9, FontStyle.Regular);
            c.FlatAppearance.BorderColor = Color.FromArgb(110, 140, 118);
            c.FlatAppearance.CheckedBackColor = colAccent;
            c.FlatAppearance.MouseOverBackColor = colCard;
            c.Cursor = Cursors.Hand;
            c.Margin = new Padding(4, 4, 16, 4);
            parent.Controls.Add(c);
            return c;
        }

        ComboBox AddCombo(Control parent, int x, int y, int w, string[] items)
        {
            var c = new ComboBox();
            c.Location = new Point(x, y);
            c.Size = new Size(w, 26);
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.FlatStyle = FlatStyle.Flat;
            c.BackColor = colInput;
            c.ForeColor = colText;
            c.Items.AddRange(items);
            c.SelectedIndex = 0;
            parent.Controls.Add(c);
            return c;
        }

        // ================= layout =================
        void BuildUI()
        {
            // header
            var header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 70;
            header.Paint += (s, e) =>
            {
                var g = e.Graphics;
                var rect = header.ClientRectangle;
                using (var bg = new SolidBrush(colBg)) g.FillRectangle(bg, rect);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var pen = new Pen(Color.FromArgb(70, 46, 158, 91), 1.5f))
                {
                    DrawSpiral(g, header.Width - 46, 35, 30, 3, pen);
                    DrawSpiral(g, header.Width - 112, 12, 10, 2, pen);
                    DrawSpiral(g, header.Width - 160, 52, 7, 2, pen);
                }
                var logoRect = new Rectangle(20, 17, 36, 36);
                using (var path = RoundPath(logoRect, 10))
                using (var logoBrush = new SolidBrush(colAccent))
                    g.FillPath(logoBrush, path);
                using (var arrowBrush = new SolidBrush(colMilk))
                using (var sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(((char)0x25BC).ToString(), F(14, FontStyle.Bold), arrowBrush, logoRect, sf);
                }
                using (var titleBrush = new SolidBrush(colDeepGreen))
                    g.DrawString("Video Downloader", F(16, FontStyle.Bold), titleBrush, 66, 11);
                using (var subBrush = new SolidBrush(colTextDim))
                    g.DrawString("Save videos and music from the web - powered by yt-dlp", F(8.5, FontStyle.Regular), subBrush, 68, 42);
            };
            Controls.Add(header);

            // links card
            var cardLinks = AddCard(16, 82, 732, 122);
            AddLabel(cardLinks, "LINKS", 14, 6, 120, 18, colAccent, true, 8.5, ContentAlignment.MiddleLeft);
            AddLabel(cardLinks, "one URL per line  |  Ctrl+Enter to start  |  drop a .txt file here", 220, 6, 498, 18, colTextDim, false, 8.5, ContentAlignment.MiddleRight);
            txtUrl = AddInput(cardLinks, 14, 30, 704, 56, true);
            btnLoad = AddButton(cardLinks, "Load from file...", 608, 90, 110, 24, false, 8.5);

            // destination card
            var cardDest = AddCard(16, 212, 732, 78);
            AddLabel(cardDest, "DESTINATION", 14, 6, 120, 18, colAccent, true, 8.5, ContentAlignment.MiddleLeft);
            txtFolder = AddInput(cardDest, 14, 28, 600, 36, false);
            txtFolder.Text = defaultFolder;
            AddButton(cardDest, "Browse...", 622, 28, 96, 36, false, 9);

            // options card
            var cardOpt = AddCard(16, 298, 732, 170);
            AddLabel(cardOpt, "OPTIONS", 14, 6, 120, 18, colAccent, true, 8.5, ContentAlignment.MiddleLeft);
            AddLabel(cardOpt, "Quality", 14, 24, 70, 16, colTextDim, false, 8.5, ContentAlignment.MiddleLeft);
            cmbFormat = AddCombo(cardOpt, 14, 42, 200, new[] {
                "Best available", "4K (2160p)", "2K (1440p)", "Full HD (1080p)", "HD (720p)", "480p", "360p", "Audio only (MP3)" });
            AddLabel(cardOpt, "Format", 226, 24, 60, 16, colTextDim, false, 8.5, ContentAlignment.MiddleLeft);
            cmbContainer = AddCombo(cardOpt, 226, 42, 110, new[] { "MP4", "MKV" });
            AddLabel(cardOpt, "Browser cookies (login-required sites)", 358, 24, 250, 16, colTextDim, false, 8.5, ContentAlignment.MiddleLeft);
            cmbCookies = AddCombo(cardOpt, 358, 42, 170, new[] { "(auto-detect)", "(none)", "chrome", "edge", "firefox", "brave", "opera", "vivaldi" });

            var flow = new FlowLayoutPanel();
            flow.Location = new Point(10, 74);
            flow.Size = new Size(710, 52);
            flow.BackColor = colCard;
            flow.FlowDirection = FlowDirection.LeftToRight;
            flow.WrapContents = true;
            cardOpt.Controls.Add(flow);
            chkPlaylist = AddCheck(flow, "Whole playlist");
            chkSubs = AddCheck(flow, "Embed subtitles");
            chkThumb = AddCheck(flow, "Embed thumbnail");
            chkMeta = AddCheck(flow, "Embed metadata");
            chkFast = AddCheck(flow, "Speed boost (4 fragments)");
            chkCompat = AddCheck(flow, "Universal player compatibility (recommended)");
            chkCompat.Checked = true;
            chkFallback = AddCheck(flow, "Auto fallback (embedded video)");
            chkFallback.Checked = true;

            txtExtra = AddInput(cardOpt, 14, 132, 704, 26, false);
            txtExtra.Font = F(9, FontStyle.Regular);

            // progress + status
            track = new Panel();
            track.Location = new Point(16, 480);
            track.Size = new Size(600, 22);
            track.BackColor = colBg;
            track.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(0, 0, track.Width - 1, track.Height - 1);
                using (var path = RoundPath(r, 11))
                using (var bgB = new SolidBrush(colCard))
                    g.FillPath(bgB, path);
                if (pct > 0)
                {
                    int pw = (int)(r.Width * Math.Min(pct, 100) / 100);
                    if (pw < 22) pw = 22;
                    var fr = new Rectangle(0, 0, pw, track.Height - 1);
                    int rad = (int)Math.Min(11, Math.Floor(pw / 2.0));
                    using (var fpath = RoundPath(fr, rad))
                    using (var fb = new LinearGradientBrush(fr, colAccent, colMilk, 0f))
                        g.FillPath(fb, fpath);
                }
                using (var path = RoundPath(r, 11))
                using (var pen = new Pen(colCardEdge, 1))
                    g.DrawPath(pen, path);
                using (var fmt = new StringFormat())
                {
                    fmt.Alignment = StringAlignment.Far;
                    fmt.LineAlignment = StringAlignment.Center;
                    using (var txtBrush = new SolidBrush(colText))
                        g.DrawString(string.Format(CultureInfo.InvariantCulture, "{0:0.0}%", pct), F(8, FontStyle.Bold), txtBrush,
                            new RectangleF(4, 0, track.Width - 10, track.Height), fmt);
                }
            };
            Controls.Add(track);
            lblStatus = AddLabel(this, "Ready", 624, 480, 108, 22, colTextDim, true, 9, ContentAlignment.MiddleRight);

            // action buttons
            btnDownload = AddButton(this, "&Download", 16, 512, 190, 40, true, 10.5);
            btnOpen = AddButton(this, "Open &Folder", 212, 512, 96, 40, false, 9.5);
            btnWeb = AddButton(this, "&Web", 314, 512, 70, 40, false, 9.5);
            btnUpdate = AddButton(this, "&Update yt-dlp", 390, 512, 110, 40, false, 9.5);
            btnUpdate.Visible = false;
            lblDone = AddLabel(this, "", 508, 512, 224, 40, colAccent, true, 10, ContentAlignment.MiddleRight);

            // background spirals
            Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var pen = new Pen(Color.FromArgb(60, 46, 158, 91), 1.5f))
                {
                    DrawSpiral(g, 30, ClientSize.Height - 32, 22, 3, pen);
                    DrawSpiral(g, ClientSize.Width - 30, ClientSize.Height - 26, 18, 2.5, pen);
                    DrawSpiral(g, ClientSize.Width - 20, 120, 13, 2, pen);
                    DrawSpiral(g, 22, 200, 9, 2, pen);
                }
            };
        }

        // ================= events =================
        void WireEvents()
        {
            Shown += (s, e) => { ThreadPool.QueueUserWorkItem(delegate { CheckForUpdates(); }); };
            btnDownload.Click += (s, e) => StartDownload();
            btnOpen.Click += (s, e) => { if (Directory.Exists(txtFolder.Text)) Process.Start("explorer.exe", txtFolder.Text); };
            btnWeb.Click += (s, e) =>
            {
                if (web == null) { MessageBox.Show(this, "Web UI is not running (port 8080 may be in use)."); return; }
                Process.Start("http://localhost:" + web.Port + "/");
            };
            btnUpdate.Click += (s, e) => StartTool(ytDlp, "-U", btnUpdate, "Updating yt-dlp...");
            btnLoad.Click += (s, e) => LoadUrlsFromFile();

            txtUrl.KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; btnDownload.PerformClick(); }
            };

            AllowDrop = true;
            DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += (s, e) =>
            {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files == null) return;
                var lines = new List<string>();
                foreach (var f in files)
                    if (File.Exists(f)) lines.AddRange(File.ReadAllLines(f).Where(l => l.Trim().Length > 0));
                AppendUrlLines(lines);
            };
        }

        // ================= update check =================
        void CheckForUpdates()
        {
            try
            {
                string current = UpdateChecker.GetYtDlpVersion(ytDlp);
                if (current == null) return;
                string latest = UpdateChecker.GetLatestVersion();
                if (!UpdateChecker.IsNewer(latest, current)) return;
                BeginInvoke((Action)(() =>
                {
                    btnUpdate.Text = "Update app now";
                    btnUpdate.Visible = true;
                    string skippedFile = Path.Combine(Path.GetDirectoryName(ytDlp), ".update_skipped");
                    string skipped = File.Exists(skippedFile) ? File.ReadAllText(skippedFile).Trim() : "";
                    if (skipped == latest) return;
                    var r = MessageBox.Show(this,
                        "A new version is available.\n\nInstalled: " + current + "\nLatest:    " + latest + "\n\nUpdate now?",
                        "Update available", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                    if (r == DialogResult.Yes)
                        StartTool(ytDlp, "-U", btnUpdate, "Updating yt-dlp...");
                    else
                        File.WriteAllText(skippedFile, latest);
                }));
            }
            catch { }
        }

        void AppendUrlLines(IEnumerable<string> lines)
        {
            var all = new List<string>();
            var existing = txtUrl.Text.Trim();
            if (existing.Length > 0) all.Add(existing);
            all.AddRange(lines);
            txtUrl.Text = string.Join("\r\n", all.ToArray());
        }

        void LoadUrlsFromFile()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*";
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    AppendUrlLines(File.ReadAllLines(dlg.FileName).Where(l => l.Trim().Length > 0));
            }
        }

        static string Q(string a)
        {
            if (a.IndexOfAny(new[] { ' ', '\t', '"' }) >= 0) return "\"" + a.Replace("\"", "\\\"") + "\"";
            return a;
        }

        static string JoinQuoted(IEnumerable<string> args)
        {
            return string.Join(" ", args.Select(Q).ToArray());
        }

        // ================= cookies =================
        static List<string> GetDetectedBrowsers()
        {
            var found = new List<string>();
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var cands = new[] {
                new KeyValuePair<string,string>("chrome",  Path.Combine(local, @"Google\Chrome\User Data")),
                new KeyValuePair<string,string>("edge",    Path.Combine(local, @"Microsoft\Edge\User Data")),
                new KeyValuePair<string,string>("firefox", Path.Combine(roaming, @"Mozilla\Firefox\Profiles")),
                new KeyValuePair<string,string>("brave",   Path.Combine(local, @"BraveSoftware\Brave-Browser\User Data")),
                new KeyValuePair<string,string>("opera",   Path.Combine(roaming, @"Opera Software\Opera Stable")),
                new KeyValuePair<string,string>("vivaldi", Path.Combine(local, @"Vivaldi\User Data"))
            };
            foreach (var c in cands)
                if (Directory.Exists(c.Value)) found.Add(c.Key);
            return found;
        }

        // ================= download =================
        void StartDownload()
        {
            var urls = txtUrl.Text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(u => u.Trim()).Where(u => u.Length > 0).ToList();
            if (urls.Count == 0) { MessageBox.Show(this, "Paste at least one video URL."); return; }

            // accept Chrome DevTools "Copy as cURL" commands pasted into the links box
            var cleanUrls = new List<string>();
            var curlArgs = new List<string>();
            foreach (var u in urls)
            {
                if (u.StartsWith("curl ", StringComparison.OrdinalIgnoreCase))
                {
                    string parsedUrl;
                    var headers = ParseCurl(u, out parsedUrl);
                    if (parsedUrl != null)
                    {
                        cleanUrls.Add(parsedUrl);
                        foreach (var kv in headers) { curlArgs.Add("--add-headers"); curlArgs.Add(kv.Key + ": " + kv.Value); }
                    }
                }
                else cleanUrls.Add(u);
            }
            if (cleanUrls.Count > 0) urls = cleanUrls;
            lastUrls.Clear();
            lastUrls.AddRange(urls);

            string folder = txtFolder.Text;
            Directory.CreateDirectory(folder);

            var args = new List<string> { "-P", folder,
                "--newline", "--windows-filenames", "--continue",
                "--retries", "25", "--fragment-retries", "25", "--file-access-retries", "5",
                "--retry-sleep", "2", "--socket-timeout", "20"
            };
            if (!string.IsNullOrEmpty(ffmpegDir)) args.InsertRange(0, new[] { "--ffmpeg-location", ffmpegDir });
            bool isAudio = false;
            int h = 0;
            if (cmbFormat.SelectedIndex == 7)
            {
                args.AddRange(new[] { "-o", "%(title)s.%(ext)s" });
                args.AddRange(new[] { "-x", "--audio-format", "mp3", "--audio-quality", "0" });
                isAudio = true;
            }
            else
            {
                args.AddRange(new[] { "-o", "%(title)s [%(height)sp].%(ext)s" });
                var heights = new[] { 0, 2160, 1440, 1080, 720, 480, 360 };
                h = heights[cmbFormat.SelectedIndex];
                args.AddRange(new[] { "--merge-output-format", cmbContainer.SelectedItem.ToString().ToLowerInvariant() });
            }
            if (!isAudio)
            {
                if (chkCompat.Checked)
                {
                    const string avc = "[vcodec~='^(avc1|h264)']";
                    string sel;
                    if (h > 0)
                    {
                        var ladder = new Dictionary<int, int> { { 2160, 1440 }, { 1440, 1080 }, { 1080, 720 }, { 720, 480 }, { 480, 360 }, { 360, 240 } };
                        int h2 = ladder.ContainsKey(h) ? ladder[h] : h;
                        sel = "bv*[height<=" + h + "]" + avc + "+ba/bv*[height<=" + h2 + "]" + avc + "+ba/bv*[height<=" + h + "]+ba/b[height<=" + h + "]";
                    }
                    else
                    {
                        sel = "bv*" + avc + "+ba/bv*+ba/b";
                    }
                    args.AddRange(new[] { "-f", sel });
                    args.AddRange(new[] { "-S", "res,fps,hdr:12,vcodec:h264,acodec:aac,ext:mp4:m4a" });
                    args.AddRange(new[] { "--ppa", "Merger:-movflags +faststart" });
                    args.AddRange(new[] { "--ppa", "VideoRemuxer:-movflags +faststart" });
                }
                else
                {
                    if (h > 0) args.AddRange(new[] { "-f", "bv*[height<=" + h + "]+ba/b[height<=" + h + "]" });
                    else args.AddRange(new[] { "-f", "bv*+ba/b" });
                }
            }
            if (chkSubs.Checked && !isAudio) args.AddRange(new[] { "--embed-subs", "--sub-langs", "all,-live_chat" });
            if (chkThumb.Checked) args.AddRange(new[] { "--embed-thumbnail", "--convert-thumbnails", "jpg" });
            if (chkMeta.Checked) args.Add("--embed-metadata");
            if (chkFast.Checked) args.AddRange(new[] { "--concurrent-fragments", "4" });
            args.AddRange(curlArgs);
            if (!chkPlaylist.Checked) args.Add("--no-playlist");

            // cookies: in auto mode try without first, then each detected browser on login failures
            string cookieBrowser = null;
            cookieQueue.Clear();
            netRetries = 0;
            if (cmbCookies.SelectedIndex == 0)
            {
                foreach (var b in GetDetectedBrowsers()) cookieQueue.Enqueue(b);
            }
            else if (cmbCookies.SelectedIndex > 1)
            {
                cookieBrowser = cmbCookies.SelectedItem.ToString();
                cookieQueue.Enqueue("");
            }

            argHead = JoinQuoted(args);
            argTail = JoinQuoted(urls);
            string extra = txtExtra.Text.Trim();
            if (extra.Length > 0) argTail += " " + extra;

            string argStr = argHead + " " + argTail;
            if (cookieBrowser != null) argStr = argHead + " --cookies-from-browser " + cookieBrowser + " " + argTail;
            StartTool(ytDlp, argStr, btnDownload, urls.Count + " URL(s) queued");
        }

        static Dictionary<string, string> ParseCurl(string cmd, out string url)
        {
            url = null;
            var headers = new Dictionary<string, string>();
            var tokens = SplitArgs(cmd);
            for (int i = 0; i < tokens.Count; i++)
            {
                string t = tokens[i];
                string next = (i + 1 < tokens.Count) ? tokens[i + 1] : null;
                if ((t == "-H" || t == "--header") && next != null)
                {
                    int idx = next.IndexOf(':');
                    if (idx > 0) headers[next.Substring(0, idx).Trim()] = next.Substring(idx + 1).Trim();
                    i++;
                }
                else if ((t == "-A" || t == "--user-agent") && next != null) { headers["User-Agent"] = next; i++; }
                else if ((t == "-e" || t == "--referer") && next != null) { headers["Referer"] = next; i++; }
                else if (t.StartsWith("http://") || t.StartsWith("https://")) url = t;
            }
            return headers;
        }

        static List<string> SplitArgs(string s)
        {
            var list = new List<string>();
            var re = new Regex("\"([^\"]*)\"|'([^']*)'|(\\S+)");
            foreach (Match m in re.Matches(s))
            {
                if (m.Groups[1].Success) list.Add(m.Groups[1].Value);
                else if (m.Groups[2].Success) list.Add(m.Groups[2].Value);
                else list.Add(m.Groups[3].Value);
            }
            return list;
        }

        // ================= process plumbing =================
        void ResetLog()
        {
            lock (logLock) logText.Length = 0;
            pct = 0;
            clearTimer.Stop();
            lblDone.Text = "";
            track.Invalidate();
        }

        void StartTool(string exe, string argStr, Button btn, string header)
        {
            ResetLog();
            lblStatus.Text = "Working...";
            lblStatus.ForeColor = colAccent;
            actionKind = (btn == btnUpdate) ? "update" : "download";
            lastFullArg = argStr;
            activeBtn = btn;
            btn.Enabled = false;
            Launch(exe, argStr);
        }

        void Launch(string exe, string argStr)
        {
            var psi = new ProcessStartInfo(exe, argStr);
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.CreateNoWindow = true;
            var p = new Process();
            p.StartInfo = psi;
            p.EnableRaisingEvents = true;
            p.OutputDataReceived += (s, e) => { if (e.Data != null) OnLine(e.Data); };
            p.ErrorDataReceived += (s, e) => { if (e.Data != null) OnLine(e.Data); };
            p.Exited += (s, e) => { try { BeginInvoke((Action)(() => OnProcessExited(p))); } catch { } };
            proc = p;
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
        }

        void OnLine(string line)
        {
            lock (logLock) logText.AppendLine(line);
            var m = Regex.Match(line, @"\[download\]\s+(\d+(?:\.\d+)?)%");
            if (m.Success)
            {
                double v = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                try { BeginInvoke((Action)(() => { pct = v; track.Invalidate(); })); } catch { }
            }
        }

        string LogSnapshot()
        {
            lock (logLock) return logText.ToString();
        }

        void OnProcessExited(Process p)
        {
            if (p != proc) return;
            int code = p.ExitCode;
            string log = LogSnapshot();

            var files = new List<string>();
            foreach (var line in log.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                Match m;
                m = Regex.Match(line, @"^\[download\] Destination: (.+)$");
                if (!m.Success) m = Regex.Match(line, @"^(.+?) has already been downloaded");
                if (!m.Success) m = Regex.Match(line, @"\[Merger\] Merging formats into ""(.+)""");
                if (!m.Success) m = Regex.Match(line, @"^\[ExtractAudio\] Destination: (.+)$");
                if (m.Success) files.Add(m.Groups[1].Value);
            }
            var doneFiles = files.Where(f => File.Exists(f) && !Regex.IsMatch(f, @"\.f\d+\.")).Distinct().ToList();
            var errCount = Regex.Matches(log, @"(?m)^\s*ERROR:.*$").Count;

            // retry with the next detected browser's cookies on login-style failures
            if (code != 0 && cookieQueue.Count > 0 &&
                Regex.IsMatch(log, "(?i)sign in|log ?in|cookies|private video|age.?restricted|confirm your age|members.?only|decrypt|dpapi|could not copy"))
            {
                string next = cookieQueue.Dequeue();
                string retryArg;
                if (!string.IsNullOrEmpty(next))
                {
                    lblStatus.Text = "Retrying with " + next + " cookies...";
                    retryArg = argHead + " --cookies-from-browser " + next + " " + argTail;
                }
                else
                {
                    lblStatus.Text = "Retrying without cookies...";
                    retryArg = argHead + " " + argTail;
                }
                lblStatus.ForeColor = colAccent;
                lastFullArg = retryArg;
                lock (logLock) logText.Length = 0;
                Launch(ytDlp, retryArg);
                return;
            }
            // automatic retry on network breaks: same command again, yt-dlp resumes the .part file
            if (code != 0 && netRetries < 2 && lastFullArg != null &&
                Regex.IsMatch(log, "(?i)timed out|connection (reset|aborted|refused)|unable to download|http error 5\\d\\d|\\b(502|503|504)\\b|network|eof"))
            {
                netRetries++;
                lblStatus.Text = "Network retry " + netRetries + "/2...";
                lblStatus.ForeColor = colAccent;
                lock (logLock) logText.Length = 0;
                Launch(ytDlp, lastFullArg);
                return;
            }
            // automatic fallback: page scan for embedded media when the normal extraction failed
            if (code != 0 && doneFiles.Count == 0 && !fallbackTried && chkFallback.Checked && lastUrls.Count > 0)
            {
                fallbackTried = true;
                lblStatus.Text = "Trying embedded-video fallback...";
                lblStatus.ForeColor = colAccent;
                string fbUrl = null;
                string fbPage = null;
                foreach (var u in lastUrls)
                {
                    var found = FindEmbeddedMedia(u);
                    if (found != null) { fbUrl = found; fbPage = u; break; }
                }
                if (fbUrl != null)
                {
                    string ua = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36";
                    var fbArgs = new List<string> {
                        "-P", txtFolder.Text, "-o", "%(title)s.%(ext)s",
                        "--newline", "--windows-filenames",
                        "--add-headers", "Referer: " + fbPage, "--add-headers", "User-Agent: " + ua,
                        Q(fbUrl)
                    };
                    if (!string.IsNullOrEmpty(ffmpegDir)) fbArgs.InsertRange(0, new[] { "--ffmpeg-location", ffmpegDir });
                    lastFullArg = string.Join(" ", fbArgs.ToArray());
                    lock (logLock) logText.Length = 0;
                    Launch(ytDlp, lastFullArg);
                    return;
                }
                lblStatus.Text = "No embedded video - paste the DevTools cURL command";
                lblStatus.ForeColor = colDanger;
                track.Invalidate();
                if (activeBtn != null) { activeBtn.Enabled = true; activeBtn = null; }
                return;
            }

            if (code == 0)
            {
                lblStatus.Text = "Done";
                lblStatus.ForeColor = colAccent;
                if (actionKind == "update") btnUpdate.Visible = false;
                lblDone.Text = actionKind == "update" ? "\u2713 yt-dlp updated" : "\u2713 Download complete";
                lblDone.ForeColor = colAccent;
                pct = 100;
                clearTimer.Start();
            }
            else if (doneFiles.Count > 0)
            {
                lblStatus.Text = errCount > 0 ? "Done with " + errCount + " warning(s)" : "Done with warnings";
                lblStatus.ForeColor = colWarn;
                lblDone.Text = "\u2713 Downloaded (warnings)";
                lblDone.ForeColor = colWarn;
                pct = 100;
                clearTimer.Start();
            }
            else
            {
                lblStatus.Text = "Finished with errors";
                lblStatus.ForeColor = colDanger;
                lblDone.Text = "\u2717 Download failed";
                lblDone.ForeColor = colDanger;
            }
            track.Invalidate();
            if (activeBtn != null) { activeBtn.Enabled = true; activeBtn = null; }
        }

        // ================= embedded-media fallback =================
        static string FindMediaInHtml(string html)
        {
            if (string.IsNullOrEmpty(html)) return null;
            var urlRx = new Regex(@"https?://[^""'\s<>]+?\.(?:m3u8|mp4|webm|mkv)(?:\?[^""'\s<>]*)?", RegexOptions.IgnoreCase);
            var m = urlRx.Match(html);
            if (m.Success) return WebUtility.HtmlDecode(m.Value);
            var srcRx = new Regex(@"<(?:video|source)[^>]*?src=""([^""]+)""", RegexOptions.IgnoreCase);
            m = srcRx.Match(html);
            if (m.Success) return WebUtility.HtmlDecode(m.Groups[1].Value);
            return null;
        }

        static string FetchPage(string url)
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Timeout = 12000;
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36";
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream()))
                    return sr.ReadToEnd();
            }
            catch { return null; }
        }

        static List<string> BrowserExes()
        {
            var list = new List<string>();
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string[] cands = {
                Path.Combine(local, @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(pf86, @"Microsoft\Edge\Application\msedge.exe"),
                Path.Combine(pf, @"Google\Chrome\Application\chrome.exe")
            };
            foreach (var c in cands) if (File.Exists(c)) list.Add(c);
            return list;
        }

        static string FindEmbeddedMedia(string url)
        {
            string found = FindMediaInHtml(FetchPage(url));
            if (found != null) return found;
            foreach (var exe in BrowserExes())
            {
                try
                {
                    var psi = new ProcessStartInfo(exe,
                        "--headless=new --disable-gpu --no-first-run --no-default-browser-check --dump-dom " + Q(url));
                    psi.UseShellExecute = false;
                    psi.RedirectStandardOutput = true;
                    psi.CreateNoWindow = true;
                    using (var p = Process.Start(psi))
                    {
                        string output = p.StandardOutput.ReadToEnd();
                        p.WaitForExit(20000);
                        found = FindMediaInHtml(output);
                        if (found != null) return found;
                    }
                }
                catch { }
            }
            return null;
        }
    }

    class WebJob
    {
        public string Id;
        public string Url;
        public int Height;      // 0 = best
        public bool Audio;
        public string Container = "mp4";
        public string Status = "queued"; // queued / running / done / error
        public double Pct;
        public string Message = "";
    }

    class WebServer
    {
        readonly string ytDlp;
        readonly string ffmpegDir;
        readonly Dictionary<string, WebJob> jobs = new Dictionary<string, WebJob>();
        readonly Queue<WebJob> queue = new Queue<WebJob>();
        readonly object gate = new object();
        TcpListener listener;
        int counter;
        bool workerRunning;

        public string DownloadDir;
        public int Port { get; private set; }
        public bool Running { get { return listener != null; } }

        public WebServer(string ytDlp, string ffmpegDir, string downloadDir)
        {
            this.ytDlp = ytDlp;
            this.ffmpegDir = ffmpegDir;
            DownloadDir = downloadDir;
        }

        public void Start(int port)
        {
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            Port = port;
            var t = new Thread(AcceptLoop);
            t.IsBackground = true;
            t.Start();
        }

        void AcceptLoop()
        {
            while (true)
            {
                TcpClient client;
                try { client = listener.AcceptTcpClient(); }
                catch { break; }
                ThreadPool.QueueUserWorkItem(delegate(object o) { try { Handle((TcpClient)o); } catch { } }, client);
            }
        }

        void Handle(TcpClient client)
        {
            using (client)
            using (var stream = client.GetStream())
            {
                var reader = new StreamReader(stream, Encoding.UTF8, false, 8192, true);
                string requestLine = reader.ReadLine();
                if (string.IsNullOrEmpty(requestLine)) return;
                var parts = requestLine.Split(' ');
                if (parts.Length < 2) return;
                string method = parts[0];
                string path = parts[1];
                if (path.Contains("?")) path = path.Substring(0, path.IndexOf('?'));
                var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string line;
                while (!string.IsNullOrEmpty(line = reader.ReadLine()))
                {
                    int idx = line.IndexOf(':');
                    if (idx > 0) headers[line.Substring(0, idx).Trim()] = line.Substring(idx + 1).Trim();
                }
                int contentLength = 0;
                string cl;
                if (headers.TryGetValue("Content-Length", out cl)) int.TryParse(cl, out contentLength);
                string body = "";
                if (contentLength > 0)
                {
                    var buf = new char[contentLength];
                    int read = 0;
                    while (read < contentLength)
                    {
                        int n = reader.Read(buf, read, contentLength - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    body = new string(buf, 0, read);
                }
                Route(stream, method, path, body);
            }
        }

        void Route(Stream s, string method, string path, string body)
        {
            if (method == "OPTIONS") { Respond(s, "204 No Content", "text/plain", new byte[0]); return; }
            if (path == "/" || path == "/index.html")
            {
                Respond(s, "200 OK", "text/html; charset=utf-8", Encoding.UTF8.GetBytes(GetHtml()));
                return;
            }
            if (path == "/api/status")
            {
                Respond(s, "200 OK", "application/json", Encoding.UTF8.GetBytes(StatusJson()));
                return;
            }
            if (path == "/api/download" && method == "POST")
            {
                Respond(s, "200 OK", "application/json", Encoding.UTF8.GetBytes(Enqueue(body)));
                return;
            }
            if (path.StartsWith("/files/"))
            {
                ServeFile(s, Uri.UnescapeDataString(path.Substring(7)));
                return;
            }
            Respond(s, "404 Not Found", "text/plain", Encoding.UTF8.GetBytes("not found"));
        }

        static void Respond(Stream s, string status, string type, byte[] body)
        {
            var head = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: " + type +
                "\r\nContent-Length: " + body.Length +
                "\r\nAccess-Control-Allow-Origin: *\r\nAccess-Control-Allow-Methods: GET, POST, OPTIONS" +
                "\r\nAccess-Control-Allow-Headers: Content-Type\r\nConnection: close\r\n\r\n");
            s.Write(head, 0, head.Length);
            s.Write(body, 0, body.Length);
        }

        string GetHtml()
        {
            try
            {
                using (var st = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("index.html"))
                using (var r = new StreamReader(st))
                    return r.ReadToEnd();
            }
            catch { return "<html><body>Web UI resource missing. Rebuild the app.</body></html>"; }
        }

        string Enqueue(string body)
        {
            string url = JsonField(body, "url");
            if (string.IsNullOrEmpty(url)) return "{\"error\":\"missing url\"}";
            var job = new WebJob { Url = url };
            string q = JsonField(body, "quality") ?? "best";
            if (q == "mp3") job.Audio = true;
            else { int h; if (int.TryParse(q, out h)) job.Height = h; }
            string fmt = JsonField(body, "format");
            if (fmt != null) job.Container = fmt.ToLowerInvariant();
            lock (gate)
            {
                job.Id = (++counter).ToString();
                jobs[job.Id] = job;
                queue.Enqueue(job);
            }
            EnsureWorker();
            return "{\"id\":\"" + job.Id + "\"}";
        }

        static string JsonField(string body, string name)
        {
            var m = Regex.Match(body ?? "", "\"" + name + "\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : null;
        }

        void EnsureWorker()
        {
            lock (gate)
            {
                if (workerRunning) return;
                workerRunning = true;
            }
            ThreadPool.QueueUserWorkItem(delegate { WorkerLoop(); });
        }

        void WorkerLoop()
        {
            while (true)
            {
                WebJob job;
                lock (gate)
                {
                    if (queue.Count == 0) { workerRunning = false; return; }
                    job = queue.Dequeue();
                }
                RunJob(job);
            }
        }

        void RunJob(WebJob job)
        {
            job.Status = "running";
            var args = new List<string> { "-P", DownloadDir,
                "--newline", "--windows-filenames", "--continue", "--retries", "10", "--fragment-retries", "10"
            };
            if (!string.IsNullOrEmpty(ffmpegDir)) args.InsertRange(0, new[] { "--ffmpeg-location", ffmpegDir });
            if (job.Audio)
            {
                args.AddRange(new[] { "-o", "%(title)s.%(ext)s", "-x", "--audio-format", "mp3", "--audio-quality", "0" });
            }
            else
            {
                args.AddRange(new[] { "-o", "%(title)s [%(height)sp].%(ext)s", "--merge-output-format", job.Container });
                string avc = "[vcodec~='^(avc1|h264)']";
                if (job.Height > 0)
                {
                    var ladder = new Dictionary<int, int> { { 2160, 1440 }, { 1440, 1080 }, { 1080, 720 }, { 720, 480 }, { 480, 360 }, { 360, 240 } };
                    int h2 = ladder.ContainsKey(job.Height) ? ladder[job.Height] : job.Height;
                    args.AddRange(new[] { "-f", "bv*[height<=" + job.Height + "]" + avc + "+ba/bv*[height<=" + h2 + "]" + avc + "+ba/bv*[height<=" + job.Height + "]+ba/b[height<=" + job.Height + "]" });
                }
                else args.AddRange(new[] { "-f", "bv*" + avc + "+ba/bv*+ba/b" });
                args.AddRange(new[] { "-S", "res,fps,hdr:12,vcodec:h264,acodec:aac,ext:mp4:m4a" });
                args.AddRange(new[] { "--ppa", "Merger:-movflags +faststart" });
            }
            var browsers = GetBrowsers();
            if (browsers.Count > 0) args.AddRange(new[] { "--cookies-from-browser", browsers[0] });
            args.Add(job.Url);

            try
            {
                var psi = new ProcessStartInfo(ytDlp, JoinQuoted(args));
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;
                using (var p = new Process())
                {
                    p.StartInfo = psi;
                    p.OutputDataReceived += (s, e) => { if (e.Data != null) JobLine(job, e.Data); };
                    p.ErrorDataReceived += (s, e) => { if (e.Data != null) JobLine(job, e.Data); };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    p.WaitForExit();
                    if (p.ExitCode == 0)
                    {
                        job.Status = "done";
                        job.Pct = 100;
                        if (job.Message.Length == 0) job.Message = "Saved";
                    }
                    else job.Status = "error";
                }
            }
            catch (Exception ex)
            {
                job.Status = "error";
                job.Message = ex.Message;
            }
        }

        static void JobLine(WebJob job, string line)
        {
            var m = Regex.Match(line, @"\[download\]\s+(\d+(?:\.\d+)?)%");
            if (m.Success) job.Pct = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            var dest = Regex.Match(line, @"^\[download\] Destination: (.+)$");
            if (dest.Success) job.Message = "Saving: " + Path.GetFileName(dest.Groups[1].Value.Trim());
            var already = Regex.Match(line, @"^(.+?) has already been downloaded");
            if (already.Success) job.Message = "Already downloaded: " + Path.GetFileName(already.Groups[1].Value.Trim());
            var err = Regex.Match(line, @"^ERROR:\s*(.+)$");
            if (err.Success) job.Message = err.Groups[1].Value;
        }

        string StatusJson()
        {
            var sb = new StringBuilder();
            sb.Append("{\"port\":").Append(Port).Append(",\"dir\":\"").Append(Esc(DownloadDir)).Append("\",\"lan\":\"").Append(LanIp()).Append("\",\"jobs\":[");
            lock (gate)
            {
                bool first = true;
                foreach (var j in jobs.Values.OrderByDescending(j => int.Parse(j.Id)).Take(20))
                {
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append("{\"id\":\"").Append(j.Id).Append("\",\"url\":\"").Append(Esc(j.Url)).Append("\",\"status\":\"").Append(j.Status)
                      .Append("\",\"pct\":").Append(j.Pct.ToString("0.0", CultureInfo.InvariantCulture))
                      .Append(",\"message\":\"").Append(Esc(j.Message)).Append("\"}");
                }
            }
            sb.Append("],\"files\":[");
            bool f = true;
            if (Directory.Exists(DownloadDir))
            {
                foreach (var file in Directory.GetFiles(DownloadDir)
                    .Where(x => !x.EndsWith(".part") && !x.EndsWith(".ytdl"))
                    .OrderByDescending(File.GetLastWriteTime).Take(50))
                {
                    if (!f) sb.Append(',');
                    f = false;
                    sb.Append("\"").Append(Esc(Path.GetFileName(file))).Append("\"");
                }
            }
            sb.Append("]}");
            return sb.ToString();
        }

        static string Esc(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", " ");
        }

        static string LanIp()
        {
            try
            {
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    foreach (var addr in ni.GetIPProperties().UnicastAddresses)
                        if (addr.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(addr.Address))
                            return addr.Address.ToString();
                }
            }
            catch { }
            return "localhost";
        }

        void ServeFile(Stream s, string name)
        {
            try
            {
                string safe = Path.GetFileName(name);
                string full = Path.Combine(DownloadDir, safe);
                if (!File.Exists(full)) { Respond(s, "404 Not Found", "text/plain", Encoding.UTF8.GetBytes("not found")); return; }
                var bytes = File.ReadAllBytes(full);
                var head = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: " + bytes.Length +
                    "\r\nContent-Disposition: attachment; filename=\"" + safe + "\"\r\nConnection: close\r\n\r\n");
                s.Write(head, 0, head.Length);
                s.Write(bytes, 0, bytes.Length);
            }
            catch { }
        }

        static List<string> GetBrowsers()
        {
            var found = new List<string>();
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (Directory.Exists(Path.Combine(local, @"Google\Chrome\User Data"))) found.Add("chrome");
            if (Directory.Exists(Path.Combine(local, @"Microsoft\Edge\User Data"))) found.Add("edge");
            if (Directory.Exists(Path.Combine(roaming, @"Mozilla\Firefox\Profiles"))) found.Add("firefox");
            if (Directory.Exists(Path.Combine(local, @"BraveSoftware\Brave-Browser\User Data"))) found.Add("brave");
            return found;
        }

        static string JoinQuoted(IEnumerable<string> args)
        {
            return string.Join(" ", args.Select(a =>
                a.IndexOfAny(new[] { ' ', '\t', '"' }) >= 0 ? "\"" + a.Replace("\"", "\\\"") + "\"" : a).ToArray());
        }
    }
}
