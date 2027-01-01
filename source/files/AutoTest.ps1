param(
    [string]$ModDir = $PSScriptRoot,
    [string]$GameLauncher = "",
    [string]$OutputDir = "",
    [switch]$SkipLaunch,
    [switch]$NoPause,
    [int]$StartupTimeoutSec = 150,
    [int]$LoadTimeoutSec = 300
)

$ErrorActionPreference = "Stop"
$script:startedAt = Get-Date
$script:log = New-Object System.Collections.Generic.List[string]
$script:checks = New-Object System.Collections.Generic.List[object]
$script:shots = New-Object System.Collections.Generic.List[string]
$script:failed = $false
$script:exitCode = 1
$script:launchedGame = $false
$script:gameHwnd = [IntPtr]::Zero
$script:overlayHwnd = [IntPtr]::Zero
$script:modDir = [IO.Path]::GetFullPath($ModDir)
$script:statePath = Join-Path $script:modDir "ui_state.txt"
$script:overlayTitle = "WeaponBench · Armory"
$script:launchTime = $null
$script:launchTimeUtc = $null
$script:lastOverlayClick = [datetime]::MinValue
$script:screenshots = @()

function Write-Log {
    param([string]$Message)
    $line = (Get-Date -Format "HH:mm:ss") + "  " + $Message
    Write-Host $line
    $script:log.Add($line)
}

function Add-Check {
    param([string]$Name, [bool]$Passed, [string]$Detail)
    $script:checks.Add([pscustomobject]@{ Name = $Name; Passed = $Passed; Detail = $Detail })
    if ($Passed) {
        Write-Log ("PASS  " + $Name + "  -- " + $Detail)
    } else {
        $script:failed = $true
        Write-Log ("FAIL  " + $Name + "  -- " + $Detail)
    }
}

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
Add-Type -ReferencedAssemblies "System.Drawing" -TypeDefinition @'
using System;
using System.Text;
using System.IO;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;

public static class WbAutoNative
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct CURSORINFO { public int cbSize; public int flags; public IntPtr hCursor; public POINT ptScreenPos; }
    [StructLayout(LayoutKind.Sequential)] private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] private struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Explicit)] private struct INPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public MOUSEINPUT mi; [FieldOffset(8)] public KEYBDINPUT ki; }

    [DllImport("user32.dll")] private static extern uint SendInput(uint n, INPUT[] inputs, int cb);
    [DllImport("user32.dll")] private static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint attach, uint attachTo, bool attachFlag);
    [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern IntPtr SetActiveWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern IntPtr SetFocus(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int cmd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT pt);
    [DllImport("user32.dll")] private static extern bool GetCursorInfo(ref CURSORINFO pci);
    [DllImport("user32.dll")] private static extern bool GetClipCursor(out RECT rect);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int maxCount);

    static WbAutoNative()
    {
        try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }
        try { SetThreadDpiAwarenessContext(new IntPtr(-4)); } catch { }
    }

    public static bool FocusWindow(IntPtr hWnd, bool makeTopMost)
    {
        if (hWnd == IntPtr.Zero || !IsWindow(hWnd) || !IsWindowVisible(hWnd)) return false;
        if (IsIconic(hWnd)) ShowWindow(hWnd, 9);
        if (makeTopMost) SetWindowPos(hWnd, new IntPtr(-1), 0, 0, 0, 0, 0x0001u | 0x0002u | 0x0040u);
        IntPtr foreground = GetForegroundWindow();
        uint fgPid;
        uint fgThread = foreground != IntPtr.Zero ? GetWindowThreadProcessId(foreground, out fgPid) : 0;
        uint ownThread = GetCurrentThreadId();
        bool attached = false;
        try
        {
            if (fgThread != 0 && fgThread != ownThread) attached = AttachThreadInput(ownThread, fgThread, true);
            BringWindowToTop(hWnd);
            SetForegroundWindow(hWnd);
            SetActiveWindow(hWnd);
            SetFocus(hWnd);
        }
        finally
        {
            if (attached) AttachThreadInput(ownThread, fgThread, false);
        }
        Thread.Sleep(300);
        return GetForegroundWindow() == hWnd;
    }

    public static void ClearTopMost(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero) return;
        try { SetWindowPos(hWnd, new IntPtr(-2), 0, 0, 0, 0, 0x0001u | 0x0002u | 0x0010u); } catch { }
    }

    public static IntPtr FindWindowForProcess(uint pid, string title)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
        {
            uint p;
            GetWindowThreadProcessId(hWnd, out p);
            if (p != pid) return true;
            StringBuilder sb = new StringBuilder(512);
            GetWindowText(hWnd, sb, sb.Capacity);
            if (sb.ToString() == title)
            {
                found = hWnd;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    public static uint GetForegroundProcessId()
    {
        IntPtr h = GetForegroundWindow();
        uint pid = 0;
        if (h != IntPtr.Zero) GetWindowThreadProcessId(h, out pid);
        return pid;
    }

    public static IntPtr GetForeground()
    {
        return GetForegroundWindow();
    }

    public static bool IsVisible(IntPtr hWnd)
    {
        return hWnd != IntPtr.Zero && IsWindow(hWnd) && IsWindowVisible(hWnd);
    }

    public static int[] GetWindowRectangle(IntPtr hWnd)
    {
        RECT r;
        if (!GetWindowRect(hWnd, out r)) return new int[] { 0, 0, 0, 0 };
        return new int[] { r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top };
    }

    public static int[] GetClipRectangle()
    {
        RECT r;
        if (!GetClipCursor(out r)) return new int[] { 0, 0, 0, 0 };
        return new int[] { r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top };
    }

    public static int[] GetCursorPosition()
    {
        POINT p;
        if (!GetCursorPos(out p)) return new int[] { -1, -1 };
        return new int[] { p.X, p.Y };
    }

    public static bool IsCursorShown()
    {
        CURSORINFO ci = new CURSORINFO();
        ci.cbSize = Marshal.SizeOf(typeof(CURSORINFO));
        if (!GetCursorInfo(ref ci)) return false;
        return (ci.flags & 0x0001) != 0;
    }

    public static bool PostHotkey(IntPtr hWnd)
    {
        return PostMessage(hWnd, 0x0312u, new IntPtr(0x5742), IntPtr.Zero);
    }

    public static bool Click(int x, int y)
    {
        if (!SetCursorPos(x, y)) return false;
        Thread.Sleep(90);
        INPUT[] down = new INPUT[1];
        down[0].type = 0;
        down[0].mi.dwFlags = 0x0002u;
        INPUT[] up = new INPUT[1];
        up[0].type = 0;
        up[0].mi.dwFlags = 0x0004u;
        uint a = SendInput(1, down, Marshal.SizeOf(typeof(INPUT)));
        Thread.Sleep(55);
        uint b = SendInput(1, up, Marshal.SizeOf(typeof(INPUT)));
        Thread.Sleep(80);
        return a == 1 && b == 1;
    }

    public static bool TapKey(ushort vk)
    {
        INPUT[] a = new INPUT[2];
        a[0].type = 1;
        a[0].ki.wVk = vk;
        a[1].type = 1;
        a[1].ki.wVk = vk;
        a[1].ki.dwFlags = 0x0002u;
        uint sent = SendInput(2, a, Marshal.SizeOf(typeof(INPUT)));
        Thread.Sleep(80);
        return sent == 2;
    }

    public static Bitmap CaptureWindow(IntPtr hWnd)
    {
        RECT r;
        if (!GetWindowRect(hWnd, out r)) return null;
        int w = r.Right - r.Left;
        int h = r.Bottom - r.Top;
        if (w <= 0 || h <= 0) return null;
        Bitmap bmp = new Bitmap(w, h);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(r.Left, r.Top, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);
        }
        return bmp;
    }

    public static double MeanLuma(Bitmap bmp, int x, int y, int w, int h, int step)
    {
        if (bmp == null) return 0.0;
        x = Math.Max(0, x); y = Math.Max(0, y);
        int x2 = Math.Min(bmp.Width, x + w);
        int y2 = Math.Min(bmp.Height, y + h);
        if (step < 1) step = 1;
        double total = 0.0;
        int count = 0;
        for (int yy = y; yy < y2; yy += step)
        {
            for (int xx = x; xx < x2; xx += step)
            {
                Color c = bmp.GetPixel(xx, yy);
                total += 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B;
                count++;
            }
        }
        return count == 0 ? 0.0 : total / count;
    }

    public static double[] MeanRgb(Bitmap bmp, int x, int y, int w, int h, int step)
    {
        if (bmp == null) return new double[] { 0, 0, 0 };
        x = Math.Max(0, x); y = Math.Max(0, y);
        int x2 = Math.Min(bmp.Width, x + w);
        int y2 = Math.Min(bmp.Height, y + h);
        if (step < 1) step = 1;
        double rr = 0, gg = 0, bb = 0;
        int count = 0;
        for (int yy = y; yy < y2; yy += step)
        {
            for (int xx = x; xx < x2; xx += step)
            {
                Color c = bmp.GetPixel(xx, yy);
                rr += c.R; gg += c.G; bb += c.B;
                count++;
            }
        }
        if (count == 0) return new double[] { 0, 0, 0 };
        return new double[] { rr / count, gg / count, bb / count };
    }

    public static string ReadShared(string path)
    {
        using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (StreamReader sr = new StreamReader(fs, Encoding.UTF8, true))
        {
            return sr.ReadToEnd();
        }
    }
}
'@

