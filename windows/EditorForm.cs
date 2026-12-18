namespace PhoneBox;

// Editor nativo. Trabaja sobre una copia de los perfiles y la aplica al pulsar Guardar.
sealed class EditorForm : Form
{
    static readonly string[] ProfileNames = ["Escritorio", "OBS", "Discord", "Spotify", "Accesos rápidos"];
    static readonly Dictionary<string, string> IconNames = new()
    {
        ["minus"] = "Menos",
        ["plus"] = "Más",
        ["speaker"] = "Altavoz",
        ["globe"] = "Globo",
        ["folder"] = "Carpeta",
        ["obs"] = "OBS",
        ["layers"] = "Capas",
        ["mic"] = "Micrófono",
        ["record"] = "Grabación",
        ["bolt"] = "Rayo",
        ["star"] = "Estrella",
        ["play"] = "Reproducir",
        ["discord"] = "Discord",
        ["headphones"] = "Auriculares",
        ["camera"] = "Cámara",
        ["hangup"] = "Colgar",
        ["spotify"] = "Spotify",
        ["back"] = "Anterior",
        ["next"] = "Siguiente",
        ["pause"] = "Pausa", ["shuffle"] = "Aleatorio", ["repeat"] = "Repetir"
    };

    sealed record Choice(string Value, string Text)
    {
        public override string ToString() => Text;
    }

