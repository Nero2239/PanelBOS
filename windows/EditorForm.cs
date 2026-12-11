namespace PhoneBox;

// Editor nativo. Trabaja sobre una copia de los perfiles y la aplica al pulsar Guardar.
sealed class EditorForm : Form
{
    static readonly string[] ProfileNames = ["Escritorio", "OBS", "Discord", "Spotify"];
    static readonly Dictionary<string, string> IconNames = new()
    {
        ["minus"] = "Menos", ["plus"] = "Más", ["speaker"] = "Altavoz", ["globe"] = "Globo", ["folder"] = "Carpeta",
        ["obs"] = "OBS", ["layers"] = "Capas", ["mic"] = "Micrófono", ["record"] = "Grabación", ["bolt"] = "Rayo",
        ["star"] = "Estrella", ["play"] = "Reproducir", ["discord"] = "Discord", ["headphones"] = "Auriculares",
        ["camera"] = "Cámara", ["hangup"] = "Colgar", ["spotify"] = "Spotify", ["back"] = "Anterior",
        ["next"] = "Siguiente", ["pause"] = "Pausa"
    };

    sealed record Choice(string Value, string Text)
    {
        public override string ToString() => Text;
    }

    readonly Controller controller;
    readonly Pairing pairing;
    readonly ComboBox profile = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
    readonly TableLayoutPanel canvas = new() { Dock = DockStyle.Fill, ColumnCount = 2, AutoScroll = true, Padding = new Padding(4) };
    readonly Dictionary<string, EditorTheme.Tile> tiles = new(StringComparer.Ordinal);
    readonly TableLayoutPanel details = new() { Dock = DockStyle.Fill, AutoScroll = true, ColumnCount = 2 };
    readonly Label status = new() { Dock = DockStyle.Bottom, AutoEllipsis = true, Height = 30, Padding = new Padding(10, 6, 10, 0) };
    readonly Label obsStatus = new() { AutoSize = true };
    readonly Label adbStatus = new() { AutoSize = true, MaximumSize = new Size(640, 0) };
    readonly Button add, remove, up, down, test, discard, save;
    readonly System.Windows.Forms.Timer countdown = new() { Interval = 1000 };
    readonly System.Windows.Forms.Timer refresh = new() { Interval = 2000 };
    Settings draft;
    ObsCatalog catalog = new([], []);
    string selected = "";
    bool dirty;
    int seconds;
    PanelButton? testing;

    public EditorForm(Controller controller, Pairing pairing, UsbMicrophone microphone)
    {
        this.controller = controller;
        this.pairing = pairing;
        draft = controller.Config;
        Text = "Stream Deck · Editor";
        Icon = TrayContext.AppIcon(SystemInformation.IconSize);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(900, 580);
        MinimumSize = new Size(830, 540);
        BackColor = EditorTheme.Deep;
        ForeColor = EditorTheme.Ice;
        StartPosition = FormStartPosition.CenterScreen;

        add = MakeButton("Nuevo", AddButton);
        remove = MakeButton("Eliminar", RemoveButton);
        up = MakeButton("Subir", () => Reorder(-1));
        down = MakeButton("Bajar", () => Reorder(1));
        test = MakeButton("Probar", StartTest);
        discard = MakeButton("Descartar cambios", Discard);
        save = MakeButton("Guardar y sincronizar", async () => await SaveProfiles());

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(ButtonsPage());
        tabs.TabPages.Add(PhonePage());
        tabs.TabPages.Add(ObsPage());
        tabs.TabPages.Add(WindowsPage());
        tabs.TabPages.Add(new MicrophonePage(microphone));
        var heading = new EditorTheme.Header
        {
            Dock = DockStyle.Top, Height = 52, Padding = new Padding(15, 0, 0, 0),
            Text = "Stream Deck   ·   Editor de Windows   ·   USB", TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font(Font.FontFamily, 14, FontStyle.Bold), ForeColor = EditorTheme.Ice
        };
        Controls.Add(tabs);
        Controls.Add(status);
        Controls.Add(heading);
        EditorTheme.Apply(this);
        EditorTheme.Tabs(tabs);

        profile.Items.AddRange(ProfileNames);
        profile.SelectedIndexChanged += (_, _) => { selected = ""; Reload(); };
        countdown.Tick += async (_, _) => await TestTick();
        refresh.Tick += (_, _) => ShowStatus();
        FormClosing += HideOnClose;
        profile.SelectedIndex = 0;
        ShowStatus();
        refresh.Start();
        Say("Los cambios llegan al teléfono al pulsar Guardar. Puedes cerrar el editor y seguir usando el panel.");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { countdown.Dispose(); refresh.Dispose(); }
        base.Dispose(disposing);
    }

