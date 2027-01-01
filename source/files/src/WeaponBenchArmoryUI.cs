using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace WeaponBench
{
    /// <summary>
    /// Armory-panel skin using the in-game Settings window palette:
    /// burnt-orange title bar, near-black body, olive-brown tiles, cream text.
    /// </summary>
    internal static class ArmoryColors
    {
        // Palette sampled from the in-game Settings window: burnt-orange title bar,
        // near-black body, olive-brown buttons and warm cream text.
        public static readonly Color Panel = Color.FromArgb(11, 8, 6);
        public static readonly Color PanelLine = Color.FromArgb(49, 36, 23);
        public static readonly Color Header = Color.FromArgb(177, 78, 24);
        public static readonly Color HeaderSubtitle = Color.FromArgb(233, 196, 154);
        public static readonly Color TabBar = Color.FromArgb(22, 15, 9);
        public static readonly Color Strip = Color.FromArgb(25, 18, 11);
        public static readonly Color TabActive = Color.FromArgb(61, 45, 28);
        public static readonly Color TabHover = Color.FromArgb(32, 23, 14);
        public static readonly Color CatActive = Color.FromArgb(38, 27, 17);
        public static readonly Color CatHover = Color.FromArgb(24, 17, 10);
        public static readonly Color Tile = Color.FromArgb(77, 57, 35);
        public static readonly Color TileHover = Color.FromArgb(95, 70, 43);
        public static readonly Color TileCurrent = Color.FromArgb(44, 32, 20);
        public static readonly Color TilePending = Color.FromArgb(111, 52, 20);
        public static readonly Color TileHoverBorder = Color.FromArgb(119, 89, 57);
        public static readonly Color Border = Color.FromArgb(78, 56, 34);
        public static readonly Color BorderSoft = Color.FromArgb(41, 29, 18);
        public static readonly Color Button = Color.FromArgb(77, 57, 35);
        public static readonly Color ButtonHover = Color.FromArgb(96, 71, 44);
        public static readonly Color ButtonDisabled = Color.FromArgb(28, 20, 13);
        public static readonly Color Amber = Color.FromArgb(177, 78, 24);
        public static readonly Color AmberBright = Color.FromArgb(207, 108, 52);
        public static readonly Color AmberDim = Color.FromArgb(121, 55, 22);
        public static readonly Color Cream = Color.FromArgb(245, 242, 214);
        public static readonly Color Muted = Color.FromArgb(176, 150, 112);
        public static readonly Color Faint = Color.FromArgb(131, 111, 88);
        public static readonly Color Ink = Color.FromArgb(18, 12, 7);
        public static readonly Color Success = Color.FromArgb(159, 188, 131);
        public static readonly Color Error = Color.FromArgb(226, 113, 88);
    }

    internal static class ArmoryFonts
    {
        private static Font Make(float px, FontStyle style)
        {
            try { return new Font("Microsoft YaHei UI", px, style, GraphicsUnit.Pixel); }
            catch { return new Font("Microsoft YaHei", px, style, GraphicsUnit.Pixel); }
        }
        public static readonly Font Title = Make(31, FontStyle.Bold);
        public static readonly Font Subtitle = Make(13, FontStyle.Regular);
        public static readonly Font PartsLabel = Make(13, FontStyle.Regular);
        public static readonly Font PartsValue = Make(22, FontStyle.Bold);
        public static readonly Font Lang = Make(16, FontStyle.Bold);
        public static readonly Font Tab = Make(23, FontStyle.Bold);
        public static readonly Font SummaryName = Make(19, FontStyle.Bold);
        public static readonly Font Summary = Make(15, FontStyle.Regular);
        public static readonly Font Category = Make(20, FontStyle.Bold);
        public static readonly Font TileZh = Make(19.5f, FontStyle.Bold);
        public static readonly Font TileEn = Make(17.5f, FontStyle.Bold);
        public static readonly Font TileCaption = Make(13, FontStyle.Bold);
        public static readonly Font Button = Make(17, FontStyle.Bold);
        public static readonly Font Page = Make(17, FontStyle.Bold);
        public static readonly Font Status = Make(15, FontStyle.Regular);
        public static readonly Font Pending = Make(14.5f, FontStyle.Bold);
        public static readonly Font Footer = Make(13, FontStyle.Regular);
        public static readonly Font Empty = Make(18, FontStyle.Regular);
    }

    internal enum ArmoryHitKind { Tab, Category, Tile, Prev, Next, Reset, Confirm, Language, RestoreSkin, RestoreDefault }

    internal class ArmoryHit
    {
        public Rectangle Bounds;
        public ArmoryHitKind Kind;
        public int Index;
        public bool Enabled;
        public string Key;
    }

    internal class ArmoryOverlayForm : Form
    {
        public string SnapshotPath = null;
        public string AutoCommand = null;

        private const int W = 1120;
        private const int H = 720;
        private const int PAD = 28;
        private const int CONTENT_W = W - PAD * 2;
        private const int TAB_Y = 82, TAB_H = 58;
        private const int SUMMARY_Y = 150, SUMMARY_H = 42;
        private const int CAT_Y = 200, CAT_H = 44;
        private const int GRID_Y = 262, TILE_W = 344, TILE_H = 104, GAP_X = 16, GAP_Y = 14;
        private const int STATUS_Y = 500;
        private const int CONTROL_Y = 588, CONTROL_H = 54;
        private const int PER_PAGE = 6;
        private const string GameProc = "StateOfDecay2-Win64-Shipping";
        private const int HOTKEY_ID = 0x5742;
        private const int WM_HOTKEY = 0x0312;
        private const int WH_KEYBOARD_LL = 13;
        private const int WH_MOUSE_LL = 14;
        private const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;

        [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true, EntryPoint = "SetWindowsHookExW")] private static extern IntPtr SetKeyboardWindowsHook(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", SetLastError = true, EntryPoint = "SetWindowsHookExW")] private static extern IntPtr SetMouseWindowsHook(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)] private static extern IntPtr GetModuleHandle(string lpModuleName);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
        [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern IntPtr SetFocus(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern IntPtr SetActiveWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int X, int Y);
        [DllImport("user32.dll")] private static extern int ShowCursor(bool bShow);
        [DllImport("user32.dll", EntryPoint = "ClipCursor")] private static extern bool ClipCursorToRect(ref RECT lpRect);
        [DllImport("user32.dll", EntryPoint = "ClipCursor")] private static extern bool ReleaseCursorClip(IntPtr lpRect);
        [DllImport("user32.dll")] private static extern bool GetClipCursor(out RECT lpRect);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] private struct CURSORINFO { public int cbSize; public int flags; public IntPtr hCursor; public POINT ptScreenPos; }
        [DllImport("user32.dll")] private static extern bool GetCursorInfo(ref CURSORINFO pci);

        private readonly string statePath, cmdPath, viewPath;
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private ParsedState state = null;
        private string lastRaw = "";
        private LowLevelKeyboardProc hookProc = null;
        private LowLevelMouseProc mouseHookProc = null;
        private IntPtr hookHandle = IntPtr.Zero;
        private IntPtr mouseHookHandle = IntPtr.Zero;
        private bool registeredHotkey = false;
        private bool altFDown = false;
        private bool swallowFRelease = false;
        private readonly uint ownPid = (uint)Process.GetCurrentProcess().Id;
        private int gamePid = 0;
        private bool cursorLockedForOverlay = false;
        private bool cursorNudgeArmed = true;
        private bool cursorNudgeInProgress = false;
        private Form cursorNudgeForm = null;
        private System.Windows.Forms.Timer cursorNudgeTimer = null;
        private DateTime lastGameSeen = DateTime.Now;
        private int ticks = 0;

        private int activeTab = 0;
        private int activeCategory = 0; // 0 muzzle, 1 sight, 2 magazine, 3 skin
        private readonly string[] pendingScope = new string[] { null, null };
        private readonly string[] pendingMag = new string[] { null, null };
        private readonly string[] pendingSkin = new string[] { null, null };
        private readonly string[] lastWeaponClass = new string[] { "", "" };
        private readonly int[,] pages = new int[2, 4];
        private static readonly string[] SkinIds = { "grass", "blue", "forest", "desert", "sand", "snow" };
        private static readonly string[] SkinFiles = { "grass.png", "blue.jpg", "forest.png", "desert.png", "sand.png", "snow.jpg" };
        private readonly Dictionary<string, Image> skinImages = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        private bool commandPending = false;
        private DateTime commandSentAt = DateTime.MinValue;
        private long seenNoticeId = 0;
        private string lastNoticeCode = null, lastNoticeDetail = null;
        private string statusText = null;
        private Color statusColor = ArmoryColors.Muted;
        private readonly List<ArmoryHit> hits = new List<ArmoryHit>();
        private string hoverKey = "";

        public ArmoryOverlayForm(string stateFile, string cmdFile)
        {
            statePath = stateFile;
            cmdPath = cmdFile;
            viewPath = Path.Combine(Path.GetDirectoryName(statePath), "ui_view.txt");
            Text = "WeaponBench · Armory";
            FormBorderStyle = FormBorderStyle.None;
            ClientSize = new Size(W, H);
            StartPosition = FormStartPosition.Manual;
            BackColor = ArmoryColors.Panel;
            DoubleBuffered = true;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            AutoScaleMode = AutoScaleMode.None;
            Opacity = 0;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            timer.Interval = 110;
            timer.Tick += TimerTick;
            SetViewFlag(false);
        }

        // =====================================================================
        // Input hooks / focus / cursor lock (same verified behavior as v1.4.0)
        // =====================================================================
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                hookProc = new LowLevelKeyboardProc(KeyboardHookCallback);
                hookHandle = SetKeyboardWindowsHook(WH_KEYBOARD_LL, hookProc, GetModuleHandle(null), 0);
                if (hookHandle != IntPtr.Zero)
                {
                    // The mouse hook is installed only while the workbench is visible.
                    // Keeping it active during normal play made every physical mouse
                    // event cross into managed code and added input/frame jitter.
                    DebugLog("v2.2.9 keyboard hook installed; mouse hook deferred until visible");
                }
                else
                {
                    int err = Marshal.GetLastWin32Error();
                    registeredHotkey = RegisterHotKey(Handle, HOTKEY_ID, 0x0001u | 0x4000u, 0x46u);
                    if (!registeredHotkey) registeredHotkey = RegisterHotKey(Handle, HOTKEY_ID, 0x0001u, 0x46u);
                    DebugLog("v2.2.9 keyboard hook failed (" + err + "), fallback RegisterHotKey=" + registeredHotkey);
                }
            }
            catch (Exception ex) { DebugLog("hook init exception " + ex.Message); }
        }

        private void InstallMouseHook()
        {
            if (mouseHookHandle != IntPtr.Zero) return;
            try
            {
                if (mouseHookProc == null) mouseHookProc = new LowLevelMouseProc(MouseHookCallback);
                mouseHookHandle = SetMouseWindowsHook(WH_MOUSE_LL, mouseHookProc, GetModuleHandle(null), 0);
            }
            catch { }
        }

        private void RemoveMouseHook()
        {
            if (mouseHookHandle != IntPtr.Zero)
            {
                try { UnhookWindowsHookEx(mouseHookHandle); } catch { }
                mouseHookHandle = IntPtr.Zero;
            }
        }

        private void RefreshGamePid()
        {
            try { Process[] ps = Process.GetProcessesByName(GameProc); gamePid = ps.Length > 0 ? ps[0].Id : 0; }
            catch { gamePid = 0; }
        }

        private int GetForegroundKind()
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero) return 0;
            uint pid = 0;
            GetWindowThreadProcessId(fg, out pid);
            if (pid == 0) return 0;
            if (pid == ownPid) return 1;
            if (gamePid == 0) RefreshGamePid();
            if (gamePid != 0 && pid == (uint)gamePid) return 2;
            return 3;
        }

        private bool IsGameOrOverlayForeground()
        {
            int kind = GetForegroundKind();
            return kind == 1 || kind == 2;
        }

        private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                try
                {
                    int vk = Marshal.ReadInt32(lParam, 0);
                    uint flags = (uint)Marshal.ReadInt32(lParam, 8);
                    bool injected = (flags & 0x10u) != 0;
                    if (vk == 0x46 && !injected)
                    {
                        int msg = wParam.ToInt32();
                        bool down = msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN;
                        bool up = msg == WM_KEYUP || msg == WM_SYSKEYUP;
                        if (down)
                        {
                            bool alt = (flags & 0x20u) != 0 || (GetAsyncKeyState(0xA4) & 0x8000) != 0 || (GetAsyncKeyState(0xA5) & 0x8000) != 0;
                            if (alt && (altFDown || IsGameOrOverlayForeground()))
                            {
                                bool firstPress = !altFDown;
                                altFDown = true;
                                swallowFRelease = true;
                                if (firstPress)
                                {
                                    try { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(ToggleOverlay)); } catch { }
                                }
                                return (IntPtr)1;
                            }
                        }
                        else if (up)
                        {
                            if (swallowFRelease) { altFDown = false; swallowFRelease = false; return (IntPtr)1; }
                            altFDown = false;
                        }
                    }
                    if (Visible && GetForegroundKind() == 2) return (IntPtr)1;
                }
                catch { }
            }
            return CallNextHookEx(hookHandle, nCode, wParam, lParam);
        }

        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                try { if (Visible && GetForegroundKind() == 2) return (IntPtr)1; }
                catch { }
            }
            return CallNextHookEx(mouseHookHandle, nCode, wParam, lParam);
        }

        private void ForceForegroundAndCursor()
        {
            if (!Visible || !IsHandleCreated) return;
            IntPtr fg = GetForegroundWindow();
            uint fgPid = 0;
            uint fgThread = fg != IntPtr.Zero ? GetWindowThreadProcessId(fg, out fgPid) : 0;
            uint ownThread = GetCurrentThreadId();
            bool attached = false;
            try
            {
                if (fgThread != 0 && fgThread != ownThread) attached = AttachThreadInput(ownThread, fgThread, true);
                const uint SWP_FLAGS = 0x0001u | 0x0002u | 0x0040u;
                SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, SWP_FLAGS);
                BringWindowToTop(Handle);
                SetForegroundWindow(Handle);
                SetActiveWindow(Handle);
                SetFocus(Handle);
            }
            catch { }
            finally { if (attached) { try { AttachThreadInput(ownThread, fgThread, false); } catch { } } }
            Activate();
            Focus();
            try
            {
                ReleaseCursorClip(IntPtr.Zero);
                if (!cursorLockedForOverlay)
                {
                    for (int i = 0; i < 12 && ShowCursor(true) < 0; i++) { }
                    Cursor.Show();
                    cursorLockedForOverlay = true;
                }
                Cursor = Cursors.Default;
                Point center = PointToScreen(new Point(W / 2, H / 2));
                SetCursorPos(center.X, center.Y);
                RECT wr;
                if (GetWindowRect(Handle, out wr)) ClipCursorToRect(ref wr);
            }
            catch { }
        }

        private void ReleaseCursorLock()
        {
            if (!cursorLockedForOverlay) return;
            try { ReleaseCursorClip(IntPtr.Zero); } catch { }
            cursorLockedForOverlay = false;
        }

        private void EnsureCursorClip()
        {
            if (!Visible || !IsHandleCreated || !cursorLockedForOverlay) return;
            try
            {
                RECT wr;
                if (!GetWindowRect(Handle, out wr)) return;
                RECT cr;
                if (GetClipCursor(out cr) && cr.Left == wr.Left && cr.Top == wr.Top && cr.Right == wr.Right && cr.Bottom == wr.Bottom) return;
                // A foreground transition can make Windows drop the clip while the overlay stays active.
                ClipCursorToRect(ref wr);
            }
            catch { }
        }

        private void RestoreGameFocus()
        {
            try
            {
                Process[] ps = Process.GetProcessesByName(GameProc);
                if (ps.Length > 0)
                {
                    gamePid = ps[0].Id;
                    IntPtr h = ps[0].MainWindowHandle;
                    if (h != IntPtr.Zero)
                    {
                        if (IsIconic(h)) ShowWindow(h, 9);
                        IntPtr fg = GetForegroundWindow();
                        uint fgPid = 0;
                        uint fgThread = fg != IntPtr.Zero ? GetWindowThreadProcessId(fg, out fgPid) : 0;
                        uint ownThread = GetCurrentThreadId();
                        bool attached = false;
                        try
                        {
                            if (fgThread != 0 && fgThread != ownThread) attached = AttachThreadInput(ownThread, fgThread, true);
                            BringWindowToTop(h);
                            SetForegroundWindow(h);
                            SetFocus(h);
                        }
                        finally { if (attached) AttachThreadInput(ownThread, fgThread, false); }
                    }
                }
            }
            catch { }
        }

        private static bool IsSystemCursorShowing()
        {
            try
            {
                CURSORINFO ci = new CURSORINFO();
                ci.cbSize = Marshal.SizeOf(typeof(CURSORINFO));
                if (!GetCursorInfo(ref ci)) return false;
                return (ci.flags & 0x0001) != 0; // CURSOR_SHOWING
            }
            catch { return false; }
        }

        private static void FocusWindowForNudge(IntPtr h)
        {
            IntPtr fg = GetForegroundWindow();
            uint fgPid = 0;
            uint fgThread = fg != IntPtr.Zero ? GetWindowThreadProcessId(fg, out fgPid) : 0;
            uint ownThread = GetCurrentThreadId();
            bool attached = false;
            try
            {
                if (fgThread != 0 && fgThread != ownThread) attached = AttachThreadInput(ownThread, fgThread, true);
                BringWindowToTop(h);
                SetForegroundWindow(h);
                SetActiveWindow(h);
                SetFocus(h);
            }
            catch { }
            finally { if (attached) { try { AttachThreadInput(ownThread, fgThread, false); } catch { } } }
        }

        // The game sometimes enters a save with the Windows pointer still
        // visible. A real foreground loss/regain makes the game hide it (this
        // is why opening and closing the workbench fixes it).  At READY, use a
        // tiny transparent focus window to reproduce only that focus cycle
        // without drawing the workbench or touching the game's cursor state.
        private void BeginCursorNudge()
        {
            if (cursorNudgeInProgress) return;
            cursorNudgeInProgress = true;
            try
            {
                var f = new Form();
                f.FormBorderStyle = FormBorderStyle.None;
                f.ShowInTaskbar = false;
                f.TopMost = true;
                f.StartPosition = FormStartPosition.Manual;
                f.Location = new Point(0, 0);
                f.ClientSize = new Size(1, 1);
                f.Opacity = 0.0;
                f.Text = "";
                f.Shown += delegate
                {
                    try { FocusWindowForNudge(f.Handle); } catch { }
                    var t = new System.Windows.Forms.Timer();
                    cursorNudgeTimer = t;
                    t.Interval = 180;
                    t.Tick += delegate
                    {
                        t.Stop();
                        int fg = GetForegroundKind();
                        try { f.Hide(); } catch { }
                        try { f.Close(); f.Dispose(); } catch { }
                        if (cursorNudgeTimer == t) { cursorNudgeTimer = null; }
                        cursorNudgeForm = null;
                        cursorNudgeInProgress = false;
                        try
                        {
                            if (Visible) ForceForegroundAndCursor();
                            else if (fg == 1) RestoreGameFocus();
                        }
                        catch { }
                    };
                    t.Start();
                };
                cursorNudgeForm = f;
                f.Show();
                DebugLog("cursor nudge started after save load");
            }
            catch (Exception ex)
            {
                DebugLog("cursor nudge failed: " + ex.Message);
                cursorNudgeInProgress = false;
                try { if (cursorNudgeForm != null) { cursorNudgeForm.Dispose(); cursorNudgeForm = null; } } catch { }
            }
        }

        private void NudgeCursorAfterLoad()
        {
            if (state == null) return;
            if (!state.Ready) { cursorNudgeArmed = true; return; }
            if (cursorNudgeInProgress) return;
            if (Visible) { cursorNudgeArmed = false; return; }
            if (!cursorNudgeArmed) return;
            if (GetForegroundKind() != 2) return;
            if (!IsSystemCursorShowing()) { cursorNudgeArmed = false; return; }
            cursorNudgeArmed = false;
            BeginCursorNudge();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Hide();
            Opacity = 0.985;
            timer.Start();
            if (!string.IsNullOrEmpty(SnapshotPath) || !string.IsNullOrEmpty(AutoCommand))
            {
                BeginInvoke(new Action(delegate
                {
                    ShowOverlay();
                    if (!string.IsNullOrEmpty(AutoCommand)) ApplyDebugCommand(AutoCommand);
                    var wait = new System.Windows.Forms.Timer();
                    wait.Interval = string.IsNullOrEmpty(AutoCommand) ? 350 : 650;
                    wait.Tick += delegate
                    {
                        wait.Stop();
                        if (!string.IsNullOrEmpty(SnapshotPath)) SaveSnapshot(SnapshotPath);
                        Close();
                    };
                    wait.Start();
                }));
            }
        }

        private void ApplyDebugCommand(string command)
        {
            string[] c = command.Split('|');
            if (c.Length >= 2)
            {
                string act = c[0];
                if (act == "LANG") { SetLanguage(c[1] == "1"); return; }
                if (act == "TAB" && c.Length >= 2) { activeTab = int.Parse(c[1]); Invalidate(); return; }
                if (act == "CAT" && c.Length >= 2) { activeCategory = int.Parse(c[1]); Invalidate(); return; }
                if (act == "VIEW" && c.Length >= 6)
                {
                    activeTab = int.Parse(c[1]); activeCategory = int.Parse(c[2]); Loc.En = c[3] == "1";
                    lastRaw = "\0"; PollStateFile();
                    string sc = c[4], mg = c[5];
                    if (sc != "-") pendingScope[activeTab] = sc; else pendingScope[activeTab] = state != null && state.Weapons[activeTab].Present ? state.Weapons[activeTab].Scope : "-";
                    if (mg != "-") pendingMag[activeTab] = mg; else pendingMag[activeTab] = state != null && state.Weapons[activeTab].Present ? state.Weapons[activeTab].Mag : "-";
                    if (c.Length > 6 && c[6] != "-") pendingSkin[activeTab] = c[6]; else pendingSkin[activeTab] = state != null && state.Weapons[activeTab].Present ? state.Weapons[activeTab].Skin : "default";
                    // jump to the page of the pending/current option
                    if (state != null)
                    {
                        if (activeCategory == 1) { int ix = state.Scopes.IndexOf(pendingScope[activeTab]); if (ix >= 0) pages[activeTab, 1] = ix / PER_PAGE; }
                        if (activeCategory == 2) { int ix = state.Mags.IndexOf(pendingMag[activeTab]); if (ix >= 0) pages[activeTab, 2] = ix / PER_PAGE; }
                        if (activeCategory == 3) { int ix = Array.IndexOf(SkinIds, pendingSkin[activeTab]); if (ix >= 0) pages[activeTab, 3] = ix / PER_PAGE; }
                    }
                    statusText = null; statusColor = ArmoryColors.Muted; lastNoticeCode = null;
                    Invalidate();
                    return;
                }
                // Backend commands can be dispatched for integration tests.
                if (act == "ADD_MUZZLE" && c.Length >= 4) { SendCommand("ADD_MUZZLE", int.Parse(c[1]), c[2]); return; }
                if (act == "CONFIRM" && c.Length >= 5)
                {
                    string pskin = c.Length > 4 && c[4].Length > 0 ? c[4] : "-";
                    SendCommand("CONFIRM", int.Parse(c[1]), c[2], c[3], pskin);
                    return;
                }
            }
        }

        private void SaveSnapshot(string path)
        {
            try
            {
                using (var bmp = new Bitmap(W, H))
                {
                    DrawToBitmap(bmp, new Rectangle(0, 0, W, H));
                    bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            catch (Exception ex) { DebugLog("snapshot failed " + ex); }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            timer.Stop();
            SetViewFlag(false);
            ReleaseCursorLock();
            try { if (cursorNudgeTimer != null) { cursorNudgeTimer.Stop(); cursorNudgeTimer.Dispose(); cursorNudgeTimer = null; } } catch { }
            try { if (cursorNudgeForm != null) { cursorNudgeForm.Close(); cursorNudgeForm.Dispose(); cursorNudgeForm = null; } } catch { }
            foreach (Image img in skinImages.Values) { try { img.Dispose(); } catch { } }
            skinImages.Clear();
            if (hookHandle != IntPtr.Zero) { UnhookWindowsHookEx(hookHandle); hookHandle = IntPtr.Zero; }
            RemoveMouseHook();
            if (registeredHotkey) { UnregisterHotKey(Handle, HOTKEY_ID); registeredHotkey = false; }
            base.OnFormClosing(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID) { ToggleOverlay(); return; }
            base.WndProc(ref m);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { HideOverlay(); e.Handled = true; return; }
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.PageUp) { ChangePage(-1); e.Handled = true; return; }
            if (e.KeyCode == Keys.Right || e.KeyCode == Keys.PageDown) { ChangePage(1); e.Handled = true; return; }
            base.OnKeyDown(e);
        }

        private static void DebugLog(string s)
        {
            try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "WeaponBenchOverlay.log"), DateTime.Now.ToString("HH:mm:ss") + " " + s + "\r\n", Encoding.UTF8); } catch { }
        }

        private void ToggleOverlay()
        {
            if (Visible) HideOverlay(); else ShowOverlay();
        }

        private void SetViewFlag(bool visible)
        {
            try
            {
                File.WriteAllText(viewPath, visible ? "1" : "0", new UTF8Encoding(false));
            }
            catch { }
        }

        private void ShowOverlay()
        {
            SetViewFlag(true);
            lastRaw = "\0";
            PollStateFile();
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.X + Math.Max(0, (area.Width - W) / 2), area.Y + Math.Max(0, (area.Height - H) / 2));
            Show();
            InstallMouseHook();
            ForceForegroundAndCursor();
            Invalidate();
        }

        private void HideOverlay()
        {
            SetViewFlag(false);
            ReleaseCursorLock();
            Hide();
            RemoveMouseHook();
            RestoreGameFocus();
        }

        private void TimerTick(object sender, EventArgs e)
        {
            ticks++;
            if (ticks % 8 == 0)
            {
                bool running = false;
                try { Process[] ps = Process.GetProcessesByName(GameProc); running = ps.Length > 0; gamePid = running ? ps[0].Id : 0; }
                catch { running = true; }
                if (running) lastGameSeen = DateTime.Now;
                else if ((DateTime.Now - lastGameSeen).TotalSeconds > 2.0) { timer.Stop(); Close(); return; }
            }
            if (Visible)
            {
                int kind = GetForegroundKind();
                if (kind == 2) ForceForegroundAndCursor();
                else if (kind == 3) ReleaseCursorLock();
                else if (kind == 1) EnsureCursorClip();
                PollStateFile();
                NudgeCursorAfterLoad();
            }
            else if (ticks % 4 == 0)
            {
                // Hidden during normal gameplay: poll only ~2.3Hz.  Polling is
                // still needed briefly after a save loads so the cursor nudge can
                // run, but the previous ~9Hz hidden polling/refresh was wasted
                // work.  ShowOverlay() always forces a fresh read immediately.
                PollStateFile();
                NudgeCursorAfterLoad();
            }
            if (commandPending && (DateTime.Now - commandSentAt).TotalMilliseconds > 2500)
            {
                commandPending = false;
                lastNoticeCode = null;
                statusText = Loc.T("操作超时：未收到游戏响应，请重试。", "Timed out: no response from the game. Please try again.");
                statusColor = ArmoryColors.Error;
                Invalidate();
            }
        }

        // =====================================================================
        // State synchronization
        // =====================================================================
        private void PollStateFile()
        {
            try
            {
                if (!File.Exists(statePath)) return;
                string raw;
                using (var fs = new FileStream(statePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var sr = new StreamReader(fs, Encoding.UTF8)) raw = sr.ReadToEnd();
                if (raw == lastRaw) return;
                ParsedState parsed = ParsedState.Parse(raw);
                if (!parsed.Valid) return;
                bool first = state == null;
                lastRaw = raw;
                ApplyState(parsed, first);
            }
            catch { }
        }

        private void ApplyState(ParsedState st, bool first)
        {
            state = st;
            if (first) seenNoticeId = st.NoticeId;
            else if (st.NoticeId > seenNoticeId)
            {
                seenNoticeId = st.NoticeId;
                if (commandPending) { commandPending = false; ShowNotice(st.NoticeCode, st.NoticeDetail); }
            }
            for (int tab = 0; tab < 2; tab++)
            {
                WeaponState w = st.Weapons[tab];
                if (!st.Ready || !w.Present)
                {
                    pendingScope[tab] = null; pendingMag[tab] = null; pendingSkin[tab] = null; lastWeaponClass[tab] = "";
                    continue;
                }
                if (pendingScope[tab] == null || lastWeaponClass[tab] != w.ClassName)
                {
                    pendingScope[tab] = w.Scope; pendingMag[tab] = w.Mag; lastWeaponClass[tab] = w.ClassName;
                    pendingSkin[tab] = w.Skin;
                    pages[tab, 0] = 0;
                    int si = st.Scopes.IndexOf(w.Scope); pages[tab, 1] = si >= 0 ? si / PER_PAGE : 0;
                    int mi = st.Mags.IndexOf(w.Mag); pages[tab, 2] = mi >= 0 ? mi / PER_PAGE : 0;
                    int ki = Array.IndexOf(SkinIds, w.Skin); pages[tab, 3] = ki >= 0 ? ki / PER_PAGE : 0;
                }
                if (pendingScope[tab] != "-" && !st.Scopes.Contains(pendingScope[tab])) pendingScope[tab] = w.Scope;
                if (pendingMag[tab] != "-" && !st.Mags.Contains(pendingMag[tab])) pendingMag[tab] = w.Mag;
                if (pendingSkin[tab] == null || (pendingSkin[tab] != "default" && Array.IndexOf(SkinIds, pendingSkin[tab]) < 0)) pendingSkin[tab] = w.Skin;
            }
            Invalidate();
        }

        private WeaponState CurrentWeapon()
        {
            if (state == null || !state.Ready) return null;
            return state.Weapons[activeTab];
        }

        private List<string> CatalogFor(int category)
        {
            if (state == null) return new List<string>();
            if (category == 1) return state.Scopes;
            if (category == 2) return state.Mags;
            if (category == 3) return new List<string>(SkinIds);
            return new List<string>();
        }

        private string FireLabel(string code)
        {
            if (code == "semi") return Loc.T("单发", "Semi-Auto");
            if (code == "auto") return Loc.T("全自动", "Full Auto");
            if (!string.IsNullOrEmpty(code) && code.StartsWith("burst", StringComparison.OrdinalIgnoreCase))
            {
                int n = 0; int.TryParse(code.Substring(5), out n); if (n <= 0) n = 1;
                string zh;
                if (n == 2) zh = "二连发"; else if (n == 3) zh = "三连发"; else zh = n + "连发";
                return Loc.T(zh, n + "-Round Burst");
            }
            return code ?? "-";
        }

        private string SkinLabel(string id)
        {
            if (id == "default") return Loc.T("系统原色", "System Color");
            if (id == "grass") return Loc.T("草地迷彩", "Grass Camo");
            if (id == "blue") return Loc.T("蓝色迷彩", "Blue Camo");
            if (id == "forest") return Loc.T("森林迷彩", "Forest Camo");
            if (id == "desert") return Loc.T("沙漠迷彩", "Desert Camo");
            if (id == "sand") return Loc.T("沙色", "Sand");
            if (id == "snow") return Loc.T("雪地迷彩", "Snow Camo");
            return id ?? "default";
        }

        private Image SkinImage(string id)
        {
            int ix = Array.IndexOf(SkinIds, id);
            if (ix < 0) return null;
            Image img;
            if (skinImages.TryGetValue(id, out img)) return img;
            try
            {
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "skins");
                string file = Path.Combine(dir, SkinFiles[ix]);
                if (File.Exists(file))
                {
                    using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (var tmp = Image.FromStream(fs)) img = new Bitmap(tmp);
                }
            }
            catch { img = null; }
            skinImages[id] = img;
            return img;
        }

        private string PendingSkin(WeaponState w) { return pendingSkin[activeTab] ?? w.Skin; }

        private int PendingParts(WeaponState w)
        {
            if (w == null) return 0;
            string ps = pendingScope[activeTab] ?? w.Scope;
            string pm = pendingMag[activeTab] ?? w.Mag;
            int cost = 0;
            if (ps != w.Scope) cost += 10;
            if (pm != w.Mag) cost += 10;
            return cost;
        }

        private int PendingChem(WeaponState w)
        {
            if (w == null) return 0;
            return PendingSkin(w) != w.Skin ? 1 : 0;
        }

        private bool HasPendingChanges(WeaponState w)
        {
            return PendingParts(w) > 0 || PendingChem(w) > 0;
        }

        private int ItemCountFor(int category)
        {
            if (state == null) return 0;
            if (category == 0) return state.Muzzles.Count;
            return CatalogFor(category).Count;
        }

        private int PageCountFor(int category)
        {
            int n = ItemCountFor(category);
            return Math.Max(1, (n + PER_PAGE - 1) / PER_PAGE);
        }

        private void EnsurePage(int category)
        {
            int pc = PageCountFor(category);
            if (pages[activeTab, category] < 0) pages[activeTab, category] = 0;
            if (pages[activeTab, category] >= pc) pages[activeTab, category] = pc - 1;
        }

        // =====================================================================
        // Commands / feedback
        // =====================================================================
        private void SetLanguage(bool english)
        {
            if (Loc.En == english) return;
            Loc.En = english;
            statusText = null;
            lastNoticeCode = null;
            lastNoticeDetail = null;
            hoverKey = "";
            Invalidate();
        }

        private void SetStatus(string text, Color color)
        {
            statusText = text; statusColor = color; lastNoticeCode = null; lastNoticeDetail = null;
        }

        private void ClearActionStatus()
        {
            statusText = null;
            lastNoticeCode = null;
            lastNoticeDetail = null;
        }

        private void ShowNotice(string code, string detail)
        {
            lastNoticeCode = code; lastNoticeDetail = detail;
            string tabName = Names.Role(activeTab);
            try
            {
                if (code == "OK_ADD")
                {
                    string[] d = (detail ?? "").Split('|');
                    int tb = d.Length > 1 ? int.Parse(d[1]) : activeTab;
                    tabName = Names.Role(tb);
                    string oldMuzzle = (d.Length > 2 && d[2] != "-") ? Names.FriendlyMuzzle(d[2]) : null;
                    if (Loc.En)
                    {
                        if (oldMuzzle != null) statusText = "Added \"" + Names.FriendlyMuzzle(d[0]) + "\" to " + tabName + ". Stock -1; returned \"" + oldMuzzle + "\" to the locker.";
                        else statusText = "Muzzle \"" + Names.FriendlyMuzzle(d[0]) + "\" added to " + tabName + ". Community locker stock -1.";
                    }
                    else
                    {
                        if (oldMuzzle != null) statusText = tabName + "已添加「" + Names.FriendlyMuzzle(d[0]) + "」，库存 -1；旧枪口「" + oldMuzzle + "」已返还补给柜。";
                        else statusText = "已为" + tabName + "添加枪口「" + Names.FriendlyMuzzle(d[0]) + "」，社区补给柜库存 -1。";
                    }
                    statusColor = ArmoryColors.Success;
                }
                else if (code == "OK_CONFIRM")
                {
                    var changes = new List<string>();
                    int cost = 0, chem = 0;
                    foreach (string part in (detail ?? "").Split(';'))
                    {
                        if (part.StartsWith("scope=")) { changes.Add(Loc.T("瞄具 → ", "Sight → ") + Names.FriendlyScope(part.Substring(6))); cost += 10; }
                        else if (part.StartsWith("mag=")) { changes.Add(Loc.T("弹夹 → ", "Magazine → ") + Names.FriendlyMag(part.Substring(4))); cost += 10; }
                        else if (part.StartsWith("skin=")) { string sk = part.Substring(5); changes.Add(Loc.T("枪械皮肤 → ", "Skin → ") + SkinLabel(sk)); chem += 1; }
                        else if (part.StartsWith("cost="))
                        {
                            int parsed;
                            if (int.TryParse(part.Substring(5), out parsed)) cost = parsed;
                        }
                        else if (part.StartsWith("chem="))
                        {
                            int parsed;
                            if (int.TryParse(part.Substring(5), out parsed)) chem = parsed;
                        }
                    }
                    string paid;
                    if (Loc.En)
                    {
                        if (cost > 0 && chem > 0) paid = cost + " Parts and " + chem + " Chemicals consumed.";
                        else if (chem > 0) paid = chem + " Chemical consumed.";
                        else paid = cost + " Parts consumed.";
                        statusText = "Applied: " + string.Join("; ", changes.ToArray()) + ". " + paid;
                    }
                    else
                    {
                        if (cost > 0 && chem > 0) paid = "已消耗 " + cost + " 份零件和 " + chem + " 份化学制品。";
                        else if (chem > 0) paid = "已消耗 " + chem + " 份化学制品。";
                        else paid = "已消耗 " + cost + " 份零件。";
                        statusText = "修改已生效：" + string.Join("；", changes.ToArray()) + "。" + paid;
                    }
                    statusColor = ArmoryColors.Success;
                }
                else if (code == "NO_CHANGES") { statusText = Loc.T("没有实际改动，未消耗任何物品。", "No actual changes. Nothing consumed."); statusColor = ArmoryColors.Muted; }
                else if (code == "ERR_PARTS")
                {
                    string[] pd = (detail ?? "").Split('|');
                    int required = 10; int have = 0;
                    if (pd.Length >= 2) { int.TryParse(pd[0], out required); int.TryParse(pd[1], out have); }
                    else int.TryParse(detail, out have);
                    statusText = Loc.En ? ("Not enough Parts: " + required + " required, only " + have + " available. Nothing changed.") : ("零件不足：需要 " + required + " 份，当前只有 " + have + " 份，未做任何修改。");
                    statusColor = ArmoryColors.Error;
                }
                else if (code == "ERR_CHEM")
                {
                    string[] cd = (detail ?? "").Split('|');
                    int required = 1; int have = 0;
                    if (cd.Length >= 2) { int.TryParse(cd[0], out required); int.TryParse(cd[1], out have); }
                    else int.TryParse(detail, out have);
                    statusText = Loc.En ? ("Not enough Chemicals: " + required + " required, only " + have + " available. Nothing changed.") : ("化学制品不足：需要 " + required + " 份，当前只有 " + have + " 份，未做任何修改。");
                    statusColor = ArmoryColors.Error;
                }
                else if (code == "ERR_PARTS_WRITE") { statusText = Loc.T("扣除零件失败，已恢复原设置。", "Could not deduct Parts. Original setup restored."); statusColor = ArmoryColors.Error; }
                else if (code == "ERR_CHEM_WRITE") { statusText = Loc.T("扣除化学制品失败，已恢复原设置。", "Could not deduct Chemicals. Original setup restored."); statusColor = ArmoryColors.Error; }
                else if (code == "ERR_SKIN") { statusText = Loc.T("无法应用该皮肤，未做任何修改。", "Could not apply that skin. Nothing changed."); statusColor = ArmoryColors.Error; }
                else if (code == "ERR_SKIN_SAME") { statusText = Loc.T("该枪的原生外观已经是这个配色，无需应用，也未消耗化学制品。", "This weapon's native look already uses that color; nothing was applied and no Chemical was consumed."); statusColor = ArmoryColors.Muted; }
                else if (code == "ERR_BAD_SKIN") { statusText = Loc.T("无法识别该皮肤选项。", "Unknown skin option."); statusColor = ArmoryColors.Error; }
                else if (code == "ERR_STOCK_WRITE") { statusText = Loc.T("扣减枪口库存失败，已恢复原枪口。", "Could not deduct muzzle stock. Original muzzle restored."); statusColor = ArmoryColors.Error; }
                else if (code == "ERR_NO_STOCK") { statusText = Loc.T("社区补给柜中该枪口已无库存。", "That muzzle is out of stock in the locker."); statusColor = ArmoryColors.Error; }
                else if (code == "ERR_REFUND") { statusText = Loc.T("旧枪口返还失败，已恢复原枪口与库存。", "Could not return the old muzzle. Original muzzle and stock restored."); statusColor = ArmoryColors.Error; }
                else if (code == "ERR_REFUND_ROLLBACK") { statusText = Loc.T("旧枪口返还失败且恢复不完整，请检查武器与库存。", "Old muzzle refund and rollback were incomplete. Check weapon and stock."); statusColor = ArmoryColors.Error; }
                else if (code == "ERR_ALREADY") { statusText = Loc.T("该枪口已经安装在当前武器上。", "That muzzle is already installed."); statusColor = ArmoryColors.Muted; }
                else if (code == "ERR_NO_WEAPON") { statusText = Names.Role(activeTab) + Loc.T("槽位没有可修改的远程武器。", " slot has no ranged weapon."); statusColor = ArmoryColors.Error; }
                else if (code == "ERR_NOT_READY") { statusText = Loc.T("尚未识别到游戏角色，请先进入存档。", "No in-game character detected yet. Load into a save first."); statusColor = ArmoryColors.Error; }
                else if (code == "ERR_BAD_CLASS") { statusText = Loc.T("无法识别该配件类型，请重新选择。", "Unknown attachment type. Please pick again."); statusColor = ArmoryColors.Error; }
                else { statusText = Loc.T("操作未生效，原有配置未改变，请重试。", "The action did not apply. Original setup unchanged."); statusColor = ArmoryColors.Error; }
            }
            catch
            {
                statusText = Loc.T("操作已完成，但反馈解析失败。", "Action completed, but response parsing failed."); statusColor = ArmoryColors.Muted;
            }
            Invalidate();
        }

        private void SendCommand(string action, int tab, params string[] args)
        {
            if (commandPending) return;
            if (action == "CONFIRM" && args != null && args.Length >= 3)
            {
                pendingScope[tab] = args[0]; pendingMag[tab] = args[1];
                pendingSkin[tab] = args[2];
            }
            try
            {
                string id = DateTime.UtcNow.Ticks.ToString();
                var sb = new StringBuilder();
                sb.Append(id).Append('\t').Append(action).Append('\t').Append(tab);
                foreach (string a in args) sb.Append('\t').Append(a);
                sb.Append('\n');
                string tmp = cmdPath + ".new";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                for (int i = 0; i < 4 && File.Exists(cmdPath); i++) { try { File.Delete(cmdPath); } catch { Thread.Sleep(25); } }
                File.Move(tmp, cmdPath);
                commandPending = true; commandSentAt = DateTime.Now;
                lastNoticeCode = null; lastNoticeDetail = null;
                statusText = action == "ADD_MUZZLE" ? Loc.T("正在安装枪口并更新库存…", "Installing muzzle and updating stock…") : Loc.T("正在应用修改并结算资源…", "Applying changes and settling resources…");
                statusColor = ArmoryColors.Muted;
                Invalidate();
            }
            catch (Exception ex)
            {
                commandPending = false;
                SetStatus(Loc.T("无法发送操作：", "Cannot send command: ") + ex.Message, ArmoryColors.Error);
                Invalidate();
            }
        }

        // =====================================================================
        // Mouse handling (single custom-drawn canvas, single-click language switch)
        // =====================================================================
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            string found = "";
            for (int i = 0; i < hits.Count; i++)
            {
                ArmoryHit h = hits[i];
                if (h.Enabled && h.Bounds.Contains(e.Location)) { found = h.Key; break; }
            }
            if (found != hoverKey)
            {
                hoverKey = found;
                Cursor = found.Length > 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverKey != "") { hoverKey = ""; Cursor = Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            for (int i = 0; i < hits.Count; i++)
            {
                ArmoryHit h = hits[i];
                if (h.Enabled && h.Bounds.Contains(e.Location))
                {
                    HandleHit(h);
                    return;
                }
            }
        }

        private void HandleHit(ArmoryHit h)
        {
            switch (h.Kind)
            {
                case ArmoryHitKind.Language:
                    SetLanguage(!Loc.En); // exactly one click toggles immediately
                    break;
                case ArmoryHitKind.Tab:
                    if (activeTab != h.Index) { activeTab = h.Index; hoverKey = ""; Invalidate(); }
                    break;
                case ArmoryHitKind.Category:
                    if (activeCategory != h.Index)
                    {
                        activeCategory = h.Index; hoverKey = "";
                        EnsurePage(activeCategory);
                        if (activeCategory == 0) SetStatus("", ArmoryColors.Muted);
                        Invalidate();
                    }
                    break;
                case ArmoryHitKind.Prev:
                    ChangePage(-1);
                    break;
                case ArmoryHitKind.Next:
                    ChangePage(1);
                    break;
                case ArmoryHitKind.Tile:
                    OnTileClick(h.Index);
                    break;
                case ArmoryHitKind.Reset:
                    ResetPending();
                    break;
                case ArmoryHitKind.Confirm:
                    ConfirmPending();
                    break;
                case ArmoryHitKind.RestoreSkin:
                    RestoreSkinPending();
                    break;
                case ArmoryHitKind.RestoreDefault:
                    RestoreDefaultAttachmentPending();
                    break;
            }
        }

        private void ChangePage(int delta)
        {
            int pc = PageCountFor(activeCategory);
            int np = pages[activeTab, activeCategory] + delta;
            if (np < 0 || np >= pc) return;
            pages[activeTab, activeCategory] = np;
            hoverKey = "";
            Invalidate();
        }

        private void OnTileClick(int index)
        {
            if (commandPending || state == null || !state.Ready) return;
            WeaponState w = CurrentWeapon();
            if (w == null || !w.Present) return;
            if (activeCategory == 0)
            {
                if (index < 0 || index >= state.Muzzles.Count) return;
                MuzzleOpt opt = state.Muzzles[index];
                if (opt.Count <= 0 || w.Muzzles.Contains(opt.ClassName)) return;
                SendCommand("ADD_MUZZLE", activeTab, opt.ClassName);
                return;
            }
            if (activeCategory == 3)
            {
                if (index < 0 || index >= SkinIds.Length) return;
                pendingSkin[activeTab] = SkinIds[index];
                ClearActionStatus();
                Invalidate();
                return;
            }
            List<string> list = CatalogFor(activeCategory);
            if (index < 0 || index >= list.Count) return;
            string name = list[index];
            if (activeCategory == 1) pendingScope[activeTab] = name; else pendingMag[activeTab] = name;
            ClearActionStatus();
            Invalidate();
        }

        private void ResetPending()
        {
            if (commandPending || state == null || !state.Ready) return;
            WeaponState w = CurrentWeapon();
            if (w == null || !w.Present) return;
            pendingScope[activeTab] = w.Scope; pendingMag[activeTab] = w.Mag;
            pendingSkin[activeTab] = w.Skin;
            SetStatus(Loc.T("已还原为当前配置，未消耗任何物品。", "Reset to current setup. Nothing consumed."), ArmoryColors.Muted);
            Invalidate();
        }

        private void RestoreSkinPending()
        {
            if (commandPending || state == null || !state.Ready) return;
            WeaponState w = CurrentWeapon();
            if (w == null || !w.Present) return;
            if (w.Skin == "default" || PendingSkin(w) == "default") return;
            pendingSkin[activeTab] = "default";
            ClearActionStatus();
            Invalidate();
        }

        private void RestoreDefaultAttachmentPending()
        {
            if (commandPending || state == null || !state.Ready) return;
            WeaponState w = CurrentWeapon();
            if (w == null || !w.Present) return;
            if (activeCategory == 1)
            {
                if (string.IsNullOrEmpty(w.DefaultScope) || pendingScope[activeTab] == w.DefaultScope) return;
                pendingScope[activeTab] = w.DefaultScope;
                int ix = state.Scopes.IndexOf(w.DefaultScope);
                if (ix >= 0) pages[activeTab, 1] = ix / PER_PAGE;
            }
            else if (activeCategory == 2)
            {
                if (string.IsNullOrEmpty(w.DefaultMag) || pendingMag[activeTab] == w.DefaultMag) return;
                pendingMag[activeTab] = w.DefaultMag;
                int ix = state.Mags.IndexOf(w.DefaultMag);
                if (ix >= 0) pages[activeTab, 2] = ix / PER_PAGE;
            }
            else return;
            ClearActionStatus();
            Invalidate();
        }

        private void ConfirmPending()
        {
            if (commandPending || state == null || !state.Ready) return;
            WeaponState w = CurrentWeapon();
            if (w == null || !w.Present) return;
            string ps = pendingScope[activeTab] ?? w.Scope;
            string pm = pendingMag[activeTab] ?? w.Mag;
            string pskin = PendingSkin(w);
            if (ps == w.Scope && pm == w.Mag && pskin == w.Skin) return;
            int required = PendingParts(w);
            int chem = PendingChem(w);
            if (state.Parts < required)
            {
                ShowNotice("ERR_PARTS", required + "|" + state.Parts);
                return;
            }
            if (state.Chemicals < chem)
            {
                ShowNotice("ERR_CHEM", chem + "|" + state.Chemicals);
                return;
            }
            SendCommand("CONFIRM", activeTab, ps, pm, pskin);
        }

        // =====================================================================
        // Custom painting
        // =====================================================================
        private static void FillRect(Graphics g, Rectangle r, Color c)
        {
            using (var b = new SolidBrush(c)) g.FillRectangle(b, r);
        }

        private static void StrokeRect(Graphics g, Rectangle r, Color c, float width)
        {
            using (var p = new Pen(c, width)) { p.Alignment = PenAlignment.Inset; g.DrawRectangle(p, r); }
        }

        private static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void FillRound(Graphics g, Rectangle r, int radius, Color c)
        {
            using (var path = RoundRect(r, radius)) using (var b = new SolidBrush(c)) g.FillPath(b, path);
        }

        private static void StrokeRound(Graphics g, Rectangle r, int radius, Color c, float width)
        {
            using (var path = RoundRect(r, radius)) using (var p = new Pen(c, width)) { p.Alignment = PenAlignment.Inset; g.DrawPath(p, path); }
        }

        private static void DrawCentered(Graphics g, string text, Font font, Color color, Rectangle r)
        {
            TextRenderer.DrawText(g, text, font, r, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        private static void DrawLeft(Graphics g, string text, Font font, Color color, Rectangle r)
        {
            TextRenderer.DrawText(g, text, font, r, color, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        private static void DrawRight(Graphics g, string text, Font font, Color color, Rectangle r)
        {
            TextRenderer.DrawText(g, text, font, r, color, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        private static int TextWidth(Graphics g, string text, Font font)
        {
            return TextRenderer.MeasureText(g, text, font, new Size(4000, 200), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(ArmoryColors.Panel);
            hits.Clear();
            FillRect(g, new Rectangle(0, 0, W, 72), ArmoryColors.Header);
            FillRect(g, new Rectangle(0, 70, W, 2), ArmoryColors.AmberDim);
            DrawHeader(g);
            DrawMainTabs(g);
            DrawSummary(g);
            DrawCategories(g);
            DrawGrid(g);
            DrawStatus(g);
            DrawControls(g);
            DrawFooter(g);
            StrokeRect(g, new Rectangle(0, 0, W - 1, H - 1), ArmoryColors.PanelLine, 1f);
        }

        private void DrawHeader(Graphics g)
        {
            string title = Loc.T("武器工作台", "WEAPON WORKBENCH");
            DrawLeft(g, title, ArmoryFonts.Title, ArmoryColors.Cream, new Rectangle(30, 17, 520, 44));
            int tw = TextWidth(g, title, ArmoryFonts.Title);
            DrawLeft(g, "STATE OF DECAY 2  ·  38.2", ArmoryFonts.Subtitle, ArmoryColors.HeaderSubtitle, new Rectangle(30 + Math.Min(tw + 18, 520), 27, 280, 28));

            // Parts and Chemicals counters (plain warm text, no rounded badge clutter)
            int parts = state != null ? state.Parts : 0;
            int chemicals = state != null ? state.Chemicals : 0;
            Rectangle partsLabel = new Rectangle(700, 22, 50, 40);
            Rectangle partsValue = new Rectangle(750, 22, 64, 40);
            DrawLeft(g, Loc.T("零件", "PARTS"), ArmoryFonts.PartsLabel, ArmoryColors.HeaderSubtitle, partsLabel);
            DrawRight(g, parts.ToString("N0"), ArmoryFonts.PartsValue, state != null && state.Ready ? ArmoryColors.Cream : ArmoryColors.HeaderSubtitle, partsValue);
            Rectangle chemLabel = new Rectangle(822, 22, 50, 40);
            Rectangle chemValue = new Rectangle(872, 22, 66, 40);
            DrawLeft(g, Loc.T("化学品", "CHEM"), ArmoryFonts.PartsLabel, ArmoryColors.HeaderSubtitle, chemLabel);
            DrawRight(g, chemicals.ToString("N0"), ArmoryFonts.PartsValue, state != null && state.Ready ? ArmoryColors.Cream : ArmoryColors.HeaderSubtitle, chemValue);

            // Single-click language toggle: 中文 | EN, active half highlighted cream.
            Rectangle whole = new Rectangle(954, 22, 138, 40);
            int half = whole.Width / 2;
            Rectangle left = new Rectangle(whole.X, whole.Y, half, whole.Height);
            Rectangle right = new Rectangle(whole.X + half, whole.Y, whole.Width - half, whole.Height);
            FillRound(g, whole, 5, ArmoryColors.Ink);
            if (!Loc.En) FillRound(g, left, 5, ArmoryColors.Cream);
            else FillRound(g, right, 5, ArmoryColors.Cream);
            StrokeRound(g, whole, 5, ArmoryColors.AmberDim, 1f);
            DrawCentered(g, "中文", ArmoryFonts.Lang, Loc.En ? ArmoryColors.Cream : ArmoryColors.Ink, left);
            DrawCentered(g, "EN", ArmoryFonts.Lang, Loc.En ? ArmoryColors.Ink : ArmoryColors.Cream, right);
            if (hoverKey == "lang") StrokeRound(g, whole, 5, ArmoryColors.Cream, 1.4f);
            hits.Add(new ArmoryHit { Bounds = whole, Kind = ArmoryHitKind.Language, Enabled = true, Key = "lang" });
        }

        private void DrawMainTabs(Graphics g)
        {
            Rectangle bar = new Rectangle(PAD, TAB_Y, CONTENT_W, TAB_H);
            FillRect(g, bar, ArmoryColors.TabBar);
            StrokeRect(g, bar, ArmoryColors.BorderSoft, 1f);
            int half = CONTENT_W / 2;
            for (int i = 0; i < 2; i++)
            {
                Rectangle r = new Rectangle(PAD + i * half, TAB_Y, half, TAB_H);
                string key = "tab" + i;
                if (activeTab == i)
                {
                    FillRect(g, new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), ArmoryColors.TabActive);
                    FillRect(g, new Rectangle(r.X + r.Width / 2 - 38, r.Bottom - 4, 76, 3), ArmoryColors.Amber);
                }
                else if (hoverKey == key) FillRect(g, r, ArmoryColors.TabHover);
                string label = i == 0 ? Loc.T("主武器", "Primary Weapon") : Loc.T("副武器", "Secondary Weapon");
                DrawCentered(g, label, ArmoryFonts.Tab, activeTab == i ? ArmoryColors.Cream : ArmoryColors.Muted, r);
                hits.Add(new ArmoryHit { Bounds = r, Kind = ArmoryHitKind.Tab, Index = i, Enabled = true, Key = key });
            }
        }

        private void DrawSummary(Graphics g)
        {
            Rectangle r = new Rectangle(PAD, SUMMARY_Y, CONTENT_W, SUMMARY_H);
            FillRect(g, r, ArmoryColors.Strip);
            WeaponState w = CurrentWeapon();
            if (state == null || !state.Ready)
            {
                DrawLeft(g, Loc.T("等待进入存档…", "Waiting for a loaded save…"), ArmoryFonts.Summary, ArmoryColors.Muted, new Rectangle(r.X + 16, r.Y, r.Width - 32, r.Height));
                return;
            }
            if (w == null || !w.Present)
            {
                DrawLeft(g, Loc.T("未检测到", "No ") + (w == null ? "" : Loc.T(Names.Role(activeTab), Names.Role(activeTab).ToLowerInvariant())) + Loc.T("远程武器", " ranged weapon detected"), ArmoryFonts.Summary, ArmoryColors.Muted, new Rectangle(r.X + 16, r.Y, r.Width - 32, r.Height));
                return;
            }
            string name = Names.FriendlyWeapon(w.ClassName);
            int nw = TextWidth(g, name, ArmoryFonts.SummaryName);
            DrawLeft(g, name, ArmoryFonts.SummaryName, ArmoryColors.Cream, new Rectangle(r.X + 16, r.Y, nw + 8, r.Height));
            string muzzleText = w.Muzzles.Count == 0 ? Loc.T("无", "None") : string.Join(" / ", w.Muzzles.ConvertAll(delegate(string m) { return Names.FriendlyMuzzle(m); }).ToArray());
            string metrics;
            if (Loc.En) metrics = string.Format("Magazine {0} rds   ·   Ammo {1}   ·   Sight {2}   ·   Muzzle {3}   ·   Fire {4}   ·   Skin {5}", w.MagSize, w.Ammo, Names.FriendlyScope(w.Scope), muzzleText, FireLabel(w.FireMode), SkinLabel(w.Skin));
            else metrics = string.Format("弹匣 {0} 发   ·   弹药 {1}   ·   瞄具 {2}   ·   枪口 {3}   ·   开火 {4}   ·   皮肤 {5}", w.MagSize, w.Ammo, Names.FriendlyScope(w.Scope), muzzleText, FireLabel(w.FireMode), SkinLabel(w.Skin));
            int mx = r.X + 16 + nw + 24;
            DrawLeft(g, metrics, ArmoryFonts.Subtitle, ArmoryColors.Muted, new Rectangle(mx, r.Y, r.Right - mx - 14, r.Height));
        }

        private void DrawCategories(Graphics g)
        {
            int cw = CONTENT_W / 4;
            string[] zh = { "枪口", "瞄具", "弹夹", "枪械皮肤" };
            string[] en = { "Muzzle", "Sights", "Magazines", "Skins" };
            for (int i = 0; i < 4; i++)
            {
                int w = (i == 3) ? CONTENT_W - cw * 3 : cw;
                Rectangle r = new Rectangle(PAD + i * cw, CAT_Y, w, CAT_H);
                string key = "cat" + i;
                if (activeCategory == i) FillRect(g, r, ArmoryColors.CatActive);
                else if (hoverKey == key) FillRect(g, r, ArmoryColors.CatHover);
                DrawCentered(g, Loc.En ? en[i] : zh[i], ArmoryFonts.Category, activeCategory == i ? ArmoryColors.Cream : ArmoryColors.Muted, r);
                if (activeCategory == i) FillRect(g, new Rectangle(r.X + r.Width / 2 - 32, r.Bottom - 4, 64, 3), ArmoryColors.Amber);
                hits.Add(new ArmoryHit { Bounds = r, Kind = ArmoryHitKind.Category, Index = i, Enabled = true, Key = key });
            }
            FillRect(g, new Rectangle(PAD, CAT_Y + CAT_H, CONTENT_W, 1), ArmoryColors.BorderSoft);
        }

        private void DrawEmpty(Graphics g, string text)
        {
            DrawCentered(g, text, ArmoryFonts.Empty, ArmoryColors.Muted, new Rectangle(PAD, GRID_Y, CONTENT_W, TILE_H * 2 + GAP_Y));
        }

        private void DrawGrid(Graphics g)
        {
            WeaponState w = CurrentWeapon();
            if (state == null || !state.Ready)
            {
                DrawEmpty(g, Loc.T("等待进入存档后读取武器与补给柜…", "Waiting for a loaded save to read weapons and locker…"));
                return;
            }
            if (w == null || !w.Present)
            {
                DrawEmpty(g, Loc.T("当前槽位未装备远程武器", "No ranged weapon is equipped in this slot"));
                return;
            }
            EnsurePage(activeCategory);
            int page = pages[activeTab, activeCategory];
            int start = page * PER_PAGE;
            int total = ItemCountFor(activeCategory);
            if (total == 0)
            {
                if (activeCategory == 0) DrawEmpty(g, Loc.T("社区补给柜中暂无可用的枪口模组", "No muzzle mods are available in the locker"));
                else DrawEmpty(g, Loc.T("没有可用选项", "No options available"));
                return;
            }
            List<string> list = CatalogFor(activeCategory);
            for (int slot = 0; slot < PER_PAGE; slot++)
            {
                int idx = start + slot;
                if (idx >= total) break;
                int col = slot % 3, row = slot / 3;
                Rectangle tile = new Rectangle(PAD + col * (TILE_W + GAP_X), GRID_Y + row * (TILE_H + GAP_Y), TILE_W, TILE_H);
                string key = "tile" + activeCategory + ":" + idx;
                string main, caption;
                bool enabled, pending = false, current = false;
                if (activeCategory == 0)
                {
                    MuzzleOpt opt = state.Muzzles[idx];
                    main = Names.FriendlyMuzzle(opt.ClassName);
                    current = w.Muzzles.Contains(opt.ClassName);
                    caption = current ? Loc.T("已安装", "Installed") : Loc.T("库存 ×", "Stock ×") + opt.Count;
                    enabled = opt.Count > 0 && !current && !commandPending;
                }
                else if (activeCategory == 1 || activeCategory == 2)
                {
                    string name = list[idx];
                    main = activeCategory == 1 ? Names.FriendlyScope(name) : Names.FriendlyMag(name);
                    string currentName = activeCategory == 1 ? w.Scope : w.Mag;
                    string pendingName = activeCategory == 1 ? (pendingScope[activeTab] ?? w.Scope) : (pendingMag[activeTab] ?? w.Mag);
                    current = (name == currentName);
                    pending = (name == pendingName && pendingName != currentName);
                    caption = pending ? Loc.T("待应用", "Pending") : (current ? Loc.T("当前装备", "Current") : "");
                    enabled = !commandPending;
                }
                else
                {
                    string name = list[idx];
                    main = SkinLabel(name);
                    current = (name == w.Skin);
                    string pendingName = pendingSkin[activeTab] ?? w.Skin;
                    pending = (name == pendingName && pendingName != w.Skin);
                    caption = pending ? Loc.T("待应用", "Pending") : (current ? Loc.T("当前皮肤", "Current") : "");
                    enabled = !commandPending;
                    DrawTile(g, tile, main, caption, enabled, pending, current, hoverKey == key, SkinImage(name));
                    hits.Add(new ArmoryHit { Bounds = tile, Kind = ArmoryHitKind.Tile, Index = idx, Enabled = enabled, Key = key });
                    continue;
                }
                DrawTile(g, tile, main, caption, enabled, pending, current, hoverKey == key);
                hits.Add(new ArmoryHit { Bounds = tile, Kind = ArmoryHitKind.Tile, Index = idx, Enabled = enabled, Key = key });
            }
        }

        private void DrawTile(Graphics g, Rectangle tile, string main, string caption, bool enabled, bool pending, bool current, bool hovered, Image thumb = null)
        {
            Color fill, border, mainColor, captionColor;
            float bw = 1f;
            if (pending) { fill = ArmoryColors.TilePending; border = ArmoryColors.AmberBright; bw = 2f; mainColor = ArmoryColors.Cream; captionColor = ArmoryColors.Cream; }
            else if (current) { fill = ArmoryColors.TileCurrent; border = ArmoryColors.Amber; mainColor = ArmoryColors.Cream; captionColor = ArmoryColors.AmberBright; }
            else if (hovered && enabled) { fill = ArmoryColors.TileHover; border = ArmoryColors.TileHoverBorder; mainColor = ArmoryColors.Cream; captionColor = ArmoryColors.Muted; }
            else { fill = ArmoryColors.Tile; border = ArmoryColors.Tile; mainColor = enabled || caption.Length > 0 ? ArmoryColors.Cream : ArmoryColors.Faint; captionColor = ArmoryColors.Muted; }
            FillRect(g, tile, fill);
            if (border != ArmoryColors.Tile) StrokeRect(g, tile, border, bw);
            Font mainFont = Loc.En ? ArmoryFonts.TileEn : ArmoryFonts.TileZh;
            if (thumb != null)
            {
                Rectangle art = new Rectangle(tile.X + 10, tile.Y + 12, 100, tile.Height - 24);
                FillRect(g, art, ArmoryColors.Ink);
                GraphicsState oldState = g.Save();
                try
                {
                    using (var clip = RoundRect(art, 2)) g.SetClip(clip);
                    float srcAspect = (float)thumb.Width / thumb.Height;
                    float dstAspect = (float)art.Width / art.Height;
                    float sx, sy, sw, sh;
                    if (srcAspect > dstAspect) { sh = thumb.Height; sw = sh * dstAspect; sx = (thumb.Width - sw) / 2f; sy = 0; }
                    else { sw = thumb.Width; sh = sw / dstAspect; sx = 0; sy = (thumb.Height - sh) / 2f; }
                    g.DrawImage(thumb, art, sx, sy, sw, sh, GraphicsUnit.Pixel);
                }
                catch { }
                finally { g.Restore(oldState); }
                StrokeRect(g, art, border, 1f);
                DrawLeft(g, main, mainFont, mainColor, new Rectangle(tile.X + 122, tile.Y + 12, tile.Width - 134, 42));
                if (caption.Length > 0)
                    DrawLeft(g, caption, ArmoryFonts.TileCaption, captionColor, new Rectangle(tile.X + 122, tile.Y + 58, tile.Width - 134, 26));
                return;
            }
            if (caption.Length == 0)
            {
                DrawCentered(g, main, mainFont, mainColor, new Rectangle(tile.X + 12, tile.Y, tile.Width - 24, tile.Height));
            }
            else
            {
                DrawCentered(g, main, mainFont, mainColor, new Rectangle(tile.X + 12, tile.Y + 13, tile.Width - 24, 48));
                DrawCentered(g, caption, ArmoryFonts.TileCaption, captionColor, new Rectangle(tile.X + 12, tile.Y + 68, tile.Width - 24, 24));
            }
        }

        private void DrawStatus(Graphics g)
        {
            string notice = statusText;
            Color nc = statusColor;
            if (string.IsNullOrEmpty(notice))
            {
                if (commandPending) { notice = Loc.T("正在处理…", "Working…"); nc = ArmoryColors.Muted; }
                else if (!Loc.En && activeCategory == 0) notice = "点击可用枪口即可立即安装；旧枪口会自动返还到社区补给柜。";
                else if (Loc.En && activeCategory == 0) notice = "Click an available muzzle to install it instantly; the old muzzle returns to the locker.";
                else if (!Loc.En && activeCategory == 3) notice = "选择配色后点击确认；应用配色或恢复系统原色均消耗 1 份化学制品。";
                else if (Loc.En && activeCategory == 3) notice = "Pick a color scheme, then Confirm; applying or restoring the system color costs 1 Chemical.";
                else if (!Loc.En) notice = "选择新瞄具或弹夹后点击确认；每项实际改动 10 份零件，恢复系统默认同样计费，两项共 20 份。";
                else if (Loc.En) notice = "Pick a new sight or magazine, then Confirm; each real change costs 10 Parts, including restoring the system default; both cost 20.";
            }
            if (!string.IsNullOrEmpty(notice))
                DrawLeft(g, notice, ArmoryFonts.Status, nc, new Rectangle(PAD + 2, STATUS_Y, CONTENT_W - 4, 26));
            WeaponState w = CurrentWeapon();
            if (state != null && state.Ready && w != null && w.Present && activeCategory != 0)
            {
                string ps = pendingScope[activeTab] ?? w.Scope;
                string pm = pendingMag[activeTab] ?? w.Mag;
                string psk = PendingSkin(w);
                var parts = new List<string>();
                if (ps != w.Scope) parts.Add(Loc.T("瞄具 → ", "Sight → ") + (ps == w.DefaultScope ? Loc.T("系统默认", "System Default") : Names.FriendlyScope(ps)));
                if (pm != w.Mag) parts.Add(Loc.T("弹夹 → ", "Magazine → ") + (pm == w.DefaultMag ? Loc.T("系统默认", "System Default") : Names.FriendlyMag(pm)));
                if (psk != w.Skin) parts.Add(Loc.T("皮肤 → ", "Skin → ") + SkinLabel(psk));
                if (parts.Count > 0)
                {
                    string text = Loc.T("待应用：", "Pending: ") + string.Join(Loc.T("；", "; "), parts.ToArray());
                    int cost = PendingParts(w);
                    int chem = PendingChem(w);
                    Color col = ArmoryColors.AmberBright;
                    if (state.Parts < cost)
                    {
                        col = ArmoryColors.Error;
                        text += Loc.En ? ("   ·   Not enough Parts (need " + cost + ")") : ("   ·   零件不足（需要 " + cost + "）");
                    }
                    else if (state.Chemicals < chem)
                    {
                        col = ArmoryColors.Error;
                        text += Loc.En ? ("   ·   Not enough Chemicals (need " + chem + ")") : ("   ·   化学制品不足（需要 " + chem + "）");
                    }
                    else if (Loc.En) text += "   ·   " + (cost > 0 && chem > 0 ? (cost + " Parts, " + chem + " Chemicals") : (cost > 0 ? (cost + " Parts") : (chem + " Chemicals"))) + " on confirm";
                    else text += "   ·   确认后消耗 " + (cost > 0 && chem > 0 ? (cost + " 份零件、" + chem + " 份化学制品") : (cost > 0 ? (cost + " 份零件") : (chem + " 份化学制品")));
                    DrawLeft(g, text, ArmoryFonts.Pending, col, new Rectangle(PAD + 2, STATUS_Y + 28, CONTENT_W - 4, 26));
                }
            }
            FillRect(g, new Rectangle(PAD, CONTROL_Y - 12, CONTENT_W, 1), ArmoryColors.BorderSoft);
        }

        private void DrawButton(Graphics g, Rectangle r, string text, bool primary, bool enabled, bool hovered, bool small)
        {
            Color fill;
            if (primary)
            {
                if (!enabled) fill = ArmoryColors.ButtonDisabled;
                else fill = hovered ? ArmoryColors.AmberBright : ArmoryColors.Amber;
            }
            else
            {
                if (!enabled) fill = ArmoryColors.ButtonDisabled;
                else fill = hovered ? ArmoryColors.ButtonHover : ArmoryColors.Button;
            }
            FillRound(g, r, 3, fill);
            if (!primary && enabled) StrokeRound(g, r, 3, ArmoryColors.BorderSoft, 1f);
            Color tc = !enabled ? ArmoryColors.Faint : ArmoryColors.Cream;
            DrawCentered(g, text, small ? ArmoryFonts.Page : ArmoryFonts.Button, tc, r);
        }

        private void DrawControls(Graphics g)
        {
            int pc = PageCountFor(activeCategory);
            int page = pages[activeTab, activeCategory];
            bool canPrev = pc > 1 && page > 0;
            bool canNext = pc > 1 && page < pc - 1;
            Rectangle prev = new Rectangle(PAD, CONTROL_Y, 126, CONTROL_H);
            Rectangle indicator = new Rectangle(PAD + 126, CONTROL_Y, 104, CONTROL_H);
            Rectangle next = new Rectangle(PAD + 230, CONTROL_Y, 126, CONTROL_H);
            DrawButton(g, prev, Loc.T("上一页", "PREV"), false, canPrev, hoverKey == "prev", false);
            DrawCentered(g, (page + 1) + " / " + pc, ArmoryFonts.Page, ArmoryColors.Cream, indicator);
            DrawButton(g, next, Loc.T("下一页", "NEXT"), false, canNext, hoverKey == "next", false);
            hits.Add(new ArmoryHit { Bounds = prev, Kind = ArmoryHitKind.Prev, Enabled = canPrev, Key = "prev" });
            hits.Add(new ArmoryHit { Bounds = next, Kind = ArmoryHitKind.Next, Enabled = canNext, Key = "next" });

            WeaponState w = CurrentWeapon();
            bool present = state != null && state.Ready && w != null && w.Present;
            if (activeCategory == 0 || !present)
            {
                if (present)
                {
                    string hint = Loc.T("枪口即时安装   ·   旧枪口自动返还补给柜", "Instant muzzle install   ·   old muzzle returned to locker");
                    DrawRight(g, hint, ArmoryFonts.Summary, ArmoryColors.Muted, new Rectangle(440, CONTROL_Y, CONTENT_W - 440 + PAD, CONTROL_H));
                }
                return;
            }
            string ps = pendingScope[activeTab] ?? w.Scope;
            string pm = pendingMag[activeTab] ?? w.Mag;
            string psk = PendingSkin(w);
            int cost = PendingParts(w);
            int chem = PendingChem(w);
            bool changed = cost > 0 || chem > 0;
            Rectangle reset = new Rectangle(W - PAD - 330 - 12 - 150, CONTROL_Y, 150, CONTROL_H);
            Rectangle confirm = new Rectangle(W - PAD - 330, CONTROL_Y, 330, CONTROL_H);
            Rectangle restore = new Rectangle(W - PAD - 330 - 12 - 150 - 12 - 190, CONTROL_Y, 190, CONTROL_H);
            bool resetEnabled = changed && !commandPending;
            bool confirmEnabled = changed && !commandPending;
            if (activeCategory == 3)
            {
                bool restoreEnabled = w.Skin != "default" && psk != "default" && !commandPending;
                DrawButton(g, restore, Loc.T("恢复系统颜色", "RESTORE"), false, restoreEnabled, hoverKey == "restore", false);
                hits.Add(new ArmoryHit { Bounds = restore, Kind = ArmoryHitKind.RestoreSkin, Enabled = restoreEnabled, Key = "restore" });
            }
            else if (activeCategory == 1 || activeCategory == 2)
            {
                string current = activeCategory == 1 ? w.Scope : w.Mag;
                string defaultName = activeCategory == 1 ? w.DefaultScope : w.DefaultMag;
                bool restoreEnabled = !string.IsNullOrEmpty(defaultName) && current != defaultName && !commandPending;
                string restoreLabel = activeCategory == 1 ? Loc.T("恢复默认瞄具", "DEFAULT SIGHT") : Loc.T("恢复默认弹夹", "DEFAULT MAG");
                DrawButton(g, restore, restoreLabel, false, restoreEnabled, hoverKey == "restore", false);
                hits.Add(new ArmoryHit { Bounds = restore, Kind = ArmoryHitKind.RestoreDefault, Enabled = restoreEnabled, Key = "restore" });
            }
            DrawButton(g, reset, Loc.T("还原", "RESET"), false, resetEnabled, hoverKey == "reset", false);
            string confirmLabel;
            if (cost > 0 && chem > 0)
                confirmLabel = Loc.En ? ("CONFIRM  ·  -" + cost + " PARTS  -" + chem + " CHEM") : ("确认修改  ·  -" + cost + " 零件  -" + chem + " 化学品");
            else if (cost > 0)
                confirmLabel = Loc.En ? ("CONFIRM  ·  -" + cost + " PARTS") : ("确认修改  ·  -" + cost + " 零件");
            else if (chem > 0)
                confirmLabel = Loc.En ? ("CONFIRM  ·  -" + chem + " CHEM") : ("确认修改  ·  -" + chem + " 化学品");
            else
                confirmLabel = Loc.T("确认修改", "CONFIRM");
            DrawButton(g, confirm, confirmLabel, true, confirmEnabled, hoverKey == "confirm", false);
            hits.Add(new ArmoryHit { Bounds = reset, Kind = ArmoryHitKind.Reset, Enabled = resetEnabled, Key = "reset" });
            hits.Add(new ArmoryHit { Bounds = confirm, Kind = ArmoryHitKind.Confirm, Enabled = confirmEnabled, Key = "confirm" });
        }

        private void DrawFooter(Graphics g)
        {
            DrawLeft(g, Loc.T("Alt + F  打开 / 关闭   ·   Esc  关闭", "Alt + F  Open / Close   ·   Esc  Close"), ArmoryFonts.Footer, ArmoryColors.Faint, new Rectangle(PAD + 2, 672, 620, 24));
            DrawRight(g, "WeaponBench  v2.2.9", ArmoryFonts.Footer, ArmoryColors.Faint, new Rectangle(W - PAD - 320, 672, 320, 24));
        }
    }
}