function Get-OverlayProcessInfo {
    $all = @(Get-Process -Name "WeaponBenchOverlay" -ErrorAction SilentlyContinue)
    foreach ($p in $all) {
        $h = [WbAutoNative]::FindWindowForProcess([uint32]$p.Id, $script:overlayTitle)
        if ($h -ne [IntPtr]::Zero) {
            return [pscustomobject]@{ Process = $p; Handle = $h }
        }
    }
    return $null
}

function Get-GameProcessInfo {
    # Do not sort by StartTime: if the game runs under a different/elevated
    # token, Windows can deny PROCESS_QUERY_LIMITED_INFORMATION for StartTime
    # even though Id/MainWindowHandle remain readable for this check.
    $candidates = @(Get-Process -Name "StateOfDecay2-Win64-Shipping" -ErrorAction SilentlyContinue)
    if ($candidates.Count -eq 0) { return $null }
    for ($i = $candidates.Count - 1; $i -ge 0; $i--) {
        $p = $candidates[$i]
        if ($p.MainWindowHandle -ne [IntPtr]::Zero) {
            return [pscustomobject]@{ Process = $p; Handle = $p.MainWindowHandle }
        }
    }
    return [pscustomobject]@{ Process = $candidates[$candidates.Count - 1]; Handle = [IntPtr]::Zero }
}

function Read-GameState {
    $st = [ordered]@{
        Valid = $false
        Ready = $false
        Parts = 0
        Chemicals = 0
        Muzzles = @()
        Scopes = @()
        Mags = @()
        Weapons = @(
            [ordered]@{ Present = $false; ClassName = ""; MagSize = 0; Ammo = 0; Zoom = "-"; Suppressed = $false; Brake = $false; Scope = "-"; Mag = "-"; Muzzles = @(); FireMask = 0; FireBurst = 1; FireMode = "-"; Skin = "default"; DefaultScope = ""; DefaultMag = "" },
            [ordered]@{ Present = $false; ClassName = ""; MagSize = 0; Ammo = 0; Zoom = "-"; Suppressed = $false; Brake = $false; Scope = "-"; Mag = "-"; Muzzles = @(); FireMask = 0; FireBurst = 1; FireMode = "-"; Skin = "default"; DefaultScope = ""; DefaultMag = "" }
        )
        NoticeId = 0
        NoticeCode = "NONE"
        NoticeDetail = "-"
    }
    if (-not (Test-Path -LiteralPath $script:statePath)) { return $st }
    try {
        $raw = [WbAutoNative]::ReadShared($script:statePath)
    } catch {
        return $st
    }
    $hasState = $false
    $hasEnd = $false
    foreach ($line in ($raw -replace "`r", "" -split "`n")) {
        if ($line -eq "END") { $hasEnd = $true; break }
        $p = $line -split "`t"
        if ($p.Length -lt 2) { continue }
        try {
            switch ($p[0]) {
                "STATE" { $hasState = $true }
                "READY" { $st.Ready = ($p[1] -eq "1") }
                "PARTS" { $st.Parts = [int]$p[1] }
                "CHEMICALS" { $st.Chemicals = [int]$p[1] }
                "MUZZLE" {
                    if ($p.Length -ge 3) {
                        $st.Muzzles += [pscustomobject]@{ ClassName = $p[1]; Count = [int]$p[2] }
                    }
                }
                "SCOPE" {
                    if ($p.Length -ge 2) { $st.Scopes += $p[1] }
                }
                "MAG" {
                    if ($p.Length -ge 2) { $st.Mags += $p[1] }
                }
                "NOTICE" {
                    if ($p.Length -ge 4) {
                        $st.NoticeId = [long]$p[1]
                        $st.NoticeCode = $p[2]
                        $st.NoticeDetail = $p[3]
                    }
                }
                "WEAPON" {
                    if ($p.Length -ge 3) {
                        $tab = [int]$p[1]
                        if ($tab -ge 0 -and $tab -le 1) {
                            $w = $st.Weapons[$tab]
                            if ($p[2] -eq "NONE") {
                                $w.Present = $false
                                $w.ClassName = ""
                            } elseif ($p.Length -ge 11) {
                                $w.Present = $true
                                $w.ClassName = $p[2]
                                $w.MagSize = [int]$p[3]
                                $w.Ammo = [int]$p[4]
                                $w.Zoom = $p[5]
                                $w.Suppressed = ($p[6] -eq "1")
                                $w.Brake = ($p[7] -eq "1")
                                $w.Scope = $p[8]
                                $w.Mag = $p[9]
                                $w.Muzzles = @()
                                if ($p[10] -ne "-") { $w.Muzzles = @($p[10] -split ",") }
                                if ($p.Length -gt 11) { $w.FireMask = [int]$p[11] }
                                if ($p.Length -gt 12) { $w.FireBurst = [int]$p[12] }
                                if ($p.Length -gt 13) { $w.FireMode = $p[13] }
                                if ($p.Length -gt 14) { $w.Skin = $p[14] }
                                if ($p.Length -gt 15) { $w.DefaultScope = $p[15] }
                                if ($p.Length -gt 16) { $w.DefaultMag = $p[16] }
                            }
                        }
                    }
                }
            }
        } catch { }
    }
    $st.Valid = ($hasState -and $hasEnd)
    return $st
}

function Get-StateFingerprint {
    param($State, [switch]$IncludeResources)
    if ($null -eq $State) { return "" }
    $sb = New-Object System.Text.StringBuilder
    # Community resource totals can change from the live game economy while the
    # UI-only test runs.  Weapon, attachment, skin and notice state are the
    # invariants we compare here; the absence of a processed Confirm command is
    # asserted separately from UE4SS.log.
    [void]$sb.Append("ready=" + $State.Ready)
    if ($IncludeResources) {
        [void]$sb.Append(";parts=" + $State.Parts + ";chemicals=" + $State.Chemicals)
    }
    for ($t = 0; $t -lt 2; $t++) {
        $w = $State.Weapons[$t]
        [void]$sb.Append(";w" + $t + "=" + $w.Present + ":" + $w.ClassName + ":" + $w.MagSize + ":" + $w.Ammo + ":" + $w.Zoom + ":" + $w.Scope + ":" + $w.Mag + ":" + ($w.Muzzles -join ",") + ":fire=" + $w.FireMask + "," + $w.FireBurst + "," + $w.FireMode + ":skin=" + $w.Skin)
    }
    [void]$sb.Append(";muzzles=")
    foreach ($m in $State.Muzzles) { [void]$sb.Append($m.ClassName + ":" + $m.Count + ",") }
    [void]$sb.Append(";notice=" + $State.NoticeId + ":" + $State.NoticeCode + ":" + $State.NoticeDetail)
    return $sb.ToString()
}

