namespace PhoneBox;

sealed class MicrophonePage : TabPage
{
    readonly UsbMicrophone microphone;
    readonly Label link = new() { AutoSize = true };
    readonly ProgressBar level = new() { Size = new Size(280, 20), AccessibleName = "Nivel del micrófono USB" };
    readonly Label virtualInput = new() { AutoSize = true };
    readonly Label diagnostics = new() { AutoSize = true };
    readonly Label warning = new() { AutoSize = true };
    readonly CheckBox listen = new() { Text = "Escucha de prueba", AutoSize = true };
    readonly System.Windows.Forms.Timer refresh = new() { Interval = 150 };

    internal MicrophonePage(UsbMicrophone microphone) : base("Micrófono USB")
    {
        this.microphone = microphone;
        var content = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoScroll = true, Padding = new Padding(16)
        };
        content.Controls.AddRange([
            new Label { AutoSize = true, Text = "En Android, abre Ajustes → Micrófono USB para iniciar." },
            link, level, diagnostics, virtualInput, listen, warning
        ]);
        Controls.Add(content);
        listen.Click += (_, _) =>
        {
            warning.Text = microphone.SetListen(listen.Checked) ? "" : "Windows no pudo abrir la salida de audio.";
        };
        refresh.Tick += (_, _) => UpdateStatus();
        refresh.Start();
        UpdateStatus();
    }

    void UpdateStatus()
    {
        var state = microphone.Status;
        link.Text = state.Active ? "Transmitiendo por USB" : "Sin transmisión";
        level.Value = state.Level;
        diagnostics.Text = $"Tramas recibidas: {state.Received} · omitidas: {state.Lost} · pausas ≥45 ms: {state.Delayed}";
        virtualInput.Text = microphone.VirtualInputStatus;
        listen.Checked = state.Listening;
        listen.Enabled = state.Active;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            refresh.Dispose();
            microphone.SetListen(false);
        }
        base.Dispose(disposing);
    }
}
