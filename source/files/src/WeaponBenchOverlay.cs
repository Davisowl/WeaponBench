using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace WeaponBench
{
    internal static class Loc
    {
        public static bool En = false;
        public static string T(string zh, string en) { return En ? en : zh; }
    }

    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(16, 19, 27);
        public static readonly Color Panel = Color.FromArgb(27, 33, 47);
        public static readonly Color Surface = Color.FromArgb(35, 43, 60);
        public static readonly Color SurfaceHover = Color.FromArgb(45, 55, 76);
        public static readonly Color Border = Color.FromArgb(54, 66, 91);
        public static readonly Color Text = Color.FromArgb(242, 246, 252);
        public static readonly Color Muted = Color.FromArgb(155, 168, 192);
        public static readonly Color Faint = Color.FromArgb(112, 126, 151);
        public static readonly Color Amber = Color.FromArgb(244, 188, 86);
        public static readonly Color AmberDark = Color.FromArgb(58, 43, 22);
        public static readonly Color Orange = Color.FromArgb(255, 160, 103);
        public static readonly Color Blue = Color.FromArgb(115, 187, 255);
        public static readonly Color Teal = Color.FromArgb(95, 222, 198);
        public static readonly Color Green = Color.FromArgb(85, 224, 164);
        public static readonly Color Red = Color.FromArgb(255, 120, 120);
        public const string FontFamily = "Microsoft YaHei UI";
        public static Font F(float size, FontStyle style)
        {
            try { return new Font(FontFamily, size, style, GraphicsUnit.Point); }
            catch { return new Font("Microsoft YaHei", size, style, GraphicsUnit.Point); }
        }
    }

    internal static class DrawUtil
    {
        public static GraphicsPath Round(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            int d = Math.Max(1, radius * 2);
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
        public static void FillRound(Graphics g, Rectangle r, int radius, Color c)
        {
            using (var path = Round(r, radius))
            using (var b = new SolidBrush(c)) g.FillPath(b, path);
        }
        public static void DrawRound(Graphics g, Rectangle r, int radius, Color c, float width)
        {
            using (var path = Round(r, radius))
            using (var pen = new Pen(c, width)) { pen.Alignment = PenAlignment.Inset; g.DrawPath(pen, path); }
        }
        public static void HighQuality(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        }
    }

    internal class FlatButton : Control
    {
        public Color NormalBack, HoverBack, PressBack, DisabledBack, BorderColor, HoverBorder, TextColor, DisabledText, ActiveBorder;
        public int Radius = 10;
        public bool Active = false;
        private bool hover, pressed;

        public FlatButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
            TabStop = false;
            BackColor = Color.Transparent;
            Font = Theme.F(10.5f, FontStyle.Bold);
            NormalBack = Theme.Surface; HoverBack = Theme.SurfaceHover; PressBack = Theme.Border;
            DisabledBack = Color.FromArgb(26, 31, 43); BorderColor = Theme.Border; HoverBorder = Theme.Amber;
            ActiveBorder = Theme.Amber; TextColor = Theme.Text; DisabledText = Theme.Faint;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left && Enabled) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool fire = pressed && Enabled && ClientRectangle.Contains(e.Location);
            pressed = false; Invalidate();
            base.OnMouseUp(e);
            if (fire) OnClick(EventArgs.Empty);
        }
        protected override void OnEnabledChanged(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; DrawUtil.HighQuality(g);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color back = !Enabled ? DisabledBack : (pressed ? PressBack : (hover ? HoverBack : NormalBack));
            DrawUtil.FillRound(g, r, Radius, back);
            Color bc = Active ? ActiveBorder : (!Enabled ? Color.FromArgb(38, 46, 62) : (hover ? HoverBorder : BorderColor));
            DrawUtil.DrawRound(g, r, Radius, bc, Active ? 1.6f : 1f);
            Color tc = Enabled ? TextColor : DisabledText;
            TextRenderer.DrawText(g, Text, Font, r, tc, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    internal class PartsBadge : Control
    {
        public int Parts = 0;
        public PartsBadge()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; DrawUtil.HighQuality(g);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            DrawUtil.FillRound(g, r, 14, Color.FromArgb(39, 35, 28));
            DrawUtil.DrawRound(g, r, 14, Color.FromArgb(108, 84, 47), 1f);
            using (var b = new SolidBrush(Theme.Amber)) { g.FillEllipse(b, 16, Height / 2 - 5, 10, 10); }
            using (var f1 = Theme.F(8.5f, FontStyle.Regular)) TextRenderer.DrawText(g, Loc.T("零件库存", "PARTS IN STOCK"), f1, new Rectangle(34, 8, 150, 16), Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            using (var f2 = Theme.F(15f, FontStyle.Bold)) TextRenderer.DrawText(g, Parts.ToString("N0"), f2, new Rectangle(34, 23, Width - 48, 29), Theme.Amber, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    internal class StockRow : Control
    {
        public string ClassName;
        public string DisplayName;
        public string SubName;
        public int Count;
        public bool Installed;
        public event EventHandler AddRequested;
        private bool hover;
        private Rectangle ButtonRect { get { return new Rectangle(Width - 100, (Height - 34) / 2, 86, 34); } }
        public bool CanAdd { get { return !Installed && Count > 0; } }

        public StockRow()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = Theme.F(10f, FontStyle.Bold);
            BackColor = Theme.Panel;
            Height = 62;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool h = CanAdd && ButtonRect.Contains(e.Location);
            if (h != hover) { hover = h; Cursor = h ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { if (hover) { hover = false; Cursor = Cursors.Default; Invalidate(); } base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left && CanAdd && ButtonRect.Contains(e.Location) && AddRequested != null) AddRequested(this, EventArgs.Empty);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; DrawUtil.HighQuality(g);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            DrawUtil.FillRound(g, r, 12, Color.FromArgb(34, 42, 59));
            DrawUtil.DrawRound(g, r, 12, Color.FromArgb(56, 68, 93), 1f);
            using (var b = new SolidBrush(Theme.Orange)) g.FillEllipse(b, 15, 18, 8, 8);
            using (var f = Theme.F(Loc.En ? 9.6f : 10.5f, FontStyle.Bold)) TextRenderer.DrawText(g, DisplayName, f, new Rectangle(32, 8, Width - 130, 22), Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            using (var f = Theme.F(8.3f, FontStyle.Regular)) TextRenderer.DrawText(g, Loc.T("库存 ×", "Stock ×") + Count, f, new Rectangle(32, 32, 92, 19), Installed ? Theme.Faint : Theme.Orange, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            var br = ButtonRect;
            if (Installed)
            {
                DrawUtil.FillRound(g, br, 9, Color.FromArgb(52, 42, 26));
                DrawUtil.DrawRound(g, br, 9, Color.FromArgb(123, 96, 55), 1f);
                using (var f = Theme.F(8.5f, FontStyle.Bold)) TextRenderer.DrawText(g, Loc.T("已安装", "Installed"), f, br, Theme.Amber, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            else if (Count <= 0)
            {
                DrawUtil.FillRound(g, br, 9, Color.FromArgb(29, 35, 49));
                using (var f = Theme.F(8.5f, FontStyle.Bold)) TextRenderer.DrawText(g, Loc.T("无库存", "Out of stock"), f, br, Theme.Faint, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            else
            {
                Color back = hover ? Color.FromArgb(255, 182, 106) : Theme.Orange;
                DrawUtil.FillRound(g, br, 9, back);
                using (var f = Theme.F(9.5f, FontStyle.Bold)) TextRenderer.DrawText(g, Loc.T("添加", "Add"), f, br, Color.FromArgb(38, 25, 15), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }

    internal class OptionItem
    {
        public string ClassName;
        public string Label;
        public OptionItem(string c, string l) { ClassName = c; Label = l; }
        public override string ToString() { return Label; }
    }

    internal class DarkCombo : ComboBox
    {
        public DarkCombo()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            DrawMode = DrawMode.OwnerDrawFixed;
            FlatStyle = FlatStyle.Flat;
            ItemHeight = 30;
            BackColor = Color.FromArgb(33, 41, 57);
            ForeColor = Theme.Text;
            Font = Theme.F(10f, FontStyle.Regular);
            IntegralHeight = false;
            MaxDropDownItems = 14;
            DropDownHeight = 330;
        }
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var g = e.Graphics;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color bg = selected ? Color.FromArgb(55, 68, 93) : Color.FromArgb(33, 41, 57);
            using (var b = new SolidBrush(bg)) g.FillRectangle(b, e.Bounds);
            string text = GetItemText(Items[e.Index]);
            Color tc = selected ? Theme.Amber : Theme.Text;
            TextRenderer.DrawText(g, text, Font, new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 14, e.Bounds.Height), tc, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    internal class WeaponState
    {
        public bool Present;
        public string ClassName = "";
        public int MagSize = 0;
        public int Ammo = 0;
        public string Zoom = "-";
        public bool Suppressed = false;
        public bool Brake = false;
        public string Scope = "-";
        public string Mag = "-";
        public string DefaultScope = "";
        public string DefaultMag = "";
        public List<string> Muzzles = new List<string>();
        public int FireMask = 0;
        public int FireBurst = 1;
        public string FireMode = "-";
        public string Skin = "default";
    }

    internal class MuzzleOpt
    {
        public string ClassName;
        public int Count;
    }

    internal class ParsedState
    {
        public bool Ready = false;
        public bool Valid = false;
        public bool Empty = true;
        public int Parts = 0;
        public int Chemicals = 0;
        public List<MuzzleOpt> Muzzles = new List<MuzzleOpt>();
        public List<string> Scopes = new List<string>();
        public List<string> Mags = new List<string>();
        public WeaponState[] Weapons = new WeaponState[] { new WeaponState(), new WeaponState() };
        public long NoticeId = 0;
        public string NoticeCode = "NONE";
        public string NoticeDetail = "-";

        public static ParsedState Parse(string text)
        {
            var st = new ParsedState();
            string[] lines = text.Replace("\r", "").Split(new char[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            bool end = false;
            foreach (string line in lines)
            {
                if (line == "END") { end = true; break; }
                string[] p = line.Split('\t');
                if (p.Length < 2) continue;
                try
                {
                    switch (p[0])
                    {
                        case "STATE": st.Valid = true; break;
                        case "READY": st.Ready = p[1] == "1"; break;
                        case "PARTS": st.Parts = int.Parse(p[1]); break;
                        case "CHEMICALS": st.Chemicals = int.Parse(p[1]); break;
                        case "MUZZLE":
                            if (p.Length >= 3) st.Muzzles.Add(new MuzzleOpt { ClassName = p[1], Count = int.Parse(p[2]) });
                            break;
                        case "SCOPE": st.Scopes.Add(p[1]); break;
                        case "MAG": st.Mags.Add(p[1]); break;
                        case "NOTICE":
                            if (p.Length >= 4) { st.NoticeId = long.Parse(p[1]); st.NoticeCode = p[2]; st.NoticeDetail = p[3]; }
                            break;
                        case "WEAPON":
                            if (p.Length >= 3)
                            {
                                int tab = int.Parse(p[1]);
                                if (tab >= 0 && tab <= 1)
                                {
                                    var w = st.Weapons[tab];
                                    if (p[2] == "NONE") { w.Present = false; w.ClassName = ""; }
                                    else if (p.Length >= 11)
                                    {
                                        w.Present = true; w.ClassName = p[2]; w.MagSize = int.Parse(p[3]); w.Ammo = int.Parse(p[4]); w.Zoom = p[5];
                                        w.Suppressed = p[6] == "1"; w.Brake = p[7] == "1"; w.Scope = p[8]; w.Mag = p[9];
                                        w.Muzzles.Clear();
                                        if (p[10] != "-") w.Muzzles.AddRange(p[10].Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                                        if (p.Length > 11) w.FireMask = int.Parse(p[11]);
                                        if (p.Length > 12) w.FireBurst = int.Parse(p[12]);
                                        if (p.Length > 13) w.FireMode = p[13];
                                        if (p.Length > 14) w.Skin = p[14];
                                        if (p.Length > 15) w.DefaultScope = p[15];
                                        if (p.Length > 16) w.DefaultMag = p[16];
                                    }
                                }
                            }
                            break;
                    }
                }
                catch { }
            }
            st.Valid = end && st.Valid;
            st.Empty = false;
            return st;
        }
    }

    internal static class Names
    {
        private static readonly Dictionary<string, string> MuzzleMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            {"Pro_Suppressor","专业消音器"},{"Adv_Suppressor","高级消音器"},{"Handmade_Suppressor","自制消音器"},{"Improvised_Suppressor","简易消音器"},
            {"Compensating_Suppressor","补偿消音器"},{"Adv_Brake","高级制退器"},{"Pro_Brake","专业制退器"},{"Handmade_Brake","自制制退器"},
            {"Internal_Muzzle_Brake","内置枪口制退器"},{"Bar_Comp_Brake","补偿型制退器"},{"Network_Brake","网状制退器"},
            {"Mod_DLC2_Brake_Accelerator","Red Talon 加速制退器"},{"Mod_DLC2_Brake_Tumbler","Red Talon 翻滚制退器"},
            {"Adv_Choke","高级喉缩"},{"Pro_Choke","专业喉缩"},{"Handmade_Choke","自制喉缩"},{"Internal_Choke","内置喉缩"}
        };
        private static readonly Dictionary<string, string> ScopeMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            {"AssaultACOG_C","ACOG 突击瞄准镜"},{"AssaultRedDot_C","突击红点瞄具"},{"AssaultHoloSight_C","突击全息瞄具"},{"LightAssaultHoloSight_C","轻型突击全息瞄具"},
            {"AssaultMagnifierSightScope_C","突击倍率瞄镜"},{"MilitaryShortScope_C","军用短瞄准镜"},{"SniperScope_C","狙击瞄准镜"},{"HuntingRifleScope_C","猎枪瞄准镜"},
            {"HighPowerRifleScope_C","高倍步枪瞄准镜"},{"Scope_Modern_Long_C","现代长瞄准镜"},{"SmallRedDotLowZoom_C","小型低倍红点"},{"HoloSightLowZoom_C","低倍全息瞄具"},
            {"HandgunRedDot_C","手枪红点瞄具"},{"HandgunMagnifierSightScope_C","手枪倍率瞄镜"},{"MilitaryRevolverShortScope_ScopedZoom_C","军用左轮短瞄准镜"},
            {"HuntingRevolverScope_C","狩猎左轮瞄准镜"},{"RifleAndShotgunSmallHoloSight_C","步枪/霰弹枪小型全息瞄具"},{"GoldenHoloSight_C","金色全息瞄具"},
            {"Sight_Multipurpose_RedDot_C","多用途红点瞄具"},{"Vector_Iron_False_Sight_C","Vector 机械瞄具"},{"Assault_Iron_False_Sight_C","突击机械瞄具"},
            {"Shotgun_Iron_False_Sight_C","霰弹枪机械瞄具"},{"Shotgun_Iron_False_Sight_2_C","霰弹枪机械瞄具 II"},{"Echo_Assault_Iron_Sight_C","Echo 突击机械瞄具"},
            {"M4_rear_iron_sight_C","M4 后机械瞄具"},{"M4A1_Carry_Handle_Sight_C","M4A1 提把瞄具"},{"DLC4_AssaultRedDot_Crossbow_C","DLC4 弩用红点"},
            {"DLC4_AssaultAcog_Crossbow_C","DLC4 弩用 ACOG"},{"DLC4_HuntingRifleScope_Crossbow_C","DLC4 弩用猎枪镜"},{"DLC4_Crossbow_Crafted_Scope_C","DLC4 自制弩镜"},
            {"Pack12_UltralightCrossbowScope_C","超轻型弩用瞄准镜"},{"Scope_C","通用瞄准镜"}
        };
        private static readonly Dictionary<string, string> WeaponMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            {"Assault_SCARH_Sighted_C","SCAR-H（瞄具型）"},{"Pistol_Deagle_Custom_C","沙漠之鹰（定制型）"},{"Assault_SCARH_SightDrum_RedTalon_C","SCAR-H 红爪弹鼓型"},
            {"Assault_DLC4_MP5_Integral_Suppressed_C","MP5（内置消音）"},{"Rifle_Model70_Heirloom01_C","M70 传承型"},
            {"Rifle_M14_SOCOM2_Drum_Auto_RedTalon_C","RTX 部落破坏者"}
        };

        private static readonly Dictionary<string, string> WeaponEn = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            {"Assault_SCARH_Sighted_C","SCAR-H (Sighted)"},{"Pistol_Deagle_Custom_C","Desert Eagle (Custom)"},{"Assault_SCARH_SightDrum_RedTalon_C","SCAR-H Red Talon Drum"},
            {"Assault_DLC4_MP5_Integral_Suppressed_C","MP5 (Integral Suppressed)"},{"Rifle_Model70_Heirloom01_C","M70 Heirloom"},
            {"Rifle_M14_SOCOM2_Drum_Auto_RedTalon_C","RTX Hordebreaker"}
        };
        private static readonly Dictionary<string, string> MuzzleEn = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            {"Pro_Suppressor","Pro Suppressor"},{"Adv_Suppressor","Adv. Suppressor"},{"Handmade_Suppressor","Handmade Suppressor"},{"Improvised_Suppressor","Improvised Suppressor"},
            {"Compensating_Suppressor","Compensating Supp."},{"Adv_Brake","Adv. Brake"},{"Pro_Brake","Pro Brake"},{"Handmade_Brake","Handmade Brake"},
            {"Internal_Muzzle_Brake","Internal Brake"},{"Bar_Comp_Brake","Bar Comp Brake"},{"Network_Brake","Network Brake"},
            {"Mod_DLC2_Brake_Accelerator","Red Talon Accelerator"},{"Mod_DLC2_Brake_Tumbler","Red Talon Tumbler"},
            {"Adv_Choke","Adv. Choke"},{"Pro_Choke","Pro Choke"},{"Handmade_Choke","Handmade Choke"},{"Internal_Choke","Internal Choke"}
        };
        private static readonly Dictionary<string, string> ScopeEn = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            {"AssaultACOG_C","ACOG Assault Scope"},{"AssaultRedDot_C","Assault Red Dot"},{"AssaultHoloSight_C","Assault Holo Sight"},{"LightAssaultHoloSight_C","Light Assault Holo Sight"},
            {"AssaultMagnifierSightScope_C","Assault Magnifier Scope"},{"MilitaryShortScope_C","Military Short Scope"},{"SniperScope_C","Sniper Scope"},{"HuntingRifleScope_C","Hunting Rifle Scope"},
            {"HighPowerRifleScope_C","High-Power Rifle Scope"},{"Scope_Modern_Long_C","Modern Long Scope"},{"SmallRedDotLowZoom_C","Small Low-Zoom Red Dot"},{"HoloSightLowZoom_C","Low-Zoom Holo Sight"},
            {"HandgunRedDot_C","Handgun Red Dot"},{"HandgunMagnifierSightScope_C","Handgun Magnifier Scope"},{"MilitaryRevolverShortScope_ScopedZoom_C","Military Revolver Short Scope"},
            {"HuntingRevolverScope_C","Hunting Revolver Scope"},{"RifleAndShotgunSmallHoloSight_C","Rifle/Shotgun Small Holo"},{"GoldenHoloSight_C","Golden Holo Sight"},
            {"Sight_Multipurpose_RedDot_C","Multipurpose Red Dot"},{"Vector_Iron_False_Sight_C","Vector Iron Sight"},{"Assault_Iron_False_Sight_C","Assault Iron Sight"},
            {"Shotgun_Iron_False_Sight_C","Shotgun Iron Sight"},{"Shotgun_Iron_False_Sight_2_C","Shotgun Iron Sight II"},{"Echo_Assault_Iron_Sight_C","Echo Assault Iron Sight"},
            {"M4_rear_iron_sight_C","M4 Rear Iron Sight"},{"M4A1_Carry_Handle_Sight_C","M4A1 Carry Handle Sight"},{"DLC4_AssaultRedDot_Crossbow_C","DLC4 Crossbow Red Dot"},
            {"DLC4_AssaultAcog_Crossbow_C","DLC4 Crossbow ACOG"},{"DLC4_HuntingRifleScope_Crossbow_C","DLC4 Crossbow Hunting Scope"},{"DLC4_Crossbow_Crafted_Scope_C","DLC4 Crafted Crossbow Scope"},
            {"Pack12_UltralightCrossbowScope_C","Pack12 Ultralight Crossbow Scope"},{"Scope_C","Scope"}
        };

        public static string Strip(string n)
        {
            if (string.IsNullOrEmpty(n)) return "";
            n = n.Trim();
            if (n.EndsWith("_C", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 2);
            return n;
        }
        public static string Pretty(string raw)
        {
            string n = Strip(raw);
            n = n.Replace("_", " ");
            var sb = new StringBuilder();
            for (int i = 0; i < n.Length; i++)
            {
                char c = n[i];
                if (i > 0 && char.IsUpper(c) && (char.IsLower(n[i - 1]) || (i + 1 < n.Length && char.IsLower(n[i + 1])))) sb.Append(' ');
                sb.Append(c);
            }
            return sb.ToString();
        }
        public static string FriendlyWeapon(string raw)
        {
            string v;
            if (Loc.En)
            {
                if (WeaponEn.TryGetValue(raw, out v)) return v;
                return Pretty(raw);
            }
            if (WeaponMap.TryGetValue(raw, out v)) return v;
            return Pretty(raw);
        }
        public static string FriendlyMuzzle(string raw)
        {
            string v;
            string n = Strip(raw);
            if (Loc.En)
            {
                if (MuzzleEn.TryGetValue(n, out v)) return v;
                if (MuzzleEn.TryGetValue(raw, out v)) return v;
                return Pretty(raw);
            }
            if (MuzzleMap.TryGetValue(n, out v)) return v;
            if (MuzzleMap.TryGetValue(raw, out v)) return v;
            n = n.Replace("Mod_DLC2_Brake_", "Red Talon ").Replace("_Suppressor", " 消音器").Replace("_Brake", " 制退器").Replace("_Choke", " 喉缩").Replace("_", " ");
            return n.Trim();
        }
        public static string FriendlyScope(string raw)
        {
            if (raw == "-") return Loc.T("无", "None");
            string v;
            if (Loc.En)
            {
                if (ScopeEn.TryGetValue(raw, out v)) return v;
                return Pretty(raw);
            }
            if (ScopeMap.TryGetValue(raw, out v)) return v;
            string n = Strip(raw);
            n = n.Replace("Crossbow", "弩用").Replace("Scope", "瞄准镜").Replace("Sight", "瞄具").Replace("_", " ");
            return n.Trim();
        }
        public static string MagSuffix(string n)
        {
            switch (n.ToLowerInvariant())
            {
                case "standard": return "标准弹匣";
                case "extended": return "加长弹匣";
                case "extendedquick": return "加长快拔弹匣";
                case "drum": return "弹鼓";
                case "beta": return "Beta 弹匣";
                case "helical": return "螺旋弹匣";
                case "doublestack": return "双排弹匣";
                case "standardfastreload": return "标准快换弹匣";
                case "competition": return "竞赛弹匣";
                case "short": return "短弹匣";
                case "ceremonial": return "礼仪弹匣";
                case "lgextended": return "大容量加长弹匣";
                case "repeating": return "连发弹匣";
                default: return null;
            }
        }
        public static string MagSuffixEn(string n)
        {
            switch (n.ToLowerInvariant())
            {
                case "standard": return "Standard Magazine";
                case "extended": return "Extended Magazine";
                case "extendedquick": return "Extended Quick Magazine";
                case "drum": return "Drum Magazine";
                case "beta": return "Beta Magazine";
                case "helical": return "Helical Magazine";
                case "doublestack": return "Double-Stack Magazine";
                case "standardfastreload": return "Standard Fast-Reload Magazine";
                case "competition": return "Competition Magazine";
                case "short": return "Short Magazine";
                case "ceremonial": return "Ceremonial Magazine";
                case "lgextended": return "Large Extended Magazine";
                case "repeating": return "Repeating Magazine";
                default: return null;
            }
        }
        public static string FriendlyMag(string raw)
        {
            if (raw == "-") return Loc.T("无", "None");
            string n = Strip(raw);
            string original = n;
            if (Loc.En)
            {
                if (n.Equals("DLC2_CLEO_Mag_Generic", StringComparison.OrdinalIgnoreCase)) return "CLEO Generic Magazine";
                if (n.Equals("DLC2_CLEO_Mag_Assault", StringComparison.OrdinalIgnoreCase)) return "CLEO Assault Magazine";
                if (n.Equals("DLC2_CLEO_Mag_Pistol", StringComparison.OrdinalIgnoreCase)) return "CLEO Pistol Magazine";
                if (n.Equals("APC9_Mod_Mag", StringComparison.OrdinalIgnoreCase)) return "APC9 Standard Magazine";
                if (n.Equals("Pirate50_Mag", StringComparison.OrdinalIgnoreCase)) return "Pirate50 Magazine";
                if (n.Equals("DLC4_Crossbow_Mod_Mag_Standard", StringComparison.OrdinalIgnoreCase)) return "DLC4 Crossbow Standard Magazine";
                n = n.Replace("_Mod_Mag_", "|").Replace("_Mag_", "|").Replace("_Mod_Mag", "|").Replace("_Mag", "|");
                string[] ep = n.Split('|');
                if (ep.Length == 2)
                {
                    string pref = ep[0].Replace("_", " ").Replace("DLC4 pistol 01", "DLC4 Pistol").Replace("AKs74u Val", "AKS-74U Val").Replace("SurvivalPistol 01", "Survival Pistol");
                    string suf = MagSuffixEn(ep[1]);
                    if (suf != null) return pref + " " + suf;
                    return pref + " " + Pretty(ep[1]);
                }
                return Pretty(original);
            }
            // explicit oddballs first
            if (n.Equals("DLC2_CLEO_Mag_Generic", StringComparison.OrdinalIgnoreCase)) return "CLEO 通用弹匣";
            if (n.Equals("DLC2_CLEO_Mag_Assault", StringComparison.OrdinalIgnoreCase)) return "CLEO 突击步枪弹匣";
            if (n.Equals("DLC2_CLEO_Mag_Pistol", StringComparison.OrdinalIgnoreCase)) return "CLEO 手枪弹匣";
            if (n.Equals("APC9_Mod_Mag", StringComparison.OrdinalIgnoreCase)) return "APC9 标准弹匣";
            if (n.Equals("Pirate50_Mag", StringComparison.OrdinalIgnoreCase)) return "Pirate50 弹匣";
            if (n.Equals("DLC4_Crossbow_Mod_Mag_Standard", StringComparison.OrdinalIgnoreCase)) return "DLC4 弩用标准弹匣";
            n = n.Replace("_Mod_Mag_", "|").Replace("_Mag_", "|").Replace("_Mod_Mag", "|").Replace("_Mag", "|");
            string[] parts = n.Split('|');
            if (parts.Length == 2)
            {
                string prefix = parts[0].Replace("_", " ");
                prefix = prefix.Replace("DLC4 pistol 01", "DLC4 手枪").Replace("AKs74u Val", "AKS-74U Val").Replace("Police Sniper", "警用狙击步枪").Replace("SurvivalPistol 01", "生存手枪");
                string suffix = MagSuffix(parts[1]);
                if (suffix != null) return prefix + " " + suffix;
                return prefix + " " + Pretty(parts[1]);
            }
            return Pretty(original);
        }
        public static string Role(int tab) { return tab == 0 ? Loc.T("主武器", "Primary") : Loc.T("副武器", "Secondary"); }
        public static string Zoom(string z)
        {
            if (Loc.En)
            {
                switch (z)
                {
                    case "DefaultCloseScoped": return "Close Scoped";
                    case "DefaultCloseSighted": return "Close Sighted";
                    case "DefaultLongScoped": return "Long Scoped";
                    case "-": return "—";
                    default: return z;
                }
            }
            switch (z)
            {
                case "DefaultCloseScoped": return "近距瞄准";
                case "DefaultCloseSighted": return "机瞄/近距瞄准";
                case "DefaultLongScoped": return "远距瞄准";
                case "-": return "—";
                default: return z;
            }
        }
    }

    internal class OverlayForm : Form
    {
        public bool ShowOnStartup = false;
        public string SnapshotPath = null;
        public string AutoCommand = null;
        private const int HOTKEY_ID = 0x5742;
        private const int WM_HOTKEY = 0x0312;
        private const int WH_KEYBOARD_LL = 13;
        private const int WH_MOUSE_LL = 14;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;
        private const string GameProc = "StateOfDecay2-Win64-Shipping";
        [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll", SetLastError = true, EntryPoint = "SetWindowsHookExW")] private static extern IntPtr SetKeyboardWindowsHook(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", SetLastError = true, EntryPoint = "SetWindowsHookExW")] private static extern IntPtr SetMouseWindowsHook(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)] private static extern IntPtr GetModuleHandle(string lpModuleName);
        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern IntPtr SetFocus(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern IntPtr SetActiveWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int X, int Y);
        [DllImport("user32.dll")] private static extern int ShowCursor(bool bShow);
        [DllImport("user32.dll", EntryPoint = "ClipCursor")] private static extern bool ClipCursorToRect(ref RECT lpRect);
        [DllImport("user32.dll", EntryPoint = "ClipCursor")] private static extern bool ReleaseCursorClip(IntPtr lpRect);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);

        private readonly string statePath, cmdPath;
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
        private DateTime lastGameSeen = DateTime.Now;
        private int tickCount = 0;

        private int activeTab = 0;
        private string[] pendingScope = new string[] { null, null };
        private string[] pendingMag = new string[] { null, null };
        private string[] lastWeaponClass = new string[] { "", "" };
        private bool updatingCombos = false;
        private bool commandPending = false;
        private long sentBaseline = 0;
        private long seenNoticeId = 0;
        private DateTime commandSentAt = DateTime.MinValue;
        private string rowsSignature = "";

        private FlatButton tabPrimary, tabSecondary, btnConfirm, btnReset, btnLang;
        private PartsBadge badge;
        private Label lblTitle, lblSubtitle, lblRole, lblWeaponName, lblMetrics;
        private Panel muzzleCard, editCard;
        private Label lblMuzzleTitle, lblMuzzleSub, lblNoMuzzles, lblMuzzleNote;
        private Panel muzzleList;
        private Label lblEditTitle, lblScopeCaption, lblMagCaption, lblInfo, lblPreview, lblStatus, lblFooterLeft, lblFooterRight;
        private DarkCombo cboScope, cboMag;
        private readonly List<StockRow> rows = new List<StockRow>();
        private string lastNoticeCode = null, lastNoticeDetail = null;

        public OverlayForm(string stateFile, string cmdFile)
        {
            statePath = stateFile; cmdPath = cmdFile;
            Text = "武器工作台 · WeaponBench";
            ClientSize = new Size(1100, 764);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.F(9.5f, FontStyle.Regular);
            DoubleBuffered = true;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            Opacity = 0;
            BuildUi();
            timer.Interval = 120;
            timer.Tick += TimerTick;
        }

        private Label MakeLabel(string text, float size, FontStyle style, Color color, Rectangle bounds)
        {
            var l = new Label();
            l.Text = text; l.Font = Theme.F(size, style); l.ForeColor = color; l.BackColor = Color.Transparent; l.UseMnemonic = false;
            l.Bounds = bounds; l.AutoSize = false; l.UseCompatibleTextRendering = false;
            return l;
        }

        private Panel MakeCard(Rectangle bounds)
        {
            var p = new Panel();
            p.Bounds = bounds; p.BackColor = Theme.Panel; p.Padding = Padding.Empty;
            p.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var pen = new Pen(Theme.Border, 1)) e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
            };
            return p;
        }

        private void BuildUi()
        {
            // Header
            lblTitle = MakeLabel("武器工作台", 23f, FontStyle.Bold, Theme.Text, new Rectangle(30, 14, 620, 52));
            Controls.Add(lblTitle);
            lblSubtitle = MakeLabel("STATE OF DECAY 2  ·  38.2    ｜    主副武器 · 枪口 / 瞄具 / 弹夹", 9f, FontStyle.Regular, Theme.Muted, new Rectangle(33, 64, 650, 22));
            Controls.Add(lblSubtitle);
            badge = new PartsBadge(); badge.Bounds = new Rectangle(860, 30, 208, 54); Controls.Add(badge);
            btnLang = new FlatButton();
            btnLang.Bounds = new Rectangle(690, 24, 156, 40);
            btnLang.Radius = 12;
            btnLang.Font = Theme.F(9.5f, FontStyle.Bold);
            btnLang.BackColor = Theme.Bg;
            btnLang.TextColor = Theme.Blue;
            btnLang.HoverBorder = Theme.Blue;
            btnLang.Click += delegate { ToggleLanguage(); };
            Controls.Add(btnLang);

            tabPrimary = new FlatButton(); tabPrimary.Text = "①  主武器"; tabPrimary.Bounds = new Rectangle(32, 104, 190, 44); tabPrimary.Font = Theme.F(11f, FontStyle.Bold); tabPrimary.Click += delegate { SwitchTab(0); }; Controls.Add(tabPrimary);
            tabSecondary = new FlatButton(); tabSecondary.Text = "②  副武器"; tabSecondary.Bounds = new Rectangle(232, 104, 190, 44); tabSecondary.Font = Theme.F(11f, FontStyle.Bold); tabSecondary.Click += delegate { SwitchTab(1); }; Controls.Add(tabSecondary);

            // Weapon summary card
            var weaponCard = MakeCard(new Rectangle(32, 164, 1036, 108));
            lblRole = MakeLabel("主武器", 8.5f, FontStyle.Bold, Theme.Amber, new Rectangle(22, 12, 180, 20)); weaponCard.Controls.Add(lblRole);
            lblWeaponName = MakeLabel("等待进入存档…", 16f, FontStyle.Bold, Theme.Text, new Rectangle(22, 34, 990, 34)); weaponCard.Controls.Add(lblWeaponName);
            lblMetrics = MakeLabel("", 9.5f, FontStyle.Regular, Theme.Muted, new Rectangle(22, 75, 990, 24)); weaponCard.Controls.Add(lblMetrics);
            Controls.Add(weaponCard);

            // Muzzle card
            muzzleCard = MakeCard(new Rectangle(32, 288, 352, 420));
            lblMuzzleTitle = MakeLabel("枪口", 14f, FontStyle.Bold, Theme.Orange, new Rectangle(22, 16, 200, 28)); muzzleCard.Controls.Add(lblMuzzleTitle);
            lblMuzzleSub = MakeLabel("社区储存柜中的可用枪口模组", 8.8f, FontStyle.Regular, Theme.Muted, new Rectangle(22, 48, 308, 20)); muzzleCard.Controls.Add(lblMuzzleSub);
            muzzleList = new Panel(); muzzleList.Bounds = new Rectangle(20, 80, 312, 282); muzzleList.BackColor = Theme.Panel; muzzleList.AutoScroll = true; muzzleCard.Controls.Add(muzzleList);
            lblNoMuzzles = MakeLabel("", 9.5f, FontStyle.Regular, Theme.Faint, new Rectangle(4, 24, 290, 44)); muzzleList.Controls.Add(lblNoMuzzles);
            lblMuzzleNote = MakeLabel("点击「添加」立即生效：\r\n自动扣减 1 个库存，并替换当前枪口。", 8.2f, FontStyle.Regular, Theme.Faint, new Rectangle(22, 368, 310, 42)); muzzleCard.Controls.Add(lblMuzzleNote);
            Controls.Add(muzzleCard);

            // Sight / magazine card
            editCard = MakeCard(new Rectangle(400, 288, 668, 420));
            lblEditTitle = MakeLabel("瞄具与弹夹", 14f, FontStyle.Bold, Theme.Blue, new Rectangle(24, 16, 300, 28)); editCard.Controls.Add(lblEditTitle);
            lblScopeCaption = MakeLabel("瞄具", 9.5f, FontStyle.Bold, Theme.Blue, new Rectangle(24, 54, 160, 20)); editCard.Controls.Add(lblScopeCaption);
            cboScope = new DarkCombo(); cboScope.Bounds = new Rectangle(24, 76, 620, 32); cboScope.SelectedIndexChanged += ComboChanged; editCard.Controls.Add(cboScope);
            lblMagCaption = MakeLabel("弹夹", 9.5f, FontStyle.Bold, Theme.Teal, new Rectangle(24, 122, 160, 20)); editCard.Controls.Add(lblMagCaption);
            cboMag = new DarkCombo(); cboMag.Bounds = new Rectangle(24, 144, 620, 32); cboMag.SelectedIndexChanged += ComboChanged; editCard.Controls.Add(cboMag);
            lblInfo = MakeLabel("确认后才会应用瞄具与弹夹的改动。\r\n每项实际改动 10 份零件；两项同时修改共 20 份；无改动不消耗。", 8.7f, FontStyle.Regular, Theme.Muted, new Rectangle(24, 184, 620, 48)); editCard.Controls.Add(lblInfo);
            lblPreview = MakeLabel("", 9f, FontStyle.Bold, Theme.Muted, new Rectangle(24, 236, 630, 76)); editCard.Controls.Add(lblPreview);
            btnConfirm = new FlatButton(); btnConfirm.Text = "确认修改"; btnConfirm.Bounds = new Rectangle(24, 314, 332, 44); btnConfirm.Font = Theme.F(10.5f, FontStyle.Bold);
            btnConfirm.NormalBack = Theme.Amber; btnConfirm.HoverBack = Color.FromArgb(255, 208, 124); btnConfirm.PressBack = Color.FromArgb(222, 166, 66); btnConfirm.BorderColor = Color.FromArgb(255, 202, 112); btnConfirm.HoverBorder = Color.FromArgb(255, 232, 180); btnConfirm.TextColor = Color.FromArgb(31, 23, 12); btnConfirm.DisabledBack = Color.FromArgb(33, 38, 50); btnConfirm.DisabledText = Theme.Faint; btnConfirm.Click += ConfirmClick; editCard.Controls.Add(btnConfirm);
            btnReset = new FlatButton(); btnReset.Text = "还原选择"; btnReset.Bounds = new Rectangle(372, 314, 140, 44); btnReset.Click += ResetClick; editCard.Controls.Add(btnReset);
            lblStatus = MakeLabel("", 9.1f, FontStyle.Regular, Theme.Muted, new Rectangle(24, 362, 630, 50)); editCard.Controls.Add(lblStatus);
            Controls.Add(editCard);

            lblFooterLeft = MakeLabel("Alt + F  打开 / 关闭工作台　·　Esc  关闭", 8.8f, FontStyle.Regular, Theme.Muted, new Rectangle(34, 724, 460, 22)); Controls.Add(lblFooterLeft);
            lblFooterRight = MakeLabel("修改写入当前游戏会话 · 请以游戏内实际效果为准", 8.8f, FontStyle.Regular, Theme.Faint, new Rectangle(640, 724, 430, 22)); lblFooterRight.TextAlign = ContentAlignment.MiddleRight; Controls.Add(lblFooterRight);
            ApplyLanguage();
        }

        private void ApplyLanguage()
        {
            Text = Loc.T("武器工作台 · WeaponBench", "Weapon Workbench · WeaponBench");
            lblTitle.Text = Loc.T("武器工作台", "Weapon Workbench");
            lblSubtitle.Font = Theme.F(Loc.En ? 8.4f : 9f, FontStyle.Regular);
            lblSubtitle.Text = Loc.T("STATE OF DECAY 2  ·  38.2    ｜    主副武器 · 枪口 / 瞄具 / 弹夹", "STATE OF DECAY 2 · 38.2  |  Primary & Secondary · Muzzle / Sight / Magazine");
            tabPrimary.Text = Loc.T("①  主武器", "①  Primary");
            tabSecondary.Text = Loc.T("②  副武器", "②  Secondary");
            btnLang.Text = Loc.T("English", "中文");
            lblMuzzleTitle.Text = Loc.T("枪口", "Muzzle");
            lblMuzzleSub.Text = Loc.T("社区储存柜中的可用枪口模组", "Available muzzle mods");
            lblMuzzleNote.Text = Loc.T("点击「添加」立即生效：\r\n自动扣减 1 个库存，并替换当前枪口。", "Click Add to apply immediately:\r\nStock -1, current muzzle replaced.");
            lblEditTitle.Text = Loc.T("瞄具与弹夹", "Sights & Magazines");
            lblScopeCaption.Text = Loc.T("瞄具", "Sight");
            lblMagCaption.Text = Loc.T("弹夹", "Magazine");
            lblInfo.Text = Loc.T("确认后才会应用瞄具与弹夹的改动。\r\n每项实际改动 10 份零件；两项同时修改共 20 份；无改动不消耗。", "Sight and magazine changes apply only after Confirm.\r\nEach actual change costs 10 Parts; changing both costs 20 Parts; no change costs nothing.");
            btnConfirm.Text = Loc.T("确认修改", "Confirm");
            btnReset.Text = Loc.T("还原选择", "Reset");
            lblFooterLeft.Text = Loc.T("Alt + F  打开 / 关闭工作台　·　Esc  关闭", "Alt + F  Open / Close  ·  Esc  Close");
            lblFooterRight.Text = Loc.T("修改写入当前游戏会话 · 请以游戏内实际效果为准", "Changes apply to this session");
            badge.Invalidate();
            if (lastNoticeCode != null) ShowNotice(lastNoticeCode, lastNoticeDetail);
        }

        private void ToggleLanguage()
        {
            Loc.En = !Loc.En;
            lastRaw = "\0";
            PollState();
            ApplyLanguage();
            RefreshUi();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                hookProc = new LowLevelKeyboardProc(KeyboardHookCallback);
                hookHandle = SetKeyboardWindowsHook(WH_KEYBOARD_LL, hookProc, GetModuleHandle(null), 0);
                if (hookHandle != IntPtr.Zero)
                {
                    mouseHookProc = new LowLevelMouseProc(MouseHookCallback);
                    mouseHookHandle = SetMouseWindowsHook(WH_MOUSE_LL, mouseHookProc, GetModuleHandle(null), 0);
                    DebugLog("low-level keyboard hook installed; Alt+F is consumed only while game or overlay is foreground; mouse hook=" + (mouseHookHandle != IntPtr.Zero));
                }
                else
                {
                    int hookError = Marshal.GetLastWin32Error();
                    registeredHotkey = RegisterHotKey(Handle, HOTKEY_ID, 0x0001u | 0x4000u, 0x46u);
                    if (!registeredHotkey) registeredHotkey = RegisterHotKey(Handle, HOTKEY_ID, 0x0001u, 0x46u);
                    DebugLog("keyboard hook failed (" + hookError + "), fallback RegisterHotKey=" + registeredHotkey);
                }
            }
            catch (Exception ex) { DebugLog("hotkey exception " + ex.Message); }
        }

        private void RefreshGamePid()
        {
            try
            {
                Process[] ps = Process.GetProcessesByName(GameProc);
                gamePid = ps.Length > 0 ? ps[0].Id : 0;
            }
            catch { gamePid = 0; }
        }

        // 0 = none, 1 = overlay's own process, 2 = game, 3 = any other app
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
                                return (IntPtr)1; // consume key-down / auto-repeat: the game never receives F
                            }
                        }
                        else if (up)
                        {
                            if (swallowFRelease)
                            {
                                altFDown = false;
                                swallowFRelease = false;
                                return (IntPtr)1; // consume the matching F key-up as well
                            }
                            altFDown = false;
                        }
                    }
                    // While the workbench is visible, nothing may reach the game if it still owns the foreground.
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
                try
                {
                    // Block camera/mouse input aimed at the still-active game. Events for the workbench itself pass through.
                    if (Visible && GetForegroundKind() == 2) return (IntPtr)1;
                }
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
                const uint SWP_FLAGS = 0x0001u | 0x0002u | 0x0040u; // NOSIZE | NOMOVE | SHOWWINDOW
                SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, SWP_FLAGS); // HWND_TOPMOST
                BringWindowToTop(Handle);
                SetForegroundWindow(Handle);
                SetActiveWindow(Handle);
                SetFocus(Handle);
            }
            catch { }
            finally
            {
                if (attached) { try { AttachThreadInput(ownThread, fgThread, false); } catch { } }
            }
            Activate();
            Focus();
            try
            {
                // The overlay is foreground now: drop any clip/hidden-cursor state the game left behind.
                ReleaseCursorClip(IntPtr.Zero);
                for (int i = 0; i < 12 && ShowCursor(true) < 0; i++) { }
                Cursor = Cursors.Default;
                Cursor.Show();
                Point center = PointToScreen(new Point(Width / 2, Height / 2));
                SetCursorPos(center.X, center.Y);
                RECT wr;
                if (GetWindowRect(Handle, out wr)) ClipCursorToRect(ref wr);
                cursorLockedForOverlay = true;
            }
            catch { }
        }

        private void ReleaseCursorLock()
        {
            if (!cursorLockedForOverlay) return;
            try { ReleaseCursorClip(IntPtr.Zero); } catch { }
            cursorLockedForOverlay = false;
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Hide();
            Opacity = 1;
            timer.Start();
            if (!string.IsNullOrEmpty(SnapshotPath) || !string.IsNullOrEmpty(AutoCommand))
            {
                BeginInvoke(new Action(delegate
                {
                    ShowOverlay();
                    if (!string.IsNullOrEmpty(AutoCommand))
                    {
                        string[] c = AutoCommand.Split(new char[] { '|' });
                        if (c.Length >= 3)
                        {
                            string action = c[0]; int tab = int.Parse(c[1]);
                            if (action == "TAB") { activeTab = tab; RefreshUi(); }
                            else if (action == "LANG") { Loc.En = tab == 1; lastRaw = "\0"; PollState(); ApplyLanguage(); RefreshUi(); }
                            else if (action == "ENSELECT")
                            {
                                Loc.En = true; lastRaw = "\0"; PollState(); activeTab = tab;
                                if (c.Length > 2) pendingScope[tab] = c[2];
                                if (c.Length > 3) pendingMag[tab] = c[3];
                                ApplyLanguage(); RefreshUi();
                            }
                            else if (action == "SELECT")
                            {
                                activeTab = tab;
                                if (c.Length > 2) pendingScope[tab] = c[2];
                                if (c.Length > 3) pendingMag[tab] = c[3];
                                RefreshUi();
                            }
                            else
                            {
                                var extra = new List<string>(); for (int i = 2; i < c.Length; i++) extra.Add(c[i]);
                                SendCommand(action, tab, extra.ToArray());
                            }
                        }
                        var wait = new System.Windows.Forms.Timer(); wait.Interval = 1200;
                        wait.Tick += delegate(object s2, EventArgs e2)
                        {
                            wait.Stop();
                            if (!string.IsNullOrEmpty(SnapshotPath)) SaveSnapshot(SnapshotPath);
                            Close();
                        };
                        wait.Start();
                    }
                    else if (!string.IsNullOrEmpty(SnapshotPath))
                    {
                        var wait = new System.Windows.Forms.Timer(); wait.Interval = 500;
                        wait.Tick += delegate(object s2, EventArgs e2)
                        {
                            wait.Stop(); SaveSnapshot(SnapshotPath); Close();
                        };
                        wait.Start();
                    }
                }));
            }
#if SHOW_ON_START
            ShowOnStartup = true;
            BeginInvoke(new Action(ShowOverlay));
#endif
        }

        private void SaveSnapshot(string path)
        {
            try
            {
                using (var bmp = new Bitmap(Width, Height))
                {
                    DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                    bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            catch (Exception ex) { DebugLog("snapshot failed " + ex); }
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            timer.Stop();
            ReleaseCursorLock();
            if (hookHandle != IntPtr.Zero) { UnhookWindowsHookEx(hookHandle); hookHandle = IntPtr.Zero; }
            if (mouseHookHandle != IntPtr.Zero) { UnhookWindowsHookEx(mouseHookHandle); mouseHookHandle = IntPtr.Zero; }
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
        private void ShowOverlay()
        {
            lastRaw = "\0"; // force reload
            PollState();
            PositionOnScreen();
            Show();
            RefreshUi();
            ForceForegroundAndCursor();
        }
        private void HideOverlay()
        {
            ReleaseCursorLock();
            Hide();
            RestoreGameFocus();
        }
        private void PositionOnScreen()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.X + Math.Max(0, (wa.Width - Width) / 2), wa.Y + Math.Max(0, (wa.Height - Height) / 2));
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

        private void TimerTick(object sender, EventArgs e)
        {
            tickCount++;
            if (tickCount % 8 == 0)
            {
                bool running = false;
                try
                {
                    Process[] ps = Process.GetProcessesByName(GameProc);
                    running = ps.Length > 0;
                    gamePid = running ? ps[0].Id : 0;
                }
                catch { running = true; }
                if (running) lastGameSeen = DateTime.Now;
                else if ((DateTime.Now - lastGameSeen).TotalSeconds > 2.0)
                {
                    timer.Stop();
                    Close();
                    return;
                }
            }
            if (Visible)
            {
                int kind = GetForegroundKind();
                if (kind == 2) ForceForegroundAndCursor();
                else if (kind == 3) ReleaseCursorLock();
            }
            PollState();
            if (commandPending && (DateTime.Now - commandSentAt).TotalMilliseconds > 2500)
            {
                commandPending = false;
                lblStatus.ForeColor = Theme.Red;
                lblStatus.Text = Loc.T("操作超时：未收到游戏响应，请重试。", "Timed out: no response from the game. Please try again.");
                UpdatePreviewAndButtons();
            }
        }

        private void PollState()
        {
            try
            {
                if (!File.Exists(statePath)) return;
                string raw;
                using (var fs = new FileStream(statePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var sr = new StreamReader(fs, Encoding.UTF8)) raw = sr.ReadToEnd();
                if (raw == lastRaw) return;
                var parsed = ParsedState.Parse(raw);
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
            if (first)
            {
                seenNoticeId = st.NoticeId;
            }
            else if (st.NoticeId > seenNoticeId)
            {
                seenNoticeId = st.NoticeId;
                if (commandPending)
                {
                    commandPending = false;
                    ShowNotice(st.NoticeCode, st.NoticeDetail);
                }
            }
            // initialise pending selections per tab
            for (int tab = 0; tab < 2; tab++)
            {
                var w = st.Weapons[tab];
                if (!st.Ready || !w.Present)
                {
                    pendingScope[tab] = null; pendingMag[tab] = null; lastWeaponClass[tab] = "";
                    continue;
                }
                if (pendingScope[tab] == null || lastWeaponClass[tab] != w.ClassName)
                {
                    pendingScope[tab] = w.Scope; pendingMag[tab] = w.Mag; lastWeaponClass[tab] = w.ClassName;
                }
                // sanitise pending against current catalog/current state
                if (pendingScope[tab] != "-" && !st.Scopes.Contains(pendingScope[tab])) pendingScope[tab] = w.Scope;
                if (pendingMag[tab] != "-" && !st.Mags.Contains(pendingMag[tab])) pendingMag[tab] = w.Mag;
            }
            RefreshUi();
            if (!first && commandPending == false && seenNoticeId == st.NoticeId) { /* notice text already shown by ShowNotice */ }
        }

        private void SwitchTab(int tab)
        {
            if (activeTab == tab) return;
            activeTab = tab;
            RefreshUi();
        }

        private void RefreshUi()
        {
            bool ready = state != null && state.Ready;
            badge.Parts = state != null ? state.Parts : 0; badge.Invalidate();
            tabPrimary.Active = activeTab == 0; tabSecondary.Active = activeTab == 1;
            tabPrimary.NormalBack = activeTab == 0 ? Color.FromArgb(49, 42, 29) : Theme.Surface;
            tabSecondary.NormalBack = activeTab == 1 ? Color.FromArgb(49, 42, 29) : Theme.Surface;
            tabPrimary.TextColor = activeTab == 0 ? Theme.Amber : Theme.Muted;
            tabSecondary.TextColor = activeTab == 1 ? Theme.Amber : Theme.Muted;
            tabPrimary.HoverBorder = Theme.Amber; tabSecondary.HoverBorder = Theme.Amber;
            tabPrimary.Invalidate(); tabSecondary.Invalidate();

            var w = ready ? state.Weapons[activeTab] : new WeaponState();
            lblRole.Text = Names.Role(activeTab);
            lblRole.ForeColor = activeTab == 0 ? Theme.Amber : Theme.Blue;
            if (!ready)
            {
                lblWeaponName.Text = Loc.T("等待进入存档…", "Waiting for a loaded save…");
                lblWeaponName.ForeColor = Theme.Muted;
                lblMetrics.Text = Loc.T("进入游戏并载入社区后，会自动识别主武器与副武器。", "Primary and secondary ranged weapons are detected automatically after you load into a community.");
                cboScope.Items.Clear(); cboMag.Items.Clear();
                cboScope.Enabled = false; cboMag.Enabled = false;
                lblPreview.Text = ""; lblPreview.ForeColor = Theme.Muted;
                btnConfirm.Enabled = false; btnReset.Enabled = false;
                RebuildMuzzleRows(ready, w);
                return;
            }
            if (!w.Present)
            {
                lblWeaponName.Text = Loc.T("未检测到" + Names.Role(activeTab), "No " + Names.Role(activeTab).ToLowerInvariant() + " weapon detected");
                lblWeaponName.ForeColor = Theme.Muted;
                lblMetrics.Text = Loc.T("请先为该槽位装备远程武器。", "Equip a ranged weapon in this slot first.");
                cboScope.Items.Clear(); cboMag.Items.Clear();
                cboScope.Enabled = false; cboMag.Enabled = false;
                lblPreview.Text = ""; btnConfirm.Enabled = false; btnReset.Enabled = false;
                RebuildMuzzleRows(ready, w);
                return;
            }
            lblWeaponName.ForeColor = Theme.Text;
            lblWeaponName.Text = Names.FriendlyWeapon(w.ClassName);
            string muzzleText = w.Muzzles.Count == 0 ? Loc.T("无", "None") : string.Join(" / ", w.Muzzles.Select(Names.FriendlyMuzzle).ToArray());
            if (Loc.En)
                lblMetrics.Text = string.Format("Magazine  {0} rds    |    Ammo  {1}    |    Sight  {2}    |    Muzzle  {3}", w.MagSize, w.Ammo, Names.FriendlyScope(w.Scope), muzzleText);
            else
                lblMetrics.Text = string.Format("弹夹容量  {0} 发    ｜    当前弹药  {1}    ｜    瞄具  {2}    ｜    枪口  {3}", w.MagSize, w.Ammo, Names.FriendlyScope(w.Scope), muzzleText);
            cboScope.Enabled = true; cboMag.Enabled = true;
            PopulateCombos(activeTab);
            RebuildMuzzleRows(ready, w);
            UpdatePreviewAndButtons();
        }

        private void PopulateCombos(int tab)
        {
            updatingCombos = true;
            try
            {
                var w = state.Weapons[tab];
                var sList = new List<OptionItem>();
                var mList = new List<OptionItem>();
                if (w.Scope == "-") sList.Add(new OptionItem("-", Loc.T("无（不安装）", "None (not installed)")));
                foreach (string n in state.Scopes) sList.Add(new OptionItem(n, Names.FriendlyScope(n)));
                if (w.Scope != "-" && !sList.Any(delegate(OptionItem o) { return o.ClassName == w.Scope; })) sList.Insert(0, new OptionItem(w.Scope, Names.FriendlyScope(w.Scope)));
                if (w.Mag == "-") mList.Add(new OptionItem("-", Loc.T("无（不安装）", "None (not installed)")));
                foreach (string n in state.Mags) mList.Add(new OptionItem(n, Names.FriendlyMag(n)));
                if (w.Mag != "-" && !mList.Any(delegate(OptionItem o) { return o.ClassName == w.Mag; })) mList.Insert(0, new OptionItem(w.Mag, Names.FriendlyMag(w.Mag)));
                // stable friendly sort, keeping "-" first
                Comparison<OptionItem> cmp = delegate(OptionItem a, OptionItem b)
                {
                    if (a.ClassName == "-") return -1;
                    if (b.ClassName == "-") return 1;
                    int c = string.Compare(a.Label, b.Label, StringComparison.CurrentCulture);
                    if (c != 0) return c;
                    return string.Compare(a.ClassName, b.ClassName, StringComparison.Ordinal);
                };
                sList.Sort(cmp); mList.Sort(cmp);
                cboScope.Items.Clear(); cboScope.Items.AddRange(sList.ToArray());
                cboMag.Items.Clear(); cboMag.Items.AddRange(mList.ToArray());
                SelectCombo(cboScope, pendingScope[tab]);
                SelectCombo(cboMag, pendingMag[tab]);
            }
            finally { updatingCombos = false; }
        }

        private void SelectCombo(ComboBox cb, string className)
        {
            for (int i = 0; i < cb.Items.Count; i++)
            {
                var o = cb.Items[i] as OptionItem;
                if (o != null && o.ClassName == className) { cb.SelectedIndex = i; return; }
            }
            if (cb.Items.Count > 0) cb.SelectedIndex = 0;
        }

        private void ComboChanged(object sender, EventArgs e)
        {
            if (updatingCombos || state == null || !state.Ready) return;
            var w = state.Weapons[activeTab];
            if (!w.Present) return;
            if (sender == cboScope)
            {
                var o = cboScope.SelectedItem as OptionItem; if (o != null) pendingScope[activeTab] = o.ClassName;
            }
            else if (sender == cboMag)
            {
                var o = cboMag.SelectedItem as OptionItem; if (o != null) pendingMag[activeTab] = o.ClassName;
            }
            UpdatePreviewAndButtons();
        }

        private void RebuildMuzzleRows(bool ready, WeaponState w)
        {
            var sb = new StringBuilder();
            sb.Append(ready ? "1|" : "0|");
            if (state != null) foreach (var m in state.Muzzles) sb.Append(m.ClassName).Append(':').Append(m.Count).Append(',');
            sb.Append("|").Append(activeTab).Append("|").Append(ready && w.Present ? string.Join(",", w.Muzzles.ToArray()) : "");
            sb.Append("|").Append(Loc.En ? "en" : "zh");
            string sig = sb.ToString();
            if (sig == rowsSignature) return;
            rowsSignature = sig;
            muzzleList.SuspendLayout();
            foreach (var r in rows) { r.AddRequested -= RowAddRequested; muzzleList.Controls.Remove(r); r.Dispose(); }
            rows.Clear();
            if (!ready)
            {
                lblNoMuzzles.Text = Loc.T("等待进入存档后读取社区储存柜…", "Waiting for a loaded save…");
                lblNoMuzzles.Visible = true;
                muzzleList.ResumeLayout();
                return;
            }
            if (state.Muzzles.Count == 0)
            {
                lblNoMuzzles.Text = Loc.T("社区储存柜中暂无可用的枪口模组。", "No muzzle mods in the locker.");
                lblNoMuzzles.Visible = true;
                muzzleList.ResumeLayout();
                return;
            }
            lblNoMuzzles.Visible = false;
            var ordered = state.Muzzles.OrderBy(delegate(MuzzleOpt o) { return Names.FriendlyMuzzle(o.ClassName); }, StringComparer.CurrentCulture).ToList();
            for (int i = 0; i < ordered.Count; i++)
            {
                var opt = ordered[i];
                var row = new StockRow();
                row.ClassName = opt.ClassName; row.Count = opt.Count; row.Installed = w.Present && w.Muzzles.Contains(opt.ClassName);
                row.DisplayName = Names.FriendlyMuzzle(opt.ClassName); row.SubName = Names.Pretty(opt.ClassName);
                row.Width = 290; row.Height = 62; row.Location = new Point(0, i * 70);
                row.AddRequested += RowAddRequested;
                rows.Add(row); muzzleList.Controls.Add(row);
            }
            muzzleList.ResumeLayout();
        }

        private void RowAddRequested(object sender, EventArgs e)
        {
            var row = sender as StockRow;
            if (row == null) return;
            if (commandPending) { SetStatus(Loc.T("上一个操作仍在处理中，请稍候…", "The previous action is still being processed…"), Theme.Muted); return; }
            if (state == null || !state.Ready) return;
            if (!row.CanAdd) return;
            SendCommand("ADD_MUZZLE", activeTab, row.ClassName);
        }

        private void UpdatePreviewAndButtons()
        {
            bool ready = state != null && state.Ready;
            var w = ready ? state.Weapons[activeTab] : null;
            bool present = w != null && w.Present;
            if (!present)
            {
                btnConfirm.Enabled = false; btnReset.Enabled = false;
                btnConfirm.Text = Loc.T("确认修改", "Confirm");
                return;
            }
            string ps = pendingScope[activeTab] ?? w.Scope;
            string pm = pendingMag[activeTab] ?? w.Mag;
            bool sc = ps != w.Scope;
            bool mc = pm != w.Mag;
            bool changed = sc || mc;
            btnConfirm.Enabled = changed && !commandPending;
            btnReset.Enabled = changed && !commandPending;
            if (!changed)
            {
                btnConfirm.Text = Loc.T("确认修改", "Confirm");
                lblPreview.ForeColor = Theme.Muted;
                lblPreview.Text = Loc.T("尚未改动瞄具或弹夹。选择新的瞄具或弹夹后再点击确认。", "No sight or magazine changes yet. Pick a new sight or magazine, then Confirm.");
                return;
            }
            int required = (sc ? 10 : 0) + (mc ? 10 : 0);
            btnConfirm.Text = Loc.En ? ("Confirm · Costs " + required + " Parts") : ("确认修改 · 消耗 " + required + " 零件");
            var parts = new List<string>();
            if (sc) parts.Add(Loc.T("瞄具 → ", "Sight → ") + Names.FriendlyScope(ps));
            if (mc) parts.Add(Loc.T("弹夹 → ", "Magazine → ") + Names.FriendlyMag(pm));
            string text = Loc.T("待应用：", "Pending: ") + string.Join(Loc.T("；", "; "), parts.ToArray());
            if (state.Parts < required)
            {
                lblPreview.ForeColor = Theme.Red;
                lblPreview.Text = text + (Loc.En ? ("\r\nNot enough Parts: " + required + " required, only " + state.Parts + " available.") : ("\r\n零件不足：需要 " + required + " 份，当前只有 " + state.Parts + " 份。"));
            }
            else
            {
                lblPreview.ForeColor = Theme.Amber;
                lblPreview.Text = text + (Loc.En ? ("\r\nConfirming will automatically consume " + required + " Parts.") : ("\r\n确认后将自动消耗 " + required + " 份零件。"));
            }
        }

        private void ConfirmClick(object sender, EventArgs e)
        {
            if (commandPending || state == null || !state.Ready) return;
            var w = state.Weapons[activeTab]; if (!w.Present) return;
            string ps = pendingScope[activeTab] ?? w.Scope;
            string pm = pendingMag[activeTab] ?? w.Mag;
            if (ps == w.Scope && pm == w.Mag) return;
            int required = (ps != w.Scope ? 10 : 0) + (pm != w.Mag ? 10 : 0);
            if (required <= 0) return;
            if (state.Parts < required)
            {
                ShowNotice("ERR_PARTS", required + "|" + state.Parts);
                return;
            }
            SendCommand("CONFIRM", activeTab, ps, pm);
        }
        private void ResetClick(object sender, EventArgs e)
        {
            if (commandPending || state == null || !state.Ready) return;
            var w = state.Weapons[activeTab]; if (!w.Present) return;
            pendingScope[activeTab] = w.Scope; pendingMag[activeTab] = w.Mag;
            updatingCombos = true;
            try { SelectCombo(cboScope, w.Scope); SelectCombo(cboMag, w.Mag); }
            finally { updatingCombos = false; }
            SetStatus(Loc.T("已还原为当前配置，未消耗任何物品。", "Selection reset to the current setup. Nothing was consumed."), Theme.Muted);
            UpdatePreviewAndButtons();
        }

        private void SetStatus(string text, Color color)
        {
            lblStatus.ForeColor = color; lblStatus.Text = text;
        }

        private void SendCommand(string action, int tab, params string[] args)
        {
            if (commandPending) return;
            if (action == "CONFIRM" && args != null && args.Length >= 2)
            {
                pendingScope[tab] = args[0]; pendingMag[tab] = args[1];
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
                sentBaseline = state != null ? state.NoticeId : 0;
                commandPending = true; commandSentAt = DateTime.Now;
                SetStatus(action == "ADD_MUZZLE" ? Loc.T("正在添加枪口并扣减库存…", "Adding the muzzle and updating stock…") : Loc.T("正在应用修改并结算零件…", "Applying changes and settling Parts…"), Theme.Muted);
                UpdatePreviewAndButtons();
            }
            catch (Exception ex)
            {
                commandPending = false;
                SetStatus(Loc.T("无法发送操作：", "Cannot send command: ") + ex.Message, Theme.Red);
                DebugLog("send command failed " + ex);
            }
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
                        if (oldMuzzle != null) SetStatus("Added \"" + Names.FriendlyMuzzle(d[0]) + "\" to " + tabName + ". Stock -1; returned \"" + oldMuzzle + "\" to the locker.", Theme.Green);
                        else SetStatus("Muzzle \"" + Names.FriendlyMuzzle(d[0]) + "\" added to " + tabName + ". Community locker stock -1.", Theme.Green);
                    }
                    else
                    {
                        if (oldMuzzle != null) SetStatus(tabName + "已添加「" + Names.FriendlyMuzzle(d[0]) + "」，库存 -1；旧枪口「" + oldMuzzle + "」已返还社区补给柜。", Theme.Green);
                        else SetStatus("已为" + tabName + "添加枪口「" + Names.FriendlyMuzzle(d[0]) + "」，社区储存柜库存 -1。", Theme.Green);
                    }
                }
                else if (code == "OK_CONFIRM")
                {
                    var changes = new List<string>();
                    int cost = 0;
                    foreach (string part in (detail ?? "").Split(';'))
                    {
                        if (part.StartsWith("scope=")) { changes.Add(Loc.T("瞄具 → ", "Sight → ") + Names.FriendlyScope(part.Substring(6))); cost += 10; }
                        else if (part.StartsWith("mag=")) { changes.Add(Loc.T("弹夹 → ", "Magazine → ") + Names.FriendlyMag(part.Substring(4))); cost += 10; }
                        else if (part.StartsWith("cost="))
                        {
                            int parsed;
                            if (int.TryParse(part.Substring(5), out parsed)) cost = parsed;
                        }
                    }
                    if (cost <= 0) cost = changes.Count * 10;
                    if (Loc.En)
                        SetStatus("Changes applied: " + string.Join("; ", changes.ToArray()) + ". " + cost + " Parts were consumed automatically.", Theme.Green);
                    else
                        SetStatus("修改已生效：" + string.Join("；", changes.ToArray()) + "。已自动消耗 " + cost + " 份零件。", Theme.Green);
                }
                else if (code == "NO_CHANGES") SetStatus(Loc.T("瞄具和弹夹没有改动，未消耗零件。", "No sight or magazine changes. No Parts were consumed."), Theme.Muted);
                else if (code == "ERR_PARTS")
                {
                    string[] pd = (detail ?? "").Split('|');
                    int required = 10; int have = 0;
                    if (pd.Length >= 2) { int.TryParse(pd[0], out required); int.TryParse(pd[1], out have); }
                    else int.TryParse(detail, out have);
                    if (Loc.En) SetStatus("Not enough Parts: " + required + " required, only " + have + " available. Nothing was changed.", Theme.Red);
                    else SetStatus("零件不足：需要 " + required + " 份，当前只有 " + have + " 份。未做任何修改。", Theme.Red);
                }
                else if (code == "ERR_PARTS_WRITE") SetStatus(Loc.T("扣除零件失败，已恢复原设置，未消耗任何物品。", "Could not deduct Parts. The original setup was restored and nothing was consumed."), Theme.Red);
                else if (code == "ERR_STOCK_WRITE") SetStatus(Loc.T("扣减枪口库存失败，已恢复原枪口。", "Could not deduct the muzzle stock. The original muzzle was restored."), Theme.Red);
                else if (code == "ERR_NO_STOCK") SetStatus(Loc.T("社区储存柜中该枪口已无库存。", "That muzzle is out of stock in the community locker."), Theme.Red);
                else if (code == "ERR_REFUND") SetStatus(Loc.T("旧枪口返还失败：已恢复原枪口与库存，本次未消耗物品。", "Could not return the old muzzle. The original muzzle and stock were restored."), Theme.Red);
                else if (code == "ERR_REFUND_ROLLBACK") SetStatus(Loc.T("旧枪口返还失败，且未能完全恢复原枪口，请检查武器与补给柜库存。", "Could not return the old muzzle, and rollback was incomplete. Please check the weapon and locker stock."), Theme.Red);
                else if (code == "ERR_ALREADY") SetStatus(Loc.T("该枪口已经安装在当前武器上，无需重复添加。", "That muzzle is already installed on this weapon."), Theme.Muted);
                else if (code == "ERR_NO_WEAPON") SetStatus(tabName + Loc.T("槽位没有可修改的远程武器。", " slot has no ranged weapon to modify."), Theme.Red);
                else if (code == "ERR_NOT_READY") SetStatus(Loc.T("尚未识别到游戏角色，请先进入存档。", "No in-game character detected yet. Load into a save first."), Theme.Red);
                else if (code == "ERR_BAD_CLASS") SetStatus(Loc.T("无法识别该配件类型，请重新选择后再试。", "Unknown attachment type. Please pick again."), Theme.Red);
                else SetStatus(Loc.T("操作未生效，原有配置未改变，请重试。", "The action did not apply. Your original setup is unchanged. Please try again."), Theme.Red);
            }
            catch
            {
                SetStatus(Loc.T("操作已完成，但反馈信息解析失败。", "The action completed, but the response could not be parsed."), Theme.Muted);
            }
            UpdatePreviewAndButtons();
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool created = false;
            string mutexName = "Local\\WeaponBenchOverlay_v1";
#if SHOW_ON_START
            mutexName = "Local\\WeaponBenchOverlay_v1_debug";
#endif
            using (var mutex = new Mutex(true, mutexName, out created))
            {
                if (!created) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                string root = Path.GetDirectoryName(Application.ExecutablePath);
                string state = Path.Combine(root, "ui_state.txt");
                string cmd = Path.Combine(root, "ui_cmd.txt");
                string snapshot = null; string autocmd = null;
                var positional = new List<string>();
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "--snapshot" && i + 1 < args.Length) { snapshot = args[++i]; }
                    else if (args[i] == "--command" && i + 1 < args.Length) { autocmd = args[++i]; }
                    else positional.Add(args[i]);
                }
                if (positional.Count > 0) state = positional[0];
                if (positional.Count > 1) cmd = positional[1];
                var form = new ArmoryOverlayForm(state, cmd);
                form.SnapshotPath = snapshot; form.AutoCommand = autocmd;
                Application.Run(form);
            }
        }
    }
}
