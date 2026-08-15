using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace VoidReaper
{
    public partial class Form1 : Form
    {
        private enum Lang { RU, EN, ZH, ES, HI }

        private Panel titleBar;
        private Label lblTitle, lblStatus, lblLoopInfo, lblSettings, lblAuthor;
        private Label lblHotRec, lblHotPlay, lblAccent, lblTheme, lblSpeed;
        private ComboBox cmbLang, cmbAccent, cmbTheme;
        private TextBox txtLoops, txtHotRec, txtHotPlay;
        private TrackBar trkSpeed;
        private CheckBox chkShutdown, chkTransparency;
        private Button btnRecord, btnPlay, btnExit, btnMin;
        private System.Windows.Forms.Timer animTimer;
        private double animT = 0;

        private Lang currentLang = Lang.EN;
        private string statusKey = "ready";
        private object[] statusArgs = null;
        private volatile bool isRecording = false;
        private volatile bool isPlaying = false;
        private volatile bool stopRequested = false;
        private List<InputEvent> events = new List<InputEvent>(4096);
        private Stopwatch recTimer = new Stopwatch();
        private Stopwatch playTimer = new Stopwatch();
        private Thread playThread;
        private IntPtr mouseHookID = IntPtr.Zero;
        private IntPtr keyboardHookID = IntPtr.Zero;
        private HookProc mouseProc;
        private HookProc keyboardProc;
        private bool dragging = false;
        private Point dragCursorPoint, dragFormPoint;
        private Keys recordHotkey = Keys.F9;
        private Keys playHotkey = Keys.F10;
        private Color bgC, panelC, ctrlC, textC, dimC;

        private static readonly Color[] Accents = new Color[]
        {
            Color.FromArgb(150, 80, 255), Color.FromArgb(235, 69, 95), Color.FromArgb(35, 165, 89),
            Color.FromArgb(88, 101, 242), Color.FromArgb(255, 160, 60), Color.FromArgb(255, 100, 200)
        };

        public Form1()
        {
            mouseProc = new HookProc(HookMouseCallback);
            keyboardProc = new HookProc(HookKeyboardCallback);
            InitializeUI();
            DetectSystemLanguage();
            LoadSettings();
            ApplyTheme();
            ApplyLanguage();
            LoadMacro();
            OptimizeMemory();
        }

        private void DetectSystemLanguage()
        {
            string sysLang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLower();
            switch (sysLang)
            {
                case "ru": currentLang = Lang.RU; break;
                case "zh": currentLang = Lang.ZH; break;
                case "es": currentLang = Lang.ES; break;
                case "hi": currentLang = Lang.HI; break;
                default: currentLang = Lang.EN; break;
            }
            cmbLang.SelectedIndex = (int)currentLang;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try { int v = 2; DwmSetWindowAttribute(this.Handle, 33, ref v, 4); } catch { }
            SetHooks();
        }

        private Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }

        private Color Lerp(Color a, Color b, double t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        private void Round(Control c, int r)
        {
            GraphicsPath gp = new GraphicsPath();
            gp.AddArc(0, 0, r, r, 180, 90);
            gp.AddArc(c.Width - r, 0, r, r, 270, 90);
            gp.AddArc(c.Width - r, c.Height - r, r, r, 0, 90);
            gp.AddArc(0, c.Height - r, r, r, 90, 90);
            gp.CloseFigure();
            c.Region = new Region(gp);
        }

        private void OptimizeMemory()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
            }
        }

        private void InitializeUI()
        {
            this.Text = "VoidReaper";
            this.ClientSize = new Size(400, 580);
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Font = new Font("Segoe UI", 10, FontStyle.Bold);
            this.TopMost = true;

            titleBar = new Panel();
            titleBar.Dock = DockStyle.Top;
            titleBar.Height = 46;
            titleBar.MouseDown += TitleBar_MouseDown;
            titleBar.MouseMove += TitleBar_MouseMove;
            titleBar.MouseUp += TitleBar_MouseUp;

            lblTitle = new Label();
            lblTitle.Text = "VOID REAPER ∞";
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(14, 10);
            lblTitle.Font = new Font("Segoe UI Black", 13);

            cmbLang = new ComboBox();
            cmbLang.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbLang.FlatStyle = FlatStyle.Flat;
            cmbLang.Width = 95;
            cmbLang.Location = new Point(252, 11);
            cmbLang.Items.Add("Русский");
            cmbLang.Items.Add("English");
            cmbLang.Items.Add("中文");
            cmbLang.Items.Add("Español");
            cmbLang.Items.Add("हिन्दी");
            cmbLang.SelectedIndexChanged += (s, e) => { currentLang = (Lang)cmbLang.SelectedIndex; ApplyLanguage(); SaveSettings(); };

            btnMin = new Button();
            btnMin.Text = "_";
            btnMin.Size = new Size(32, 28);
            btnMin.Location = new Point(354, 9);
            btnMin.FlatStyle = FlatStyle.Flat;
            btnMin.FlatAppearance.BorderSize = 0;
            btnMin.Font = new Font("Segoe UI", 11, FontStyle.Bold);
            btnMin.Cursor = Cursors.Hand;
            btnMin.Click += (s, e) => { this.WindowState = FormWindowState.Minimized; OptimizeMemory(); };
            Round(btnMin, 6);

            titleBar.Controls.Add(lblTitle);
            titleBar.Controls.Add(cmbLang);
            titleBar.Controls.Add(btnMin);
            this.Controls.Add(titleBar);

            lblStatus = new Label();
            lblStatus.AutoSize = true;
            lblStatus.Location = new Point(20, 58);
            this.Controls.Add(lblStatus);

            lblLoopInfo = new Label();
            lblLoopInfo.AutoSize = true;
            lblLoopInfo.Location = new Point(20, 90);
            lblLoopInfo.Font = new Font("Segoe UI", 9);
            this.Controls.Add(lblLoopInfo);

            txtLoops = new TextBox();
            txtLoops.Text = "1";
            txtLoops.Location = new Point(20, 112);
            txtLoops.Width = 360;
            txtLoops.BorderStyle = BorderStyle.FixedSingle;
            txtLoops.Font = new Font("Segoe UI", 11);
            txtLoops.TextAlign = HorizontalAlignment.Center;
            txtLoops.MaxLength = 9;
            this.Controls.Add(txtLoops);
            Round(txtLoops, 8);

            btnRecord = CreateButton("R", 20, 150, C(218, 55, 60), C(235, 80, 85));
            btnPlay = CreateButton("P", 20, 192, C(35, 165, 89), C(52, 190, 110));
            btnRecord.Click += (s, e) => { ToggleRecording(); this.ActiveControl = null; };
            btnPlay.Click += (s, e) => { TogglePlayback(); this.ActiveControl = null; };
            this.Controls.Add(btnRecord);
            this.Controls.Add(btnPlay);

            lblSettings = new Label();
            lblSettings.AutoSize = true;
            lblSettings.Location = new Point(20, 242);
            this.Controls.Add(lblSettings);

            lblHotRec = new Label(); lblHotRec.AutoSize = true; lblHotRec.Location = new Point(20, 272);
            txtHotRec = new TextBox(); txtHotRec.Location = new Point(230, 268); txtHotRec.Width = 150;
            txtHotRec.ReadOnly = true; txtHotRec.TextAlign = HorizontalAlignment.Center; txtHotRec.Text = "F9";
            txtHotRec.KeyDown += TxtHotRec_KeyDown;
            Round(txtHotRec, 8);
            this.Controls.Add(lblHotRec); this.Controls.Add(txtHotRec);

            lblHotPlay = new Label(); lblHotPlay.AutoSize = true; lblHotPlay.Location = new Point(20, 304);
            txtHotPlay = new TextBox(); txtHotPlay.Location = new Point(230, 300); txtHotPlay.Width = 150;
            txtHotPlay.ReadOnly = true; txtHotPlay.TextAlign = HorizontalAlignment.Center; txtHotPlay.Text = "F10";
            txtHotPlay.KeyDown += TxtHotPlay_KeyDown;
            Round(txtHotPlay, 8);
            this.Controls.Add(lblHotPlay); this.Controls.Add(txtHotPlay);

            lblAccent = new Label(); lblAccent.AutoSize = true; lblAccent.Location = new Point(20, 336);
            cmbAccent = new ComboBox();
            cmbAccent.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbAccent.FlatStyle = FlatStyle.Flat;
            cmbAccent.Width = 150;
            cmbAccent.Location = new Point(230, 332);
            cmbAccent.Items.Add("Purple"); cmbAccent.Items.Add("Red"); cmbAccent.Items.Add("Green");
            cmbAccent.Items.Add("Blurple"); cmbAccent.Items.Add("Orange"); cmbAccent.Items.Add("Pink");
            cmbAccent.SelectedIndexChanged += (s, e) => { ApplyTheme(); SaveSettings(); };
            this.Controls.Add(lblAccent); this.Controls.Add(cmbAccent);

            lblTheme = new Label(); lblTheme.AutoSize = true; lblTheme.Location = new Point(20, 368);
            cmbTheme = new ComboBox();
            cmbTheme.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbTheme.FlatStyle = FlatStyle.Flat;
            cmbTheme.Width = 150;
            cmbTheme.Location = new Point(230, 364);
            cmbTheme.Items.Add("Discord"); cmbTheme.Items.Add("AMOLED"); cmbTheme.Items.Add("Light");
            cmbTheme.SelectedIndexChanged += (s, e) => { ApplyTheme(); SaveSettings(); };
            this.Controls.Add(lblTheme); this.Controls.Add(cmbTheme);

            lblSpeed = new Label(); lblSpeed.AutoSize = true; lblSpeed.Location = new Point(20, 400);
            trkSpeed = new TrackBar();
            trkSpeed.Location = new Point(225, 394);
            trkSpeed.Width = 155;
            trkSpeed.Minimum = 50;
            trkSpeed.Maximum = 200;
            trkSpeed.Value = 100;
            trkSpeed.TickFrequency = 25;
            trkSpeed.Scroll += (s, e) => { UpdateSpeedLabel(); SaveSettings(); };
            this.Controls.Add(lblSpeed); this.Controls.Add(trkSpeed);

            chkShutdown = new CheckBox();
            chkShutdown.AutoSize = true;
            chkShutdown.Location = new Point(20, 430);
            chkShutdown.FlatStyle = FlatStyle.Flat;
            chkShutdown.Cursor = Cursors.Hand;
            chkShutdown.Font = new Font("Segoe UI", 9, FontStyle.Bold);
            chkShutdown.CheckedChanged += (s, e) => SaveSettings();
            this.Controls.Add(chkShutdown);

            chkTransparency = new CheckBox();
            chkTransparency.AutoSize = true;
            chkTransparency.Location = new Point(20, 458);
            chkTransparency.FlatStyle = FlatStyle.Flat;
            chkTransparency.Cursor = Cursors.Hand;
            chkTransparency.Font = new Font("Segoe UI", 9, FontStyle.Bold);
            chkTransparency.CheckedChanged += (s, e) =>
            {
                this.Opacity = chkTransparency.Checked ? 0.80 : 1.0;
                SaveSettings();
            };
            this.Controls.Add(chkTransparency);

            btnExit = CreateButton("X", 20, 492, C(78, 80, 88), C(95, 97, 105));
            btnExit.Click += (s, e) => { if (!isPlaying) Application.Exit(); };
            this.Controls.Add(btnExit);

            // Кнопка автора с прямой ссылкой на ваш Boosty
            lblAuthor = new Label();
            lblAuthor.Text = "© WantYouWant | supporting";
            lblAuthor.Location = new Point(0, 542);
            lblAuthor.Size = new Size(400, 30);
            lblAuthor.TextAlign = ContentAlignment.MiddleCenter;
            lblAuthor.Font = new Font("Segoe UI", 9, FontStyle.Underline);
            lblAuthor.Cursor = Cursors.Hand;
            lblAuthor.Click += (s, e) =>
            {
                try
                {
                    Process.Start(new ProcessStartInfo("https://boosty.to/wantyouwant/donate") { UseShellExecute = true });
                }
                catch { }
            };
            this.Controls.Add(lblAuthor);

            animTimer = new System.Windows.Forms.Timer();
            animTimer.Interval = 40;
            animTimer.Tick += AnimTick;
            animTimer.Start();

            cmbAccent.SelectedIndex = 0;
            cmbTheme.SelectedIndex = 0;
        }

        private void AnimTick(object sender, EventArgs e)
        {
            if (this.WindowState == FormWindowState.Minimized) return;
            animT += 0.08;
            int a = cmbAccent.SelectedIndex; if (a < 0) a = 0;
            double k = (Math.Sin(animT) + 1) / 2;
            lblTitle.ForeColor = Lerp(Accents[a], Color.White, 0.2 + k * 0.5);
        }

        private Button CreateButton(string text, int x, int y, Color baseC, Color hoverC)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Location = new Point(x, y);
            btn.Size = new Size(360, 38);
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.BackColor = baseC;
            btn.ForeColor = Color.White;
            btn.FlatAppearance.MouseOverBackColor = hoverC;
            btn.FlatAppearance.MouseDownBackColor = baseC;
            btn.Font = new Font("Segoe UI", 10, FontStyle.Bold);
            btn.Cursor = Cursors.Hand;
            Round(btn, 10);
            return btn;
        }

        private void TxtHotRec_KeyDown(object sender, KeyEventArgs e)
        {
            recordHotkey = e.KeyCode;
            txtHotRec.Text = e.KeyCode.ToString();
            e.SuppressKeyPress = true;
            UpdateButtonTitles();
            SaveSettings();
        }

        private void TxtHotPlay_KeyDown(object sender, KeyEventArgs e)
        {
            playHotkey = e.KeyCode;
            txtHotPlay.Text = e.KeyCode.ToString();
            e.SuppressKeyPress = true;
            UpdateButtonTitles();
            SaveSettings();
        }

        private void UpdateSpeedLabel()
        {
            lblSpeed.Text = T("speed") + " " + trkSpeed.Value + "%";
        }

        private void ApplyTheme()
        {
            int t = cmbTheme.SelectedIndex; if (t < 0) t = 0;
            if (t == 0) { bgC = C(49, 51, 56); panelC = C(43, 45, 49); ctrlC = C(30, 31, 34); textC = C(219, 222, 225); dimC = C(148, 155, 164); }
            else if (t == 1) { bgC = Color.Black; panelC = C(10, 10, 10); ctrlC = C(18, 18, 18); textC = Color.White; dimC = Color.Gray; }
            else { bgC = C(240, 240, 245); panelC = C(226, 226, 234); ctrlC = Color.White; textC = C(30, 30, 30); dimC = C(90, 90, 90); }

            this.BackColor = bgC;
            this.ForeColor = textC;
            titleBar.BackColor = panelC;
            lblSettings.ForeColor = Accents[cmbAccent.SelectedIndex < 0 ? 0 : cmbAccent.SelectedIndex];
            lblStatus.ForeColor = dimC;
            lblLoopInfo.ForeColor = dimC;
            lblHotRec.ForeColor = dimC;
            lblHotPlay.ForeColor = dimC;
            lblAccent.ForeColor = dimC;
            lblTheme.ForeColor = dimC;
            lblSpeed.ForeColor = dimC;
            lblAuthor.ForeColor = dimC;
            chkShutdown.ForeColor = textC;
            chkTransparency.ForeColor = textC;

            cmbLang.BackColor = ctrlC; cmbLang.ForeColor = textC;
            cmbAccent.BackColor = ctrlC; cmbAccent.ForeColor = textC;
            cmbTheme.BackColor = ctrlC; cmbTheme.ForeColor = textC;
            txtLoops.BackColor = ctrlC; txtLoops.ForeColor = textC;
            txtHotRec.BackColor = ctrlC; txtHotRec.ForeColor = textC;
            txtHotPlay.BackColor = ctrlC; txtHotPlay.ForeColor = textC;
            trkSpeed.BackColor = bgC;
            btnMin.BackColor = ctrlC; btnMin.ForeColor = textC;
        }

        private void UpdateButtonTitles()
        {
            btnRecord.Text = txtHotRec.Text + "  |  " + T("btnRecord");
            btnPlay.Text = txtHotPlay.Text + "  |  " + T("btnPlay");
        }

        private void ApplyLanguage()
        {
            lblTitle.Text = "VOID REAPER ∞";
            lblLoopInfo.Text = T("loops");
            btnExit.Text = T("btnExit");
            UpdateButtonTitles();
            lblSettings.Text = T("settings");
            lblHotRec.Text = T("hotRec");
            lblHotPlay.Text = T("hotPlay");
            lblAccent.Text = T("accent");
            lblTheme.Text = T("theme");
            chkShutdown.Text = T("shutdown");
            chkTransparency.Text = T("transparency");
            UpdateSpeedLabel();
            lblStatus.Text = GetStatusText();
        }

        private string GetStatusText()
        {
            string text = T(statusKey);
            if (statusArgs != null && statusArgs.Length > 0) return string.Format(text, statusArgs);
            return text;
        }

        private void SetStatus(string key, params object[] args)
        {
            statusKey = key;
            statusArgs = args;
            lblStatus.Text = GetStatusText();
        }

        private string T(string key)
        {
            Dictionary<string, string> dict;
            if (LangDb.TryGetValue(currentLang, out dict))
            {
                string val;
                if (dict.TryGetValue(key, out val)) return val;
            }
            return key;
        }

        private void TitleBar_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                dragging = true;
                dragCursorPoint = Cursor.Position;
                dragFormPoint = this.Location;
            }
        }

        private void TitleBar_MouseMove(object sender, MouseEventArgs e)
        {
            if (dragging)
            {
                Point dif = Point.Subtract(Cursor.Position, new Size(dragCursorPoint));
                this.Location = Point.Add(dragFormPoint, new Size(dif));
            }
        }

        private void TitleBar_MouseUp(object sender, MouseEventArgs e) { dragging = false; }

        private bool OwnWindow(int x, int y)
        {
            return x >= this.Left && x <= this.Right && y >= this.Top && y <= this.Bottom;
        }

        private void ToggleRecording()
        {
            if (isPlaying) return;
            if (!isRecording)
            {
                events.Clear();
                recTimer.Restart();
                isRecording = true;
                SetStatus("recording");
                lblStatus.ForeColor = C(235, 69, 95);
            }
            else
            {
                isRecording = false;
                SaveMacro();
                SetStatus("recorded", events.Count);
                lblStatus.ForeColor = C(35, 165, 89);
                OptimizeMemory();
            }
        }

        private void SaveMacro()
        {
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VoidReaper.last.vrm");
                using (BinaryWriter bw = new BinaryWriter(File.Create(path)))
                {
                    bw.Write(events.Count);
                    foreach (var ev in events)
                    {
                        bw.Write(ev.Timestamp);
                        bw.Write(ev.IsMouse ? (byte)1 : (byte)0);
                        bw.Write(ev.Message);
                        bw.Write(ev.X);
                        bw.Write(ev.Y);
                        bw.Write(ev.Data);
                    }
                }
            }
            catch { }
        }

        private void LoadMacro()
        {
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VoidReaper.last.vrm");
                if (!File.Exists(path)) return;
                using (BinaryReader br = new BinaryReader(File.OpenRead(path)))
                {
                    int count = br.ReadInt32();
                    if (count <= 0 || count > 5000000) return;
                    events.Clear();
                    for (int i = 0; i < count; i++)
                    {
                        InputEvent ev = new InputEvent();
                        ev.Timestamp = br.ReadInt64();
                        ev.IsMouse = br.ReadByte() == 1;
                        ev.Message = br.ReadUInt32();
                        ev.X = br.ReadInt32();
                        ev.Y = br.ReadInt32();
                        ev.Data = br.ReadUInt32();
                        events.Add(ev);
                    }
                    if (events.Count > 0)
                    {
                        SetStatus("loaded", events.Count);
                        lblStatus.ForeColor = dimC;
                    }
                }
            }
            catch { }
        }

        private void TogglePlayback()
        {
            if (isRecording) return;
            if (!isPlaying)
            {
                if (events.Count == 0)
                {
                    MessageBox.Show(T("msgEmpty"), T("msgTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                int loops;
                if (!int.TryParse(txtLoops.Text, out loops)) loops = 1;
                if (loops == 0) loops = int.MaxValue;
                bool doShutdown = chkShutdown.Checked;
                double speed = trkSpeed.Value / 100.0;
                stopRequested = false;
                isPlaying = true;
                lblStatus.ForeColor = C(88, 101, 242);
                playThread = new Thread(() => PlayLoop(loops, doShutdown, speed));
                playThread.Priority = ThreadPriority.Highest;
                playThread.Start();
            }
            else
            {
                stopRequested = true;
                isPlaying = false;
                SetStatus("stopped");
                lblStatus.ForeColor = dimC;
                OptimizeMemory();
            }
        }

        private void PlayLoop(int loops, bool doShutdown, double speed)
        {
            Rectangle virtualScreen = SystemInformation.VirtualScreen;
            string totalStr = (loops == int.MaxValue) ? "∞" : loops.ToString();

            for (int i = 0; i < loops; i++)
            {
                if (stopRequested) break;

                int currentLoop = i + 1;
                if (this.InvokeRequired)
                {
                    this.Invoke(new Action(() => SetStatus("playingLoop", currentLoop, totalStr)));
                }

                long baseTime = events[0].Timestamp;
                playTimer.Restart();
                foreach (var evt in events)
                {
                    if (stopRequested) break;
                    long targetTime = (long)((evt.Timestamp - baseTime) / speed);
                    while (playTimer.ElapsedMilliseconds < targetTime) Thread.Yield();
                    SendEvent(evt, virtualScreen);
                }
            }
            bool finished = !stopRequested;
            if (this.InvokeRequired)
            {
                this.Invoke(new Action(() =>
                {
                    if (finished)
                    {
                        isPlaying = false;
                        SetStatus("ready");
                        lblStatus.ForeColor = dimC;
                        OptimizeMemory();
                    }
                }));
            }
            if (finished && doShutdown)
            {
                try
                {
                    Process.Start(new ProcessStartInfo("shutdown", "/s /t 0 /f") { UseShellExecute = false, CreateNoWindow = true });
                }
                catch { }
            }
        }

        private void SendEvent(InputEvent evt, Rectangle screen)
        {
            INPUT input = new INPUT();
            if (evt.IsMouse)
            {
                input.type = INPUT_MOUSE;
                input.U.mi.dx = (evt.X - screen.X) * 65535 / screen.Width;
                input.U.mi.dy = (evt.Y - screen.Y) * 65535 / screen.Height;
                input.U.mi.mouseData = evt.Data;
                input.U.mi.dwFlags = GetMouseFlags(evt.Message);
                input.U.mi.time = 0;
                input.U.mi.dwExtraInfo = IntPtr.Zero;
            }
            else
            {
                input.type = INPUT_KEYBOARD;
                ushort vk = (ushort)evt.Data;
                ushort scan = (ushort)MapVirtualKey(vk, 0);

                input.U.ki.wVk = vk;
                input.U.ki.wScan = scan;
                input.U.ki.dwFlags = GetKeyboardFlags(evt.Message);
                input.U.ki.time = 0;
                input.U.ki.dwExtraInfo = IntPtr.Zero;
            }
            SendInput(1, new INPUT[] { input }, Marshal.SizeOf(typeof(INPUT)));
        }

        private uint GetMouseFlags(uint msg)
        {
            switch (msg)
            {
                case WM_MOUSEMOVE: return MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE;
                case WM_LBUTTONDOWN: return MOUSEEVENTF_LEFTDOWN;
                case WM_LBUTTONUP: return MOUSEEVENTF_LEFTUP;
                case WM_RBUTTONDOWN: return MOUSEEVENTF_RIGHTDOWN;
                case WM_RBUTTONUP: return MOUSEEVENTF_RIGHTUP;
                case WM_MBUTTONDOWN: return MOUSEEVENTF_MIDDLEDOWN;
                case WM_MBUTTONUP: return MOUSEEVENTF_MIDDLEUP;
                case WM_MOUSEWHEEL: return MOUSEEVENTF_WHEEL;
                case WM_XBUTTONDOWN: return MOUSEEVENTF_XDOWN;
                case WM_XBUTTONUP: return MOUSEEVENTF_XUP;
                default: return 0;
            }
        }

        private uint GetKeyboardFlags(uint msg)
        {
            if (msg == WM_KEYUP || msg == WM_SYSKEYUP) return KEYEVENTF_KEYUP;
            return 0;
        }

        private void SetHooks()
        {
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                mouseHookID = SetWindowsHookEx(WH_MOUSE_LL, mouseProc, GetModuleHandle(curModule.ModuleName), 0);
                keyboardHookID = SetWindowsHookEx(WH_KEYBOARD_LL, keyboardProc, GetModuleHandle(curModule.ModuleName), 0);
            }
        }

        private void UnhookEvents()
        {
            if (mouseHookID != IntPtr.Zero) UnhookWindowsHookEx(mouseHookID);
            if (keyboardHookID != IntPtr.Zero) UnhookWindowsHookEx(keyboardHookID);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            animTimer.Stop();
            UnhookEvents();
            SaveSettings();
            base.OnFormClosed(e);
        }

        private void SaveSettings()
        {
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VoidReaper.cfg");
                List<string> lines = new List<string>();
                lines.Add("lang=" + (int)currentLang);
                lines.Add("accent=" + cmbAccent.SelectedIndex);
                lines.Add("theme=" + cmbTheme.SelectedIndex);
                lines.Add("speed=" + trkSpeed.Value);
                lines.Add("shutdown=" + (chkShutdown.Checked ? 1 : 0));
                lines.Add("transparency=" + (chkTransparency.Checked ? 1 : 0));
                lines.Add("hotrec=" + (int)recordHotkey);
                lines.Add("hotplay=" + (int)playHotkey);
                File.WriteAllLines(path, lines);
            }
            catch { }
        }

        private void LoadSettings()
        {
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VoidReaper.cfg");
                if (!File.Exists(path)) return;
                foreach (string line in File.ReadAllLines(path))
                {
                    string[] kv = line.Split('=');
                    if (kv.Length != 2) continue;
                    int v; int.TryParse(kv[1], out v);
                    switch (kv[0])
                    {
                        case "lang": if (v >= 0 && v < 5) cmbLang.SelectedIndex = v; break;
                        case "accent": if (v >= 0 && v < Accents.Length) cmbAccent.SelectedIndex = v; break;
                        case "theme": if (v >= 0 && v < 3) cmbTheme.SelectedIndex = v; break;
                        case "speed": if (v >= 50 && v <= 200) trkSpeed.Value = v; break;
                        case "shutdown": chkShutdown.Checked = v == 1; break;
                        case "transparency":
                            chkTransparency.Checked = v == 1;
                            this.Opacity = chkTransparency.Checked ? 0.80 : 1.0;
                            break;
                        case "hotrec": recordHotkey = (Keys)v; txtHotRec.Text = recordHotkey.ToString(); break;
                        case "hotplay": playHotkey = (Keys)v; txtHotPlay.Text = playHotkey.ToString(); break;
                    }
                }
            }
            catch { }
        }

        private IntPtr HookMouseCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && isRecording)
            {
                MSLLHOOKSTRUCT hookStruct = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
                if (!OwnWindow(hookStruct.pt.x, hookStruct.pt.y))
                {
                    events.Add(new InputEvent
                    {
                        Timestamp = recTimer.ElapsedMilliseconds,
                        IsMouse = true,
                        Message = (uint)wParam.ToInt32(),
                        X = hookStruct.pt.x,
                        Y = hookStruct.pt.y,
                        Data = hookStruct.mouseData
                    });
                }
            }
            return CallNextHookEx(mouseHookID, nCode, wParam, lParam);
        }

        private IntPtr HookKeyboardCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                KBDLLHOOKSTRUCT hookStruct = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                bool isKeyDown = wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN;
                if (isKeyDown)
                {
                    if (hookStruct.vkCode == (uint)recordHotkey)
                    {
                        ToggleRecording();
                        return (IntPtr)1;
                    }
                    if (hookStruct.vkCode == (uint)playHotkey)
                    {
                        TogglePlayback();
                        return (IntPtr)1;
                    }
                }
                if (isRecording && GetForegroundWindow() != this.Handle)
                {
                    events.Add(new InputEvent
                    {
                        Timestamp = recTimer.ElapsedMilliseconds,
                        IsMouse = false,
                        Message = (uint)wParam.ToInt32(),
                        X = 0,
                        Y = 0,
                        Data = hookStruct.vkCode
                    });
                }
            }
            return CallNextHookEx(keyboardHookID, nCode, wParam, lParam);
        }

        private class InputEvent
        {
            public long Timestamp;
            public bool IsMouse;
            public uint Message;
            public int X;
            public int Y;
            public uint Data;
        }

        private static readonly Dictionary<Lang, Dictionary<string, string>> LangDb = new Dictionary<Lang, Dictionary<string, string>>
        {
            { Lang.RU, new Dictionary<string, string> {
                { "ready", "СИСТЕМА ГОТОВА" }, { "recording", "ЗАПИСЬ ДЕЙСТВИЙ..." }, { "recorded", "ЗАПИСАНО: {0} СОБЫТИЙ" },
                { "playingLoop", "ВОСПРОИЗВЕДЕНИЕ ({0} / {1})" }, { "stopped", "ОСТАНОВЛЕНО" }, { "loaded", "ПОСЛЕДНИЙ МАКРОС: {0} СОБЫТИЙ" },
                { "loops", "Повторы (0 = бесконечно):" },
                { "btnRecord", "ЗАПИСЬ / СТОП" }, { "btnPlay", "ИГРАТЬ / СТОП" }, { "btnExit", "ВЫХОД" },
                { "msgEmpty", "Сначала запиши действия!" }, { "msgTitle", "VoidReaper" },
                { "settings", "НАСТРОЙКИ" }, { "hotRec", "Клавиша записи:" }, { "hotPlay", "Клавиша запуска:" },
                { "accent", "Цвет акцента:" }, { "theme", "Тема:" },
                { "speed", "Скорость:" }, { "shutdown", "Выключить ПК после макроса" }, { "transparency", "Прозрачность" } } },
            { Lang.EN, new Dictionary<string, string> {
                { "ready", "SYSTEM READY" }, { "recording", "RECORDING..." }, { "recorded", "RECORDED: {0} EVENTS" },
                { "playingLoop", "PLAYING ({0} / {1})" }, { "stopped", "STOPPED" }, { "loaded", "LAST MACRO: {0} EVENTS" },
                { "loops", "Loops (0 = infinite):" },
                { "btnRecord", "RECORD / STOP" }, { "btnPlay", "PLAY / STOP" }, { "btnExit", "EXIT" },
                { "msgEmpty", "Record actions first!" }, { "msgTitle", "VoidReaper" },
                { "settings", "SETTINGS" }, { "hotRec", "Record key:" }, { "hotPlay", "Play key:" },
                { "accent", "Accent color:" }, { "theme", "Theme:" },
                { "speed", "Speed:" }, { "shutdown", "Shut down PC after macro" }, { "transparency", "Transparency" } } },
            { Lang.ZH, new Dictionary<string, string> {
                { "ready", "系统就绪" }, { "recording", "正在录制..." }, { "recorded", "已录制：{0} 个事件" },
                { "playingLoop", "正在播放 ({0} / {1})" }, { "stopped", "已停止" }, { "loaded", "上次宏：{0} 个事件" },
                { "loops", "循环次数（0 = 无限）:" },
                { "btnRecord", "录制 / 停止" }, { "btnPlay", "播放 / 停止" }, { "btnExit", "退出" },
                { "msgEmpty", "请先录制操作！" }, { "msgTitle", "VoidReaper" },
                { "settings", "设置" }, { "hotRec", "录制键:" }, { "hotPlay", "播放键:" },
                { "accent", "强调色:" }, { "theme", "主题:" },
                { "speed", "速度:" }, { "shutdown", "宏结束后关闭电脑" }, { "transparency", "透明度" } } },
            { Lang.ES, new Dictionary<string, string> {
                { "ready", "SISTEMA LISTO" }, { "recording", "GRABANDO..." }, { "recorded", "GRABADO: {0} EVENTOS" },
                { "playingLoop", "REPRODUCIENDO ({0} / {1})" }, { "stopped", "DETENIDO" }, { "loaded", "ÚLTIMO MACRO: {0} EVENTOS" },
                { "loops", "Repeticiones (0 = infinito):" },
                { "btnRecord", "GRABAR / PARAR" }, { "btnPlay", "REPRODUCIR / PARAR" }, { "btnExit", "SALIR" },
                { "msgEmpty", "¡Graba acciones primero!" }, { "msgTitle", "VoidReaper" },
                { "settings", "AJUSTES" }, { "hotRec", "Tecla grabar:" }, { "hotPlay", "Tecla reproducir:" },
                { "accent", "Color de acento:" }, { "theme", "Tema:" },
                { "speed", "Velocidad:" }, { "shutdown", "Apagar PC tras el macro" }, { "transparency", "Transparencia" } } },
            { Lang.HI, new Dictionary<string, string> {
                { "ready", "सिस्टम तैयार है" }, { "recording", "रिकॉर्डिंग हो रही है..." }, { "recorded", "रिकॉर्ड किए गए: {0} इवेंट" },
                { "playingLoop", "चलाया जा रहा है ({0} / {1})" }, { "stopped", "रोक दिया गया" }, { "loaded", "पिछला मैक्रो: {0} इवेंट" },
                { "loops", "लूप (0 = अनंत):" },
                { "btnRecord", "रिकॉर्ड / स्टॉप" }, { "btnPlay", "चलाएँ / स्टॉप" }, { "btnExit", "बाहर निकलें" },
                { "msgEmpty", "पहले रिकॉर्ड करें!" }, { "msgTitle", "VoidReaper" },
                { "settings", "सेटिंग्स" }, { "hotRec", "रिकॉर्ड कुंजी:" }, { "hotPlay", "प्ले कुंजी:" },
                { "accent", "एक्सेंट रंग:" }, { "theme", "थीम:" },
                { "speed", "गति:" }, { "shutdown", "मैक्रो के बाद PC बंद करें" }, { "transparency", "पारदर्शिता" } } }
        };

        private const int WH_MOUSE_LL = 14;
        private const int WH_KEYBOARD_LL = 13;
        private const uint WM_MOUSEMOVE = 0x0200;
        private const uint WM_LBUTTONDOWN = 0x0201;
        private const uint WM_LBUTTONUP = 0x0202;
        private const uint WM_RBUTTONDOWN = 0x0204;
        private const uint WM_RBUTTONUP = 0x0205;
        private const uint WM_MBUTTONDOWN = 0x0207;
        private const uint WM_MBUTTONUP = 0x0208;
        private const uint WM_MOUSEWHEEL = 0x020A;
        private const uint WM_XBUTTONDOWN = 0x020B;
        private const uint WM_XBUTTONUP = 0x020C;
        private const uint WM_KEYDOWN = 0x0100;
        private const uint WM_KEYUP = 0x0101;
        private const uint WM_SYSKEYDOWN = 0x0104;
        private const uint WM_SYSKEYUP = 0x0105;
        private const uint INPUT_MOUSE = 0;
        private const uint INPUT_KEYBOARD = 1;
        private const uint MOUSEEVENTF_MOVE = 0x0001;
        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;
        private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
        private const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
        private const uint MOUSEEVENTF_XDOWN = 0x0080;
        private const uint MOUSEEVENTF_XUP = 0x0100;
        private const uint MOUSEEVENTF_WHEEL = 0x0800;
        private const uint MOUSEEVENTF_ABSOLUTE = 0x8000;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        public delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int x; public int y; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT { public uint type; public InputUnion U; }

        [StructLayout(LayoutKind.Explicit)]
        public struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

        [DllImport("kernel32.dll")]
        private static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);
    }
}