    // ---- Pestañas

    TabPage ButtonsPage()
    {
        var page = new TabPage("Botones y atajos") { Padding = new Padding(8) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var top = Row(new Label { Text = "Perfil", AutoSize = true, Margin = new Padding(3, 8, 6, 0) }, profile);
        layout.Controls.Add(top, 0, 0);
        layout.SetColumnSpan(top, 2);
        canvas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        canvas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.Controls.Add(canvas, 0, 1);
        layout.Controls.Add(details, 1, 1);
        layout.Controls.Add(Row(add, remove, up, down), 0, 2);
        var commands = Row(save, discard, test);
        commands.FlowDirection = FlowDirection.RightToLeft;
        commands.Dock = DockStyle.Fill;
        layout.Controls.Add(commands, 1, 2);
        page.Controls.Add(layout);
        return page;
    }

    TabPage PhonePage()
    {
        var code = new TextBox { ReadOnly = true, Width = 160, Font = new Font(FontFamily.GenericMonospace, 18) };
        var expires = new Label { AutoSize = true, Text = "Cada código sirve para un enlace y vence en cinco minutos." };
        var generate = MakeButton("Generar código", () =>
        {
            Guarded(() =>
            {
                var created = pairing.NewCode();
                code.Text = created.Usb;
                expires.Text = $"Código de un solo uso. Vence a las {created.Expires.ToLocalTime():HH:mm}.";
            });
        });
        var copy = MakeButton("Copiar", () => { if (code.Text.Length > 0) Guarded(() => Clipboard.SetText(code.Text)); });
        var revoke = MakeButton("Revocar enlaces", () =>
        {
            if (MessageBox.Show(this, "¿Desvincular todos los teléfonos guardados?", "Stream Deck",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Guarded(() => { pairing.Revoke(); code.Text = ""; Say("Enlaces revocados."); });
        });
        var demo = MakeButton("Abrir demostración", () => Guarded(() => WindowsSystem.Open("browser")));
        return Page("Teléfono",
            new Label { AutoSize = true, Text = "USB · Detección automática con ADB · Puerto 43170" },
            adbStatus, Row(generate, revoke), Row(code, copy), expires, demo);
    }

    TabPage ObsPage()
    {
        var port = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = Math.Clamp(draft.ObsPort, 1, 65535), Width = 100 };
        var password = new TextBox { UseSystemPasswordChar = true, MaxLength = 256, Width = 260, Text = draft.ObsPassword };
        var connect = MakeButton("Guardar conexión", async () =>
        {
            try
            {
                var current = controller.Config;
                await controller.Save(current with { ObsPort = (int)port.Value, ObsPassword = password.Text });
                Say("Conexión con OBS guardada.");
                await LoadCatalog();
            }
            catch (Exception ex) when (SaveFailure(ex)) { Warn(ex.Message); }
        });
        var update = MakeButton("Actualizar destinos", async () => await LoadCatalog());
        return Page("OBS",
            obsStatus,
            new Label { AutoSize = true, Text = "Puerto local" }, port,
            new Label { AutoSize = true, Text = "Contraseña" }, password,
            Row(connect, update),
            new Label { AutoSize = true, Text = "Habilita el servidor WebSocket en Herramientas de OBS." });
    }

    TabPage WindowsPage()
    {
        var start = new CheckBox { AutoSize = true, Text = "Iniciar con Windows" };
        void Update(object? sender, EventArgs args)
        {
            try { start.Checked = StartupRegistration.Enabled; }
            catch (Exception ex) when (StartupRegistration.IsUnavailable(ex))
            {
                start.Checked = false;
                Say("No se pudo consultar el inicio automático. " + ex.Message);
            }
        }
        start.Click += (_, _) =>
        {
            try { StartupRegistration.Enabled = start.Checked; }
            catch (Exception ex) when (StartupRegistration.IsUnavailable(ex))
            {
                Update(null, EventArgs.Empty);
                Warn("No se pudo cambiar el inicio automático. " + ex.Message);
            }
        };
        Update(null, EventArgs.Empty);
        Activated += Update;
        return Page("Windows", start,
            new Label { AutoSize = true, Text = "Stream Deck se ejecuta en la bandeja. Usa Salir en su menú para detenerlo." });
    }

    static TabPage Page(string title, params Control[] controls)
    {
        var page = new TabPage(title);
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoScroll = true, Padding = new Padding(16)
        };
        foreach (var control in controls)
        {
            control.Margin = new Padding(3, 3, 3, 9);
            flow.Controls.Add(control);
        }
        page.Controls.Add(flow);
        return page;
    }

    static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        row.Controls.AddRange(controls);
        return row;
    }

