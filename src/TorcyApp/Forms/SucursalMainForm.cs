using System.Drawing;
using TorcyApp.Config;
using TorcyApp.Helpers;
using TorcyApp.Models;
using TorcyApp.Repositories;

namespace TorcyApp.Forms;

public class SucursalMainForm : Form
{
    readonly SucursalRepo _repo = new();
    Panel _content  = null!;
    Label _lblPage  = null!;
    Panel? _activeSidebar;

    // Connection string de CENTRAL para consultas de transferencias
    // (sin linked server: segunda conexion directa)
    readonly string _centralConnStr = AppSession.Nodos.FirstOrDefault(n => n.EsCentral)?.ConnectionString
        ?? "Server=localhost,1433;Database=CentralDB;User Id=sa;Password=Admin1234!;Encrypt=False;TrustServerCertificate=True;Connect Timeout=10;";

    public SucursalMainForm()
    {
        Text            = $"Torcy — {AppSession.SucursalNombre}  |  {AppSession.Username}";
        Size            = new Size(1100, 680);
        StartPosition   = FormStartPosition.CenterScreen;
        MinimumSize     = new Size(800, 500);
        BackColor       = Theme.BgLight;
        Font            = Theme.FontNormal;
        Text = $"Torcy — {AppSession.SucursalNombre}  |  {AppSession.Username}  |  ROL: {AppSession.RolNombre}";

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.Controls.Add(BuildSidebar(),  0, 0);
        layout.Controls.Add(BuildMainArea(), 1, 0);
        Controls.Add(layout);

        ShowPage("Stock", BuildStockPage);
    }

    // ── Sidebar ──────────────────────────────────────────────

    Panel BuildSidebar()
    {
        var sb = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Sidebar };

        var header = new Panel { Height = 70, Dock = DockStyle.Top, BackColor = Theme.Sidebar };
        header.Controls.Add(new Label
        {
            Text      = $"⬡ {AppSession.SucursalNombre}",
            Font      = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize  = true,
            Location  = new Point(12, 24),
        });
        sb.Controls.Add(header);