function Get-OverlayRect {
    return [WbAutoNative]::GetWindowRectangle($script:overlayHwnd)
}

function Get-OverlayMeanRel {
    param([double]$RelX, [double]$RelY, [double]$RelW, [double]$RelH, [int]$Step = 1)
    $r = Get-OverlayRect
    $sx = [double]$r[2] / 1120.0
    $sy = [double]$r[3] / 720.0
    $bmp = [WbAutoNative]::CaptureWindow($script:overlayHwnd)
    if ($null -eq $bmp) { return [pscustomobject]@{ R = 0; G = 0; B = 0 } }
    try {
        $x = [int][Math]::Round($RelX * $sx)
        $y = [int][Math]::Round($RelY * $sy)
        $w = [Math]::Max(1, [int][Math]::Round($RelW * $sx))
        $h = [Math]::Max(1, [int][Math]::Round($RelH * $sy))
        $c = [WbAutoNative]::MeanRgb($bmp, $x, $y, $w, $h, $Step)
        return [pscustomobject]@{ R = [double]$c[0]; G = [double]$c[1]; B = [double]$c[2] }
    } finally {
        $bmp.Dispose()
    }
}

function Test-AmberColor {
    param($Color)
    return ($Color.R -gt 120 -and $Color.G -gt 40 -and $Color.B -lt 130 -and ($Color.R - $Color.G) -gt 45 -and ($Color.G - $Color.B) -gt 15)
}

function Test-CreamColor {
    param($Color)
    return ($Color.R -gt 180 -and $Color.G -gt 175 -and $Color.B -gt 145)
}

function Click-OverlayRel {
    param([double]$X, [double]$Y)
    $since = ((Get-Date) - $script:lastOverlayClick).TotalMilliseconds
    if ($since -lt 800.0) { Start-Sleep -Milliseconds ([int](800.0 - $since)) }
    $r = Get-OverlayRect
    $sx = [double]$r[2] / 1120.0
    $sy = [double]$r[3] / 720.0
    $px = $r[0] + [int][Math]::Round($X * $sx)
    $py = $r[1] + [int][Math]::Round($Y * $sy)
    $ok = [WbAutoNative]::Click($px, $py)
    $script:lastOverlayClick = Get-Date
    Start-Sleep -Milliseconds 260
    return $ok
}

function Save-OverlayShot {
    param([string]$Name)
    if ([WbAutoNative]::GetForeground() -ne $script:overlayHwnd) {
        [void][WbAutoNative]::FocusWindow($script:overlayHwnd, $true)
        Start-Sleep -Milliseconds 150
    }
    $bmp = [WbAutoNative]::CaptureWindow($script:overlayHwnd)
    if ($null -eq $bmp) { return $null }
    try {
        $path = Join-Path $script:shotsDir $Name
        $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
        $script:shots.Add($path)
        $script:screenshots += $Name
        Write-Log ("screenshot " + $Name)
        return $path
    } finally {
        $bmp.Dispose()
    }
}

function Get-GameLuma {
    param($Handle)
    $bmp = [WbAutoNative]::CaptureWindow($Handle)
    if ($null -eq $bmp) { return 0.0 }
    try {
        return [WbAutoNative]::MeanLuma($bmp, 0, 0, $bmp.Width, $bmp.Height, 20)
    } finally {
        $bmp.Dispose()
    }
}

function Get-AvatarScore {
    param($Handle)
    $bmp = [WbAutoNative]::CaptureWindow($Handle)
    if ($null -eq $bmp) { return 0.0 }
    try {
        $x = [int][Math]::Round($bmp.Width * 0.035)
        $y = [int][Math]::Round($bmp.Height * 0.095)
        $w = [int][Math]::Round($bmp.Width * 0.040)
        $h = [int][Math]::Round($bmp.Height * 0.060)
        $c = [WbAutoNative]::MeanRgb($bmp, $x, $y, $w, $h, 3)
        return ($c[0] + $c[1] + $c[2])
    } finally {
        $bmp.Dispose()
    }
}

function Click-GameRel {
    param($Handle, [double]$RelX, [double]$RelY)
    $r = [WbAutoNative]::GetWindowRectangle($Handle)
    if ($r[2] -le 0 -or $r[3] -le 0) { return $false }
    $px = $r[0] + [int][Math]::Round($r[2] * $RelX)
    $py = $r[1] + [int][Math]::Round($r[3] * $RelY)
    return [WbAutoNative]::Click($px, $py)
}

function Wait-GameReady {
    param([int]$TimeoutSec)
    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    $lastLog = Get-Date
    while ((Get-Date) -lt $deadline) {
        $gp = Get-GameProcessInfo
        if ($null -eq $gp) { return $null }
        $script:gameHwnd = $gp.Handle
        $st = Read-GameState
        if ($st.Ready -and ($st.Weapons[0].Present -or $st.Weapons[1].Present)) { return $st }
        if (((Get-Date) - $lastLog).TotalSeconds -ge 15) {
            Write-Log ("waiting for the loaded save (backend READY=" + $st.Ready + ")")
            $lastLog = Get-Date
        }
        Start-Sleep -Milliseconds 700
    }
    return (Read-GameState)
}

function Get-ActiveLanguage {
    $left = Get-OverlayMeanRel 958 55 6 3 1
    $right = Get-OverlayMeanRel 1054 55 6 3 1
    $la = Test-CreamColor $left
    $ra = Test-CreamColor $right
    if ($la -and -not $ra) { return "zh" }
    if ($ra -and -not $la) { return "en" }
    return "unknown"
}

function Get-TabUnderlineAmber {
    param([int]$Tab)
    $center = if ($Tab -eq 0) { 294.0 } else { 826.0 }
    $c = Get-OverlayMeanRel ($center - 20.0) 137 40 2 1
    return (Test-AmberColor $c)
}

function Get-CategoryUnderlineAmber {
    param([int]$Category)
    # Four equal categories across the 1064 px content area (1120 - 2*28):
    # centres are 161, 427, 693, 959.
    $center = 161.0 + 266.0 * $Category
    $c = Get-OverlayMeanRel ($center - 20.0) 241 40 2 1
    return (Test-AmberColor $c)
}

function Test-ConfirmActive {
    $c = Get-OverlayMeanRel 774 598 20 10 2
    return (Test-AmberColor $c)
}

function Get-PrevRed {
    $c = Get-OverlayMeanRel 40 600 20 10 2
    return [double]$c.R
}

function Go-OverlayFirstPage {
    for ($i = 0; $i -lt 20; $i++) {
        $red = Get-PrevRed
        if ($red -lt 53.0) { return $true }
        [void](Click-OverlayRel 91 615)
        Start-Sleep -Milliseconds 300
    }
    return ((Get-PrevRed) -lt 53.0)
}

function Move-OverlayToPage {
    param([int]$Page)
    [void](Go-OverlayFirstPage)
    for ($i = 0; $i -lt $Page; $i++) { [void](Click-OverlayRel 321 615) }
    Start-Sleep -Milliseconds 250
}

function Get-AlternateIndexOnPage {
    param([int]$Count, [int]$CurrentIndex)
    if ($Count -le 1) { return -1 }
    $page = [int][Math]::Floor($CurrentIndex / 6)
    $start = $page * 6
    $end = [Math]::Min($Count - 1, $start + 5)
    for ($i = $start; $i -le $end; $i++) {
        if ($i -ne $CurrentIndex) { return $i }
    }
    if ($page -gt 0) { return (($page - 1) * 6) }
    return 6
}

function Select-OverlayTile {
    param([int]$ItemIndex)
    $slot = $ItemIndex % 6
    $col = $slot % 3
    $row = [int][Math]::Floor($slot / 3)
    $x = 28 + $col * (344 + 16) + 172
    $y = 262 + $row * (104 + 14) + 52
    return (Click-OverlayRel $x $y)
}