    static Button MakeButton(string text, Action click)
    {
        var button = new Button
        {
            Text = text, AutoSize = true, Padding = new Padding(6, 2, 6, 2), FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(41, 90, 123), ForeColor = EditorTheme.Ice
        };
        button.FlatAppearance.BorderColor = Color.FromArgb(122, 183, 208);
        button.Click += (_, _) => click();
        return button;
    }

    // ---- Borrador y lista

    PanelButton[] Buttons
    {
        get => profile.SelectedIndex switch { 1 => draft.Obs, 2 => draft.Discord, 3 => draft.Spotify, _ => draft.Desktop };
    }

    void SetButtons(PanelButton[] buttons)
    {
        draft = profile.SelectedIndex switch
        {
            1 => draft with { Obs = buttons },
            2 => draft with { Discord = buttons },
            3 => draft with { Spotify = buttons },
            _ => draft with { Desktop = buttons }
        };
        dirty = true;
    }

    PanelButton? Current => Buttons.FirstOrDefault(button => button.Id == selected);

    void Change(Func<PanelButton, PanelButton> edit)
    {
        SetButtons(Buttons.Select(button => button.Id == selected ? edit(button) : button).ToArray());
        if (Current is { } current && tiles.TryGetValue(current.Id, out var tile))
        {
            tile.Text = current.Name;
            tile.AccessibleName = current.Name;
            tile.Caption = IconNames.GetValueOrDefault(current.Icon, current.Icon);
            tile.Invalidate();
        }
        UpdateCommands();
    }

    // Mismos grupos y orden que el panel del teléfono.
    static string Group(string action) => action switch
    {
        _ when action.StartsWith("spotify-", StringComparison.Ordinal) => "Reproducción",
        "open" => "Programas",
        "hotkey" => "Atajos",
        "scene" => "Escenas",
        "mic" or "record" => "Micrófono y grabación",
        "discord-sound" => "Sonidos",
        _ when action.StartsWith("discord-", StringComparison.Ordinal) => "Llamada",
        _ => "Volumen"
    };

    void Reload()
    {
        canvas.SuspendLayout();
        foreach (var control in canvas.Controls.Cast<Control>().ToArray()) control.Dispose();
        tiles.Clear();
        canvas.Controls.Clear();
        canvas.RowStyles.Clear();
        var ordered = Buttons.GroupBy(button => Group(button.Action)).SelectMany(group => group).ToArray();
        if (!ordered.Any(button => button.Id == selected)) selected = ordered.FirstOrDefault()?.Id ?? "";
        var rows = (ordered.Length + 1) / 2;
        canvas.RowCount = rows + 1;
        for (var index = 0; index < rows; index++)
            canvas.RowStyles.Add(new RowStyle(SizeType.Absolute, 65));
        for (var index = 0; index < ordered.Length; index++)
        {
            var button = ordered[index];
            var tile = new EditorTheme.Tile
            {
                Dock = DockStyle.Fill, Margin = new Padding(4), Text = button.Name,
                Caption = IconNames.GetValueOrDefault(button.Icon, button.Icon),
                AccessibleName = button.Name, Selected = button.Id == selected
            };
            tile.Click += (_, _) =>
            {
                selected = button.Id;
                foreach (var (id, item) in tiles)
                {
                    item.Selected = id == selected;
                    item.Invalidate();
                }
                ShowDetails();
            };
            tiles.Add(button.Id, tile);
            canvas.Controls.Add(tile, index % 2, index / 2);
        }
        canvas.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var space = new Panel { Dock = DockStyle.Fill };
        canvas.Controls.Add(space, 0, rows);
        canvas.SetColumnSpan(space, 2);
        canvas.ResumeLayout();
        ShowDetails();
    }

