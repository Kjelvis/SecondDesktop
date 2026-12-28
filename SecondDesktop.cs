// SecondDesktop - opens the extra desktop that is built into Windows ("child session").
// No internet access, no saved passwords, no auto-update. Everything it does is in this file.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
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
        status.SetBounds(290, 4, 970, 54);
        status.ForeColor = Color.White;
        status.TextAlign = ContentAlignment.MiddleLeft;
        bar.Controls.Add(connect);
        bar.Controls.Add(off);
        bar.Controls.Add(copyPaste);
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
    }

    void Connect()
    {
        try
        {
            dynamic client = rdp.Ocx;
            if ((int)client.Connected != 0) return;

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
                if (!wasConnected) connectedSince = DateTime.UtcNow;
                wasConnected = true;
                var time = DateTime.UtcNow - connectedSince;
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
        object hello = Read(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\PasswordLess\Device", "DevicePasswordLessBuildVersion");
        object deny = Read(@"SYSTEM\CurrentControlSet\Control\Terminal Server", "fDenyTSConnections");
        return "Windows " + (edition ?? "?") + ", PIN only: " + (hello is int && (int)hello == 2 ? "YES" : "no")
            + ", Remote Desktop: " + (deny is int && (int)deny == 0 ? "on" : "off");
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
        const int SysCommand = 0x0112, Minimize = 0xF020;
        if (m.Msg == SysCommand && wasConnected && ((int)(m.WParam.ToInt64() & 0xFFF0)) == Minimize)
        {
            SendToBack();
            return;
        }
        base.WndProc(ref m);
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
        Fast = args.Length == 1 && args[0] == "--fast";
        if (SystemInformation.TerminalServerSession)
        {
            MessageBox.Show("Open this on your normal desktop, not on desktop 2.", "Second Desktop");
            return 1;
        }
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