    readonly Controller controller;
    readonly Pairing pairing;
    readonly SpotifyLibrary spotify;
    readonly Label spotifyLink = new() { AutoSize = true };
    readonly ComboBox profile = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220, AccessibleName = "Perfil" };
    readonly Dictionary<string, EditorTheme.Tile> tiles = new(StringComparer.Ordinal);
    readonly Panel fields = new() { AutoScroll = true, BackColor = EditorTheme.Panel };
    readonly TableLayoutPanel details = new() { AutoSize = true, Dock = DockStyle.Top, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2 };
    readonly Label status = new() { Dock = DockStyle.Bottom, AutoEllipsis = true, Height = 30, Padding = new Padding(10, 6, 10, 0) };
    readonly Label obsStatus = new() { AutoSize = true };
    readonly Label adbStatus = new() { AutoSize = true, MaximumSize = new Size(640, 0) };
    readonly Button add, remove, up, down, test, discard, save;
    readonly System.Windows.Forms.Timer countdown = new() { Interval = 1000 };
    readonly System.Windows.Forms.Timer refresh = new() { Interval = 2000 };
    readonly System.Windows.Forms.Timer aero = new() { Interval = 100 };
    Settings draft;
    ObsCatalog catalog = new([], []);
    string selected = "";
    bool dirty;
    int pendingOperations;
    readonly List<Func<bool>> keepDraft = new();
    readonly Bitmap mascot = EditorTheme.LoadMascot();

    Button AsyncButton(string name, Func<Task> action) => MakeButton(name, async () =>
    {
        pendingOperations++;
        try { await action(); }
        finally { pendingOperations--; }
    });
    int seconds;
    PanelButton? testing;

    public EditorForm(Controller controller, Pairing pairing, UsbMicrophone microphone, SpotifyLibrary spotify)
    {
        this.controller = controller;
        this.pairing = pairing;
        this.spotify = spotify;
        mic = microphone;
        header.Mascot = capsule.Mascot = mascot;
        draft = controller.Config;
        Text = "Stream Deck · Editor";
        Font = new Font("Segoe UI", 9.75f);
        Icon = TrayContext.AppIcon(SystemInformation.IconSize);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Size = new Size(1340, 760);
        MinimumSize = new Size(1150, 680);
        BackColor = EditorTheme.Deep;
        ForeColor = EditorTheme.Ice;
        StartPosition = FormStartPosition.CenterScreen;

        add = MakeButton("Agregar acción", () => AddButton("hotkey"));
        ((EditorTheme.Tile)add).Dashed = true;
        ((EditorTheme.Tile)add).Compact = false;
        previous = MakeButton("‹", () => TurnPage(-1));
        next = MakeButton("›", () => TurnPage(1));
        previous.AccessibleName = "Página anterior";
        next.AccessibleName = "Página siguiente";
        remove = MakeButton("Eliminar", RemoveButton);
        up = MakeButton("Subir", () => Reorder(-1));
        down = MakeButton("Bajar", () => Reorder(1));
        test = MakeButton("Probar", StartTest);
        discard = MakeButton("Descartar cambios", Discard);
        save = AsyncButton("Guardar y sincronizar", async () => await SaveProfiles());

        ((EditorTheme.Tile)save).Green = true;
        BuildPages();
        EditorTheme.Apply(this);

        profile.Items.AddRange(ProfileNames);
        profile.SelectedIndexChanged += (_, _) =>
        {
            selected = "";
            Reload();
            Say(Quick ? "Accesos rápidos de Escritorio · Pulsa una acción de la biblioteca para añadirla o seleccionarla."
                : "Selecciona una acción para editarla. Usa Probar para ejecutarla.");
        };
        countdown.Tick += async (_, _) => await TestTick();
        refresh.Tick += (_, _) => ShowStatus();
        // Animar solo el encabezado. El lienzo y el inspector se pintan al cambiar.
        aero.Tick += (_, _) => header.Invalidate();
        Activated += (_, _) => UpdateTimers();
        Deactivate += (_, _) => aero.Stop();
        VisibleChanged += (_, _) => UpdateTimers();
        Resize += (_, _) => UpdateTimers();
        FormClosing += HideOnClose;
        profile.SelectedIndex = 0;
        Say("Selecciona una acción para editarla. Usa Probar para ejecutarla.");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { countdown.Dispose(); refresh.Dispose(); aero.Dispose(); icons.Dispose(); mascot.Dispose(); }
        base.Dispose(disposing);
    }

    // ---- Pestañas

    readonly EditorTheme.Surface header = new() { Header = true };
    readonly EditorTheme.Surface capsule = new() { Capsule = true, Title = "Nozomi" };
    readonly EditorTheme.Surface board = new() { Grid = true, Title = "Lienzo de acciones" };
    readonly EditorTheme.Surface inspector = new() { Title = "Inspector de acción" };
    readonly EditorTheme.Surface library = new() { Title = "Biblioteca de acciones" };
    readonly Panel host = new();
    readonly Panel catalogBar = new() { AutoScroll = true, BackColor = Color.Transparent };
    readonly EditorTheme.Tile preview = new() { Compact = true, Preview = true, TabStop = false, Cursor = Cursors.Default };
    readonly EditorIcons icons = new();
    readonly List<EditorTheme.Tile> nav = [], categories = [];
    readonly Label profileTitle = new() { Text = "Perfil", BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft };
    readonly Label pageNumber = new() { TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.Transparent };
    readonly Label micState = new() { BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleCenter };
    readonly UsbMicrophone mic;
    readonly Button previous, next;
    int category, pageIndex;
    int U(int value) => (int)Math.Round(value * DeviceDpi / 96d);

    void BuildPages()
    {
        Panel[] pages = [ButtonsPage(), PhonePage(), ObsPage(), new MicrophonePage(mic), SpotifyPage(), WindowsPage()];
        foreach (var page in pages)
        {
            var body = page;
            body.Dock = DockStyle.Fill;
            host.Controls.Add(body);
            body.Visible = nav.Count == 0;

            var tab = (EditorTheme.Tile)MakeButton(page.Text, () =>
            {
                for (int i = 0; i < nav.Count; i++)
                {
                    host.Controls[i]!.Visible = host.Controls[i] == body;
                    nav[i].Selected = host.Controls[i] == body;
                    nav[i].Invalidate();
                }
            });
            tab.Selected = nav.Count == 0;
            nav.Add(tab);
            header.Controls.Add(tab);
        }
        Controls.AddRange([header, host, status]);
        Resize += (_, _) => { if (WindowState != FormWindowState.Minimized) Arrange(); };
        Shown += (_, _) => Arrange();
        Arrange();
    }

    void Arrange()
    {
        int w = ClientSize.Width - U(20);
        header.SetBounds(U(10), U(6), w, U(80));
        host.SetBounds(U(10), U(94), w, ClientSize.Height - U(122));
        int start = Math.Min(U(440), w - U(760));
        int width = (w - start - U(14)) / Math.Max(1, nav.Count);
        for (int i = 0; i < nav.Count; i++)
            nav[i].SetBounds(start + i * width, U(19), width - U(7), U(42));
        var left = Math.Clamp(w * 23 / 100, U(220), U(310));
        int right = Math.Max(U(326), w / 4);
        int gap = U(10), height = host.Height - U(160);
        capsule.SetBounds(0, 0, left, host.Height);
        board.SetBounds(left + gap, 0, w - left - right - 2 * gap, height);
        inspector.SetBounds(w - right, 0, right, height);
        library.SetBounds(left + gap, height + gap, w - left - gap, host.Height - height - gap);
        profileTitle.Visible = board.Width > U(545);
        profileTitle.SetBounds(board.Width - U(335), U(5), U(43), U(27));
        profile.SetBounds(board.Width - U(292), U(7), U(150), U(25));
        previous.SetBounds(board.Width - U(132), U(4), U(36), U(30));
        pageNumber.SetBounds(board.Width - U(96), U(4), U(50), U(30));
        next.SetBounds(board.Width - U(46), U(4), U(36), U(30));
        preview.SetBounds(U(12), U(42), right - U(24), U(48));
        fields.SetBounds(U(13), U(96), right - U(26), height - U(255));
        int small = (right - U(24)) / 3;
        int y = height - U(155);
        up.SetBounds(U(12), y, small, U(34));
        down.SetBounds(U(12) + small, y, small, U(34));
        remove.SetBounds(U(12) + small * 2, y, small, U(34));
        test.SetBounds(U(12), y + U(35), small, U(34));
        discard.SetBounds(U(12) + small, y + U(35), small * 2, U(34));
        micState.SetBounds(U(12), y + U(70), right - U(24), U(26));
        save.SetBounds(U(12), height - U(56), right - U(24), U(45));
        for (int i = 0; i < categories.Count; i++)
            categories[i].SetBounds(U(12 + i * 117), U(39), U(114), U(33));
        catalogBar.SetBounds(U(12), U(75), library.Width - U(24), library.Height - U(84));
        ArrangeTiles();
    }

    void ArrangeTiles()
    {
        int gap = U(12);
        int side = Math.Min((board.Width - U(65)) / 4, (board.Height - U(81)) / 3);
        int x = (board.Width - 4 * side - 3 * gap) / 2;
        int y = U(37) + (board.Height - U(37) - 3 * side - 2 * gap) / 2;
        int i = 0;
        board.FirstSlot = new Rectangle(x, y, side, side);
        board.SlotGap = gap;
        board.Invalidate();
        foreach (var tile in tiles.Values.Cast<Button>().Append(add))
        {
            tile.SetBounds(x + i % 4 * (side + gap), y + i / 4 * (side + gap), side, side);
            i++;
        }
        int width = Math.Max(U(165), catalogBar.ClientSize.Width / Math.Max(1, catalogBar.Controls.Count));
        for (int j = 0; j < catalogBar.Controls.Count; j++)
            catalogBar.Controls[j]!.SetBounds(j * width, 0, width - U(6), U(width * catalogBar.Controls.Count > catalogBar.Width ? 46 : 62));
    }

    Panel ButtonsPage()
    {
        var page = new Panel { Text = "Botones y atajos" };
        var surface = new Panel { Dock = DockStyle.Fill, BackColor = EditorTheme.Deep };
        surface.Controls.AddRange([capsule, board, inspector, library]);
        page.Controls.Add(surface);
        board.Controls.AddRange([profileTitle, profile, previous, pageNumber, next, add]);
        fields.Controls.Add(details);
        inspector.Controls.AddRange([preview, fields, up, down, remove, test, discard, save, micState]);
        library.Controls.Add(catalogBar);
        foreach (string label in new[] { "Sistema", "Audio", "OBS", "Discord", "Spotify" })
        {
            int index = categories.Count;
            var tab = (EditorTheme.Tile)MakeButton(label, () => { category = index; Library(); ArrangeTiles(); });
            categories.Add(tab);
            library.Controls.Add(tab);
        }
        return page;
    }

    void Library()
    {
        foreach (var tab in categories)
        {
            tab.Selected = categories[category] == tab;
            tab.Invalidate();
        }
        catalogBar.AutoScrollPosition = Point.Empty;
        foreach (Control child in catalogBar.Controls.Cast<Control>().ToArray()) child.Dispose();
        void Entry(PanelButton item, Action select)
        {
            var tile = (EditorTheme.Tile)MakeButton(item.Name, select);
            tile.Shelf = true;
            tile.ActionItem = item;
            tile.Artwork = icons.Get(item);
            catalogBar.Controls.Add(tile);
        }
        if (category == 0)
        {
            if (!Quick) Entry(WhatsApp, () =>
            {
                profile.SelectedIndex = 0;
                selected = WhatsApp.Id;
                Reload();
            });
            if (Quick) foreach (var tool in Settings.Tools) Entry(tool, () => Link(tool));
            Entry(new("", "Abrir programa", "folder", "open", ""), () => AddButton("open"));
            Entry(new("", "Enviar atajo", "bolt", "hotkey", ""), () => AddButton("hotkey"));
        }
        var source = category switch { 2 => draft.Obs, 3 => draft.Discord, 4 => draft.Spotify, _ => draft.Desktop };
        foreach (var item in source.Where(b => (Quick || !b.IsCustom) &&
            (category >= 2 || (category == 0 ? b.Action == "open" : b.Action != "open"))))
        {
            Entry(item, () =>
            {
                if (Quick) { Link(item); return; }
                profile.SelectedIndex = Math.Max(0, category - 1);
                if (item.Hidden) SetButtons(Buttons.Select(b => b.Id == item.Id ? b with { Hidden = false } : b).ToArray());
                selected = item.Id;
                Reload();
            });
        }
    }

    Panel PhonePage()
    {
        var code = new TextBox { ReadOnly = true, Width = 160, Font = new Font(FontFamily.GenericMonospace, 18) };
        var codeExpiry = DateTimeOffset.MinValue;
        keepDraft.Add(() => code.TextLength > 0 && codeExpiry > DateTimeOffset.UtcNow);
        var expires = new Label { AutoSize = true, Text = "Cada código sirve para un enlace y vence en cinco minutos." };
        var generate = MakeButton("Generar código", () =>
        {
            Guarded(() =>
            {
                var created = pairing.NewCode();
                code.Text = created.Usb;
                codeExpiry = created.Expires;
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

    Panel ObsPage()
    {
        var port = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = Math.Clamp(draft.ObsPort, 1, 65535), Width = 100 };
        var password = new TextBox { UseSystemPasswordChar = true, MaxLength = 256, Width = 260, Text = draft.ObsPassword };
        keepDraft.Add(() => port.Value != controller.Config.ObsPort || password.Text != controller.Config.ObsPassword);
        var connect = AsyncButton("Guardar conexión", async () =>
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
        var update = AsyncButton("Actualizar destinos", async () => await LoadCatalog());
        return Page("OBS",
            obsStatus,
            new Label { AutoSize = true, Text = "Puerto local" }, port,
            new Label { AutoSize = true, Text = "Contraseña" }, password,
            Row(connect, update),
            new Label { AutoSize = true, Text = "Habilita el servidor WebSocket en Herramientas de OBS." });
    }

    Panel SpotifyPage()
    {
        var clientId = new TextBox { Text = spotify.ClientId, MaxLength = 32, Width = 345 };
        var device = new TextBox { Text = spotify.DeviceName, MaxLength = 120, Width = 345 };
        keepDraft.Add(() => clientId.Text != spotify.ClientId || device.Text != spotify.DeviceName);
        var callback = new TextBox { Text = spotify.RedirectUri, ReadOnly = true, Width = 345 };
        var connect = AsyncButton("Vincular Spotify", async () =>
        {
            try { await spotify.Begin(clientId.Text, device.Text); }
            catch (Exception ex) when (SaveFailure(ex)) { Warn(ex.Message); }
        });
        var unlink = AsyncButton("Desvincular", async () =>
        {
            try { await spotify.Unlink(); ShowStatus(); }
            catch (Exception ex) when (SaveFailure(ex)) { Warn(ex.Message); }
        });
        var dashboard = MakeButton("Abrir panel de desarrolladores de Spotify", () => Guarded(() =>
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://developer.spotify.com/dashboard")
                { UseShellExecute = true })));
        return Page("Spotify", spotifyLink,
            new Label { AutoSize = true, Text = "Client ID de tu aplicación de Spotify" }, clientId,
            new Label { AutoSize = true, Text = "Nombre de esta PC en el selector de dispositivos de Spotify" }, device,
            new Label { AutoSize = true, Text = "URI de redirección para registrar en Spotify" }, callback,
            Row(connect, unlink),
            new Label { AutoSize = true, Text = "Cómo vincular Spotify al teléfono" },
            dashboard,
            new Label { AutoSize = true, MaximumSize = new Size(620, 0), Text =
                "1. En el panel de desarrolladores, inicia sesión con tu cuenta Spotify Premium. Pulsa Create app, nómbrala PhoneBox y selecciona Web API si aparece." },
            new Label { AutoSize = true, MaximumSize = new Size(620, 0), Text =
                $"2. Copia {spotify.RedirectUri} en Redirect URI. Guarda y pega el Client ID de Settings en el campo de arriba." },
            new Label { AutoSize = true, MaximumSize = new Size(620, 0), Text =
                "3. Abre Spotify en esta PC. Copia el nombre de la PC tal como aparece en Conectar a un dispositivo. Pulsa Vincular Spotify y acepta en el navegador." },
            new Label { AutoSize = true, MaximumSize = new Size(620, 0), Text =
                "4. Conecta el teléfono por USB. En PhoneBox abre Spotify, pulsa Revisar vínculo si aparece y prueba Buscar o Mis playlists." },
            new Label { AutoSize = true, MaximumSize = new Size(620, 0), Text =
                "Si Spotify ya estaba vinculado, pulsa Vincular Spotify de nuevo para autorizar el historial de reproducciones." });
    }

    Panel WindowsPage()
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

    static Panel Page(string title, params Control[] controls)
    {
        var page = new Panel { Text = title };
        var flow = new EditorTheme.Flow
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(16)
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
        var button = new EditorTheme.Tile { Compact = true, Text = text, Width = Math.Max(124, TextRenderer.MeasureText(text, SystemFonts.MessageBoxFont).Width + 50), Height = 36 };
        button.Click += (_, _) => click();
        return button;
    }

    // ---- Borrador y lista

    int Limit => profile.SelectedIndex == 3 ? 50 : 48;
    bool Quick => profile.SelectedIndex == 4;
    bool Linked => Quick && draft.QuickAccess.Any(b => b.Id == selected && b.Action == "reference");

    void Link(PanelButton item)
    {
        if (!draft.QuickAccess.Any(b => b.Id == item.Id))
        {
            if (Buttons.Length >= 48) { Say("Máximo de 48 accesos rápidos."); return; }
            draft = draft with { QuickAccess = [.. draft.QuickAccess, Settings.Reference(item.Id)] };
            dirty = true;
        }
        selected = item.Id;
        Reload();
    }

    PanelButton[] Buttons
    {
        get => profile.SelectedIndex switch { 1 => draft.Obs, 2 => draft.Discord, 3 => draft.Spotify, 4 => draft.QuickButtons(), _ => draft.Desktop };
    }

    void SetButtons(PanelButton[] buttons)
    {
        draft = profile.SelectedIndex switch
        {
            1 => draft with { Obs = buttons },
            2 => draft with { Discord = buttons },
            3 => draft with { Spotify = buttons },
            4 => draft with { QuickAccess = buttons.Select(b => draft.QuickAccess.FirstOrDefault(
                q => q.Id == b.Id && q.Action == "reference") ?? b).ToArray() },
            _ => draft with { Desktop = buttons }
        };
        dirty = true;
    }

    static readonly PanelButton WhatsApp = new("android-whatsapp", "WhatsApp", "whatsapp", "android-whatsapp", "");
    bool LocalCard => profile.SelectedIndex == 0 && selected == WhatsApp.Id;
    PanelButton? Current => LocalCard ? WhatsApp : Buttons.FirstOrDefault(button => button.Id == selected);

    PanelButton[] Ordered()
    {
        var actions = Buttons.Where(b => Quick || !b.Hidden).ToList();
        if (profile.SelectedIndex == 0 && draft.WhatsAppVisible)
            actions.Insert(Math.Clamp(draft.WhatsAppPosition, 0, actions.Count), WhatsApp);
        return actions.ToArray();
    }

    void Change(Func<PanelButton, PanelButton> edit)
    {
        SetButtons(Buttons.Select(button => button.Id == selected ? edit(button) : button).ToArray());
        if (Current is { } current && tiles.TryGetValue(current.Id, out var tile))
        {
            PaintItem(tile, current);
            PaintItem(preview, current);
        }
        UpdateCommands();
    }

    void Reload()
    {
        board.SuspendLayout();
        foreach (var old in tiles.Values) old.Dispose();
        tiles.Clear();
        var ordered = Ordered();
        int index = Array.FindIndex(ordered, b => b.Id == selected);
        if (index < 0 && !LocalCard) selected = ordered.FirstOrDefault()?.Id ?? "";
        pageIndex = Math.Max(0, index) / 12;
        int pages = Math.Max(1, (ordered.Length + 11) / 12);
        pageNumber.Text = $"{pageIndex + 1} / {pages}";
        previous.Enabled = pageIndex > 0;
        next.Enabled = pageIndex + 1 < pages;
        foreach (var button in ordered.Skip(pageIndex * 12).Take(12))
        {
            var tile = new EditorTheme.Tile { AccessibleName = button.Name, Selected = button.Id == selected };
            PaintItem(tile, button);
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
            board.Controls.Add(tile);
        }
        add.Visible = tiles.Count < 12 && Buttons.Length < Limit;
        Library();
        ArrangeTiles();
        board.ResumeLayout();
        ShowDetails();
    }

    void TurnPage(int delta)
    {
        var list = Ordered();
        int index = (pageIndex + delta) * 12;
        if (index < 0 || index >= list.Length) return;
        selected = list[index].Id;
        Reload();
    }

    void PaintItem(EditorTheme.Tile tile, PanelButton item)
    {
        tile.ActionItem = item;
        tile.Text = tile.AccessibleName = item.Name;
        tile.Artwork = icons.Get(item);
        tile.Invalidate();
    }

    void UpdateCommands()
    {
        var current = Current;
        var group = Ordered();
        var position = current is null ? -1 : Array.FindIndex(group, button => button.Id == current.Id);
        add.Enabled = Buttons.Length < Limit;
        remove.Text = Linked ? "Quitar" : current?.IsCustom == true ? "Eliminar" : "Ocultar";
        remove.Enabled = current is not null && !LocalCard;
        up.Enabled = position > 0;
        down.Enabled = position >= 0 && position < group.Length - 1;
        test.Enabled = testing is null && current is not null && current.Action is not ("record" or "discord-leave" or "system-sleep");
        if (LocalCard)
        {
            up.Enabled = draft.WhatsAppVisible && draft.WhatsAppPosition > 0;
            down.Enabled = draft.WhatsAppVisible && position < group.Length - 1;
            test.Enabled = false;
        }
        save.Enabled = discard.Enabled = dirty;
    }

    void AddButton(string action)
    {
        if (Buttons.Length >= Limit) { Say($"El perfil ya tiene {Limit} botones."); return; }
        var button = new PanelButton("custom-" + Guid.NewGuid().ToString("N"), "Nuevo botón", "bolt", action, "")
        { Mode = action == "hotkey" ? "global" : "" };
        SetButtons([.. Buttons, button]);
        selected = button.Id;
        Reload();
    }

    void AdjustLocalSlot(PanelButton removing)
    {
        if (profile.SelectedIndex != 0 || !draft.WhatsAppVisible) return;
        var items = Ordered();
        int slot = Array.IndexOf(items, WhatsApp);
        if (Array.IndexOf(items, removing) < slot) draft = draft with { WhatsAppPosition = slot - 1 };
    }

    void RemoveButton()
    {
        if (Current is not { } current || LocalCard) return;
        if (!Quick && !current.IsCustom)
        {
            AdjustLocalSlot(current);
            SetButtons(Buttons.Select(b => b.Id == current.Id ? b with { Hidden = true } : b).ToArray());
            selected = "";
            Reload();
            Say("Oculto. Para recuperarlo, selecciónalo en la biblioteca.");
            return;
        }
        if (MessageBox.Show(this, Linked ? $"¿Quitar el acceso a «{current.Name}»?" : $"¿Eliminar «{current.Name}»?", "Stream Deck", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes) return;
        AdjustLocalSlot(current);
        SetButtons(Buttons.Where(button => button.Id != current.Id).ToArray());
        if (!Quick) draft = draft with { QuickAccess = draft.QuickAccess.Where(q => q.Id != current.Id).ToArray() };
        selected = "";
        Reload();
    }

    void Reorder(int step)
    {
        if (Current is not { } current) return;
        var ordered = Ordered();
        int from = Array.FindIndex(ordered, b => b.Id == current.Id);
        int to = from + step;
        if (from < 0 || to < 0 || to >= ordered.Length) return;
        (ordered[from], ordered[to]) = (ordered[to], ordered[from]);
        int local = Array.IndexOf(ordered, WhatsApp);
        if (local >= 0) draft = draft with { WhatsAppPosition = local };
        SetButtons(ordered.Where(b => b != WhatsApp).Concat(Buttons.Where(b => !Quick && b.Hidden)).ToArray());
        Reload();
    }

    // ---- Formulario del botón seleccionado

    void ShowDetails()
    {
        fields.AutoScrollPosition = Point.Empty;
        details.SuspendLayout();
        foreach (var control in details.Controls.Cast<Control>().ToArray()) control.Dispose();
        details.Controls.Clear();
        details.RowStyles.Clear();
        details.ColumnStyles.Clear();
        details.RowCount = 0;
        details.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        if (LocalCard)
        {
            PaintItem(preview, WhatsApp);
            var show = new CheckBox { Text = "Mostrar en Escritorio", Checked = draft.WhatsAppVisible, AutoSize = true };
            show.CheckedChanged += (_, _) =>
            {
                draft = draft with { WhatsAppVisible = show.Checked };
                dirty = true;
                BeginInvoke(Reload);
            };
            Field("Android", show);
            Note("Usa Subir o Bajar para cambiar la posición. Los mensajes y contactos permanecen en el teléfono.");
        }
        else if (Linked && Current is { } source)
        {
            PaintItem(preview, source);
            Note(source.Name + " · Acceso vinculado. Edita la acción en su perfil de origen. Quitar solo elimina el acceso.");
        }
        else if (Current is { } button)
        {
            PaintItem(preview, button);
            var name = new TextBox { AccessibleName = "Nombre", Text = button.Name, MaxLength = 32 };
            name.TextChanged += (_, _) => Change(item => item with { Name = name.Text });
            Field("Nombre", name);
            if (!button.IsCustom) Field("Acción", new Label { AutoSize = true, MaximumSize = new Size(U(182), 0), Text = ActionTitle(button), Margin = new Padding(3, 8, 3, 6) });
            Field("Icono", Combo(Controller.Icons.Select(key => new Choice(key, IconNames.GetValueOrDefault(key, key)))
                .Prepend(new Choice("", "Automático")), button.ManualIcon ? button.Icon : "",
                value => Change(item => item with
                {
                    ManualIcon = value != "",
                    Icon = value != "" ? value :
                    Settings.Default().Desktop.Concat(Settings.Default().Obs).Concat(Settings.Default().Spotify)
                        .Concat(Settings.Default().Discord).FirstOrDefault(b => b.Id == item.Id)?.Icon ?? "bolt"
                })));
            if (button.IsCustom)
                Field("Acción", Combo([new("hotkey", "Enviar atajo"), new("open", "Abrir programa")], button.Action, value =>
                {
                    Change(item => item with { Action = value, Target = "", Mode = value == "hotkey" ? "global" : "", App = "" });
                    // Se reconstruye después de que el control termine de procesar su evento.
                    BeginInvoke(Reload);
                }));
            ActionFields(button);
        }

        else
        {
            preview.ActionItem = null;
            preview.Artwork = null;
            preview.Text = "";
            Note("Añade un programa o atajo, o pulsa una acción de la biblioteca.");
        }
        EditorTheme.Apply(details);
        details.ResumeLayout(true);
        UpdateCommands();
    }

    static string ActionTitle(PanelButton item) => item.Action switch
    {
        "open" => "Abrir programa",
        "record" => "Grabación de OBS",
        "scene" => "Cambiar escena",
        "mic" => "Silenciar fuente",
        "up" => "Subir volumen",
        "down" => "Bajar volumen",
        "mute" => "Silenciar salida",
        _ => Settings.Default().Discord.Concat(Settings.Default().Spotify).FirstOrDefault(b => b.Id == item.Id)?.Name ?? item.Name
    };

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
        control.Margin = new Padding(3, U(5), 3, U(5));
        details.Controls.Add(control, 1, row);
    }

    void Note(string text)
    {
        var note = new Label { Text = text, AutoSize = true, MaximumSize = new Size(U(256), 0), ForeColor = SystemColors.GrayText };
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
            host.Enabled = false;
            var next = controller.Config with
            {
                WhatsAppPosition = draft.WhatsAppPosition,
                WhatsAppVisible = draft.WhatsAppVisible,
                Desktop = draft.Desktop,
                Obs = draft.Obs,
                Discord = draft.Discord,
                QuickAccess = draft.QuickAccess,
                Spotify = draft.Spotify
            };
            await controller.Save(next);
            draft = controller.Config;
            dirty = false;
            Library();
            ArrangeTiles();
            Say(controller.UsbActive ? "Guardado en la PC. El panel recibirá los cambios en su próxima consulta."
                : "Guardado en la PC. El teléfono se actualizará cuando vuelva a conectarse por USB.");
            return true;
        }
        catch (Exception ex) when (SaveFailure(ex)) { Warn(ex.Message); return false; }
        finally { host.Enabled = true; UpdateCommands(); }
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
        // La bandeja sigue activa. Conservar la instancia solo cuando se perdería trabajo.
        if (!dirty && pendingOperations == 0 && testing is null && !mic.Status.SessionOpen &&
            !keepDraft.Any(check => check())) return;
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

    void UpdateTimers()
    {
        bool showing = Visible && WindowState != FormWindowState.Minimized;
        if (showing && !refresh.Enabled) ShowStatus();
        refresh.Enabled = showing;
        aero.Enabled = showing && Form.ActiveForm == this && SystemInformation.IsMenuAnimationEnabled;
    }

    void ShowStatus()
    {
        spotifyLink.Text = spotify.Linked ? "Cuenta de Spotify vinculada" : "Vincula Spotify para buscar y reproducir playlists desde Android.";
        if (!Visible && IsHandleCreated) return;
        var linked = controller.UsbActive;
        if (header.Linked != linked)
        {
            header.Linked = linked;
            header.Invalidate();
        }
        var current = controller.Metrics;
        var previous = capsule.Metrics;
        if ((current?.Cpu, current?.Ram, current?.Disk, current?.Gpu) !=
            (previous?.Cpu, previous?.Ram, previous?.Disk, previous?.Gpu))
        {
            capsule.Metrics = current;
            if (capsule.Visible)
                capsule.Invalidate(new Rectangle(0, capsule.Height - U(135), capsule.Width, U(135)));
        }
        micState.Text = mic.Status.Active ? "●  Micrófono USB transmitiendo" : "Micrófono USB inactivo";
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