function Hide-OverlayForTest {
    if ($script:overlayHwnd -ne [IntPtr]::Zero -and [WbAutoNative]::IsVisible($script:overlayHwnd)) {
        [void][WbAutoNative]::PostHotkey($script:overlayHwnd)
        for ($i = 0; $i -lt 20; $i++) {
            if (-not [WbAutoNative]::IsVisible($script:overlayHwnd)) { return $true }
            Start-Sleep -Milliseconds 100
        }
        if ([WbAutoNative]::IsVisible($script:overlayHwnd)) {
            [void][WbAutoNative]::TapKey(0x1B)
            Start-Sleep -Milliseconds 400
        }
        return (-not [WbAutoNative]::IsVisible($script:overlayHwnd))
    }
    return $true
}

$reportPath = ""
$reportJsonPath = ""
$reportMdPath = ""
$initialState = $null
$finalState = $null
$targetTab = 0
$notTested = New-Object System.Collections.Generic.List[string]
$notTested.Add("Physical Alt+F key opening: injected Alt+F is intentionally ignored by the keyboard hook; automation opens the window with WM_HOTKEY instead.")
    $notTested.Add("A real Confirm that consumes Parts or Chemicals: not clicked by this safe test. The script checks UE4SS.log to confirm no Confirm command was processed; the live community economy can still change Parts/Chemicals independently during the run.")