        var scroll = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Sidebar, AutoScroll = true,
        };
        int _sidebarY = 8;

        void AddGroup(string g)
        {
            scroll.Controls.Add(new Label
            {
                Text = g.ToUpper(), Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 130, 160), AutoSize = false,
                Location = new Point(0, _sidebarY),
                Width = 200, Height = 24, Padding = new Padding(14, 6, 0, 0),
            });
            _sidebarY += 24;
        }

        // ── Control de acceso por rol ────────────────────────
        bool CanAccess(params string[] roles)
        {
            if (roles.Length == 0) return true;
            var rolActual = (AppSession.RolNombre ?? "").Trim().ToLower();
            return rolActual == "admin" || roles.Contains(rolActual);
        }

        void AddItem(string icon, string text, Func<Panel> builder, params string[] roles)
        {
            if (!CanAccess(roles)) return;

            var btn = new Panel { Width = 200, Height = 38, Location = new Point(0, _sidebarY), BackColor = Theme.Sidebar, Cursor = Cursors.Hand };
            _sidebarY += 38;
            var lbl = new Label
            {
                Text = $"  {icon}  {text}",
                Font = Theme.FontSidebar,
                ForeColor = Color.FromArgb(200, 215, 230),
                AutoSize = false,
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Cursor = Cursors.Hand,
            };
            void DoClick()
            {
                if (_activeSidebar != null) _activeSidebar.BackColor = Theme.Sidebar;
                btn.BackColor = Theme.SidebarHover; _activeSidebar = btn;
                ShowPage(text, builder);
            }
            btn.Click += (_, _) => DoClick();
            lbl.Click += (_, _) => DoClick();
            btn.MouseEnter += (_, _) => { if (_activeSidebar != btn) btn.BackColor = Color.FromArgb(38, 52, 70); };
            btn.MouseLeave += (_, _) => { if (_activeSidebar != btn) btn.BackColor = Theme.Sidebar; };
            btn.Controls.Add(lbl);
            scroll.Controls.Add(btn);
        }

        AddGroup("Operaciones");
        AddItem("📦", "Stock",        BuildStockPage);
        AddItem("🚛", "Transferencias", BuildTransferenciasPage, "gerente_sucursal");

        AddGroup("Catalogos");
        AddItem("👥", "Clientes",     BuildClientesPage, "vendedor", "cajero", "gerente_sucursal");
        AddItem("🖼️", "Multimedia",   BuildMultimediaPage, "vendedor", "cajero", "gerente_sucursal");
        AddItem("💵", "Nueva Venta",  BuildVentaPage, "vendedor", "cajero", "gerente_sucursal");
        AddItem("📊", "Historial Ventas", BuildHistorialVentasPage, "gerente_sucursal");

        AddGroup("Sistema");
        AddItem("🔄", "Sincronizar",  BuildSyncPage, "gerente_sucursal");
        AddItem("🔍", "Auditoría",    BuildAuditoriaPage);

        var btnLogout = new Panel { Width = 200, Height = 38, Location = new Point(0, _sidebarY + 20), BackColor = Color.FromArgb(40, 20, 20), Cursor = Cursors.Hand };
        btnLogout.Controls.Add(new Label
        {
            Text = "  ⏻  Cerrar sesión", Font = Theme.FontSidebar,
            ForeColor = Theme.Danger, AutoSize = false, Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
        });
        btnLogout.Click += (_, _) => Close();
        scroll.Controls.Add(btnLogout);

        sb.Controls.Add(scroll);
        scroll.AutoScrollPosition = new Point(0, 0);
        return sb;
    }

    // ── Area principal ───────────────────────────────────────

    Panel BuildMainArea()
    {
        var area = new Panel { Dock = DockStyle.Fill, BackColor = Theme.BgLight };
        var topBar = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = Color.White };
        _lblPage = new Label { Font = Theme.FontLarge, ForeColor = Theme.TextDark, AutoSize = true };
        _lblPage.Location = new Point(20, 12);
        var userLbl = new Label
        {
            Text = $"👤 {AppSession.Username}  |  {AppSession.RolNombre}  |  {AppSession.Jerarquia}",
            Font = Theme.FontSmall, ForeColor = Theme.TextGray, AutoSize = true,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
        };
        topBar.Layout += (_, _) => userLbl.Location = new Point(topBar.Width - userLbl.Width - 20, 18);
        topBar.Controls.AddRange(new Control[] { _lblPage, userLbl });

        _content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.BgLight, Padding = new Padding(20) };
        area.Controls.Add(_content);
        area.Controls.Add(topBar);
        return area;
    }

    void ShowPage(string name, Func<Panel> builder)
    {
        _lblPage.Text = name;
        _content.Controls.Clear();
        var p = builder();
        p.Dock = DockStyle.Fill;
        _content.Controls.Add(p);
    }

    // ── PAGINAS ──────────────────────────────────────────────

    // ── Nueva Venta ──────────────────────────────────────────
    Panel BuildVentaPage()
    {
        var page    = new Panel();
        var cmbCli  = Theme.MakeCombo(260);
        var cmbProd = Theme.MakeCombo(260);
        var numCant = Theme.MakeNumeric(1, 9999, 0, 120);
        var lblStock = new Label { AutoSize = true, Font = Theme.FontSmall, ForeColor = Theme.TextGray };

        // Al cambiar producto, mostrar stock disponible
        cmbProd.SelectedIndexChanged += async (_, _) =>
        {
            if (cmbProd.SelectedItem is Producto p)
            {
                var stock = await DbHelper.QuerySqlAsync<StockItem>(
                    "SELECT stock_actual as StockActual FROM vw_stock_local WHERE producto_id=@id",
                    new { id = p.Id });
                var s = stock.FirstOrDefault();
                lblStock.Text = s != null
                    ? $"Stock disponible: {s.StockActual}"
                    : "Stock disponible: 0";
                lblStock.ForeColor = (s?.StockActual ?? 0) > 0 ? Theme.Success : Theme.Danger;
            }
        };

        // Layout manual para mejor aspecto
        var card = new Panel
        {
            BackColor = Color.White,
            Width     = 400,
            Height    = 320,
            Location  = new Point(0, 0),
            Padding   = new Padding(24),
        };

        card.Controls.Add(new Label { Text = "Nueva Venta", Font = Theme.FontLarge,
            ForeColor = Theme.TextDark, AutoSize = true, Location = new Point(24, 16) });

        int y = 56;
        void Row(string lbl, Control ctrl)
        {
            card.Controls.Add(new Label { Text = lbl, Font = Theme.FontSmall, ForeColor = Theme.TextGray,
                AutoSize = true, Location = new Point(24, y) });
            y += 18;
            ctrl.Location = new Point(24, y);
            ctrl.Width    = 340;
            card.Controls.Add(ctrl);
            y += ctrl.Height + 14;
        }

        Row("Cliente",  cmbCli);
        Row("Producto", cmbProd);

        card.Controls.Add(new Label { Text = "Cantidad", Font = Theme.FontSmall, ForeColor = Theme.TextGray,
            AutoSize = true, Location = new Point(24, y) }); y += 18;
        numCant.Location = new Point(24, y); card.Controls.Add(numCant); y += numCant.Height + 6;
        lblStock.Location = new Point(24, y); card.Controls.Add(lblStock); y += 22;

        var btnV = Theme.MakeButton("💵 Registrar Venta", Theme.Success);
        btnV.Width    = 340;
        btnV.Location = new Point(24, y);
        card.Controls.Add(btnV);

        btnV.Click += async (_, _) =>
        {
            if (cmbCli.SelectedItem  is not Cliente  c) { Theme.ShowError("Seleccione cliente."); return; }
            if (cmbProd.SelectedItem is not Producto p) { Theme.ShowError("Seleccione producto."); return; }
            if (!Theme.Confirm($"¿Vender {numCant.Value} x {p.Nombre} a {c.Nombre}?")) return;
            try
            {
                await _repo.RegistrarVentaAsync(c.Id, AppSession.EmpleadoId,
                    p.Id, (int)numCant.Value);
                Theme.ShowSuccess($"Venta registrada.\n{numCant.Value} x {p.Nombre}");
                numCant.Value = 1;
                // Refrescar stock
                cmbProd.SelectedIndexChanged -= null;
                cmbProd.SelectedIndex = cmbProd.SelectedIndex; // trigger
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        page.Controls.Add(card);

        _ = Task.Run(async () =>
        {
            var clis = await _repo.GetClientesAsync();
            var prods = await _repo.GetProductosAsync();
            Invoke(() =>
            {
                foreach (var c in clis)  cmbCli.Items.Add(c);
                foreach (var p in prods) cmbProd.Items.Add(p);
            });
        });

        return page;
    }

    // ── Stock ────────────────────────────────────────────────
    Panel BuildStockPage()
    {
        var page = new Panel();
        var grid = Theme.MakeGrid();
        var btn  = Theme.MakeButton("↻ Actualizar");
        btn.Location  = new Point(0, 0);
        grid.Location = new Point(0, 44);
        grid.Anchor   = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        page.Controls.AddRange(new Control[] { btn, grid });
        page.Layout += (_, _) => { grid.Width = page.Width; grid.Height = page.Height - 54; };

        async Task Load()
        {
            var d = await _repo.GetStockAsync();
            grid.DataSource = d.ToList();
        }
        btn.Click += async (_, _) => await Load();
        _ = Load();
        return page;
    }

    // ── Clientes ─────────────────────────────────────────────
    Panel BuildClientesPage()
    {
        var page = new Panel();
        var txt  = Theme.MakeTextBox(260);
        var grid = Theme.MakeGrid();

        var card = new Panel
        {
            BackColor = Color.White, Width = 320, Height = 160, Location = new Point(0, 0), Padding = new Padding(20),
        };
        card.Controls.Add(new Label { Text = "Nuevo Cliente", Font = Theme.FontMedium,
            ForeColor = Theme.TextDark, AutoSize = true, Location = new Point(0, 0) });
        card.Controls.Add(new Label { Text = "Nombre", Font = Theme.FontSmall, ForeColor = Theme.TextGray,
            AutoSize = true, Location = new Point(0, 32) });
        txt.Location = new Point(0, 52);
        var btn = Theme.MakeButton("+ Agregar", Theme.Accent);
        btn.Location = new Point(0, 90);
        card.Controls.AddRange(new Control[] { txt, btn });

        btn.Click += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txt.Text)) { Theme.ShowError("Ingrese nombre."); return; }
            try
            {
                await _repo.AgregarClienteAsync(txt.Text.Trim());
                txt.Clear();
                Theme.ShowSuccess("Cliente registrado.");
                grid.DataSource = (await _repo.GetClientesAsync()).ToList();
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        grid.Location = new Point(340, 0);
        grid.Anchor   = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        page.Controls.AddRange(new Control[] { card, grid });
        page.Layout += (_, _) => { grid.Width = page.Width - 360; grid.Height = page.Height; };

        _ = Task.Run(async () =>
        {
            var d = await _repo.GetClientesAsync();
            Invoke(() => grid.DataSource = d.ToList());
        });
        return page;
    }

    // ── Sincronizacion ───────────────────────────────────────
    Panel BuildSyncPage()
    {
        var page = new Panel();
        var lblInfo = new Label
        {
            Text = "Sincronización con CENTRAL",
            Font = Theme.FontLarge, ForeColor = Theme.TextDark,
            AutoSize = true, Location = new Point(0, 0),
        };
        var lblDesc = new Label
        {
            Text = "• Sincronizar: envía las ventas y movimientos pendientes a CENTRAL.\n" +
                   "• Replicar: descarga productos, categorías y empleados actualizados desde CENTRAL.",
            Font = Theme.FontNormal, ForeColor = Theme.TextGray,
            AutoSize = true, Location = new Point(0, 36),
            MaximumSize = new Size(500, 0),
        };

        var btnSync = Theme.MakeButton("↑ Sincronizar a Central", Theme.Accent);
        btnSync.Width    = 220;
        btnSync.Location = new Point(0, 110);

        var btnRepl = Theme.MakeButton("↓ Replicar desde Central", Theme.Warning);
        btnRepl.Width    = 220;
        btnRepl.Location = new Point(240, 110);

        var lblResult = new Label
        {
            AutoSize = true, Location = new Point(0, 160),
            Font = Theme.FontNormal, ForeColor = Theme.Success,
        };

        string centralConnStr = _centralConnStr;

        btnSync.Click += async (_, _) =>
        {
            btnSync.Enabled = false;
            lblResult.Text  = "Sincronizando...";
            try
            {
                var ok = await _repo.SincronizarAsync(centralConnStr);
                if (ok)
                {
                    lblResult.Text      = "✓ Sincronización completada.";
                    lblResult.ForeColor = Theme.Success;
                }
                else
                {
                    lblResult.Text      = "✗ CENTRAL no disponible (modo offline).";
                    lblResult.ForeColor = Theme.Warning;
                }
            }
            catch (Exception ex)
            {
                lblResult.Text      = $"✗ Error: {ex.Message}";
                lblResult.ForeColor = Theme.Danger;
            }
            finally { btnSync.Enabled = true; }
        };

        btnRepl.Click += async (_, _) =>
        {
            btnRepl.Enabled = false;
            lblResult.Text  = "Descargando desde CENTRAL...";
            try
            {
                var ok = await _repo.ReplicarIncrementalAsync(centralConnStr);
                if (ok)
                {
                    lblResult.Text      = "✓ Replicación completada.";
                    lblResult.ForeColor = Theme.Success;
                }
                else
                {
                    lblResult.Text      = "✗ CENTRAL no disponible (modo offline).";
                    lblResult.ForeColor = Theme.Warning;
                }
            }
            catch (Exception ex)
            {
                lblResult.Text      = $"✗ Error: {ex.Message}";
                lblResult.ForeColor = Theme.Danger;
            }
            finally { btnRepl.Enabled = true; }
        };

        page.Controls.AddRange(new Control[] { lblInfo, lblDesc, btnSync, btnRepl, lblResult });
        return page;
    }

    // ── Auditoria ────────────────────────────────────────────
    // ── Historial de Ventas ──────────────────────────────────
    Panel BuildHistorialVentasPage()
    {
        var page = new Panel();
        var grid = Theme.MakeGrid();
        var btn  = Theme.MakeButton("↻ Actualizar");
        btn.Location  = new Point(0, 0);
        grid.Location = new Point(0, 44);
        grid.Anchor   = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        page.Controls.AddRange(new Control[] { btn, grid });
        page.Layout += (_, _) => { grid.Width = page.Width; grid.Height = page.Height - 54; };
        async Task Load()
        {
            var d = await _repo.GetHistorialVentasAsync();
            grid.DataSource = d.ToList();
        }
        btn.Click += async (_, _) => await Load();
        _ = Load();
        return page;
    }

    Panel BuildAuditoriaPage()
    {
        var page = new Panel();
        var grid = Theme.MakeGrid();
        var btn  = Theme.MakeButton("↻ Actualizar");
        btn.Location  = new Point(0, 0);
        grid.Location = new Point(0, 44);
        grid.Anchor   = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        page.Controls.AddRange(new Control[] { btn, grid });
        page.Layout += (_, _) => { grid.Width = page.Width; grid.Height = page.Height - 54; };
        async Task Load()
        {
            var d = await _repo.GetAuditoriaAsync();
            grid.DataSource = d.ToList();
        }
        btn.Click += async (_, _) => await Load();
        _ = Load();
        return page;
    }

    // ── TRANSFERENCIAS ───────────────────────────────────────
    Panel BuildTransferenciasPage()
    {
        var page   = new Panel();
        var lblTit = new Label { Text = "Transferencias pendientes de CENTRAL",
            Font = Theme.FontMedium, ForeColor = Theme.TextDark, AutoSize = true, Location = new Point(0, 0) };
        var btnRef = Theme.MakeButton("↻ Actualizar", Theme.Accent);
        btnRef.Width = 120; btnRef.Location = new Point(0, 30);
        var btnConf = Theme.MakeButton("✓ Confirmar recepción", Theme.Success);
        btnConf.Width = 200; btnConf.Location = new Point(130, 30);

        var split = new SplitContainer
        {
            Orientation = Orientation.Horizontal,
            Location    = new Point(0, 68),
            Anchor      = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
        };
        var grid    = Theme.MakeGrid();
        var gridDet = Theme.MakeGrid();
        split.Panel1.Controls.Add(grid);
        split.Panel2.Controls.Add(gridDet);

        page.Layout += (_, _) =>
        {
            split.Width  = page.Width;
            split.Height = page.Height - 68;
            grid.Width   = split.Panel1.Width;
            grid.Height  = split.Panel1.Height;
            gridDet.Width  = split.Panel2.Width;
            gridDet.Height = split.Panel2.Height;
        };

        async Task LoadGrid()
        {
            try { grid.DataSource = (await _repo.GetTransferenciasPendientesAsync(_centralConnStr)).ToList(); }
            catch (Exception ex) { Theme.ShowError($"Error: {ex.Message}"); }
        }

        grid.SelectionChanged += async (_, _) =>
        {
            if (grid.SelectedRows.Count == 0) return;
            if (grid.SelectedRows[0].DataBoundItem is not Transferencia t) return;
            try { gridDet.DataSource = (await _repo.GetDetalleTransferenciaAsync(_centralConnStr, t.Id)).ToList(); }
            catch { }
        };

        btnConf.Click += async (_, _) =>
        {
            if (grid.SelectedRows.Count == 0 ||
                grid.SelectedRows[0].DataBoundItem is not Transferencia t)
            { Theme.ShowError("Seleccione una transferencia."); return; }
            if (!Theme.Confirm($"¿Confirmar recepción de transferencia #{t.Id}?")) return;
            try
            {
                await _repo.ConfirmarTransferenciaAsync(_centralConnStr, t);
                Theme.ShowSuccess("Recepción confirmada. Stock actualizado.");
                await LoadGrid();
                gridDet.DataSource = null;
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        btnRef.Click += async (_, _) => await LoadGrid();
        page.Controls.AddRange(new Control[] { lblTit, btnRef, btnConf, split });
        _ = LoadGrid();
        return page;
    }

    // ── MULTIMEDIA / FACTURAS (MongoDB) ──────────────────────
    Panel BuildMultimediaPage()
    {
        var page = new Panel();

        // -- Columna izquierda: fotos --
        var lblFotos = new Label { Text = "Fotos (MongoDB)", Font = Theme.FontMedium,
            ForeColor = Theme.TextDark, AutoSize = true, Location = new Point(0, 0) };

        var lblProd = new Label { Text = "Producto:", Font = Theme.FontSmall,
            ForeColor = Theme.TextGray, AutoSize = true, Location = new Point(0, 36) };
        var cmbProd = new ComboBox { Location = new Point(0, 54), Width = 280,
            DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.FontNormal };
        var picProd = new PictureBox { Location = new Point(0, 90), Width = 140, Height = 140,
            BorderStyle = BorderStyle.FixedSingle, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White };
        var btnSubirProd = Theme.MakeButton("📤 Subir foto", Theme.Accent);
        btnSubirProd.Width = 140; btnSubirProd.Location = new Point(150, 90);

        var lblCli = new Label { Text = "Cliente:", Font = Theme.FontSmall,
            ForeColor = Theme.TextGray, AutoSize = true, Location = new Point(0, 250) };
        var cmbCli = new ComboBox { Location = new Point(0, 268), Width = 280,
            DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.FontNormal };
        var picCli = new PictureBox { Location = new Point(0, 304), Width = 140, Height = 140,
            BorderStyle = BorderStyle.FixedSingle, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White };
        var btnSubirCli = Theme.MakeButton("📤 Subir foto", Theme.Accent);
        btnSubirCli.Width = 140; btnSubirCli.Location = new Point(150, 304);

        // -- Columna derecha: facturas --
        var lblFact = new Label { Text = "Facturas de venta (esta sucursal)", Font = Theme.FontMedium,
            ForeColor = Theme.TextDark, AutoSize = true, Location = new Point(320, 0) };
        var btnRefFact = Theme.MakeButton("↻ Actualizar", Theme.Accent);
        btnRefFact.Width = 120; btnRefFact.Location = new Point(320, 30);
        var btnDescargar = Theme.MakeButton("⬇ Descargar PDF", Theme.Success);
        btnDescargar.Width = 160; btnDescargar.Location = new Point(450, 30);

        var gridFact = Theme.MakeGrid();
        gridFact.Location = new Point(320, 68);
        gridFact.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

        page.Layout += (_, _) =>
        {
            gridFact.Width  = page.Width  - 330;
            gridFact.Height = page.Height - 68;
        };

        // Cargar foto de producto seleccionado
        cmbProd.SelectedIndexChanged += async (_, _) =>
        {
            if (cmbProd.SelectedItem is not Producto p) return;
            var bytes = await _repo.GetFotoProductoAsync(p.Id);
            picProd.Image = bytes != null ? ImageFromBytes(bytes) : null;
        };

        btnSubirProd.Click += async (_, _) =>
        {
            if (cmbProd.SelectedItem is not Producto p) { Theme.ShowError("Seleccione un producto."); return; }
            using var ofd = new OpenFileDialog { Filter = "Imagenes|*.jpg;*.jpeg;*.png" };
            if (ofd.ShowDialog() != DialogResult.OK) return;
            try
            {
                var bytes = await File.ReadAllBytesAsync(ofd.FileName);
                await _repo.SubirFotoProductoAsync(p.Id, bytes);
                picProd.Image = ImageFromBytes(bytes);
                Theme.ShowSuccess("Foto de producto guardada en MongoDB.");
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        // Cargar foto de cliente seleccionado
        cmbCli.SelectedIndexChanged += async (_, _) =>
        {
            if (cmbCli.SelectedItem is not Cliente c) return;
            var bytes = await _repo.GetFotoClienteAsync(c.Id);
            picCli.Image = bytes != null ? ImageFromBytes(bytes) : null;
        };

        btnSubirCli.Click += async (_, _) =>
        {
            if (cmbCli.SelectedItem is not Cliente c) { Theme.ShowError("Seleccione un cliente."); return; }
            using var ofd = new OpenFileDialog { Filter = "Imagenes|*.jpg;*.jpeg;*.png" };
            if (ofd.ShowDialog() != DialogResult.OK) return;
            try
            {
                var bytes = await File.ReadAllBytesAsync(ofd.FileName);
                await _repo.SubirFotoClienteAsync(c.Id, bytes);
                picCli.Image = ImageFromBytes(bytes);
                Theme.ShowSuccess("Foto de cliente guardada en MongoDB.");
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        // Facturas
        async Task LoadFacturas()
        {
            try
            {
                var facturas = await _repo.ListarFacturasAsync();
                gridFact.DataSource = facturas.Select(f => new
                {
                    f.VentaId, f.Fecha, f.ClienteNombre, f.EmpleadoNombre, f.Total
                }).ToList();
            }
            catch (Exception ex) { Theme.ShowError($"Mongo: {ex.Message}"); }
        }
        btnRefFact.Click += async (_, _) => await LoadFacturas();

        btnDescargar.Click += async (_, _) =>
        {
            if (gridFact.SelectedRows.Count == 0) { Theme.ShowError("Seleccione una factura."); return; }
            dynamic row = gridFact.SelectedRows[0].DataBoundItem!;
            int ventaId = (int)row.VentaId;
            try
            {
                var pdf = await _repo.GetPdfVentaAsync(ventaId);
                if (pdf == null) { Theme.ShowError("No se encontro el comprobante."); return; }
                using var sfd = new SaveFileDialog { FileName = $"factura_venta_{ventaId}.png", Filter = "PNG|*.png" };
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    await File.WriteAllBytesAsync(sfd.FileName, pdf);
                    Theme.ShowSuccess("Comprobante descargado.");
                }
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        page.Controls.AddRange(new Control[]
        {
            lblFotos, lblProd, cmbProd, picProd, btnSubirProd,
            lblCli, cmbCli, picCli, btnSubirCli,
            lblFact, btnRefFact, btnDescargar, gridFact
        });

        _ = Task.Run(async () =>
        {
            try
            {
                var prods = await _repo.GetProductosAsync();
                var clis  = await _repo.GetClientesAsync();
                Invoke(() =>
                {
                    foreach (var p in prods) cmbProd.Items.Add(p);
                    foreach (var c in clis)  cmbCli.Items.Add(c);
                });
                await LoadFacturas();
            }
            catch (Exception ex) { Invoke(() => Theme.ShowError(ex.Message)); }
        });

        return page;
    }

    // Helper: bytes -> Image (libera el stream original)
    static Image ImageFromBytes(byte[] bytes)
    {
        using var ms = new MemoryStream(bytes);
        return Image.FromStream(ms);
    }
}
