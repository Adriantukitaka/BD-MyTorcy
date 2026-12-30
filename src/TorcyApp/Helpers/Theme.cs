namespace TorcyApp.Helpers;

public static class Theme
{
    // Colores
    public static readonly Color Sidebar      = Color.FromArgb(30,  42,  58);
    public static readonly Color SidebarHover = Color.FromArgb(45,  63,  85);
    public static readonly Color Accent       = Color.FromArgb(52,  152, 219);
    public static readonly Color AccentDark   = Color.FromArgb(41,  128, 185);
    public static readonly Color BgLight      = Color.FromArgb(245, 246, 250);
    public static readonly Color CardBg       = Color.White;
    public static readonly Color TextDark     = Color.FromArgb(44,  62,  80);
    public static readonly Color TextGray     = Color.FromArgb(127, 140, 141);
    public static readonly Color Success      = Color.FromArgb(39,  174, 96);
    public static readonly Color Danger       = Color.FromArgb(231, 76,  60);
    public static readonly Color Warning      = Color.FromArgb(243, 156, 18);
    public static readonly Color Border       = Color.FromArgb(220, 221, 225);

    // Fuentes
    public static readonly Font FontSmall   = new("Segoe UI", 8.5f);
    public static readonly Font FontNormal  = new("Segoe UI", 9.5f);
    public static readonly Font FontMedium  = new("Segoe UI", 10.5f);
    public static readonly Font FontLarge   = new("Segoe UI", 13f, FontStyle.Bold);
    public static readonly Font FontTitle   = new("Segoe UI", 16f, FontStyle.Bold);
    public static readonly Font FontSidebar = new("Segoe UI", 10f);

    // ── Fabricas de controles ────────────────────────────────

    public static Label MakeLabel(string text, Font? font = null, Color? color = null)
        => new()
        {
            Text      = text,
            Font      = font ?? FontNormal,
            ForeColor = color ?? TextDark,
            AutoSize  = true,
        };

    public static TextBox MakeTextBox(int width = 220, bool password = false)
        => new()
        {
            Width        = width,
            Height       = 30,
            Font         = FontNormal,
            BorderStyle  = BorderStyle.FixedSingle,
            UseSystemPasswordChar = password,
        };

    public static ComboBox MakeCombo(int width = 220)
        => new()
        {
            Width         = width,
            Font          = FontNormal,
            DropDownStyle = ComboBoxStyle.DropDownList,
        };

    public static NumericUpDown MakeNumeric(decimal min = 0, decimal max = 99999,
        int decimals = 0, int width = 120)
        => new()
        {
            Minimum       = min,
            Maximum       = max,
            DecimalPlaces = decimals,
            Width         = width,
            Font          = FontNormal,
        };

    public static Button MakeButton(string text, Color? bg = null, Color? fg = null)
    {
        var btn = new Button
        {
            Text      = text,
            Font      = FontNormal,
            FlatStyle = FlatStyle.Flat,
            BackColor = bg  ?? Accent,
            ForeColor = fg  ?? Color.White,
            Height    = 34,
            Width     = 130,
            Cursor    = Cursors.Hand,
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }

    public static DataGridView MakeGrid()
    {
        var g = new DataGridView
        {
            Dock                  = DockStyle.Fill,
            ReadOnly              = true,
            AllowUserToAddRows    = false,
            AllowUserToDeleteRows = false,
            AutoSizeColumnsMode   = DataGridViewAutoSizeColumnsMode.Fill,
            BorderStyle           = BorderStyle.None,
            CellBorderStyle       = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            SelectionMode         = DataGridViewSelectionMode.FullRowSelect,
            RowHeadersVisible     = false,
            Font                  = FontSmall,
            BackgroundColor       = CardBg,
            GridColor             = Border,
        };
        g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(240,242,245);
        g.ColumnHeadersDefaultCellStyle.ForeColor = TextDark;
        g.ColumnHeadersDefaultCellStyle.Font      = new Font("Segoe UI", 9f, FontStyle.Bold);
        g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250,251,253);
        g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(232,244,253);
        g.DefaultCellStyle.SelectionForeColor = TextDark;
        return g;
    }

    public static Panel MakeCard(int padding = 16)
        => new()
        {
            BackColor = CardBg,
            Padding   = new Padding(padding),
        };

    // Muestra un mensaje de error estandar
    public static void ShowError(string msg, string title = "Error")
        => MessageBox.Show(msg, title, MessageBoxButtons.OK, MessageBoxIcon.Error);

    public static void ShowSuccess(string msg, string title = "Listo")
        => MessageBox.Show(msg, title, MessageBoxButtons.OK, MessageBoxIcon.Information);

    public static bool Confirm(string msg)
        => MessageBox.Show(msg, "Confirmar", MessageBoxButtons.YesNo,
               MessageBoxIcon.Question) == DialogResult.Yes;
}