    void UpdateCommands()
    {
        var current = Current;
        var group = current is null ? Array.Empty<PanelButton>() : Buttons.Where(button => Group(button.Action) == Group(current.Action)).ToArray();
        var position = current is null ? -1 : Array.FindIndex(group, button => button.Id == current.Id);
        add.Enabled = Buttons.Length < 48;
        remove.Enabled = current?.IsCustom == true;
        up.Enabled = position > 0;
        down.Enabled = position >= 0 && position < group.Length - 1;
        test.Enabled = testing is null && current is not null && current.Action is not ("record" or "discord-leave");
        save.Enabled = discard.Enabled = dirty;
    }

    void AddButton()
    {
        var button = new PanelButton("custom-" + Guid.NewGuid().ToString("N"), "Nuevo botón", "bolt", "hotkey", "")
            { Mode = "global" };
        SetButtons([.. Buttons, button]);
        selected = button.Id;
        Reload();
    }

    void RemoveButton()
    {
        if (Current is not { IsCustom: true } current) return;
        if (MessageBox.Show(this, $"¿Eliminar «{current.Name}»?", "Stream Deck", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes) return;
        SetButtons(Buttons.Where(button => button.Id != current.Id).ToArray());
        selected = "";
        Reload();
    }

    void Reorder(int step)
    {
        if (Current is not { } current) return;
        var buttons = Buttons.ToArray();
        var group = buttons.Where(button => Group(button.Action) == Group(current.Action)).ToList();
        var other = group.FindIndex(button => button.Id == current.Id) + step;
        if (other < 0 || other >= group.Count) return;
        var from = Array.FindIndex(buttons, button => button.Id == current.Id);
        var to = Array.FindIndex(buttons, button => button.Id == group[other].Id);
        (buttons[from], buttons[to]) = (buttons[to], buttons[from]);
        SetButtons(buttons);
        Reload();
    }

    // ---- Formulario del botón seleccionado

    void ShowDetails()
    {
        details.SuspendLayout();
        foreach (var control in details.Controls.Cast<Control>().ToArray()) control.Dispose();
        details.Controls.Clear();
        details.RowStyles.Clear();
        details.ColumnStyles.Clear();
        details.RowCount = 0;
        details.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        if (Current is { } button)
        {
            var name = new TextBox { Text = button.Name, MaxLength = 32 };
            name.TextChanged += (_, _) => Change(item => item with { Name = name.Text });
            Field("Nombre", name);
            Field("Icono", Combo(Controller.Icons.Select(key => new Choice(key, IconNames.GetValueOrDefault(key, key))),
                button.Icon, value => Change(item => item with { Icon = value })));
            if (button.IsCustom)
                Field("Acción", Combo([new("hotkey", "Enviar atajo"), new("open", "Abrir programa")], button.Action, value =>
                {
                    Change(item => item with { Action = value, Target = "", Mode = value == "hotkey" ? "global" : "", App = "" });
                    // Se reconstruye después de que el control termine de procesar su evento.
                    BeginInvoke(Reload);
                }));
            ActionFields(button);
        }
        details.RowCount++;
        details.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        EditorTheme.Apply(details);
        details.ResumeLayout();
        UpdateCommands();
    }

    void ActionFields(PanelButton button)
    {
        switch (button.Action)
        {
            case "open":
                ProgramFields(button);
                break;
            case "hotkey":
                ShortcutFields(button);
                var app = new TextBox { Text = button.App, MaxLength = 64 };
                app.TextChanged += (_, _) => Change(item => item with { App = app.Text.Trim() });
                Field("Aplicación", app);
                Field("", MakeButton("Elegir aplicación…", () =>
                {
                    if (PickFile("Programas de Windows (*.exe)|*.exe") is { } path)
                        app.Text = Path.GetFileNameWithoutExtension(path);
                }));
                Note("«Atajo global» envía las teclas sin cambiar de ventana; configura el mismo atajo en esa aplicación. " +
                    "«Ventana activa» las envía a lo que tengas delante; si escribes una aplicación, solo funciona cuando está al frente.");
                break;
            case "discord-mute":
            case "discord-deafen":
            case "discord-camera":
                ShortcutFields(button);
                Note(button.Action == "discord-camera"
                    ? "Sin un atajo que tu cliente de Discord reconozca, el botón aparece como no disponible en segundo plano."
                    : "Usa el mismo atajo en Discord → Ajustes de usuario → Atajos de teclado. Stream Deck no abre ni enfoca Discord.");
                break;
            case "discord-open":
                Field("Destino", Combo([new("voice", "Canal de voz activo"), new("window", "Ventana de Discord")],
                    button.Target, value => Change(item => item with { Target = value })));
                Note("Este es el único control de Discord que trae su ventana al frente.");
                break;
            case "discord-sound":
                var sound = new TextBox { Text = button.Target, ReadOnly = true, PlaceholderText = "Sin archivo" };
                Field("Sonido WAV", sound);
                Field("", Row(
                    MakeButton("Elegir WAV…", () =>
                    {
                        if (PickFile("Audio WAV (*.wav)|*.wav") is not { } path) return;
                        sound.Text = path;
                        Change(item => item with { Target = path });
                    }),
                    MakeButton("Quitar", () => { sound.Text = ""; Change(item => item with { Target = "" }); })));
                break;
            case "scene":
            case "mic":
                var found = button.Action == "scene" ? catalog.Scenes : catalog.AudioInputs;
                var choices = new List<Choice> { new("", "Sin configurar") };
                choices.AddRange(found.Select(value => new Choice(value, value)));
                if (button.Target.Length > 0 && !found.Contains(button.Target))
                    choices.Add(new(button.Target, button.Target + " (guardado)"));
                Field(button.Action == "scene" ? "Escena" : "Fuente de audio",
                    Combo(choices, button.Target, value => Change(item => item with { Target = value })));
                if (found.Length == 0) Note("Pulsa «Actualizar destinos» en la pestaña OBS para ver la lista.");
                break;
            default:
                Note("Este control tiene un destino fijo.");
                break;
        }
    }

    void ProgramFields(PanelButton button)
    {
        var program = new TextBox { ReadOnly = true, PlaceholderText = "Sin programa" };
        program.Text = button.Target switch
        {
            "browser" => "Demostración en el navegador",
            "explorer" => "Explorador de Windows",
            "obs" => "OBS (instalación estándar)",
            _ => button.Target
        };
        Field("Programa", program);
        Field("", MakeButton("Elegir ejecutable…", () =>
        {
            if (PickFile("Programas de Windows (*.exe)|*.exe") is not { } path) return;
            program.Text = path;
            Change(item => item with { Target = path });
        }));
    }

    void ShortcutFields(PanelButton button)
    {
        var shortcut = new ShortcutBox { Text = button.Target == "window" ? "" : button.Target };
        shortcut.TextChanged += (_, _) => Change(item => item with { Target = shortcut.Text });
        Field("Atajo", shortcut);
        Field("", MakeButton("Quitar atajo", () => shortcut.Text = ""));
        Field("Envío", Combo([new("global", "Atajo global de una aplicación"), new("active", "A la ventana activa")],
            button.Mode == "active" ? "active" : "global", value => Change(item => item with { Mode = value })));
    }

    void Field(string label, Control control)
    {
        var row = details.RowCount++;
        details.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        details.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(3, 8, 8, 3) }, 0, row);
        if (control is TextBox or ComboBox) control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        details.Controls.Add(control, 1, row);
    }

    void Note(string text)
    {
        var note = new Label { Text = text, AutoSize = true, MaximumSize = new Size(500, 0), ForeColor = SystemColors.GrayText };
        var row = details.RowCount++;
        details.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        details.Controls.Add(note, 0, row);
        details.SetColumnSpan(note, 2);
    }

    static ComboBox Combo(IEnumerable<Choice> choices, string value, Action<string> update)
    {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        combo.Items.AddRange(choices.Cast<object>().ToArray());
        combo.SelectedIndex = combo.Items.Cast<Choice>().ToList().FindIndex(choice => choice.Value == value);
        // El manejador se agrega después para no marcar cambios al cargar.
        combo.SelectedIndexChanged += (_, _) => { if (combo.SelectedItem is Choice choice) update(choice.Value); };
        return combo;
    }

    string? PickFile(string filter)
    {
        using var dialog = new OpenFileDialog { Filter = filter, CheckFileExists = true, RestoreDirectory = true };
        return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
    }

    // ---- Probar, guardar y cerrar

    async void StartTest()
    {
        if (Current is not { } button) return;
        testing = button;
        UpdateCommands();
        if (Hotkeys.HasShortcut(button))
        {
            // El editor está al frente: se da tiempo para cambiar a la ventana de destino.
            seconds = 3;
            Say($"Cambia a la ventana de destino. Se enviará en {seconds}…");
            countdown.Start();
        }
        else await RunTest();
    }

    async Task TestTick()
    {
        if (--seconds > 0)
        {
            Say($"Cambia a la ventana de destino. Se enviará en {seconds}…");
            return;
        }
        countdown.Stop();
        await RunTest();
    }

    async Task RunTest()
    {
        if (testing is not { } button) return;
        try { Say((await controller.Test(button)).Message); }
        catch (Exception ex) when (SaveFailure(ex)) { Say(ex.Message); }
        finally { testing = null; UpdateCommands(); }
    }

    async Task<bool> SaveProfiles()
    {
        try
        {
            save.Enabled = false;
            var next = controller.Config with
            {
                Desktop = draft.Desktop, Obs = draft.Obs, Discord = draft.Discord, Spotify = draft.Spotify
            };
            await controller.Save(next);
            draft = controller.Config;
            dirty = false;
            Say("Guardado. El teléfono se actualiza solo.");
            return true;
        }
        catch (Exception ex) when (SaveFailure(ex)) { Warn(ex.Message); return false; }
        finally { UpdateCommands(); }
    }

    void Discard()
    {
        draft = controller.Config;
        dirty = false;
        Reload();
        Say("Se restauró la configuración guardada.");
    }

    async Task LoadCatalog()
    {
        try
        {
            catalog = await controller.Catalog();
            Say($"{catalog.Scenes.Length} escenas y {catalog.AudioInputs.Length} fuentes de audio disponibles.");
            Reload();
        }
        catch (Exception ex) when (SaveFailure(ex)) { Say(ex.Message); }
    }

    void HideOnClose(object? sender, FormClosingEventArgs e)
    {
        if (e.CloseReason != CloseReason.UserClosing) return;
        e.Cancel = true;
        Hide();
    }

    public bool ConfirmExit()
    {
        if (!dirty) return true;
        const string question = "Hay cambios sin guardar. ¿Salir de Stream Deck y descartarlos?";
        return MessageBox.Show(Visible ? this : null, question, Text, MessageBoxButtons.YesNo,
            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }

    void ShowStatus()
    {
        var state = controller.Obs;
        obsStatus.Text = state.Connected ? "OBS conectado · " + (state.Scene ?? "Escena desconocida") : "OBS desconectado";
        adbStatus.Text = UsbConnection.Warning ?? "";
    }

    void Say(string message) => status.Text = message;

    void Warn(string message)
    {
        Say(message);
        MessageBox.Show(this, message, "Stream Deck", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    void Guarded(Action action)
    {
        try { action(); }
        catch (Exception ex) when (SaveFailure(ex)) { Warn(ex.Message); }
    }

    static bool SaveFailure(Exception ex) => ex is ArgumentException or ObsRejected or IOException or
        UnauthorizedAccessException or System.ComponentModel.Win32Exception or
        System.Runtime.InteropServices.ExternalException;
}
