// SecondDesktop - opens the extra desktop that is built into Windows ("child session").
// No internet access, no saved passwords, no auto-update. Everything it does is in this file.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[ComImport, Guid("302D8188-0052-4807-806A-362B628F9AC5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IRdpExtendedSettings
{
    void PutProperty([MarshalAs(UnmanagedType.BStr)] string name, [In, MarshalAs(UnmanagedType.Struct)] ref object value);
    [return: MarshalAs(UnmanagedType.Struct)]
    object GetProperty([MarshalAs(UnmanagedType.BStr)] string name);
}

// Lets Windows tell us WHY a connection stopped.
[ComVisible(true), Guid("336D5562-EFA8-482E-8CB3-C5C0FC7A7DB6"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
public interface IRdpEvents
{
    [DispId(4)] void OnDisconnected(int reason);
    [DispId(10)] void OnFatalError(int error);
    [DispId(22)] void OnLogonError(int error);
}

[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
public class RdpEvents : IRdpEvents
{
    public int Reason = -1, Fatal = -1, Logon = 0;
    public void OnDisconnected(int reason) { Reason = reason; }
    public void OnFatalError(int error) { Fatal = error; }
    public void OnLogonError(int error) { Logon = error; }
}

// Microsoft's own Remote Desktop control (mstscax.dll), already part of Windows.
class RdpControl : AxHost
{
    public RdpControl() : base("A0C63C30-F08D-4AB4-907C-34905D770C7D") { }
    public object Ocx { get { return GetOcx(); } }
}

class MainForm : Form
{
    readonly RdpControl rdp = new RdpControl();
    readonly Label status = new Label();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly CheckBox copyPaste = new CheckBox();
    readonly CheckBox mouseLock = new CheckBox();
    readonly System.Windows.Forms.Timer mouseTimer = new System.Windows.Forms.Timer();
    readonly HelperLink helper = new HelperLink();
    readonly MouseReader reader;
    readonly ManualResetEvent inFront = new ManualResetEvent(false);
    volatile bool held, rightTurn;
    volatile int settleUntil;
    int strikes;
    Point center;
    bool inside, caged, gameLock, paused, pausedByMenu;
    int helperTries, helperWait;
    Point heldAt;
    string notice = "";
    DateTime noticeUntil;
    DateTime connectedSince;
    readonly Button connect = new Button();
    bool wasConnected;
    RdpEvents events = new RdpEvents();
    AxHost.ConnectionPointCookie cookie;
    bool closingNow;

    public MainForm()
    {
        Text = "Second Desktop";
        ClientSize = new Size(1280, 760);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch (Exception) { }

        var bar = new Panel { Dock = DockStyle.Top, Height = 62, BackColor = Color.FromArgb(32, 32, 36) };
        connect.SetBounds(8, 6, 130, 28);
        connect.Text = "Connect";
        connect.BackColor = Color.White;
        connect.Click += delegate { Connect(); };
        var off = new Button { Text = "Close desktop 2", BackColor = Color.White };
        off.SetBounds(146, 6, 130, 28);
        off.Click += delegate { LogOff(); };
        copyPaste.SetBounds(10, 37, 270, 22);
        copyPaste.Text = "Copy and paste between desktops";
        copyPaste.ForeColor = Color.White;
        copyPaste.Click += delegate
        {
            if (wasConnected) MessageBox.Show(this, "This starts the next time you connect. Your macro keeps running now.", Text);
        };
        mouseLock.SetBounds(290, 37, 220, 22);
        mouseLock.Text = "Keep mouse inside (F8)";
        mouseLock.ForeColor = Color.White;
        mouseLock.AutoCheck = false;
        mouseLock.Click += delegate { SwitchInside(); };
        status.SetBounds(290, 2, 970, 34);
        status.ForeColor = Color.White;
        status.TextAlign = ContentAlignment.MiddleLeft;
        bar.Controls.Add(connect);
        bar.Controls.Add(off);
        bar.Controls.Add(copyPaste);
        bar.Controls.Add(mouseLock);
        bar.Controls.Add(status);

        ((ISupportInitialize)rdp).BeginInit();
        rdp.Dock = DockStyle.Fill;
        Controls.Add(rdp);
        Controls.Add(bar);
        ((ISupportInitialize)rdp).EndInit();

        timer.Interval = 1000;
        timer.Tick += delegate { UpdateStatus(); };
        Shown += delegate { Connect(); timer.Start(); };
        FormClosing += OnClosing;

        // F8 only belongs to this window while it is in front, so other games keep their F8.
        // Nothing here runs while the window is behind other windows.
        Activated += delegate { Native.RegisterHotKey(Handle, 1, 0, (uint)Keys.F8); mouseTimer.Start(); inFront.Set(); };
        Deactivate += delegate { Native.UnregisterHotKey(Handle, 1); mouseTimer.Stop(); inFront.Reset(); rightTurn = false; FreeAll(); };
        FormClosed += delegate { FreeAll(); };
        mouseTimer.Interval = 15;
        mouseTimer.Tick += delegate { WatchMouse(true); };
        helper.CursorAt += delegate(int x, int y) { OnMain(delegate { FollowCursor(x, y); }); };
        helper.ShutdownStopped += delegate { OnMain(delegate { EndDesktop2(); }); };

        LoadChoices();
        copyPaste.CheckedChanged += delegate { SaveChoices(); };
        helper.Start();
        reader = new MouseReader(delegate(int dx, int dy) { if (held) helper.Move(dx, dy); });
        new Thread(WatchKeys) { IsBackground = true, Priority = ThreadPriority.AboveNormal }.Start();
    }

    void OnMain(MethodInvoker work)
    {
        try { BeginInvoke(work); }
        catch (InvalidOperationException) { } // The window is closing.
    }

    void Say(string text)
    {
        notice = text;
        noticeUntil = DateTime.UtcNow.AddSeconds(12);
        status.Text = text;
    }

    // ---- Mouse lock ----
    // Remote Desktop only sends WHERE the mouse is. Games that turn a camera need HOW FAR it moved.
    // While locked, the pointer stands still here and the movement goes to the helper on desktop 2.

    // Two different things:
    // gameLock = Shift Lock in Roblox. The pointer stands still and the camera turns. Follows the Shift key.
    // inside   = F8. The pointer moves as normal, but can not leave the picture of desktop 2.

    void FreeAll()
    {
        inside = pausedByMenu = false;
        paused = gameLock; // Roblox itself is still in Shift Lock.
        WatchMouse(false);
    }

    // F8, or a click on the checkbox.
    void SwitchInside()
    {
        if (!wasConnected) return;
        if (!paused && (inside || gameLock)) { FreeAll(); return; }
        if (!gameLock) inside = true;
        paused = pausedByMenu = false;
        rdp.Focus();
        if (inside) Say("The mouse stays inside. F8, Esc or Alt+Tab lets it out.");
        WatchMouse(true);
    }

    // Looks only at Shift, Esc and the right mouse button, and only while this window is in front.
    // It has its own thread, so a busy picture can not delay it. Nothing is saved.
    void WatchKeys()
    {
        var keys = new[] { Keys.ShiftKey, Keys.Escape, Keys.RButton };
        var down = new bool[keys.Length];
        int asked = 0;
        while (true)
        {
            if (!inFront.WaitOne(0))
            {
                inFront.WaitOne();
                for (int i = 0; i < keys.Length; i++) down[i] = Native.IsDown(keys[i]);
            }
            for (int i = 0; i < keys.Length; i++)
            {
                bool isDown = Native.IsDown(keys[i]);
                if (isDown == down[i]) continue;
                down[i] = isDown;
                Keys key = keys[i];
                bool other = Native.IsDown(Keys.ControlKey) || Native.IsDown(Keys.Menu) || Native.IsDown(Keys.LWin);
                OnMain(delegate { KeyChanged(key, isDown, other); });
            }
            // Where does the game keep the pointer now? Often right after Shift, later only now and then.
            int now = Environment.TickCount;
            if (held && !rightTurn && now - asked >= (settleUntil - now > 0 ? 20 : 80))
            {
                asked = now;
                helper.AskCursor();
            }
            Thread.Sleep(5);
        }
    }

    void KeyChanged(Keys key, bool down, bool withOther)
    {
        if (Native.GetForegroundWindow() != Handle || !wasConnected) return;
        if (key == Keys.ShiftKey && down && !withOther)
        {
            // Roblox turns Shift Lock on and off the moment Shift goes down, so this does the same.
            gameLock = !gameLock;
            paused = pausedByMenu = false;
            strikes = 0;
            settleUntil = Environment.TickCount + 500;
            if (gameLock && !helper.Ready) Say("Mouse lock is not ready. " + helper.Problem);
        }
        if (key == Keys.Escape && down)
        {
            // Esc opens the game menu, which needs the pointer. Esc again closes it and locks again.
            if (!paused && (inside || gameLock)) paused = pausedByMenu = true;
            else if (pausedByMenu) paused = pausedByMenu = false;
        }
        if (key == Keys.RButton)
        {
            // Holding the right button on the picture turns the camera, so it locks until you let go.
            rightTurn = down && rdp.RectangleToScreen(rdp.ClientRectangle).Contains(Cursor.Position);
        }
        WatchMouse(true);
    }

    void WatchMouse(bool front)
    {
        if (front && (Native.GetForegroundWindow() != Handle || !wasConnected))
        {
            rightTurn = false;
            FreeAll();
            return;
        }
        bool locked = front && gameLock && !paused && helper.Ready;
        bool cage = front && inside && !paused;
        if (mouseLock.Checked != cage)
        {
            mouseLock.Checked = cage;
            if (!cage) noticeUntil = DateTime.MinValue;
        }

        if (!locked && !(front && rightTurn && helper.Ready))
        {
            LetGo();
            if (cage) Cursor.Clip = rdp.RectangleToScreen(rdp.ClientRectangle); // Windows forgets this now and then.
            else if (caged) Cursor.Clip = Rectangle.Empty;
            caged = cage;
            return;
        }
        if (!held) Hold(Cursor.Position);
        else Cursor.Clip = new Rectangle(heldAt, new Size(1, 1));
    }

    // The window can not reach into desktop 2, so Windows' own Task Scheduler starts the helper there.
    void WakeHelper()
    {
        if (helper.Ready) { helperTries = 0; helperWait = 0; return; }
        if (helperTries >= 40 || --helperWait > 0) return;
        uint id;
        if (!Native.WTSGetChildSessionId(out id) || id == 0 || id == uint.MaxValue) return;
        helperTries++;
        helperWait = 6; // seconds until the next try
        try { Program.StartHelperIn(id); helper.Problem = "Starting it now, try again in a few seconds."; }
        catch (Exception ex)
        {
            helper.Problem = "Open Second Desktop one time INSIDE desktop 2. (" + (ex.InnerException ?? ex).Message.Trim() + ")";
        }
    }

    void Hold(Point place)
    {
        Cursor.Clip = Rectangle.Empty;
        Cursor.Position = place;
        heldAt = place;
        Cursor.Clip = new Rectangle(place, new Size(1, 1));
        if (held) return;
        strikes = 0;
        center = place;
        settleUntil = Environment.TickCount + 500;
        held = Native.ReadMouse(reader.Window, true);
        if (!held) { Cursor.Clip = Rectangle.Empty; paused = true; Say("Windows would not lock the mouse."); }
    }

    void LetGo()
    {
        if (!held) return;
        held = false;
        Native.ReadMouse(reader.Window, false);
        Cursor.Clip = Rectangle.Empty;
    }

    // The helper tells where the pointer is on desktop 2, from 0 to 65535 in both directions.
    void FollowCursor(int x, int y)
    {
        if (!held || !gameLock || paused || rightTurn) return;
        Rectangle area = rdp.RectangleToScreen(rdp.ClientRectangle);
        var place = new Point(area.Left + Math.Min(area.Width - 1, (int)((long)x * area.Width / 65536)),
            area.Top + Math.Min(area.Height - 1, (int)((long)y * area.Height / 65536)));
        if (settleUntil - Environment.TickCount > 0)
        {
            // The game puts the pointer in its own middle. Go there at once.
            center = place;
            if (Math.Abs(place.X - heldAt.X) + Math.Abs(place.Y - heldAt.Y) > 2) Hold(place);
            return;
        }
        // A game in Shift Lock keeps the pointer still. Does it wander off? Then the game is not locked, so let go.
        bool away = Math.Abs(place.X - center.X) > area.Width / 12 || Math.Abs(place.Y - center.Y) > area.Height / 12;
        strikes = away ? strikes + 1 : 0;
        if (strikes < 3) return;
        gameLock = false;
        LetGo();
        Cursor.Position = place;
        WatchMouse(true);
    }

    // Remembers the copy and paste checkbox in settings.txt next to the program. Nothing else is saved.
    static string ChoicesFile { get { return Path.Combine(Application.StartupPath, "settings.txt"); } }

    void LoadChoices()
    {
        try
        {
            string text = File.Exists(ChoicesFile) ? File.ReadAllText(ChoicesFile) : "";
            copyPaste.Checked = text.Contains("copypaste=on");
        }
        catch (Exception) { }
    }

    void SaveChoices()
    {
        try
        {
            File.WriteAllText(ChoicesFile, "copypaste=" + (copyPaste.Checked ? "on" : "off") + Environment.NewLine);
        }
        catch (Exception) { }
    }

    void Connect()
    {
        try
        {
            dynamic client = rdp.Ocx;
            if ((int)client.Connected != 0) return;
            if (PinOnly() && MessageBox.Show(this, "This PC is set to sign in with PIN only. Desktop 2 needs your Windows password.\n\n"
                + "1. Open Settings > Accounts > Sign-in options\n"
                + "2. Turn off \"For improved security, only allow Windows Hello sign-in\"\n"
                + "3. Lock the PC and sign in one time with your password\n\nTry to connect anyway?",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes)
            {
                status.Text = "Not connected. Turn off PIN only, then press Connect.";
                return;
            }

            var extended = (IRdpExtendedSettings)rdp.Ocx;
            object yes = true;
            // This makes Windows open the local extra desktop. It can not connect to another PC.
            extended.PutProperty("ConnectToChildSession", ref yes);

            client.Server = "localhost";
            client.UserName = Environment.MachineName + "\\" + Environment.UserName;
            client.DesktopWidth = 1920;
            client.DesktopHeight = 1080;
            client.ColorDepth = 32;
            dynamic settings = client.AdvancedSettings7;
            settings.SmartSizing = true;
            settings.EnableCredSspSupport = true;
            settings.RedirectDrives = false;
            settings.RedirectPrinters = false;
            settings.RedirectClipboard = copyPaste.Checked; // Off unless the user turns it on.
            settings.RedirectSmartCards = false;
            settings.RedirectPorts = false;
            // Both desktops are on this PC, so packing the picture only wastes processor time.
            // 1 = no wallpaper, 2 = no moving window contents, 4 = no menu animations, 32 = no mouse shadow.
            try { settings.Compress = 0; settings.PerformanceFlags = 1 | 2 | 4 | 32; }
            catch (Exception) { }
            // The mouse helper starts one time when Windows opens desktop 2. It is not left as an auto start.
            uint open;
            if (!Native.WTSGetChildSessionId(out open) || open == 0 || open == uint.MaxValue) Program.StartHelperNextTime(true);
            // Normal picture by default. "SecondDesktop.exe --fast" tries the graphics speed-up.
            if (Program.Fast)
                foreach (string name in new[] { "EnableFrameBufferRedirection", "EnableHardwareMode" })
                {
                    try { object on = true; extended.PutProperty(name, ref on); }
                    catch (COMException) { }
                }
            wasConnected = false;
            events.Reason = -1; events.Fatal = -1; events.Logon = 0;
            if (cookie == null)
            {
                try { cookie = new AxHost.ConnectionPointCookie(rdp.Ocx, events, typeof(IRdpEvents)); }
                catch (Exception) { } // We only lose the detailed reason.
            }
            status.Text = "Connecting...";
            client.Connect();
        }
        catch (Exception ex)
        {
            status.Text = "Could not connect: " + ex.Message;
        }
    }

    void UpdateStatus()
    {
        try
        {
            dynamic client = rdp.Ocx;
            int state = (int)client.Connected; // 0 = off, 1 = on, 2 = connecting
            connect.Enabled = state == 0;
            KeepAwake(state == 1);
            if (state == 1)
            {
                if (!wasConnected) { connectedSince = DateTime.UtcNow; helperTries = 0; helperWait = 0; }
                wasConnected = true;
                WakeHelper();
                var time = DateTime.UtcNow - connectedSince;
                if (DateTime.UtcNow < noticeUntil) { status.Text = notice; return; }
                status.Text = "Connected for " + (int)time.TotalHours + "h " + time.Minutes + "m. The PC stays awake. You can put other windows on top.";
            }
            else if (state == 2) status.Text = "Connecting...";
            else if (wasConnected || status.Text.StartsWith("Disconnected"))
            {
                wasConnected = false;
                status.Text = "Disconnected. Press Connect to open it again.";
            }
            else if (status.Text == "Connecting...")
                status.Text = Why(client);
        }
        catch (Exception ex) { status.Text = ex.Message; }
    }

    string Why(dynamic client)
    {
        int extended = (int)client.ExtendedDisconnectReason;
        string words = "";
        try { words = (string)client.GetErrorDescription((uint)Math.Max(events.Reason, 0), (uint)extended); }
        catch (Exception) { }
        return "Not connected. Code " + events.Reason + "/" + extended + "/" + events.Logon + "/" + events.Fatal
            + "  |  " + Checks() + "\n" + (words ?? "").Replace("\r", " ").Replace("\n", " ");
    }

    // Only reads settings. It changes nothing.
    static string Checks()
    {
        object edition = Read(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "EditionID");
        object deny = Read(@"SYSTEM\CurrentControlSet\Control\Terminal Server", "fDenyTSConnections");
        return "Windows " + (edition ?? "?") + ", PIN only: " + (PinOnly() ? "YES" : "no")
            + ", Remote Desktop: " + (deny is int && (int)deny == 0 ? "on" : "off");
    }

    static bool PinOnly()
    {
        object hello = Read(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\PasswordLess\Device", "DevicePasswordLessBuildVersion");
        return hello is int && (int)hello == 2;
    }

    static object Read(string path, string name)
    {
        try { using (var key = Registry.LocalMachine.OpenSubKey(path)) return key == null ? null : key.GetValue(name); }
        catch (Exception) { return null; }
    }

    // Stops the PC from sleeping while desktop 2 is open. Ends when this program closes.
    static void KeepAwake(bool on)
    {
        const uint Continuous = 0x80000000, System = 0x00000001;
        Native.SetThreadExecutionState(on ? Continuous | System : Continuous);
    }

    // The minimize button would freeze the picture and stop the macro,
    // so it puts this window behind the others instead.
    protected override void WndProc(ref Message m)
    {
        const int SysCommand = 0x0112, Minimize = 0xF020, HotKey = 0x0312;
        if (m.Msg == HotKey) { SwitchInside(); return; }
        if (m.Msg == SysCommand && wasConnected && ((int)(m.WParam.ToInt64() & 0xFFF0)) == Minimize)
        {
            SendToBack();
            return;
        }
        base.WndProc(ref m);
    }

    // Someone chose Shut down on desktop 2 and it was stopped. Close only desktop 2.
    void EndDesktop2()
    {
        uint id;
        if (!Native.WTSGetChildSessionId(out id) || id == 0 || id == uint.MaxValue || id == (uint)Process.GetCurrentProcess().SessionId) return;
        Native.WTSLogoffSession(IntPtr.Zero, id, false);
        Say("Desktop 2 is closed. The PC stays on.");
    }

    void LogOff()
    {
        uint id;
        if (!Native.WTSGetChildSessionId(out id) || id == 0 || id == uint.MaxValue || id == (uint)Process.GetCurrentProcess().SessionId)
        {
            status.Text = "Desktop 2 is not open.";
            return;
        }
        if (MessageBox.Show(this, "This closes every program on desktop 2. Continue?", Text,
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        if (!Native.WTSLogoffSession(IntPtr.Zero, id, false))
            status.Text = "Windows could not close it: " + new Win32Exception(Marshal.GetLastWin32Error()).Message;
    }

    void OnClosing(object sender, FormClosingEventArgs e)
    {
        if (closingNow || e.CloseReason != CloseReason.UserClosing) return;
        try
        {
            dynamic client = rdp.Ocx;
            if ((int)client.Connected == 0) return;
            if (MessageBox.Show(this, "The macro will stop working if you close this window. Close it?", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) { e.Cancel = true; return; }
            closingNow = true;
            client.Disconnect();
        }
        catch (Exception) { }
    }
}

static class Native
{
    [DllImport("wtsapi32.dll", SetLastError = true)]
    public static extern bool WTSEnableChildSessions([MarshalAs(UnmanagedType.Bool)] bool enable);
    [DllImport("wtsapi32.dll", SetLastError = true)]
    public static extern bool WTSIsChildSessionsEnabled([MarshalAs(UnmanagedType.Bool)] out bool enabled);
    [DllImport("wtsapi32.dll", SetLastError = true)]
    public static extern bool WTSGetChildSessionId(out uint id);
    [DllImport("wtsapi32.dll", SetLastError = true)]
    public static extern bool WTSLogoffSession(IntPtr server, uint id, [MarshalAs(UnmanagedType.Bool)] bool wait);
    [DllImport("kernel32.dll")]
    public static extern uint SetThreadExecutionState(uint flags);
    [DllImport("user32.dll")]
    public static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr window, int id);
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll", SetLastError = true)]
    static extern uint SendInput(uint count, MouseInput[] inputs, int size);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterRawInputDevices(RawDevice[] devices, uint count, uint size);
    [DllImport("user32.dll")]
    static extern uint GetRawInputData(IntPtr input, uint command, byte[] data, ref uint size, uint headerSize);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GetNamedPipeClientSessionId(IntPtr pipe, out uint session);
    [DllImport("kernel32.dll")]
    public static extern uint WTSGetActiveConsoleSessionId();
    [DllImport("kernel32.dll")]
    public static extern bool SetProcessShutdownParameters(uint level, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool ShutdownBlockReasonCreate(IntPtr window, string reason);

    [StructLayout(LayoutKind.Sequential)]
    struct MouseData { public int X, Y; public uint Data, Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)]
    struct MouseInput { public uint Type; public MouseData Mouse; } // Type 0 = mouse
    [StructLayout(LayoutKind.Sequential)]
    struct RawDevice { public ushort Page, Usage; public uint Flags; public IntPtr Window; }

    public static bool IsDown(Keys key) { return (GetAsyncKeyState((int)key) & 0x8000) != 0; }

    // Only the mouse, and only while it is locked. No keys are read this way.
    public static bool ReadMouse(IntPtr window, bool on)
    {
        const uint Remove = 0x01, InputSink = 0x100;
        var device = new RawDevice { Page = 1, Usage = 2, Flags = on ? InputSink : Remove, Window = on ? window : IntPtr.Zero };
        return RegisterRawInputDevices(new[] { device }, 1, (uint)Marshal.SizeOf(typeof(RawDevice)));
    }

    public static bool Movement(IntPtr handle, byte[] data, out int dx, out int dy)
    {
        dx = dy = 0;
        const int Header = 24; // 64-bit Windows. The build is always 64-bit.
        uint size = (uint)data.Length;
        uint got = GetRawInputData(handle, 0x10000003, data, ref size, Header);
        if (got == uint.MaxValue || got < Header + 24 || BitConverter.ToUInt32(data, 0) != 0) return false;
        if ((BitConverter.ToUInt16(data, Header) & 1) != 0) return false; // A tablet or touch screen, not a mouse.
        dx = BitConverter.ToInt32(data, Header + 12);
        dy = BitConverter.ToInt32(data, Header + 16);
        return dx != 0 || dy != 0;
    }

    public static void MoveMouse(int dx, int dy)
    {
        var move = new MouseInput[1];
        move[0].Mouse.X = dx;
        move[0].Mouse.Y = dy;
        move[0].Mouse.Flags = 0x0001;
        SendInput(1, move, Marshal.SizeOf(typeof(MouseInput)));
    }
}

// Reads how far the mouse moves while it is locked. It has its own thread, so the picture can not make it stutter.
class MouseReader : NativeWindow
{
    readonly Action<int, int> moved;
    readonly byte[] data = new byte[256];
    public IntPtr Window { get; private set; }

    public MouseReader(Action<int, int> moved)
    {
        this.moved = moved;
        using (var ready = new ManualResetEvent(false))
        {
            new Thread(delegate()
            {
                CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); // -3 = a window that only gets messages.
                Window = Handle;
                ready.Set();
                Application.Run();
            }) { IsBackground = true, Priority = ThreadPriority.AboveNormal }.Start();
            ready.WaitOne();
        }
    }

    protected override void WndProc(ref Message m)
    {
        const int Input = 0x00FF;
        int dx, dy;
        if (m.Msg == Input && Native.Movement(m.LParam, data, out dx, out dy)) moved(dx, dy);
        base.WndProc(ref m);
    }
}

// Messages between the window and the helper. Always 12 bytes: what, x, y. It never leaves this PC.
static class Link
{
    public const int Move = 1, AskCursor = 2, CursorAt = 3, ShutdownStopped = 4;
    public static string Name { get { return "SecondDesktop-" + WindowsIdentity.GetCurrent().User.Value; } }

    public static void Write(Stream stream, int what, int x, int y)
    {
        var data = new byte[12];
        BitConverter.GetBytes(what).CopyTo(data, 0);
        BitConverter.GetBytes(x).CopyTo(data, 4);
        BitConverter.GetBytes(y).CopyTo(data, 8);
        stream.Write(data, 0, data.Length);
        stream.Flush();
    }

    public static bool Read(Stream stream, byte[] data)
    {
        for (int have = 0; have < data.Length; )
        {
            int got = stream.Read(data, have, data.Length - have);
            if (got <= 0) return false;
            have += got;
        }
        return true;
    }
}

// The window's end of the link.
class HelperLink
{
    readonly object gate = new object();
    readonly AutoResetEvent work = new AutoResetEvent(false);
    volatile NamedPipeServerStream pipe;
    int moveX, moveY;
    bool ask;

    public volatile string Problem = "Wait a few seconds and try again.";
    public event Action<int, int> CursorAt;
    public event Action ShutdownStopped;
    public bool Ready { get { return pipe != null; } }

    public void Start()
    {
        new Thread(Listen) { IsBackground = true }.Start();
        new Thread(Send) { IsBackground = true, Priority = ThreadPriority.AboveNormal }.Start();
    }

    public void Move(int dx, int dy) { lock (gate) { moveX += dx; moveY += dy; } work.Set(); }
    public void AskCursor() { lock (gate) ask = true; work.Set(); }

    void Listen()
    {
        var data = new byte[12];
        while (true)
        {
            NamedPipeServerStream server = null;
            try
            {
                // Only this Windows user may connect.
                var rules = new PipeSecurity();
                rules.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));
                server = new NamedPipeServerStream(Link.Name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, rules);
                server.WaitForConnection();
                uint from, child;
                if (Native.GetNamedPipeClientSessionId(server.SafePipeHandle.DangerousGetHandle(), out from)
                    && Native.WTSGetChildSessionId(out child) && from == child)
                {
                    lock (gate) { moveX = moveY = 0; ask = false; }
                    pipe = server;
                    while (Link.Read(server, data))
                    {
                        int what = BitConverter.ToInt32(data, 0);
                        if (what == Link.CursorAt && CursorAt != null) CursorAt(BitConverter.ToInt32(data, 4), BitConverter.ToInt32(data, 8));
                        if (what == Link.ShutdownStopped && ShutdownStopped != null) ShutdownStopped();
                    }
                }
            }
            catch (Exception ex) { Problem = "(" + ex.Message.Trim() + ")"; }
            pipe = null;
            if (server != null) server.Dispose();
            Thread.Sleep(500);
        }
    }

    void Send()
    {
        while (true)
        {
            work.WaitOne();
            int x, y; bool cursor;
            lock (gate) { x = moveX; y = moveY; cursor = ask; moveX = moveY = 0; ask = false; }
            var target = pipe;
            if (target == null) continue;
            try
            {
                if (x != 0 || y != 0) Link.Write(target, Link.Move, x, y);
                if (cursor) Link.Write(target, Link.AskCursor, 0, 0);
            }
            catch (Exception) { }
        }
    }
}

// Runs on desktop 2. Moves the mouse there, and stops Shut down from turning off the whole PC.
class HelperForm : Form
{
    volatile NamedPipeClientStream pipe;
    bool stopped;

    public HelperForm()
    {
        // Windows only lets a visible window stop a shutdown, so it is tiny and outside the screen.
        Text = "Second Desktop helper";
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        SetBounds(-30000, -30000, 10, 10);
        Native.SetProcessShutdownParameters(0x3FF, 0); // Ask this program first, before the game closes.
        Load += delegate
        {
            Native.ShutdownBlockReasonCreate(Handle, "Press Cancel. Then only desktop 2 closes and the PC stays on.");
            new Thread(Work) { IsBackground = true, Priority = ThreadPriority.Highest }.Start();
        };
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override void WndProc(ref Message m)
    {
        const int QueryEnd = 0x0011, End = 0x0016;
        const long SignOut = 0x80000000L;
        if (m.Msg == QueryEnd && (m.LParam.ToInt64() & SignOut) == 0)
        {
            stopped = true;
            m.Result = IntPtr.Zero; // No
            return;
        }
        if (m.Msg == End && m.WParam == IntPtr.Zero && stopped)
        {
            stopped = false;
            var target = pipe;
            try { if (target != null) Link.Write(target, Link.ShutdownStopped, 0, 0); }
            catch (Exception) { }
        }
        base.WndProc(ref m);
    }

    void Work()
    {
        var data = new byte[12];
        while (true)
        {
            try
            {
                using (var client = new NamedPipeClientStream(".", Link.Name, PipeDirection.InOut, PipeOptions.Asynchronous))
                {
                    client.Connect(2000);
                    pipe = client;
                    while (Link.Read(client, data))
                    {
                        int what = BitConverter.ToInt32(data, 0);
                        if (what == Link.Move) Native.MoveMouse(BitConverter.ToInt32(data, 4), BitConverter.ToInt32(data, 8));
                        if (what != Link.AskCursor) continue;
                        Point at = Cursor.Position;
                        Size screen = Screen.PrimaryScreen.Bounds.Size;
                        Link.Write(client, Link.CursorAt, (int)(at.X * 65536L / screen.Width), (int)(at.Y * 65536L / screen.Height));
                    }
                }
            }
            catch (Exception) { }
            pipe = null;
            Thread.Sleep(1000);
        }
    }
}

static class Program
{
    public static bool Fast;

    static bool Enabled()
    {
        bool on;
        return Native.WTSIsChildSessionsEnabled(out on) && on;
    }

    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        if (args.Length == 1 && (args[0] == "--enable" || args[0] == "--disable"))
        {
            bool want = args[0] == "--enable";
            if (!want && !new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
                return RunAsAdmin("--disable") ? 0 : 1;
            if (!Native.WTSEnableChildSessions(want))
            {
                MessageBox.Show("Windows said no: " + new Win32Exception(Marshal.GetLastWin32Error()).Message, "Second Desktop");
                return 1;
            }
            if (!want) MessageBox.Show("The extra desktop is turned off.", "Second Desktop");
            return 0;
        }
        if (args.Length == 1 && (args[0] == "--install" || args[0] == "--uninstall"))
        {
            try { Shortcuts(args[0] == "--install"); return 0; }
            catch (Exception ex) { MessageBox.Show("Could not change the shortcuts: " + ex.Message, "Second Desktop"); return 1; }
        }
        Fast = args.Length == 1 && args[0] == "--fast";
        bool asHelper = args.Length == 1 && args[0] == "--helper";
        if (OnDesktop2())
        {
            // On desktop 2 this program is only the mouse helper.
            bool only;
            using (new Mutex(true, @"Local\SecondDesktopHelper", out only))
            {
                if (!asHelper) MessageBox.Show("Mouse lock is ready.", "Second Desktop");
                if (only) Application.Run(new HelperForm());
            }
            return 0;
        }
        if (asHelper) return 0; // Not needed on the normal desktop.
        if (!Enabled())
        {
            if (MessageBox.Show("The extra desktop in Windows is off. Turn it on now?\n\nWindows will ask for permission once.",
                "Second Desktop", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 1;
            if (!RunAsAdmin("--enable") || !Enabled())
            {
                MessageBox.Show("Could not turn it on. This Windows version may not support it.", "Second Desktop");
                return 1;
            }
        }
        bool first;
        using (new Mutex(true, @"Local\SecondDesktopWindow", out first))
        {
            if (!first)
            {
                MessageBox.Show("Second Desktop is already open. Look behind your other windows.", "Second Desktop");
                return 1;
            }
            Application.Run(new MainForm());
        }
        return 0;
    }

    static bool OnDesktop2()
    {
        // The normal desktop is the one that owns the real screen.
        return SystemInformation.TerminalServerSession
            || (uint)Process.GetCurrentProcess().SessionId != Native.WTSGetActiveConsoleSessionId();
    }

    const string TaskName = "Second Desktop mouse helper";

    // A task without a schedule. It only runs when this program asks, as the same user, without extra rights.
    public static void StartHelperIn(uint session)
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
        service.Connect();
        dynamic folder = service.GetFolder("\\");
        dynamic task = service.NewTask(0);
        task.RegistrationInfo.Description = "Lets Second Desktop move the mouse on desktop 2. It has no schedule.";
        task.Settings.DisallowStartIfOnBatteries = false;
        task.Settings.StopIfGoingOnBatteries = false;
        task.Settings.ExecutionTimeLimit = "PT0S"; // No time limit.
        task.Settings.MultipleInstances = 0; // The helper itself makes sure there is only one.
        task.Settings.Priority = 5; // Normal speed. Tasks are slow by default.
        dynamic action = task.Actions.Create(0);
        action.Path = Application.ExecutablePath;
        action.Arguments = "--helper";
        const int CreateOrUpdate = 6, AsThisUser = 3, UseSession = 4;
        dynamic ready = folder.RegisterTaskDefinition(TaskName, task, CreateOrUpdate, null, null, AsThisUser, null);
        ready.RunEx(null, UseSession, (int)session, null);
    }

    static void RemoveTask()
    {
        try
        {
            dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            service.Connect();
            service.GetFolder("\\").DeleteTask(TaskName, 0);
        }
        catch (Exception) { } // It was never made.
    }

    const string HelperKey = @"Software\Microsoft\Windows\CurrentVersion\RunOnce";

    // Windows runs this one time at the next sign-in and then removes it.
    public static void StartHelperNextTime(bool on)
    {
        try
        {
            using (var key = Registry.CurrentUser.CreateSubKey(HelperKey))
            {
                if (on) key.SetValue("SecondDesktopHelper", "\"" + Application.ExecutablePath + "\" --helper");
                else key.DeleteValue("SecondDesktopHelper", false);
            }
        }
        catch (Exception) { } // Only the mouse lock is missing then.
    }

    // One icon on the desktop, two in the Start menu.
    static void Shortcuts(bool add)
    {
        if (!add) { StartHelperNextTime(false); RemoveTask(); }
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string start = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        string exe = Application.ExecutablePath;
        string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        Shortcut(add, Path.Combine(desktop, "Second Desktop.lnk"), exe, "", exe);
        Shortcut(add, Path.Combine(start, "Second Desktop.lnk"), exe, "", exe);
        // Windows search can stay empty on desktop 2. This opens a list of all programs instead.
        Shortcut(add, Path.Combine(start, "Find programs.lnk"), explorer, "shell:AppsFolder", explorer);
    }

    static void Shortcut(bool add, string file, string target, string arguments, string icon)
    {
        if (!add) { File.Delete(file); return; }
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link = shell.CreateShortcut(file);
        link.TargetPath = target;
        link.Arguments = arguments;
        link.WorkingDirectory = Path.GetDirectoryName(target);
        link.IconLocation = icon + ",0";
        link.Save();
    }

    static bool RunAsAdmin(string argument)
    {
        try
        {
            var start = new ProcessStartInfo(Application.ExecutablePath, argument) { UseShellExecute = true, Verb = "runas" };
            using (var process = Process.Start(start)) { process.WaitForExit(); return process.ExitCode == 0; }
        }
        catch (Win32Exception) { return false; } // The user pressed No.
    }
}
