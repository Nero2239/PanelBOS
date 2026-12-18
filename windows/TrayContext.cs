namespace PhoneBox;

sealed class TrayContext : ApplicationContext
{
    readonly Controller controller;
    readonly Pairing pairing;
    readonly UsbMicrophone microphone;
    readonly SpotifyLibrary spotify;
    readonly EventWaitHandle openRequested;
    readonly NotifyIcon tray;
    readonly ContextMenuStrip menu = new();
    readonly ToolStripMenuItem autostart = new("Iniciar con Windows");
    readonly System.Windows.Forms.Timer requests = new() { Interval = 200 };
    EditorForm? editor;

    public TrayContext(Controller controller, Pairing pairing, EventWaitHandle openRequested, UsbMicrophone microphone, SpotifyLibrary spotify)
    {
        this.controller = controller;
        this.pairing = pairing;
        this.microphone = microphone;
        this.spotify = spotify;
        this.openRequested = openRequested;
        menu.Items.Add("Abrir editor", null, (_, _) => ShowEditor());
        menu.Items.Add(autostart);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Salir", null, (_, _) => Quit());
        autostart.Click += (_, _) => ChangeStartup();
        menu.Opening += (_, _) => UpdateStartup();

        tray = new NotifyIcon
        {
            Icon = AppIcon(SystemInformation.SmallIconSize), Text = "Stream Deck", ContextMenuStrip = menu, Visible = true
        };
        tray.DoubleClick += (_, _) => ShowEditor();
        requests.Tick += (_, _) =>
        {
            if (openRequested.WaitOne(0)) ShowEditor();
        };
        requests.Start();
    }

    internal static Icon AppIcon(Size size)
    {
        using var stream = typeof(TrayContext).Assembly.GetManifestResourceStream("phonebox.ico")!;
        return new Icon(stream, size);
    }

    void ShowEditor()
    {
        if (editor is null || editor.IsDisposed)
        {
            editor = new EditorForm(controller, pairing, microphone, spotify);
            editor.FormClosed += (_, _) => editor = null;
        }
        if (editor.WindowState == FormWindowState.Minimized) editor.WindowState = FormWindowState.Normal;
        if (!editor.Visible) editor.Show();
        if (!IsWindowVisible(editor.Handle)) ShowWindow(editor.Handle, 5);
        editor.Activate();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr window);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr window, int command);

    void UpdateStartup()
    {
        try
        {
            autostart.Checked = StartupRegistration.Enabled;
            autostart.Enabled = true;
        }
        catch (Exception ex) when (StartupRegistration.IsUnavailable(ex))
        {
            autostart.Checked = false;
            autostart.Enabled = false;
        }
    }

    void ChangeStartup()
    {
        try
        {
            StartupRegistration.Enabled = !autostart.Checked;
            UpdateStartup();
        }
        catch (Exception ex) when (StartupRegistration.IsUnavailable(ex))
        {
            MessageBox.Show("Windows no permitió cambiar el inicio automático. " + ex.Message,
                "Stream Deck", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    void Quit()
    {
        if (editor?.ConfirmExit() == false) return;
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            requests.Dispose();
            if (editor is { IsDisposed: false }) editor.Dispose();
            tray.Visible = false;
            tray.Dispose();
            menu.Dispose();
        }
        base.Dispose(disposing);
    }
}
