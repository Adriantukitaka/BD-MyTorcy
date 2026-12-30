// LoginForm.cs
// CAMBIOS:
//   - Eliminado el panel de "conexion manual" (ocupaba espacio
//     y complicaba el layout, causando que el combo de Nodo
//     quedara fuera de vista)
//   - Combo de Nodo ahora con altura explicita y visible
//   - Encrypt=False explicito (sin TLS, conexion directa)
//   - Errores de conexion muestran el mensaje real

using BCrypt.Net;
using TorcyApp.Config;
using TorcyApp.Helpers;
using TorcyApp.Models;

namespace TorcyApp.Forms;

public class LoginForm : Form
{
    private ComboBox cmbNodo   = null!;
    private TextBox  txtUser   = null!;
    private TextBox  txtPass   = null!;
    private Button   btnLogin  = null!;
    private Label    lblStatus = null!;

    public LoginForm()
    {
        AppSession.Nodos = NodoInfo.Default();
        Build();
    }

    void Build()
    {
        Text            = "Torcy — Seleccionar nodo";
        Size            = new Size(440, 480);
        StartPosition   = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox     = false;
        BackColor       = Theme.BgLight;
        Font            = Theme.FontNormal;

        // ── Header ────────────────────────────────────────────
        var header = new Panel
        {
            Dock      = DockStyle.Top,
            Height    = 90,
            BackColor = Theme.Sidebar,
        };
        header.Controls.Add(new Label
        {
            Text      = "TORCY",
            Font      = new Font("Segoe UI", 22f, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize  = true,
            Location  = new Point(20, 16),
        });
        header.Controls.Add(new Label
        {
            Text      = "Sistema de Gestión Multi-Sucursal",
            Font      = Theme.FontSmall,
            ForeColor = Color.FromArgb(180, 200, 220),
            AutoSize  = true,
            Location  = new Point(21, 52),
        });

        // ── Contenido ─────────────────────────────────────────
        var pnl = new Panel
        {
            Dock    = DockStyle.Fill,
            Padding = new Padding(30, 24, 30, 20),
        };

        int y = 0;

        void AddLabel(string text)
        {
            pnl.Controls.Add(new Label
            {
                Text      = text,
                Font      = Theme.FontSmall,
                ForeColor = Theme.TextGray,
                AutoSize  = true,
                Location  = new Point(0, y),
            });
            y += 20;
        }

        void AddControl(Control ctrl, int height)
        {
            ctrl.Location = new Point(0, y);
            ctrl.Width    = 360;
            ctrl.Height   = height;
            pnl.Controls.Add(ctrl);
            y += height + 16;
        }

        // ── Selector de Nodo (Sucursal) ─────────────────────────
        AddLabel("Sucursal / Nodo");
        cmbNodo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font          = Theme.FontNormal,
        };
        foreach (var n in AppSession.Nodos) cmbNodo.Items.Add(n);
        AddControl(cmbNodo, 28);
        cmbNodo.SelectedIndex = 0;   // despues de agregarlo, sin riesgo de NRE

        // ── Usuario ──────────────────────────────────────────
        AddLabel("Usuario");
        txtUser = Theme.MakeTextBox(360);
        AddControl(txtUser, 28);

        // ── Contraseña ───────────────────────────────────────
        AddLabel("Contraseña");
        txtPass = Theme.MakeTextBox(360, password: true);
        txtPass.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) DoLogin(); };
        AddControl(txtPass, 28);

        y += 8;

        // ── Boton ─────────────────────────────────────────────
        btnLogin = Theme.MakeButton("  Conectar  ", Theme.Accent);
        btnLogin.Click += async (_, _) => await LoginAsync();
        AddControl(btnLogin, 38);

        // ── Estado ────────────────────────────────────────────
        lblStatus = new Label
        {
            Text      = "",
            Font      = Theme.FontSmall,
            ForeColor = Theme.Danger,
            AutoSize  = false,
            Width     = 360,
            Height    = 60,
            Location  = new Point(0, y),
            TextAlign = ContentAlignment.MiddleCenter,
        };
        pnl.Controls.Add(lblStatus);

        Controls.Add(pnl);
        Controls.Add(header);
    }

    void DoLogin() => _ = LoginAsync();

    async Task LoginAsync()
    {
        lblStatus.Text   = "";
        btnLogin.Enabled = false;
        btnLogin.Text    = "Conectando...";

        try
        {
            if (cmbNodo.SelectedItem is not NodoInfo nodo)
            {
                lblStatus.Text = "Seleccione un nodo.";
                return;
            }

            string user = txtUser.Text.Trim();
            string pass = txtPass.Text;

            if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
            {
                lblStatus.Text = "Ingrese usuario y contraseña.";
                return;
            }

            // Sin encriptacion: conexion directa al contenedor SQL Server
            string connStr =
                $"Server={nodo.Host},{nodo.Puerto};Database={nodo.Database};" +
                $"User Id=sa;Password=Admin1234!;" +
                $"Encrypt=False;TrustServerCertificate=True;Connect Timeout=10;";

            var (ok, err) = await DbHelper.TestWithErrorAsync(connStr);
            if (!ok) { lblStatus.Text = $"No se pudo conectar: {err}"; return; }

            AppSession.ConnectionString = connStr;
            AppSession.DatabaseName     = nodo.Database;

            var usuario = await DbHelper.QuerySpFirstAsync<UsuarioLogin>(
                "sp_obtener_usuario", new { username = user }, connStr);

            if (usuario is null || !usuario.Activo)
            {
                lblStatus.Text = "Usuario no encontrado o inactivo.";
                return;
            }

            bool passOk = BCrypt.Net.BCrypt.Verify(pass, usuario.Contra);
            if (!passOk)
            {
                lblStatus.Text = "Contraseña incorrecta.";
                return;
            }

            AppSession.UsuarioId      = usuario.UsuarioId;
            AppSession.EmpleadoId     = usuario.EmpleadoId;
            AppSession.Username       = usuario.Username;
            AppSession.RolNombre      = usuario.RolNombre;
            AppSession.SucursalId     = usuario.SucursalId;
            AppSession.SucursalNombre = usuario.SucursalNombre;
            AppSession.EsCentral      = usuario.EsCentral;
            AppSession.Jerarquia      = usuario.Jerarquia;
            AppSession.Nivel          = usuario.Nivel;

            Hide();
            Form next = AppSession.EsCentral
                ? new CentralMainForm()
                : new SucursalMainForm();

            next.FormClosed += (_, _) => { Show(); AppSession.Clear(); };
            next.Show();
        }
        catch (Exception ex)
        {
            lblStatus.Text = $"Error: {ex.Message}";
        }
        finally
        {
            btnLogin.Enabled = true;
            btnLogin.Text    = "  Conectar  ";
        }
    }
}
