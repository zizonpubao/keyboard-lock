// 키보드 잠금 (KeyboardLock)
// 지정한 단축키로 키보드 입력을 잠그고 / 다시 누르면 해제하는 트레이 프로그램.
// .NET Framework 4.x 의 csc.exe 로 빌드 (C# 5 문법만 사용). 빌드: build.ps1

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("키보드 잠금")]
[assembly: System.Reflection.AssemblyProduct("키보드 잠금")]
[assembly: System.Reflection.AssemblyDescription("단축키로 키보드를 잠그고 해제합니다")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]

namespace KeyboardLock
{
    // ───────────────────────── Win32 ─────────────────────────
    static class Native
    {
        public const int WH_KEYBOARD_LL = 13;
        public const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;
        public const uint LLKHF_INJECTED = 0x10;
        public const uint KEYEVENTF_KEYUP = 0x2;

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT
        {
            public uint vkCode, scanCode, flags, time;
            public IntPtr dwExtraInfo;
        }

        public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc fn, IntPtr hMod, uint threadId);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")]
        public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extraInfo);
        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr hIcon);
    }

    // ───────────────────────── 단축키 ─────────────────────────
    [Flags]
    enum Mods { None = 0, Ctrl = 1, Alt = 2, Shift = 4, Win = 8 }

    struct Hotkey
    {
        public Mods Mods;
        public int Vk;
        public Hotkey(Mods mods, int vk) { Mods = mods; Vk = vk; }

        public static readonly Hotkey Default = new Hotkey(Mods.Ctrl | Mods.Alt, 0x4B); // Ctrl + Alt + K

        public override string ToString()
        {
            var parts = new List<string>();
            if ((Mods & Mods.Ctrl) != 0) parts.Add("Ctrl");
            if ((Mods & Mods.Alt) != 0) parts.Add("Alt");
            if ((Mods & Mods.Shift) != 0) parts.Add("Shift");
            if ((Mods & Mods.Win) != 0) parts.Add("Win");
            parts.Add(KeyName(Vk));
            return string.Join(" + ", parts.ToArray());
        }

        public static bool IsModifierVk(int vk)
        {
            return vk == 0x10 || vk == 0x11 || vk == 0x12 || (vk >= 0xA0 && vk <= 0xA5) || vk == 0x5B || vk == 0x5C;
        }

        static bool IsStandaloneOk(int vk)
        {
            return (vk >= 0x70 && vk <= 0x87) // F1~F24
                || vk == 0x13 || vk == 0x91 || vk == 0x2D; // Pause, Scroll Lock, Insert
        }

        // 쓸 수 없는 조합이면 이유를, 괜찮으면 null 을 돌려준다.
        public string Validate()
        {
            if (Vk <= 0 || IsModifierVk(Vk)) return "일반 키를 하나 함께 눌러주세요.";
            if ((Mods & ~Mods.Shift) == Mods.None && !IsStandaloneOk(Vk))
                return "글자 입력과 겹쳐요. Ctrl / Alt / Win 중 하나와 함께 눌러주세요.\n(F1~F24, Pause, Scroll Lock, Insert 는 단독 사용 가능)";

            string[] reserved = {
                "Win + L", "Alt + Tab", "Alt + F4", "Alt + Esc", "Ctrl + Esc", "Ctrl + Shift + Esc",
                "Ctrl + C", "Ctrl + V", "Ctrl + X", "Ctrl + Z", "Ctrl + A", "Ctrl + S"
            };
            string me = ToString();
            foreach (var r in reserved)
                if (string.Equals(r, me, StringComparison.OrdinalIgnoreCase))
                    return me + " 는 윈도우나 자주 쓰는 기능과 겹쳐서 쓸 수 없어요.";
            return null;
        }

        public static string KeyName(int vk)
        {
            if ((vk >= 0x30 && vk <= 0x39) || (vk >= 0x41 && vk <= 0x5A)) return ((char)vk).ToString();
            if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
            if (vk >= 0x60 && vk <= 0x69) return "Num " + (vk - 0x60);
            switch (vk)
            {
                case 0x08: return "Backspace";
                case 0x09: return "Tab";
                case 0x0D: return "Enter";
                case 0x13: return "Pause";
                case 0x14: return "Caps Lock";
                case 0x15: return "한/영";
                case 0x19: return "한자";
                case 0x1B: return "Esc";
                case 0x20: return "Space";
                case 0x21: return "Page Up";
                case 0x22: return "Page Down";
                case 0x23: return "End";
                case 0x24: return "Home";
                case 0x25: return "←";
                case 0x26: return "↑";
                case 0x27: return "→";
                case 0x28: return "↓";
                case 0x2C: return "Print Screen";
                case 0x2D: return "Insert";
                case 0x2E: return "Delete";
                case 0x5D: return "Menu";
                case 0x6A: return "Num *";
                case 0x6B: return "Num +";
                case 0x6D: return "Num -";
                case 0x6E: return "Num .";
                case 0x6F: return "Num /";
                case 0x90: return "Num Lock";
                case 0x91: return "Scroll Lock";
                case 0xBA: return ";";
                case 0xBB: return "=";
                case 0xBC: return ",";
                case 0xBD: return "-";
                case 0xBE: return ".";
                case 0xBF: return "/";
                case 0xC0: return "`";
                case 0xDB: return "[";
                case 0xDC: return "\\";
                case 0xDD: return "]";
                case 0xDE: return "'";
            }
            return ((Keys)vk).ToString();
        }
    }

    // ───────────────────────── 설정 (레지스트리) ─────────────────────────
    static class Settings
    {
        const string AppKey = @"Software\KeyboardLock";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "KeyboardLock";

        public static Hotkey LoadHotkey()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(AppKey))
                {
                    if (k != null)
                    {
                        object m = k.GetValue("HotkeyMods"), v = k.GetValue("HotkeyVk");
                        if (m is int && v is int)
                        {
                            var h = new Hotkey((Mods)(int)m, (int)v);
                            if (h.Validate() == null) return h;
                        }
                    }
                }
            }
            catch { }
            return Hotkey.Default;
        }

        public static void SaveHotkey(Hotkey h)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(AppKey))
            {
                k.SetValue("HotkeyMods", (int)h.Mods, RegistryValueKind.DWord);
                k.SetValue("HotkeyVk", h.Vk, RegistryValueKind.DWord);
            }
        }

        public static bool AutostartEnabled
        {
            get
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                    {
                        var v = k == null ? null : k.GetValue(RunName) as string;
                        return v != null && v.IndexOf(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) >= 0;
                    }
                }
                catch { return false; }
            }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) k.SetValue(RunName, "\"" + Application.ExecutablePath + "\" --autostart");
                    else if (k.GetValue(RunName) != null) k.DeleteValue(RunName);
                }
            }
        }
    }

    // ───────────────────────── 키보드 후킹 ─────────────────────────
    // 저수준 키보드 훅으로 모든 키 입력을 먼저 받아서, 잠금 중이면 버린다.
    // 단축키 조합만은 잠금 중에도 인식해서 해제할 수 있다.
    class KeyboardHook : IDisposable
    {
        public const int SelfTestMagic = 0x4B4C5354;
        const int MaskMagic = 0x4B4C4D4B;
        const byte MaskVk = 0xE8; // 할당되지 않은 가상 키: Alt/Win 단독 입력으로 인한 메뉴·시작 메뉴 열림 방지용

        IntPtr handle = IntPtr.Zero;
        Native.LowLevelKeyboardProc proc;
        SynchronizationContext ui;

        readonly bool[] physDown = new bool[256];  // 실제로 눌려 있는 키
        readonly bool[] swallowed = new bool[256]; // 눌림을 우리가 버린 키 (뗌도 버려야 함)

        public bool Locked { get; private set; }
        public Hotkey Hotkey = Hotkey.Default;
        public bool Capturing;      // 단축키 설정 창에서 새 조합을 받는 중
        public bool SelfTest;
        public List<string> TestLog = new List<string>();

        public event EventHandler LockChanged;
        public event Action<Hotkey> Captured;

        public void Install()
        {
            ui = SynchronizationContext.Current;
            proc = Callback;
            handle = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, proc, Native.GetModuleHandle(null), 0);
            if (handle == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        public void SetLocked(bool value)
        {
            if (Locked == value) return;
            Locked = value;
            RaiseLockChanged();
        }

        void RaiseLockChanged()
        {
            var h = LockChanged;
            if (h != null) ui.Post(delegate { h(this, EventArgs.Empty); }, null);
        }

        IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode < 0) return Native.CallNextHookEx(handle, nCode, wParam, lParam);

            var k = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
            long extra = k.dwExtraInfo.ToInt64();
            bool isTest = SelfTest && extra == SelfTestMagic;

            // 자체 시험 모드: 시험용 입력만 판정하고, 실제 키보드는 건드리지 않는다.
            if (SelfTest && !isTest) return Native.CallNextHookEx(handle, nCode, wParam, lParam);
            // 프로그램이 보낸 입력(화상 키보드 등)은 통과시킨다.
            if (!isTest && (k.flags & Native.LLKHF_INJECTED) != 0) return Native.CallNextHookEx(handle, nCode, wParam, lParam);

            int msg = wParam.ToInt32();
            bool down = msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN;
            int vk = (int)(k.vkCode & 0xFF);

            bool block = Decide(vk, down);

            if (isTest)
            {
                TestLog.Add(Hotkey.KeyName(vk) + (down ? " down" : " up") + (block ? " BLOCK" : " PASS"));
                return (IntPtr)1; // 시험 입력은 판정과 상관없이 시스템에 보내지 않는다
            }
            return block ? (IntPtr)1 : Native.CallNextHookEx(handle, nCode, wParam, lParam);
        }

        bool Decide(int vk, bool down)
        {
            bool wasDown = physDown[vk];
            physDown[vk] = down;

            if (!down)
            {
                // 눌림을 버린 키는 뗌도 버리고, 통과시킨 키는 뗌도 통과 (키가 눌린 채로 남지 않게)
                bool b = swallowed[vk];
                swallowed[vk] = false;
                return b;
            }

            bool repeat = wasDown; // 꾹 누르고 있을 때 반복 입력
            if (!Hotkey.IsModifierVk(vk))
            {
                Mods m = CurrentMods();
                if (Capturing)
                {
                    if (!repeat)
                    {
                        var hk = new Hotkey(m, vk);
                        var c = Captured;
                        if (c != null) ui.Post(delegate { c(hk); }, null);
                        SendMaskKeyIfNeeded();
                    }
                    swallowed[vk] = true;
                    return true;
                }
                if (vk == Hotkey.Vk && m == Hotkey.Mods)
                {
                    if (!repeat)
                    {
                        Locked = !Locked;
                        if (SelfTest) TestLog.Add("TOGGLE " + (Locked ? "locked" : "unlocked"));
                        RaiseLockChanged();
                        SendMaskKeyIfNeeded();
                    }
                    swallowed[vk] = true;
                    return true;
                }
            }

            swallowed[vk] = Locked;
            return Locked;
        }

        Mods CurrentMods()
        {
            Mods m = Mods.None;
            if (physDown[0xA2] || physDown[0xA3] || physDown[0x11]) m |= Mods.Ctrl;
            if (physDown[0xA4] || physDown[0xA5] || physDown[0x12]) m |= Mods.Alt;
            if (physDown[0xA0] || physDown[0xA1] || physDown[0x10]) m |= Mods.Shift;
            if (physDown[0x5B] || physDown[0x5C]) m |= Mods.Win;
            return m;
        }

        // Alt 나 Win 이 시스템에 눌린 것으로 전달된 상태에서 다른 키를 버리면,
        // 떼는 순간 메뉴바/시작 메뉴가 열린다. 의미 없는 키를 하나 끼워 넣어 막는다.
        void SendMaskKeyIfNeeded()
        {
            if (SelfTest) return;
            int[] vks = { 0xA4, 0xA5, 0x12, 0x5B, 0x5C };
            bool need = false;
            foreach (int v in vks) if (physDown[v] && !swallowed[v]) need = true;
            if (!need) return;
            ui.Post(delegate
            {
                Native.keybd_event(MaskVk, 0, 0, (UIntPtr)(uint)MaskMagic);
                Native.keybd_event(MaskVk, 0, Native.KEYEVENTF_KEYUP, (UIntPtr)(uint)MaskMagic);
            }, null);
        }

        public void Dispose()
        {
            if (handle != IntPtr.Zero)
            {
                Native.UnhookWindowsHookEx(handle);
                handle = IntPtr.Zero;
            }
        }
    }

    // ───────────────────────── 아이콘 그리기 ─────────────────────────
    static class LockArt
    {
        public static readonly Color LockedColor = Color.FromArgb(232, 72, 85);
        public static readonly Color UnlockedColor = Color.FromArgb(52, 168, 83);

        public static Bitmap Draw(bool locked, int size)
        {
            var bmp = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                float s = size / 16f;
                Color c = locked ? LockedColor : UnlockedColor;

                using (var pen = new Pen(c, 2.1f * s))
                {
                    if (locked)
                    {
                        g.DrawArc(pen, 4.5f * s, 1.6f * s, 7f * s, 7f * s, 180, 180);
                        g.DrawLine(pen, 4.5f * s, 5.1f * s, 4.5f * s, 8f * s);
                        g.DrawLine(pen, 11.5f * s, 5.1f * s, 11.5f * s, 8f * s);
                    }
                    else
                    {
                        // 걸쇠가 열린 모양: 위로 올라가고 왼쪽 다리가 몸통에서 빠짐
                        g.DrawArc(pen, 4.5f * s, 0.4f * s, 7f * s, 7f * s, 180, 180);
                        g.DrawLine(pen, 4.5f * s, 3.9f * s, 4.5f * s, 5.2f * s);
                        g.DrawLine(pen, 11.5f * s, 3.9f * s, 11.5f * s, 8f * s);
                    }
                }
                using (var body = RoundRect(new RectangleF(2.3f * s, 7f * s, 11.4f * s, 8.4f * s), 1.8f * s))
                using (var br = new SolidBrush(c))
                    g.FillPath(br, body);
                using (var hole = new SolidBrush(Color.White))
                {
                    g.FillEllipse(hole, 6.8f * s, 9.4f * s, 2.4f * s, 2.4f * s);
                    g.FillRectangle(hole, 7.45f * s, 10.8f * s, 1.1f * s, 2.6f * s);
                }
            }
            return bmp;
        }

        public static Icon MakeIcon(bool locked, int size)
        {
            using (var bmp = Draw(locked, size))
            {
                IntPtr h = bmp.GetHicon();
                using (var tmp = Icon.FromHandle(h))
                {
                    var copy = (Icon)tmp.Clone();
                    Native.DestroyIcon(h);
                    return copy;
                }
            }
        }

        public static GraphicsPath RoundRect(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    // ───────────────────────── 화면 알림 ─────────────────────────
    // 잠금/해제 시 화면 가운데에 잠깐 떴다가 사라지는 표시. 클릭이 통과되고 포커스를 뺏지 않는다.
    class Overlay : Form
    {
        bool locked;
        string title = "", sub = "";
        readonly float scale;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly Stopwatch clock = new Stopwatch();
        const int HoldMs = 1100, FadeMs = 350;
        const double MaxOpacity = 0.93;

        public Overlay(float scale)
        {
            this.scale = scale;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(28, 28, 32);
            DoubleBuffered = true;
            Opacity = MaxOpacity;
            timer.Interval = 25;
            timer.Tick += OnTick;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80        // WS_EX_TOOLWINDOW
                            | 0x08000000  // WS_EX_NOACTIVATE
                            | 0x20;       // WS_EX_TRANSPARENT (클릭 통과)
                return cp;
            }
        }

        public void ShowState(bool isLocked, string hotkeyText)
        {
            locked = isLocked;
            title = isLocked ? "키보드 잠김" : "키보드 잠금 해제";
            sub = (isLocked ? "해제: " : "다시 잠그기: ") + hotkeyText;

            float s = scale;
            int w;
            using (var g = CreateGraphics())
            using (var f1 = TitleFont())
            using (var f2 = SubFont())
            {
                float tw = Math.Max(g.MeasureString(title, f1).Width, g.MeasureString(sub, f2).Width);
                w = (int)Math.Max(300 * s, 92 * s + tw + 28 * s);
            }
            int h = (int)(112 * s);
            var screen = Screen.FromPoint(Cursor.Position).WorkingArea;
            Bounds = new Rectangle(screen.X + (screen.Width - w) / 2, screen.Y + (screen.Height - h) / 2, w, h);
            using (var path = LockArt.RoundRect(new RectangleF(0, 0, w, h), 16 * s))
                Region = new Region(path);

            Opacity = MaxOpacity;
            if (!Visible) Show();
            Invalidate();
            clock.Restart();
            timer.Start();
        }

        Font TitleFont() { return new Font("Malgun Gothic", 21 * scale, FontStyle.Bold, GraphicsUnit.Pixel); }
        Font SubFont() { return new Font("Malgun Gothic", 15 * scale, FontStyle.Regular, GraphicsUnit.Pixel); }

        void OnTick(object sender, EventArgs e)
        {
            long t = clock.ElapsedMilliseconds;
            if (t < HoldMs) return;
            double f = 1.0 - (t - HoldMs) / (double)FadeMs;
            if (f <= 0) { timer.Stop(); Hide(); return; }
            Opacity = MaxOpacity * f;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float s = scale;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            int icon = (int)(52 * s);
            using (var bmp = LockArt.Draw(locked, icon))
                g.DrawImage(bmp, 24 * s, (Height - icon) / 2f);

            using (var f1 = TitleFont())
            using (var f2 = SubFont())
            using (var subBrush = new SolidBrush(Color.FromArgb(190, 190, 198)))
            {
                g.DrawString(title, f1, Brushes.White, 92 * s, 26 * s);
                g.DrawString(sub, f2, subBrush, 93 * s, 60 * s);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }

    // ───────────────────────── 단축키 설정 창 ─────────────────────────
    class HotkeyDialog : Form
    {
        readonly KeyboardHook hook;
        readonly Label keyBox, hint;
        readonly Button changeBtn, okBtn;
        Hotkey current;
        public Hotkey Result { get; private set; }

        public HotkeyDialog(KeyboardHook hook)
        {
            this.hook = hook;
            current = hook.Hotkey;
            Result = current;

            SuspendLayout();
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            Text = "단축키 설정 - 키보드 잠금";
            Font = new Font("Malgun Gothic", 9.5f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            ClientSize = new Size(380, 210);
            ShowIcon = false;

            var title = new Label
            {
                Text = "잠금을 켜고 끌 단축키",
                Location = new Point(20, 16),
                AutoSize = true
            };

            keyBox = new Label
            {
                Text = current.ToString(),
                Font = new Font("Malgun Gothic", 15f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.White,
                Location = new Point(20, 42),
                Size = new Size(340, 52)
            };

            hint = new Label
            {
                Text = "'새 단축키 입력'을 누른 뒤 원하는 키 조합을 누르세요.",
                ForeColor = Color.DimGray,
                Location = new Point(20, 102),
                Size = new Size(340, 44)
            };

            changeBtn = new Button { Text = "새 단축키 입력", Location = new Point(20, 158), Size = new Size(130, 32) };
            okBtn = new Button { Text = "저장", Location = new Point(176, 158), Size = new Size(88, 32), Enabled = false };
            var cancelBtn = new Button { Text = "취소", Location = new Point(272, 158), Size = new Size(88, 32), DialogResult = DialogResult.Cancel };

            changeBtn.Click += delegate { StartCapture(); };
            okBtn.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            CancelButton = cancelBtn;

            Controls.AddRange(new Control[] { title, keyBox, hint, changeBtn, okBtn, cancelBtn });
            ResumeLayout(false);

            hook.Captured += OnCaptured;
        }

        void StartCapture()
        {
            hook.Capturing = true;
            keyBox.Text = "키 조합을 누르세요...";
            keyBox.ForeColor = Color.SteelBlue;
            hint.ForeColor = Color.DimGray;
            hint.Text = "예: Ctrl + Alt + K,  Ctrl + Shift + F12\nEsc 만 누르면 입력을 취소해요.";
            changeBtn.Enabled = false;
            okBtn.Enabled = false;
        }

        void OnCaptured(Hotkey h)
        {
            if (!hook.Capturing || IsDisposed) return;
            hook.Capturing = false;
            changeBtn.Enabled = true;
            keyBox.ForeColor = Color.Black;

            if (h.Vk == 0x1B && h.Mods == Mods.None)
            {
                keyBox.Text = Result.ToString();
                hint.ForeColor = Color.DimGray;
                hint.Text = "입력을 취소했어요.";
                okBtn.Enabled = !Equals(Result, current);
                return;
            }

            string err = h.Validate();
            if (err != null)
            {
                keyBox.Text = h.ToString();
                keyBox.ForeColor = Color.Firebrick;
                hint.ForeColor = Color.Firebrick;
                hint.Text = err;
                okBtn.Enabled = false;
                return;
            }

            Result = h;
            keyBox.Text = h.ToString();
            hint.ForeColor = Color.SeaGreen;
            hint.Text = Equals(h, current) ? "지금 쓰는 단축키와 같아요." : "'저장'을 누르면 바로 적용돼요.";
            okBtn.Enabled = !Equals(h, current);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            hook.Capturing = false;
            hook.Captured -= OnCaptured;
            base.OnFormClosed(e);
        }
    }

    // ───────────────────────── 트레이 앱 ─────────────────────────
    class App : ApplicationContext
    {
        readonly KeyboardHook hook = new KeyboardHook();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Overlay overlay;
        readonly Icon iconLocked, iconUnlocked;
        readonly ToolStripMenuItem toggleItem, hotkeyInfoItem, changeItem, autostartItem;
        HotkeyDialog dialog;

        public App(bool quietStart)
        {
            float scale;
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            int iconSize = SystemInformation.SmallIconSize.Width;
            iconLocked = LockArt.MakeIcon(true, iconSize);
            iconUnlocked = LockArt.MakeIcon(false, iconSize);
            overlay = new Overlay(scale);

            hook.Hotkey = Settings.LoadHotkey();
            hook.LockChanged += delegate { OnLockChanged(true); };
            hook.Install();

            var menu = new ContextMenuStrip();
            toggleItem = new ToolStripMenuItem("", null, delegate { hook.SetLocked(!hook.Locked); });
            toggleItem.Font = new Font(toggleItem.Font, FontStyle.Bold);
            hotkeyInfoItem = new ToolStripMenuItem("") { Enabled = false };
            changeItem = new ToolStripMenuItem("단축키 변경...", null, delegate { ShowHotkeyDialog(); });
            autostartItem = new ToolStripMenuItem("윈도우 시작 시 자동 실행", null, delegate { ToggleAutostart(); });
            menu.Items.Add(toggleItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(hotkeyInfoItem);
            menu.Items.Add(changeItem);
            menu.Items.Add(autostartItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("종료", null, delegate { Quit(); }));
            menu.Opening += delegate { autostartItem.Checked = Settings.AutostartEnabled; };

            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { hook.SetLocked(!hook.Locked); };
            OnLockChanged(false);
            tray.Visible = true;

            if (!quietStart)
                tray.ShowBalloonTip(4000, "키보드 잠금",
                    "트레이에서 실행 중이에요.\n" + hook.Hotkey + " 를 누르면 잠기고, 다시 누르면 풀려요.",
                    ToolTipIcon.Info);
        }

        void OnLockChanged(bool showOverlay)
        {
            bool locked = hook.Locked;
            string hk = hook.Hotkey.ToString();
            tray.Icon = locked ? iconLocked : iconUnlocked;
            string tip = "키보드 잠금 - " + (locked ? "잠김" : "해제됨") + " (" + hk + ")";
            tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
            toggleItem.Text = locked ? "잠금 해제" : "지금 잠그기";
            hotkeyInfoItem.Text = "단축키: " + hk;
            changeItem.Enabled = !locked;
            if (showOverlay) overlay.ShowState(locked, hk);
        }

        void ShowHotkeyDialog()
        {
            if (dialog != null) { dialog.Activate(); return; }
            using (dialog = new HotkeyDialog(hook))
            {
                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    hook.Hotkey = dialog.Result;
                    try { Settings.SaveHotkey(dialog.Result); }
                    catch (Exception ex) { MessageBox.Show("설정을 저장하지 못했어요: " + ex.Message, "키보드 잠금"); }
                    OnLockChanged(false);
                    tray.ShowBalloonTip(2500, "키보드 잠금", "새 단축키: " + dialog.Result, ToolTipIcon.Info);
                }
            }
            dialog = null;
        }

        void ToggleAutostart()
        {
            try { Settings.AutostartEnabled = !Settings.AutostartEnabled; }
            catch (Exception ex) { MessageBox.Show("자동 실행 설정을 바꾸지 못했어요: " + ex.Message, "키보드 잠금"); }
        }

        void Quit()
        {
            hook.Dispose();
            tray.Visible = false;
            tray.Dispose();
            overlay.Dispose();
            ExitThread();
        }
    }

    // ───────────────────────── 자체 시험 ─────────────────────────
    // KeyboardLock.exe --selftest <로그 경로>
    // 표시가 붙은 가짜 키 입력만 판정하고 모두 버리므로, 실제 키보드 사용에는 영향이 없다.
    static class SelfTest
    {
        public static int Run(string logPath)
        {
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            var ui = SynchronizationContext.Current;
            var hook = new KeyboardHook { SelfTest = true, Hotkey = Hotkey.Default };
            hook.Install();
            var ctx = new ApplicationContext();

            const int A = 0x41, K = 0x4B, CTRL = 0xA2, ALT = 0xA4, SHIFT = 0xA0;
            var steps = new List<int[]>
            {
                new[] { A, 1 }, new[] { A, 0 },                                   // 평소: 통과
                new[] { CTRL, 1 }, new[] { ALT, 1 }, new[] { K, 1 }, new[] { K, 1 }, new[] { K, 0 }, // 잠금 (반복 입력은 한 번만)
                new[] { ALT, 0 }, new[] { CTRL, 0 },                              // 미리 통과한 Ctrl/Alt 의 뗌은 통과
                new[] { A, 1 }, new[] { A, 0 },                                   // 잠김: 차단
                new[] { CTRL, 1 }, new[] { ALT, 1 }, new[] { K, 1 }, new[] { K, 0 }, new[] { ALT, 0 }, new[] { CTRL, 0 }, // 해제
                new[] { A, 1 }, new[] { A, 0 },                                   // 다시 통과
                new[] { SHIFT, 1 }, new[] { K, 1 }, new[] { K, 0 }, new[] { SHIFT, 0 }, // 조합이 다르면 그냥 글자
            };
            var expected = new[]
            {
                "A down PASS", "A up PASS",
                "LControlKey down PASS", "LMenu down PASS", "TOGGLE locked", "K down BLOCK", "K down BLOCK", "K up BLOCK",
                "LMenu up PASS", "LControlKey up PASS",
                "A down BLOCK", "A up BLOCK",
                "LControlKey down BLOCK", "LMenu down BLOCK", "TOGGLE unlocked", "K down BLOCK", "K up BLOCK", "LMenu up BLOCK", "LControlKey up BLOCK",
                "A down PASS", "A up PASS",
                "LShiftKey down PASS", "K down PASS", "K up PASS", "LShiftKey up PASS",
            };

            var t = new Thread(delegate ()
            {
                Thread.Sleep(300);
                foreach (var s in steps)
                {
                    Native.keybd_event((byte)s[0], 0, s[1] == 1 ? 0 : Native.KEYEVENTF_KEYUP, (UIntPtr)(uint)KeyboardHook.SelfTestMagic);
                    Thread.Sleep(40);
                }
                Thread.Sleep(300);
                ui.Post(delegate { ctx.ExitThread(); }, null);
            });
            t.IsBackground = true;
            t.Start();
            Application.Run(ctx);
            hook.Dispose();

            var sb = new StringBuilder();
            bool ok = hook.TestLog.Count == expected.Length;
            for (int i = 0; i < Math.Max(hook.TestLog.Count, expected.Length); i++)
            {
                string got = i < hook.TestLog.Count ? hook.TestLog[i] : "(없음)";
                string exp = i < expected.Length ? expected[i] : "(없음)";
                bool same = got == exp;
                if (!same) ok = false;
                sb.AppendLine((same ? "  ok  " : "  FAIL") + "  " + got + (same ? "" : "   (기대: " + exp + ")"));
            }
            sb.AppendLine(ok ? "RESULT: PASS" : "RESULT: FAIL");
            File.WriteAllText(logPath, sb.ToString(), Encoding.UTF8);
            return ok ? 0 : 1;
        }
    }

    // ───────────────────────── 시작점 ─────────────────────────
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (args.Length >= 2 && args[0] == "--selftest") return SelfTest.Run(args[1]);

            bool createdNew;
            using (var mutex = new Mutex(true, @"Local\KeyboardLock-SingleInstance-7d1c", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("키보드 잠금이 이미 실행 중이에요.\n작업 표시줄 오른쪽 트레이(^)에서 자물쇠 아이콘을 찾아보세요.",
                        "키보드 잠금", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 0;
                }

                Native.SetProcessDPIAware();
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                bool quiet = Array.IndexOf(args, "--autostart") >= 0;
                try
                {
                    Application.Run(new App(quiet));
                }
                catch (Exception ex)
                {
                    MessageBox.Show("키보드 잠금을 시작하지 못했어요.\n\n" + ex.Message, "키보드 잠금",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 1;
                }
                GC.KeepAlive(mutex);
            }
            return 0;
        }
    }
}
