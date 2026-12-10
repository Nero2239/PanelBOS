namespace PhoneBox;

// Campo que guarda la combinación pulsada en lugar de escribir texto.
sealed class ShortcutBox : TextBox
{
    public ShortcutBox()
    {
        ReadOnly = true;
        BackColor = SystemColors.Window;
        ShortcutsEnabled = false;
        PlaceholderText = "Haz clic aquí y pulsa la combinación";
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var code = keyData & Keys.KeyCode;
        // Tab y Esc solos conservan su función para moverse por la ventana.
        if (keyData is Keys.Tab or (Keys.Shift | Keys.Tab) or Keys.Escape)
            return base.ProcessCmdKey(ref msg, keyData);
        if (keyData is Keys.Back or Keys.Delete)
        {
            Text = "";
            return true;
        }
        if (code is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin) return true;
        var windows = GetKeyState((int)Keys.LWin) < 0 || GetKeyState((int)Keys.RWin) < 0;
        if (Hotkeys.Format(keyData, windows) is { } shortcut) Text = shortcut;
        return true;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern short GetKeyState(int key);
}