try {
    Write-Log "WeaponBench AutoTest started"
    if (-not (Test-Path -LiteralPath (Join-Path $script:modDir "WeaponBenchOverlay.exe"))) {
        throw ("WeaponBenchOverlay.exe not found in " + $script:modDir + ". Run this script from the installed mod folder.")
    }
    if (-not (Test-Path -LiteralPath (Join-Path $script:modDir "Scripts\main.lua"))) {
        throw ("Scripts\main.lua not found in " + $script:modDir + ". Run this script from the installed mod folder.")
    }
    if ($OutputDir -eq "") {
        $OutputDir = Join-Path $script:modDir ("test-output\" + (Get-Date -Format "yyyyMMdd_HHmmss"))
    }
    $script:outputDir = [IO.Path]::GetFullPath($OutputDir)
    $script:shotsDir = Join-Path $script:outputDir "screenshots"
    New-Item -ItemType Directory -Force -Path $script:shotsDir | Out-Null

    $gp = Get-GameProcessInfo
    if ($null -eq $gp) {
        if ($SkipLaunch) { throw "-SkipLaunch was given, but State of Decay 2 is not running." }
        if ($GameLauncher -eq "") {
            $p = $script:modDir
            for ($i = 0; $i -lt 6; $i++) { $p = Split-Path -Path $p -Parent }
            $GameLauncher = Join-Path $p "StateOfDecay2.exe"
        }
        if (-not (Test-Path -LiteralPath $GameLauncher)) {
            throw ("Game launcher not found: " + $GameLauncher + ". Pass -GameLauncher with the full path to StateOfDecay2.exe.")
        }
        Write-Log ("launching game: " + $GameLauncher)
        $script:launchTime = Get-Date
        $script:launchTimeUtc = $script:launchTime.ToUniversalTime()
        $launched = Start-Process -FilePath $GameLauncher -WorkingDirectory (Split-Path -Path $GameLauncher -Parent) -PassThru
        $script:launchedGame = $true
        $deadline = (Get-Date).AddSeconds(90)
        while ((Get-Date) -lt $deadline) {
            $gp = Get-GameProcessInfo
            if ($null -ne $gp -and $gp.Handle -ne [IntPtr]::Zero) { break }
            Start-Sleep -Milliseconds 500
        }
        if ($null -eq $gp) { throw "The game process did not start within 90 seconds." }
    } else {
        Write-Log ("using the already running game process, PID " + $gp.Process.Id)
    }
    if ($gp.Handle -eq [IntPtr]::Zero) {
        $deadline = (Get-Date).AddSeconds(60)
        while ((Get-Date) -lt $deadline -and $gp.Handle -eq [IntPtr]::Zero) {
            Start-Sleep -Milliseconds 500
            $gp = Get-GameProcessInfo
        }
    }
    if ($null -eq $gp -or $gp.Handle -eq [IntPtr]::Zero) { throw "The State of Decay 2 game window was not found." }
    $script:gameHwnd = $gp.Handle

    # Wait until the Lua backend has written a fresh state file, then keep it available.
    $stateDeadline = (Get-Date).AddSeconds(40)
    $lastOverlayWait = Get-Date
    $overlay = $null
    while ((Get-Date) -lt $stateDeadline) {
        $overlay = Get-OverlayProcessInfo
        if ($null -ne $overlay) { $script:overlayHwnd = $overlay.Handle; break }
        if (((Get-Date) - $lastOverlayWait).TotalSeconds -ge 10) {
            Write-Log "waiting for the WeaponBench overlay helper process"
            $lastOverlayWait = Get-Date
        }
        Start-Sleep -Milliseconds 500
    }
    if ($null -eq $overlay) { throw "WeaponBenchOverlay.exe did not appear. Check that UE4SS loads WeaponBench and that mods.txt contains WeaponBench : 1." }
    Write-Log ("overlay helper PID " + $overlay.Process.Id + ", window handle " + $script:overlayHwnd)

    if ($script:launchedGame -and $null -ne $script:launchTimeUtc) {
        $freshAfter = $script:launchTimeUtc.AddSeconds(-2)
        $freshDeadline = (Get-Date).AddSeconds(40)
        $fresh = $false
        while ((Get-Date) -lt $freshDeadline) {
            if (Test-Path -LiteralPath $script:statePath) {
                $mf = Get-Item -LiteralPath $script:statePath
                if ($mf.LastWriteTimeUtc -ge $freshAfter) { $fresh = $true; break }
            }
            Start-Sleep -Milliseconds 300
        }
        if (-not $fresh) { throw "The new game process did not write a fresh ui_state.txt; the mod backend may not be running." }
    }

    $st = Read-GameState
    if (-not $st.Valid) {
        $deadline = (Get-Date).AddSeconds(20)
        while ((Get-Date) -lt $deadline) {
            Start-Sleep -Milliseconds 400
            $st = Read-GameState
            if ($st.Valid) { break }
        }
    }
    if (-not $st.Valid) { throw ("The mod state file is missing or invalid: " + $script:statePath) }

    $st = Read-GameState
    if (-not ($st.Ready -and ($st.Weapons[0].Present -or $st.Weapons[1].Present))) {
        Write-Log "game is not in a loaded save; navigating the main menu"
        [void][WbAutoNative]::FocusWindow($script:gameHwnd, $true)
        $deadline = (Get-Date).AddSeconds($StartupTimeoutSec)
        $lastClick = [datetime]::MinValue
        $menuSeen = $false
        $startupBase = Get-Date
        while ((Get-Date) -lt $deadline) {
            $gp = Get-GameProcessInfo
            if ($null -eq $gp) { throw "State of Decay 2 exited before entering the save." }
            $script:gameHwnd = $gp.Handle
            [void][WbAutoNative]::FocusWindow($script:gameHwnd, $true)
            $st = Read-GameState
            if ($st.Ready -and ($st.Weapons[0].Present -or $st.Weapons[1].Present)) { $menuSeen = $false; break }
            $luma = Get-GameLuma $script:gameHwnd
            if ($luma -gt 65.0) { $menuSeen = $true; break }
            $elapsed = ((Get-Date) - $startupBase).TotalSeconds
            if ($elapsed -gt 22 -and ((Get-Date) - $lastClick).TotalSeconds -gt 3.0) {
                Write-Log ("advancing the title screen (screen luma " + [Math]::Round($luma, 1) + ")")
                [void](Click-GameRel $script:gameHwnd 0.5 0.5)
                $lastClick = Get-Date
            }
            Start-Sleep -Milliseconds 900
        }
        $st = Read-GameState
        if (-not ($st.Ready -and ($st.Weapons[0].Present -or $st.Weapons[1].Present))) {
            if (-not $menuSeen) {
                throw "The main menu or the save did not become ready within the startup timeout."
            }
            # Wait until the cached profile avatar has finished loading, then choose Campaign.
            $profileDeadline = (Get-Date).AddSeconds(70)
            $profileScore = 0.0
            while ((Get-Date) -lt $profileDeadline) {
                [void][WbAutoNative]::FocusWindow($script:gameHwnd, $true)
                $profileScore = Get-AvatarScore $script:gameHwnd
                if ($profileScore -gt 145.0) { break }
                Start-Sleep -Milliseconds 800
            }
            Write-Log ("profile area score " + [Math]::Round($profileScore, 1) + "; selecting Campaign")
            if (-not (Click-GameRel $script:gameHwnd 0.10 0.722)) { throw "Could not click the Campaign entry on the main menu." }
            $st = Wait-GameReady $LoadTimeoutSec
            if ($null -eq $st -or -not ($st.Ready -and ($st.Weapons[0].Present -or $st.Weapons[1].Present))) {
                throw "The game did not report a loaded save after selecting Campaign. Load a save manually and rerun with -SkipLaunch."
            }
        }
    }
    $st = Read-GameState
    if (-not ($st.Ready -and ($st.Weapons[0].Present -or $st.Weapons[1].Present))) {
        throw "No ranged weapon was detected in either slot. Equip a ranged weapon and rerun."
    }
    Add-Check "Save loaded and backend ready" $true ("READY=" + $st.Ready + ", Notice=" + $st.NoticeCode + ", Parts=" + $st.Parts)

    # The backend replays its persisted skin store shortly after READY (the
    # target texture normally becomes available within about two seconds).
    # Wait long enough for the texture/fallback path to settle before capturing
    # the initial fingerprint.
    $customStoreFiles = @()
    foreach ($storeName in @("ui_skins.txt", "ui_skin_items.txt")) {
        if (Test-Path -LiteralPath (Join-Path $script:modDir $storeName)) { $customStoreFiles += $storeName }
    }
    foreach ($scopedStore in @(Get-ChildItem -LiteralPath $script:modDir -Filter "ui_skin_items_*.txt" -File -ErrorAction SilentlyContinue)) {
        $customStoreFiles += $scopedStore.Name
    }
    if ($customStoreFiles.Count -gt 0) {
        Start-Sleep -Seconds 10
        $st = Read-GameState
        if (-not ($st.Ready -and ($st.Weapons[0].Present -or $st.Weapons[1].Present))) {
            throw "The save stopped reporting ready while persisted customizations were replayed."
        }
        $replaySummary = "stores=" + ($customStoreFiles -join ", ") + "; Parts=" + $st.Parts + ", Chemicals=" + $st.Chemicals
        if ($st.Weapons[0].Present) { $replaySummary += "; weapon0 nativeFire=" + $st.Weapons[0].FireMode + " skin=" + $st.Weapons[0].Skin }
        if ($st.Weapons[1].Present) { $replaySummary += "; weapon1 nativeFire=" + $st.Weapons[1].FireMode + " skin=" + $st.Weapons[1].Skin }
        Add-Check "Persisted customizations replayed before testing" $true $replaySummary
    }

    # v2.2.7: the game loads user texture paks from Saved\Paks, not from the
    # game's Content\Paks directory.  A pak left next to the game files is
    # silently ignored, which is exactly why the custom skins did not show.
    $savedPaksDir = Join-Path $env:LOCALAPPDATA "StateOfDecay2\Saved\Paks"
    $skinPak = $null
    if (Test-Path -LiteralPath $savedPaksDir) {
        $skinPak = Get-ChildItem -LiteralPath $savedPaksDir -Filter "*WeaponBenchSkins*.pak" -File -ErrorAction SilentlyContinue | Select-Object -First 1
    }
    $skinPakOk = ($null -ne $skinPak)
    if ($skinPakOk) {
        $skinPakDetail = $skinPak.Name + " (" + $skinPak.Length + " bytes) in " + $savedPaksDir
    } else {
        $skinPakDetail = "no *WeaponBenchSkins*.pak in " + $savedPaksDir + "; custom skins will show the game's original textures"
    }
    Add-Check "Companion skin pak is installed in Saved\Paks" $skinPakOk $skinPakDetail

    # v2.2.6: the overlay's one-shot focus nudge makes the game hide the Windows
    # pointer it sometimes leaves visible when a save finishes loading.
    if ($script:launchedGame) {
        $cursorHiddenAfterLoad = $false
        for ($i = 0; $i -lt 30; $i++) {
            if (-not [WbAutoNative]::IsCursorShown()) { $cursorHiddenAfterLoad = $true; break }
            Start-Sleep -Milliseconds 100
        }
        Add-Check "Windows pointer is hidden after entering the save" $cursorHiddenAfterLoad ("GetCursorInfo showing=" + [WbAutoNative]::IsCursorShown())
    } else {
        Add-Check "Windows pointer is hidden after entering the save" $true "skipped: game was already running (-SkipLaunch); run without -SkipLaunch to test the fresh-load pointer fix"
    }

    $initialState = $st
    $initialFingerprint = Get-StateFingerprint $st
    if ($st.Weapons[0].Present) { $targetTab = 0 } else { $targetTab = 1 }
    $targetWeapon = $st.Weapons[$targetTab]
    Write-Log ("target tab " + $targetTab + ", weapon " + $targetWeapon.ClassName + ", Scope=" + $targetWeapon.Scope + ", Mag=" + $targetWeapon.Mag)
    Add-Check "Weapon data available" ($targetWeapon.Scope -ne "-" -and $targetWeapon.Mag -ne "-") ("slot=" + $targetTab + ", scope=" + $targetWeapon.Scope + ", magazine=" + $targetWeapon.Mag)
    Add-Check "Attachment catalog loaded" ($st.Scopes.Count -ge 7 -and $st.Mags.Count -ge 7) ("scopes=" + $st.Scopes.Count + ", magazines=" + $st.Mags.Count + ", muzzle stacks=" + $st.Muzzles.Count)

    # Record the backend log position so the end of the UI-only test can assert
    # that no real CONFIRM was processed. Parts/Chemicals themselves may move
    # because the live community simulation continues during the test.
    $script:ue4ssLogPath = [IO.Path]::GetFullPath((Join-Path $script:modDir '..\..\UE4SS.log'))
    $script:ue4ssLogStartLines = -1
    if (Test-Path -LiteralPath $script:ue4ssLogPath) {
        $script:ue4ssLogStartLines = @(Get-Content -LiteralPath $script:ue4ssLogPath -Encoding UTF8).Count
    }

    # Start from a hidden overlay so this run always tests the opening path too.
    $overlay = Get-OverlayProcessInfo
    if ($null -eq $overlay) { throw "The overlay helper disappeared before testing." }
    $script:overlayHwnd = $overlay.Handle
    [void][WbAutoNative]::FocusWindow($script:gameHwnd, $true)
    Start-Sleep -Milliseconds 350
    $gameFocused = [WbAutoNative]::GetForegroundProcessId()
    $gamePidBeforeOpen = 0
    $gpBeforeOpen = Get-GameProcessInfo
    if ($null -ne $gpBeforeOpen) { $gamePidBeforeOpen = [uint32]$gpBeforeOpen.Process.Id }
    Add-Check "Game foreground before opening the workbench" ($gameFocused -eq $gamePidBeforeOpen) ("foreground PID " + $gameFocused + ", game PID " + $gamePidBeforeOpen)
    if ($gameFocused -ne $gamePidBeforeOpen) { throw "The game did not take foreground; the hotkey test needs the same starting focus as a real Alt+F press." }
    $wasVisible = [WbAutoNative]::IsVisible($script:overlayHwnd)
    if ($wasVisible) {
        [void](Hide-OverlayForTest)
        Start-Sleep -Milliseconds 400
    }
    $wasVisible = [WbAutoNative]::IsVisible($script:overlayHwnd)
    Add-Check "Overlay starts hidden" (-not $wasVisible) ("hidden before WM_HOTKEY test")
    if ($wasVisible) { throw "The overlay could not be hidden for the open test." }

    $posted = [WbAutoNative]::PostHotkey($script:overlayHwnd)
    for ($i = 0; $i -lt 50; $i++) {
        if ([WbAutoNative]::IsVisible($script:overlayHwnd)) { break }
        Start-Sleep -Milliseconds 100
    }
    Add-Check "Overlay opens from the game process" ($posted -and [WbAutoNative]::IsVisible($script:overlayHwnd)) "WM_HOTKEY (Alt+F) to the hidden overlay window"
    if (-not [WbAutoNative]::IsVisible($script:overlayHwnd)) { throw "The overlay window did not become visible." }
    Start-Sleep -Milliseconds 500
    $overlayRect = Get-OverlayRect
    Add-Check "Overlay window geometry" ($overlayRect[2] -eq 1120 -and $overlayRect[3] -eq 720) ("x=" + $overlayRect[0] + ", y=" + $overlayRect[1] + ", " + $overlayRect[2] + "x" + $overlayRect[3])
    Add-Check "Overlay takes foreground" ([WbAutoNative]::GetForegroundProcessId() -eq [uint32]$overlay.Process.Id) ("foreground PID " + [WbAutoNative]::GetForegroundProcessId())
    $clip = [WbAutoNative]::GetClipRectangle()
    $clipOk = ([Math]::Abs($clip[0] - $overlayRect[0]) -le 2 -and [Math]::Abs($clip[1] - $overlayRect[1]) -le 2 -and [Math]::Abs($clip[2] - $overlayRect[2]) -le 2 -and [Math]::Abs($clip[3] - $overlayRect[3]) -le 2)
    Add-Check "Mouse is clipped to the workbench" $clipOk ("clip=" + ($clip -join ","))
    $cursor = [WbAutoNative]::GetCursorPosition()
    $cursorIn = ($cursor[0] -ge $overlayRect[0] -and $cursor[0] -le $overlayRect[0] + $overlayRect[2] -and $cursor[1] -ge $overlayRect[1] -and $cursor[1] -le $overlayRect[1] + $overlayRect[3])
    Add-Check "Mouse cursor visible inside the overlay" $cursorIn ("cursor=" + ($cursor -join ","))

    $langInitial = Get-ActiveLanguage
    Add-Check "Language control is readable" ($langInitial -eq "zh" -or $langInitial -eq "en") ("initial language=" + $langInitial + "; 中文 | EN segmented control")
    if ($langInitial -eq "zh") {
        Add-Check "Initial language is Chinese" $true "default Chinese UI before any click"
        [void](Save-OverlayShot "01_overlay_chinese.png")
    } else {
        [void](Save-OverlayShot "00_overlay_initial_english.png")
        [void](Click-OverlayRel 1023 42)
        Start-Sleep -Milliseconds 250
        $langNorm = Get-ActiveLanguage
        Add-Check "One click switches the reused UI from English to Chinese" ($langNorm -eq "zh") ("after one click language=" + $langNorm)
        [void](Save-OverlayShot "01_overlay_chinese_after_one_click.png")
    }

    # Single-click language toggle: exactly one mouse down/up pair per state, checked both directions.
    [void](Click-OverlayRel 1023 42)
    Start-Sleep -Milliseconds 250
    $langAfterOne = Get-ActiveLanguage
    Add-Check "One click switches Chinese to English" ($langAfterOne -eq "en") ("after one click language=" + $langAfterOne)
    [void](Save-OverlayShot "02_overlay_english_one_click.png")
    [void](Click-OverlayRel 1023 42)
    Start-Sleep -Milliseconds 250
    $langBack = Get-ActiveLanguage
    Add-Check "One click switches English back to Chinese" ($langBack -eq "zh") ("after one click language=" + $langBack)
    [void](Save-OverlayShot "03_overlay_chinese_one_click.png")

    # Main weapon tabs.
    $otherTab = 1 - $targetTab
    [void](Click-OverlayRel (294.0 + 532.0 * $targetTab) 111)
    Start-Sleep -Milliseconds 250
    Add-Check "Weapon tab active state" ((Get-TabUnderlineAmber $targetTab) -and -not (Get-TabUnderlineAmber $otherTab)) ("slot " + $targetTab + " active")
    [void](Click-OverlayRel (294.0 + 532.0 * $otherTab) 111)
    Start-Sleep -Milliseconds 250
    Add-Check "Weapon tab switch" ((Get-TabUnderlineAmber $otherTab) -and -not (Get-TabUnderlineAmber $targetTab)) ("slot " + $otherTab + " active after click")
    [void](Click-OverlayRel (294.0 + 532.0 * $targetTab) 111)
    Start-Sleep -Milliseconds 250

    # Category tabs.
    [void](Click-OverlayRel 161 222)
    Start-Sleep -Milliseconds 250
    Add-Check "Muzzle category" ((Get-CategoryUnderlineAmber 0) -and -not (Get-CategoryUnderlineAmber 1)) "muzzle selected"
    [void](Click-OverlayRel 427 222)
    Start-Sleep -Milliseconds 250
    Add-Check "Sights category" ((Get-CategoryUnderlineAmber 1) -and -not (Get-CategoryUnderlineAmber 0)) "sights selected"
    [void](Save-OverlayShot "04_sights_category.png")
    [void](Click-OverlayRel 693 222)
    Start-Sleep -Milliseconds 250
    Add-Check "Magazines category" ((Get-CategoryUnderlineAmber 2) -and -not (Get-CategoryUnderlineAmber 1)) "magazines selected"
    [void](Click-OverlayRel 427 222)
    Start-Sleep -Milliseconds 250

    # Clear any pending choice, then test pagination.
    [void](Click-OverlayRel 675 615)
    Start-Sleep -Milliseconds 250
    Add-Check "Confirm is disabled without changes" (-not (Test-ConfirmActive)) "Confirm button is dark until an attachment is pending"

    $haveMoreSights = ($st.Scopes.Count -gt 6)
    if ($haveMoreSights) {
        $atFirst = Go-OverlayFirstPage
        $prevBefore = Get-PrevRed
        Add-Check "Pager reaches the first page" $atFirst ("Prev fill R=" + [Math]::Round($prevBefore, 1) + " (disabled); paged back with distinct clicks")
        [void](Click-OverlayRel 321 615)
        Start-Sleep -Milliseconds 350
        $prevAfter = Get-PrevRed
        Add-Check "Next page advances pagination" (($prevAfter - $prevBefore) -gt 6.0) ("Prev fill R: " + [Math]::Round($prevBefore, 1) + " -> " + [Math]::Round($prevAfter, 1))
        [void](Save-OverlayShot "05_next_page.png")
        [void](Click-OverlayRel 91 615)
        Start-Sleep -Milliseconds 350
        $prevBack = Get-PrevRed
        Add-Check "Previous page returns" ($prevBack -lt ($prevAfter - 6.0)) ("Prev fill R: " + [Math]::Round($prevAfter, 1) + " -> " + [Math]::Round($prevBack, 1))
    } else {
        Add-Check "Next page advances pagination" $true "skipped: fewer than 7 sight options"
    }

    # Pending sight, then pending magazine, then Reset. No Confirm click is issued.
    $scopeIndex = [Array]::IndexOf([string[]]$st.Scopes, [string]$targetWeapon.Scope)
    $altScope = Get-AlternateIndexOnPage $st.Scopes.Count $scopeIndex
    $scopePage = [int][Math]::Floor($altScope / 6)
    Move-OverlayToPage $scopePage
    [void](Select-OverlayTile $altScope)
    Start-Sleep -Milliseconds 400
    $confirmScope = Test-ConfirmActive
    Add-Check "Sight can be selected as pending" ($scopeIndex -ge 0 -and $altScope -ge 0 -and $confirmScope) ("current index " + $scopeIndex + ", pending index " + $altScope + ", Confirm active=" + $confirmScope)
    if (-not $confirmScope) { throw "The pending sight selection did not enable Confirm." }
    [void](Save-OverlayShot "06_pending_sight.png")
    $stAfterSight = Read-GameState
    Add-Check "Selecting a sight does not send a game change" ((Get-StateFingerprint $stAfterSight) -eq $initialFingerprint) "state fingerprint unchanged after selecting a pending sight"

    $magIndex = [Array]::IndexOf([string[]]$st.Mags, [string]$targetWeapon.Mag)
    $altMag = Get-AlternateIndexOnPage $st.Mags.Count $magIndex
    $magPage = [int][Math]::Floor($altMag / 6)
    [void](Click-OverlayRel 693 222)
    Start-Sleep -Milliseconds 250
    Move-OverlayToPage $magPage
    [void](Select-OverlayTile $altMag)
    Start-Sleep -Milliseconds 400
    $confirmMag = Test-ConfirmActive
    Add-Check "Magazine can be selected as pending" ($magIndex -ge 0 -and $altMag -ge 0 -and $confirmMag) ("current index " + $magIndex + ", pending index " + $altMag + ", Confirm active=" + $confirmMag)
    if (-not $confirmMag) { throw "The pending magazine selection did not enable Confirm." }
    [void](Save-OverlayShot "07_pending_sight_and_magazine.png")
    $stAfterMag = Read-GameState
    Add-Check "Selecting a magazine does not send a game change" ((Get-StateFingerprint $stAfterMag) -eq $initialFingerprint) "state fingerprint unchanged after selecting a pending magazine"

    [void](Click-OverlayRel 675 615)
    Start-Sleep -Milliseconds 350
    $confirmAfterReset = Test-ConfirmActive
    Add-Check "Reset clears both pending choices" (-not $confirmAfterReset) ("Confirm active after Reset=" + $confirmAfterReset)
    $stAfterReset = Read-GameState
    Add-Check "Reset does not change the game state" ((Get-StateFingerprint $stAfterReset) -eq $initialFingerprint) "weapons, attachments, muzzle stock and Notice unchanged"
    [void](Save-OverlayShot "08_after_reset.png")
    $finalState = $stAfterReset
    Add-Check "Weapon and attachments unchanged" ($initialFingerprint -eq (Get-StateFingerprint $finalState)) "weapons, scopes, magazines, muzzles and Notice are identical before/after"

    # v2.2.6: restore-to-blueprint-default buttons for sight and magazine.
    # Clicking one only creates a pending choice; Reset clears it without any
    # game change and without clicking Confirm.
    if (-not [string]::IsNullOrEmpty($targetWeapon.DefaultScope) -and $targetWeapon.Scope -ne $targetWeapon.DefaultScope) {
        [void](Click-OverlayRel 427 222)
        Start-Sleep -Milliseconds 250
        [void](Click-OverlayRel 493 615)
        Start-Sleep -Milliseconds 350
        $confirmRestoreScope = Test-ConfirmActive
        Add-Check "System stock sight can be queued as pending" $confirmRestoreScope ("current=" + $targetWeapon.Scope + " stock=" + $targetWeapon.DefaultScope + ", Confirm active=" + $confirmRestoreScope)
        if (-not $confirmRestoreScope) { throw "The restore-stock-sight action did not enable Confirm." }
        [void](Save-OverlayShot "09_pending_stock_sight.png")
        Add-Check "Selecting stock sight does not send a game change" ((Get-StateFingerprint (Read-GameState)) -eq $initialFingerprint) "state fingerprint unchanged while the stock sight is pending"
        [void](Click-OverlayRel 675 615)
        Start-Sleep -Milliseconds 350
        Add-Check "Reset clears the stock sight choice" (-not (Test-ConfirmActive)) "Confirm inactive after Reset"
    } else {
        Add-Check "System stock sight can be queued as pending" $true "skipped: weapon already uses its stock sight or no stock sight default was published"
    }

    if (-not [string]::IsNullOrEmpty($targetWeapon.DefaultMag) -and $targetWeapon.Mag -ne $targetWeapon.DefaultMag) {
        [void](Click-OverlayRel 693 222)
        Start-Sleep -Milliseconds 250
        [void](Click-OverlayRel 493 615)
        Start-Sleep -Milliseconds 350
        $confirmRestoreMag = Test-ConfirmActive
        Add-Check "System stock magazine can be queued as pending" $confirmRestoreMag ("current=" + $targetWeapon.Mag + " stock=" + $targetWeapon.DefaultMag + ", Confirm active=" + $confirmRestoreMag)
        if (-not $confirmRestoreMag) { throw "The restore-stock-magazine action did not enable Confirm." }
        [void](Save-OverlayShot "10_pending_stock_magazine.png")
        Add-Check "Selecting stock magazine does not send a game change" ((Get-StateFingerprint (Read-GameState)) -eq $initialFingerprint) "state fingerprint unchanged while the stock magazine is pending"
        [void](Click-OverlayRel 675 615)
        Start-Sleep -Milliseconds 350
        Add-Check "Reset clears the stock magazine choice" (-not (Test-ConfirmActive)) "Confirm inactive after Reset"
    } else {
        Add-Check "System stock magazine can be queued as pending" $true "skipped: weapon already uses its stock magazine or no stock magazine default was published"
    }

    # Skin category: selecting a camo must stay pending only and spend no Chemicals.
    [void](Click-OverlayRel 959 222)
    Start-Sleep -Milliseconds 300
    Add-Check "Skins category" ((Get-CategoryUnderlineAmber 3) -and -not (Get-CategoryUnderlineAmber 2)) "skins selected"
    [void](Select-OverlayTile 0)
    Start-Sleep -Milliseconds 400
    $confirmSkin = Test-ConfirmActive
    Add-Check "Skin can be selected as pending" $confirmSkin "first skin tile selected; Confirm active=" + $confirmSkin
    if (-not $confirmSkin) { throw "The pending skin selection did not enable Confirm." }
    Add-Check "Selecting a skin does not send a game change" ((Get-StateFingerprint (Read-GameState)) -eq $initialFingerprint) "state fingerprint unchanged after selecting a pending skin"
    [void](Click-OverlayRel 675 615)
    Start-Sleep -Milliseconds 350
    Add-Check "Reset clears the pending skin" (-not (Test-ConfirmActive)) "Confirm inactive after Reset"
    $finalState = Read-GameState
    Add-Check "Weapon, attachments and skin unchanged" ((Get-StateFingerprint $finalState) -eq $initialFingerprint) "state fingerprint unchanged after skin UI tests"

    # Escape must close the overlay and give the game back its foreground and cursor.
    $escSent = [WbAutoNative]::TapKey(0x1B)
    $escClosed = $false
    for ($i = 0; $i -lt 30; $i++) {
        if (-not [WbAutoNative]::IsVisible($script:overlayHwnd)) { $escClosed = $true; break }
        Start-Sleep -Milliseconds 100
    }
    Add-Check "Esc closes the overlay" ($escSent -and $escClosed) ("visible after Esc=" + [WbAutoNative]::IsVisible($script:overlayHwnd))
    Start-Sleep -Milliseconds 350
    $fgPid = [WbAutoNative]::GetForegroundProcessId()
    $gamePidNow = 0
    $gpNow = Get-GameProcessInfo
    if ($null -ne $gpNow) { $gamePidNow = [uint32]$gpNow.Process.Id }
    Add-Check "Game foreground restored after close" ($fgPid -eq $gamePidNow) ("foreground PID " + $fgPid + ", game PID " + $gamePidNow)
    $clipAfter = [WbAutoNative]::GetClipRectangle()
    $cursorAfter = [WbAutoNative]::GetCursorPosition()
    $stillClipped = ($clipAfter[0] -ge $overlayRect[0] -and $clipAfter[0] -le $overlayRect[0] + 2 -and $clipAfter[1] -ge $overlayRect[1] -and $clipAfter[1] -le $overlayRect[1] + 2 -and $clipAfter[2] -eq $overlayRect[2] -and $clipAfter[3] -eq $overlayRect[3])
    Add-Check "Mouse clip released after close" (-not $stillClipped) ("clip after close=" + ($clipAfter -join ","))
    Add-Check "Live save safety (weapons, attachments, skin, Notice)" ((Get-StateFingerprint $finalState) -eq $initialFingerprint) ("weapons, attachments, skin and Notice unchanged; Parts " + $initialState.Parts + "->" + $finalState.Parts + ", Chemicals " + $initialState.Chemicals + "->" + $finalState.Chemicals)

    # The live community simulation can add/remove stock while the script runs.
    # That is not a mod charge.  A charge can only happen after handleConfirm,
    # which logs "confirm begin"/"confirmed" in UE4SS.log.  Assert the log
    # segment written during this run contains no such command.
    $logChecked = ($script:ue4ssLogStartLines -ge 0 -and (Test-Path -LiteralPath $script:ue4ssLogPath))
    $confirmLines = @()
    if ($logChecked) {
        $allLogLines = @(Get-Content -LiteralPath $script:ue4ssLogPath -Encoding UTF8)
        if ($allLogLines.Count -ge $script:ue4ssLogStartLines) {
            $newLogLines = @($allLogLines | Select-Object -Skip $script:ue4ssLogStartLines)
            $confirmLines = @($newLogLines | Where-Object { $_ -match '\[WeaponBench\] (confirm begin|confirmed)' })
        } else {
            $logChecked = $false
        }
    }
    Add-Check "No Confirm command was processed during the UI-only test" ($logChecked -and $confirmLines.Count -eq 0) ("UE4SS.log checked from line " + ($script:ue4ssLogStartLines + 1) + "; confirm lines=" + $confirmLines.Count + "; Parts " + $initialState.Parts + "->" + $finalState.Parts + " (live community economy), Chemicals " + $initialState.Chemicals + "->" + $finalState.Chemicals)
}
catch {
    $msg = $_.Exception.Message
    Write-Log ("ERROR  " + $msg)
    if (-not $script:failed) {
        $script:checks.Add([pscustomobject]@{ Name = "Automatic test completed"; Passed = $false; Detail = $msg })
    }
    $script:failed = $true
    try {
        if ($script:overlayHwnd -ne [IntPtr]::Zero -and [WbAutoNative]::IsVisible($script:overlayHwnd)) {
            [void](Save-OverlayShot "failure_screen.png")
        }
    } catch { }
}
finally {
    try {
        if ($script:overlayHwnd -ne [IntPtr]::Zero -and [WbAutoNative]::IsVisible($script:overlayHwnd)) {
            [void](Hide-OverlayForTest)
        }
    } catch { }
    try {
        if ($script:gameHwnd -ne [IntPtr]::Zero) {
            [WbAutoNative]::ClearTopMost($script:gameHwnd)
            [void][WbAutoNative]::FocusWindow($script:gameHwnd, $false)
        }
    } catch { }
    try {
        $finishedAt = Get-Date
        $resultText = if ($script:failed) { "FAIL" } else { "PASS" }
        $script:exitCode = if ($script:failed) { 1 } else { 0 }
        $gpFinal = Get-GameProcessInfo
        $gamePid = 0
        if ($null -ne $gpFinal) { $gamePid = $gpFinal.Process.Id }
        $screen = [System.Windows.Forms.Screen]::PrimaryScreen
        $report = [pscustomobject]@{
            Tool = "WeaponBench AutoTest"
            ToolVersion = "2.2.9"
            Game = "State of Decay 2 38.2"
            Result = $resultText
            StartedAt = $script:startedAt.ToString("o")
            FinishedAt = $finishedAt.ToString("o")
            DurationSeconds = [Math]::Round(($finishedAt - $script:startedAt).TotalSeconds, 1)
            LaunchedByScript = $script:launchedGame
            GameProcessId = $gamePid
            ModDir = $script:modDir
            StateFile = $script:statePath
            OutputDir = $script:outputDir
            Screen = ($screen.Bounds.Width.ToString() + "x" + $screen.Bounds.Height.ToString())
            Checks = $script:checks
            Screenshots = $script:screenshots
            NotTested = $notTested
            Log = $script:log
        }
        $reportJsonPath = Join-Path $script:outputDir "report.json"
        [IO.File]::WriteAllText($reportJsonPath, ($report | ConvertTo-Json -Depth 8), (New-Object System.Text.UTF8Encoding($false)))

        $md = New-Object System.Text.StringBuilder
        [void]$md.AppendLine("# WeaponBench v2.2.9 自动测试报告")
        [void]$md.AppendLine("")
        [void]$md.AppendLine("- 结果：**" + $resultText + "**")
        [void]$md.AppendLine("- 开始：" + $script:startedAt.ToString("yyyy-MM-dd HH:mm:ss"))
        [void]$md.AppendLine("- 结束：" + $finishedAt.ToString("yyyy-MM-dd HH:mm:ss"))
        [void]$md.AppendLine("- 耗时：" + [Math]::Round(($finishedAt - $script:startedAt).TotalSeconds, 1) + " 秒")
        [void]$md.AppendLine("- 游戏进程 PID：" + $gamePid)
        [void]$md.AppendLine("- 由脚本启动游戏：" + $script:launchedGame)
        [void]$md.AppendLine("- 显示分辨率：" + $screen.Bounds.Width + " × " + $screen.Bounds.Height)
        [void]$md.AppendLine("- 模组目录：" + $script:modDir)
        [void]$md.AppendLine("")
        [void]$md.AppendLine("## 检查项目")
        [void]$md.AppendLine("")
        [void]$md.AppendLine("| 结果 | 检查 | 详情 |")
        [void]$md.AppendLine("|---|---|---|")
        foreach ($c in $script:checks) {
            $stateText = if ($c.Passed) { "通过" } else { "失败" }
            $detailText = ([string]$c.Detail).Replace("|", "\|").Replace("`r", "").Replace("`n", " ")
            [void]$md.AppendLine("| " + $stateText + " | " + ([string]$c.Name).Replace("|", "\|") + " | " + $detailText + " |")
        }
        [void]$md.AppendLine("")
        if ($script:screenshots.Count -gt 0) {
            [void]$md.AppendLine("## 界面截图")
            [void]$md.AppendLine("")
            foreach ($s in $script:screenshots) {
                [void]$md.AppendLine("### " + $s)
                [void]$md.AppendLine("")
                [void]$md.AppendLine("![ " + $s + " ](screenshots/" + $s + ")")
                [void]$md.AppendLine("")
            }
        }
        [void]$md.AppendLine("## 测试边界")
        [void]$md.AppendLine("")
        foreach ($n in $notTested) { [void]$md.AppendLine("- " + $n) }
        [void]$md.AppendLine("")
        [void]$md.AppendLine("## 说明")
        [void]$md.AppendLine("")
        [void]$md.AppendLine("- 自动测试通过窗口消息 **WM_HOTKEY** 打开工作台。工作台的真实 Alt+F 底层键盘钩子会故意忽略注入按键，真实按键行为沿用 v1.4.0 已由用户实机确认的逻辑。")
        [void]$md.AppendLine("- 自动测试只切换语言、页签、分类、分页，并选择「待应用」配件后点击「还原」。没有点击会扣零件的「确认修改」，也没有修改武器、配件、补给柜库存或存档。")
        [void]$md.AppendLine("- 测试结束后游戏保持运行并停留在当前存档，工作台已关闭，鼠标裁切已释放，游戏前台已恢复。")
        [void]$md.AppendLine("")
        [void]$md.AppendLine("## 运行日志")
        [void]$md.AppendLine("")
        [void]$md.AppendLine('```')
        foreach ($l in $script:log) { [void]$md.AppendLine($l) }
        [void]$md.AppendLine('```')
        $reportMdPath = Join-Path $script:outputDir "report.md"
        [IO.File]::WriteAllText($reportMdPath, $md.ToString(), (New-Object System.Text.UTF8Encoding($false)))
    } catch {
        Write-Host ("Failed to write test report: " + $_.Exception.Message)
        $script:failed = $true
        $script:exitCode = 1
    }
}

Write-Host ""
if ($script:failed) {
    Write-Host "AutoTest: FAIL"
} else {
    Write-Host "AutoTest: PASS"
}
if ($reportMdPath -ne "") { Write-Host ("Report: " + $reportMdPath) }
if ($reportJsonPath -ne "") { Write-Host ("JSON:   " + $reportJsonPath) }
if (-not $NoPause) {
    try { Read-Host "按 Enter 键关闭" | Out-Null } catch { }
}
exit $script:exitCode
