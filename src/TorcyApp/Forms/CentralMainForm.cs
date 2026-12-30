using TorcyApp.Config;
using TorcyApp.Helpers;
using TorcyApp.Models;
using TorcyApp.Repositories;

namespace TorcyApp.Forms;

public class CentralMainForm : Form
{
    readonly CentralRepo _repo = new();
    Panel _content = null!;
    Label _lblPage = null!;
    Panel? _activeSidebar;

    // ── Build ────────────────────────────────────────────────

    public CentralMainForm()
    {
        Text            = $"Torcy Central — {AppSession.SucursalNombre}  |  {AppSession.Username}";
        Size            = new Size(1200, 720);
        StartPosition   = FormStartPosition.CenterScreen;
        MinimumSize     = new Size(900, 600);
        BackColor       = Theme.BgLight;
        Font            = Theme.FontNormal;

        var layout = new TableLayoutPanel
        {
            Dock        = DockStyle.Fill,
            ColumnCount = 2,
            RowCount    = 1,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var sidebar  = BuildSidebar();
        var mainArea = BuildMainArea();

        layout.Controls.Add(sidebar,  0, 0);
        layout.Controls.Add(mainArea, 1, 0);
        Controls.Add(layout);

        // Pagina por defecto
        ShowPage("Stock", BuildStockPage);
    }

    // ── Sidebar ──────────────────────────────────────────────

    Panel BuildSidebar()
    {
        var sb = new Panel
        {
            Dock      = DockStyle.Fill,
            BackColor = Theme.Sidebar,
        };

        var header = new Panel
        {
            Height    = 70,
            Dock      = DockStyle.Top,
            BackColor = Theme.Sidebar,
        };
        header.Controls.Add(new Label
        {
            Text      = "⬡ TORCY",
            Font      = new Font("Segoe UI", 13f, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize  = true,
            Location  = new Point(14, 22),
        });
        sb.Controls.Add(header);

        var scroll = new Panel
        {
            Dock          = DockStyle.Fill,
            BackColor     = Theme.Sidebar,
            AutoScroll    = true,
        };
        int _sidebarY = 8;

        void AddGroup(string group)
        {
            scroll.Controls.Add(new Label
            {
                Text      = group.ToUpper(),
                Font      = new Font("Segoe UI", 7.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 130, 160),
                AutoSize  = false,
                Location  = new Point(0, _sidebarY),
                Width     = 210,
                Height    = 24,
                Padding   = new Padding(14, 6, 0, 0),
            });
            _sidebarY += 24;
        }

        // ── Control de acceso por rol ────────────────────────
        // admin siempre ve todo. Otros roles solo ven los modulos
        // listados en 'roles'. Sin roles especificados = todos.
        bool CanAccess(params string[] roles)
        {
            if (roles.Length == 0) return true;
            var rol = (AppSession.RolNombre ?? "").Trim().ToLower();
            return rol == "admin" || roles.Contains(rol);
        }

        void AddItem(string icon, string text, Func<Panel> builder, params string[] roles)
        {
            if (!CanAccess(roles)) return;

            var btn = new Panel
            {
                Width     = 210,
                Height    = 38,
                Location  = new Point(0, _sidebarY),
                BackColor = Theme.Sidebar,
                Cursor    = Cursors.Hand,
            };
            _sidebarY += 38;
            var lbl = new Label
            {
                Text      = $"  {icon}  {text}",
                Font      = Theme.FontSidebar,
                ForeColor = Color.FromArgb(200, 215, 230),
                AutoSize  = false,
                Dock      = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Cursor    = Cursors.Hand,
            };
            void DoClick()
            {
                if (_activeSidebar != null) _activeSidebar.BackColor = Theme.Sidebar;
                btn.BackColor    = Theme.SidebarHover;
                _activeSidebar   = btn;
                ShowPage(text, builder);
            }
            btn.Click += (_, _) => DoClick();
            lbl.Click += (_, _) => DoClick();
            btn.MouseEnter += (_, _) => { if (_activeSidebar != btn) btn.BackColor = Color.FromArgb(38, 52, 70); };
            btn.MouseLeave += (_, _) => { if (_activeSidebar != btn) btn.BackColor = Theme.Sidebar; };
            btn.Controls.Add(lbl);
            scroll.Controls.Add(btn);
        }

        AddGroup("Inventario");
        AddItem("📦", "Stock",       BuildStockPage);
        AddItem("🏭", "Fabricación", BuildFabricacionPage, "fabricacion");
        AddItem("🛒", "Compras",     BuildComprasPage,     "comprador");

        AddGroup("Catalogos");
        AddItem("🏪", "Sucursales",  BuildSucursalesPage,  "gerente_sucursal");
        AddItem("🚚", "Proveedores", BuildProveedoresPage, "comprador");
        AddItem("📂", "Categorías",  BuildCategoriasPage, "admin");
        AddItem("📦", "Productos",   BuildProductosPage,  "admin");
        AddItem("💰", "Precios",     BuildPreciosPage,    "admin");
        AddItem("🖼️", "Multimedia",  BuildMultimediaPage,  "comprador", "fabricacion", "gerente_sucursal");

        AddGroup("Personal");
        AddItem("👤", "Empleados",   BuildEmpleadosPage,  "admin");
        AddItem("🔑", "Usuarios",    BuildUsuariosPage,   "admin");

        AddGroup("Reportes");
        AddItem("📊", "Ventas",      BuildReporteVentasPage,      "gerente_sucursal");
        AddItem("🏗️",  "Producción",  BuildReporteProduccionPage, "fabricacion", "gerente_sucursal");
        AddItem("🚛", "Transferencias", BuildTransferenciasPage,  "gerente_sucursal");
        AddItem("🔍", "Auditoría",   BuildAuditoriaPage,          "gerente_sucursal");

        // Boton logout
        var btnLogout = new Panel
        {
            Width     = 210,
            Height    = 38,
            Location  = new Point(0, _sidebarY + 20),
            BackColor = Color.FromArgb(40, 20, 20),
            Cursor    = Cursors.Hand,
        };
        btnLogout.Controls.Add(new Label
        {
            Text      = "  ⏻  Cerrar sesión",
            Font      = Theme.FontSidebar,
            ForeColor = Color.FromArgb(231, 76, 60),
            AutoSize  = false,
            Dock      = DockStyle.Fill,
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

        var topBar = new Panel
        {
            Dock      = DockStyle.Top,
            Height    = 50,
            BackColor = Color.White,
            Padding   = new Padding(20, 0, 20, 0),
        };
        _lblPage = new Label
        {
            Font      = Theme.FontLarge,
            ForeColor = Theme.TextDark,
            AutoSize  = true,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        _lblPage.Location = new Point(20, 12);
        topBar.Controls.Add(_lblPage);

        var userLabel = new Label
        {
            Text      = $"👤 {AppSession.Username}  |  {AppSession.RolNombre}",
            Font      = Theme.FontSmall,
            ForeColor = Theme.TextGray,
            AutoSize  = true,
            Anchor    = AnchorStyles.Right | AnchorStyles.Top,
        };
        topBar.Layout += (_, _) =>
            userLabel.Location = new Point(topBar.Width - userLabel.Width - 20, 18);
        topBar.Controls.Add(userLabel);

        _content = new Panel
        {
            Dock      = DockStyle.Fill,
            BackColor = Theme.BgLight,
            Padding   = new Padding(20),
        };

        area.Controls.Add(_content);
        area.Controls.Add(topBar);
        return area;
    }

    void ShowPage(string name, Func<Panel> builder)
    {
        _lblPage.Text = name;
        _content.Controls.Clear();
        var page = builder();
        page.Dock = DockStyle.Fill;
        _content.Controls.Add(page);
    }

    // ── Helpers de layout ────────────────────────────────────

    static (Panel form, int[] refs) MakeForm(params (string label, Control ctrl)[] rows)
    {
        var pnl = new Panel { AutoSize = false };
        int y = 0;
        int maxW = 0;
        var refs = new int[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            var (lbl, ctrl) = rows[i];
            pnl.Controls.Add(new Label
            {
                Text      = lbl,
                Font      = Theme.FontSmall,
                ForeColor = Theme.TextGray,
                AutoSize  = true,
                Location  = new Point(0, y),
            });
            y += 18;
            ctrl.Location = new Point(0, y);
            if (ctrl.Width < 240) ctrl.Width = 240;
            pnl.Controls.Add(ctrl);
            refs[i] = y;
            maxW = Math.Max(maxW, ctrl.Width);
            y += ctrl.Height + 14;
        }
        pnl.Width  = maxW;
        pnl.Height = y;
        return (pnl, refs);
    }

    Panel WrapCard(string title, Panel inner, Control? actionBtn = null)
    {
        var card = new Panel
        {
            BackColor = Color.White,
            Padding   = new Padding(20),
            AutoSize  = false,
        };
        int y = 0;
        if (!string.IsNullOrEmpty(title))
        {
            card.Controls.Add(new Label
            {
                Text      = title,
                Font      = Theme.FontMedium,
                ForeColor = Theme.TextDark,
                AutoSize  = true,
                Location  = new Point(0, y),
            });
            y += 30;
        }
        inner.Location = new Point(0, y);
        card.Controls.Add(inner);
        y += inner.Height + 16;

        int contentWidth = inner.Width;

        if (actionBtn != null)
        {
            actionBtn.Location = new Point(0, y);
            card.Controls.Add(actionBtn);
            y += actionBtn.Height;
            contentWidth = Math.Max(contentWidth, actionBtn.Width);
        }

        if (!string.IsNullOrEmpty(title))
        {
            var titleLbl = card.Controls.OfType<Label>().FirstOrDefault();
            if (titleLbl != null) contentWidth = Math.Max(contentWidth, titleLbl.Width);
        }

        // Tamaño explicito: Panel con AutoSize=false no se ajusta solo al contenido
        card.Width  = contentWidth + card.Padding.Left + card.Padding.Right;
        card.Height = y + card.Padding.Top + card.Padding.Bottom;

        return card;
    }

    // ── PAGINAS ──────────────────────────────────────────────

    // ── Stock ────────────────────────────────────────────────
    Panel BuildStockPage()
    {
        var page  = new Panel();
        var grid  = Theme.MakeGrid();
        var btnR  = Theme.MakeButton("↻ Actualizar");
        btnR.Location  = new Point(0, 0);
        grid.Location  = new Point(0, 44);
        grid.Anchor    = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        page.Controls.AddRange(new Control[] { btnR, grid });
        page.Layout += (_, _) =>
        {
            grid.Width  = page.Width;
            grid.Height = page.Height - 54;
        };
        async Task Load()
        {
            try
            {
                var data = await _repo.GetStockGlobalAsync();
                grid.DataSource = data.ToList();
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        }
        btnR.Click += async (_, _) => await Load();
        _ = Load();
        return page;
    }

    // ── Fabricacion ──────────────────────────────────────────
    Panel BuildFabricacionPage()
    {
        var page = new Panel();
        var cmbProd  = Theme.MakeCombo();
        var numCant  = Theme.MakeNumeric(1, 99999, 0);
        var txtObs   = Theme.MakeTextBox(360);
        var (form, _) = MakeForm(
            ("Producto (TERMINADO)", cmbProd),
            ("Cantidad a fabricar",  numCant),
            ("Observación",          txtObs));

        var btn = Theme.MakeButton("🏭 Fabricar", Theme.Success);
        btn.Click += async (_, _) =>
        {
            if (cmbProd.SelectedItem is not Producto p) { Theme.ShowError("Seleccione producto."); return; }
            if (!Theme.Confirm($"¿Fabricar {numCant.Value} unidades de {p.Nombre}?")) return;
            try
            {
                await _repo.RegistrarFabricacionAsync(AppSession.EmpleadoId, p.Id,
                    (int)numCant.Value, txtObs.Text.Trim());
                Theme.ShowSuccess("Fabricación registrada.");
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        var card = WrapCard("Registrar Fabricación", form, btn);
        card.Location = new Point(0, 0);
        page.Controls.Add(card);

        async Task LoadCombos()
        {
            var prods = await _repo.GetProductosAsync();
            cmbProd.Items.Clear();
            foreach (var p in prods.Where(p => p.Categoria == "TERMINADO"))
                cmbProd.Items.Add(p);
        }
        _ = LoadCombos();
        return page;
    }

    // ── Compras ──────────────────────────────────────────────
    Panel BuildComprasPage()
    {
        var page    = new Panel();
        var cmbProv = Theme.MakeCombo();
        var cmbProd = Theme.MakeCombo();
        var numCant = Theme.MakeNumeric(1, 99999, 0);
        var (form, _) = MakeForm(
            ("Proveedor",  cmbProv),
            ("Producto",   cmbProd),
            ("Cantidad",   numCant));

        var btn = Theme.MakeButton("🛒 Registrar compra", Theme.Success);
        btn.Click += async (_, _) =>
        {
            if (cmbProv.SelectedItem is not Proveedor prov) { Theme.ShowError("Seleccione proveedor."); return; }
            if (cmbProd.SelectedItem is not Producto  prod) { Theme.ShowError("Seleccione producto.");  return; }
            try
            {
                await _repo.RegistrarCompraAsync(prov.Id, AppSession.EmpleadoId,
                    prod.Id, (int)numCant.Value);
                Theme.ShowSuccess("Compra registrada.");
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        var card = WrapCard("Registrar Compra", form, btn);
        card.Location = new Point(0, 0);
        page.Controls.Add(card);

        async Task Load()
        {
            var provs = await _repo.GetProveedoresAsync();
            var prods = await _repo.GetProductosAsync();
            cmbProv.Items.Clear();
            foreach (var p in provs) cmbProv.Items.Add(p);
            cmbProd.Items.Clear();
            foreach (var p in prods) cmbProd.Items.Add(p);
        }
        _ = Load();
        return page;
    }

    // ── Sucursales ───────────────────────────────────────────
    Panel BuildSucursalesPage()
    {
        var page    = new Panel();
        var txtNom  = Theme.MakeTextBox();
        var txtDir  = Theme.MakeTextBox();
        var grid    = Theme.MakeGrid();
        var (form, _) = MakeForm(("Nombre", txtNom), ("Dirección", txtDir));

        var btn = Theme.MakeButton("+ Agregar", Theme.Accent);
        btn.Click += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txtNom.Text)) { Theme.ShowError("Ingrese nombre."); return; }
            try
            {
                await _repo.AgregarSucursalAsync(txtNom.Text.Trim(), txtDir.Text.Trim());
                txtNom.Clear(); txtDir.Clear();
                Theme.ShowSuccess("Sucursal creada.");
                await LoadGrid();
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        var card = WrapCard("Nueva Sucursal", form, btn);
        card.Width = 320; card.Location = new Point(0, 0);
        grid.Location = new Point(340, 0);
        grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        page.Controls.AddRange(new Control[] { card, grid });
        page.Layout += (_, _) =>
        {
            grid.Width  = page.Width - 360;
            grid.Height = page.Height;
        };

        async Task LoadGrid()
        {
            grid.DataSource = (await _repo.GetSucursalesAsync()).ToList();
        }
        _ = LoadGrid();
        return page;
    }

    // ── Proveedores ──────────────────────────────────────────
    Panel BuildProveedoresPage()
    {
        var page   = new Panel();
        var txtN   = Theme.MakeTextBox();
        var txtC   = Theme.MakeTextBox();
        var txtT   = Theme.MakeTextBox();
        var grid   = Theme.MakeGrid();
        var (form, _) = MakeForm(("Nombre", txtN), ("Contacto", txtC), ("Teléfono", txtT));

        var btn = Theme.MakeButton("+ Agregar", Theme.Accent);
        btn.Click += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txtN.Text)) { Theme.ShowError("Ingrese nombre."); return; }
            try
            {
                await _repo.AgregarProveedorAsync(txtN.Text.Trim(), txtC.Text.Trim(), txtT.Text.Trim());
                txtN.Clear(); txtC.Clear(); txtT.Clear();
                Theme.ShowSuccess("Proveedor agregado.");
                grid.DataSource = (await _repo.GetProveedoresAsync()).ToList();
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        var card = WrapCard("Nuevo Proveedor", form, btn);
        card.Width = 320; card.Location = new Point(0, 0);
        grid.Location = new Point(340, 0);
        grid.Anchor   = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        page.Controls.AddRange(new Control[] { card, grid });
        page.Layout += (_, _) => { grid.Width = page.Width - 360; grid.Height = page.Height; };
        _ = Task.Run(async () =>
        {
            var d = await _repo.GetProveedoresAsync();
            Invoke(() => grid.DataSource = d.ToList());
        });
        return page;
    }

    // ── Categorias ───────────────────────────────────────────
    Panel BuildCategoriasPage()
    {
        var page  = new Panel();
        var txtN  = Theme.MakeTextBox();
        var cmbCat = Theme.MakeCombo();
        cmbCat.Items.AddRange(new object[] { "TERMINADO", "VENTA" });
        cmbCat.SelectedIndex = 1;
        var grid  = Theme.MakeGrid();
        var (form, _) = MakeForm(("Nombre", txtN), ("Categoría", cmbCat));

        var btn = Theme.MakeButton("+ Agregar", Theme.Accent);
        btn.Click += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txtN.Text)) { Theme.ShowError("Ingrese nombre."); return; }
            try
            {
                await _repo.AgregarTipoProductoAsync(txtN.Text.Trim(), cmbCat.Text);
                txtN.Clear();
                Theme.ShowSuccess("Categoría creada.\nSe replicará a las sucursales al sincronizar.");
                grid.DataSource = (await _repo.GetTiposProductoAsync()).ToList();
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        var card = WrapCard("Nueva Categoría", form, btn);
        card.Width = 320; card.Location = new Point(0, 0);
        grid.Location = new Point(340, 0);
        grid.Anchor   = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        page.Controls.AddRange(new Control[] { card, grid });
        page.Layout += (_, _) => { grid.Width = page.Width - 360; grid.Height = page.Height; };
        _ = Task.Run(async () =>
        {
            var d = await _repo.GetTiposProductoAsync();
            Invoke(() => grid.DataSource = d.ToList());
        });
        return page;
    }

    // ── Productos ────────────────────────────────────────────
    Panel BuildProductosPage()
    {
        var page    = new Panel();
        var txtN    = Theme.MakeTextBox();
        var numP    = Theme.MakeNumeric(0, 99999, 2);
        var numC    = Theme.MakeNumeric(0, 99999, 2);
        var cmbTipo = Theme.MakeCombo();
        var grid    = Theme.MakeGrid();
        var (form, _) = MakeForm(
            ("Nombre",             txtN),
            ("Precio de venta",    numP),
            ("Costo producción",   numC),
            ("Tipo de producto",   cmbTipo));

        var btn = Theme.MakeButton("+ Agregar", Theme.Accent);
        btn.Click += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txtN.Text)) { Theme.ShowError("Ingrese nombre."); return; }
            if (cmbTipo.SelectedItem is not TipoProducto t) { Theme.ShowError("Seleccione tipo."); return; }
            decimal? costo = numC.Value > 0 ? numC.Value : null;
            try
            {
                await _repo.AgregarProductoAsync(txtN.Text.Trim(), numP.Value, costo, t.Id);
                txtN.Clear(); numP.Value = 0; numC.Value = 0;
                Theme.ShowSuccess("Producto creado.\nSe replicará a las sucursales al sincronizar.");
                grid.DataSource = (await _repo.GetProductosAsync()).ToList();
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        async Task LoadCombos()
        {
            var tipos = await _repo.GetTiposProductoAsync();
            cmbTipo.Items.Clear();
            foreach (var t in tipos) cmbTipo.Items.Add(t);
        }

        var btnRefresh = Theme.MakeButton("↻ Actualizar");
        btnRefresh.Location = new Point(340, 0);
        btnRefresh.Click += async (_, _) => grid.DataSource = (await _repo.GetProductosAsync()).ToList();

        var card = WrapCard("Nuevo Producto", form, btn);
        card.Width = 320; card.Location = new Point(0, 0);
        grid.Location = new Point(340, 44);
        grid.Anchor   = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        page.Controls.AddRange(new Control[] { card, btnRefresh, grid });
        page.Layout += (_, _) => { grid.Width = page.Width - 360; grid.Height = page.Height - 44; };

        _ = Task.Run(async () =>
        {
            await LoadCombos();
            var d = await _repo.GetProductosAsync();
            Invoke(() => grid.DataSource = d.ToList());
        });
        return page;
    }

    // ── Precios ──────────────────────────────────────────────
    Panel BuildPreciosPage()
    {
        var page    = new Panel();
        var cmbProd = Theme.MakeCombo(300);
        var numPV   = Theme.MakeNumeric(0, 99999, 2);
        var numCP   = Theme.MakeNumeric(0, 99999, 2);
        var txtMot  = Theme.MakeTextBox(300);

        // Cargar valores actuales al seleccionar producto
        cmbProd.SelectedIndexChanged += (_, _) =>
        {
            if (cmbProd.SelectedItem is Producto p)
            {
                numPV.Value = p.Precio;
                numCP.Value = p.CostoProduccion ?? 0;
            }
        };

        var (form, _) = MakeForm(
            ("Producto",              cmbProd),
            ("Nuevo precio de venta", numPV),
            ("Nuevo costo producción",numCP),
            ("Motivo del cambio",     txtMot));

        var btnPV = Theme.MakeButton("💰 Actualizar precio", Theme.Warning);
        btnPV.Click += async (_, _) =>
        {
            if (cmbProd.SelectedItem is not Producto p) { Theme.ShowError("Seleccione producto."); return; }
            if (!Theme.Confirm($"¿Cambiar precio de venta a {numPV.Value:C}?")) return;
            try
            {
                await _repo.ActualizarPrecioVentaAsync(p.Id, numPV.Value, AppSession.EmpleadoId);
                Theme.ShowSuccess("Precio de venta actualizado.\nCambio registrado en auditoría.");
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        var btnCP = Theme.MakeButton("🔧 Actualizar costo", Theme.Warning);
        btnCP.Location = new Point(140, 0);
        btnCP.Click += async (_, _) =>
        {
            if (cmbProd.SelectedItem is not Producto p) { Theme.ShowError("Seleccione producto."); return; }
            if (!Theme.Confirm($"¿Cambiar costo de producción a {numCP.Value:C}?")) return;
            try
            {
                await _repo.ActualizarCostoProduccionAsync(p.Id, numCP.Value,
                    AppSession.EmpleadoId, txtMot.Text.Trim());
                Theme.ShowSuccess("Costo actualizado.\nLotes históricos no se modifican.");
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        var btnPanel = new Panel { AutoSize = true };
        btnPV.Location = new Point(0, 0);
        btnCP.Location = new Point(btnPV.Width + 10, 0);
        btnPanel.Controls.AddRange(new Control[] { btnPV, btnCP });

        var card = WrapCard("Actualizar Precios", form, btnPanel);
        card.Location = new Point(0, 0);
        page.Controls.Add(card);

        _ = Task.Run(async () =>
        {
            var d = await _repo.GetProductosAsync();
            Invoke(() => { cmbProd.Items.Clear(); foreach (var p in d) cmbProd.Items.Add(p); });
        });
        return page;
    }

    // ── Empleados ────────────────────────────────────────────
    Panel BuildEmpleadosPage()
    {
        var page    = new Panel();
        var txtN    = Theme.MakeTextBox();
        var txtAp   = Theme.MakeTextBox();
        var cmbSuc  = Theme.MakeCombo();
        var cmbRol  = Theme.MakeCombo();
        var grid    = Theme.MakeGrid();
        var (form, _) = MakeForm(
            ("Nombre",    txtN),
            ("Apellido",  txtAp),
            ("Sucursal",  cmbSuc),
            ("Rol",       cmbRol));

        var btn = Theme.MakeButton("+ Agregar", Theme.Accent);
        btn.Click += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txtN.Text) || string.IsNullOrWhiteSpace(txtAp.Text))
            { Theme.ShowError("Ingrese nombre y apellido."); return; }
            if (cmbSuc.SelectedItem is not Sucursal s) { Theme.ShowError("Seleccione sucursal."); return; }
            if (cmbRol.SelectedItem is not Rol r) { Theme.ShowError("Seleccione rol."); return; }
            try
            {
                // nivel/jerarquia derivados del rol elegido (sin entrada manual de numeros)
                int empId = await _repo.AgregarEmpleadoAsync(txtN.Text.Trim(), txtAp.Text.Trim(),
                    r.Id, r.Nombre, s.Id);

                // Asignar el rol elegido al empleado recien creado
                await _repo.AsignarRolAsync(empId, r.Id, AppSession.UsuarioId);

                txtN.Clear(); txtAp.Clear();
                Theme.ShowSuccess("Empleado agregado y rol asignado.");
                grid.DataSource = (await _repo.GetEmpleadosAsync()).ToList();
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        var card = WrapCard("Nuevo Empleado", form, btn);
        card.Location = new Point(0, 0);
        grid.Location = new Point(card.Width + 20, 0);
        grid.Anchor   = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        page.Controls.AddRange(new Control[] { card, grid });
        page.Layout += (_, _) => { grid.Width = page.Width - card.Width - 30; grid.Height = page.Height; };
        _ = Task.Run(async () =>
        {
            var sucs = await _repo.GetSucursalesAsync();
            var roles = await _repo.GetRolesAsync();
            var emps = await _repo.GetEmpleadosAsync();
            Invoke(() =>
            {
                foreach (var s in sucs) cmbSuc.Items.Add(s);
                foreach (var r in roles) cmbRol.Items.Add(r);
                grid.DataSource = emps.ToList();
            });
        });
        return page;
    }

    // ── Usuarios ─────────────────────────────────────────────
    Panel BuildUsuariosPage()
    {
        var page    = new Panel();
        var cmbEmp  = Theme.MakeCombo();
        var txtUser = Theme.MakeTextBox();
        var txtPass = Theme.MakeTextBox(220, true);
        var txtPass2 = Theme.MakeTextBox(220, true);
        var (form, _) = MakeForm(
            ("Empleado",          cmbEmp),
            ("Username",          txtUser),
            ("Contraseña",        txtPass),
            ("Confirmar contraseña", txtPass2));

        var btn = Theme.MakeButton("+ Crear usuario", Theme.Accent);
        btn.Click += async (_, _) =>
        {
            if (cmbEmp.SelectedItem is not Empleado e) { Theme.ShowError("Seleccione empleado."); return; }
            if (string.IsNullOrWhiteSpace(txtUser.Text)) { Theme.ShowError("Ingrese username."); return; }
            if (txtPass.Text != txtPass2.Text) { Theme.ShowError("Las contraseñas no coinciden."); return; }
            if (txtPass.Text.Length < 6) { Theme.ShowError("La contraseña debe tener al menos 6 caracteres."); return; }
            try
            {
                string hash = BCrypt.Net.BCrypt.HashPassword(txtPass.Text);
                await _repo.AgregarUsuarioAsync(e.Id, txtUser.Text.Trim(), hash);
                txtUser.Clear(); txtPass.Clear(); txtPass2.Clear();
                Theme.ShowSuccess("Usuario creado.");
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        var card = WrapCard("Nuevo Usuario", form, btn);
        card.Location = new Point(0, 0);
        page.Controls.Add(card);
        _ = Task.Run(async () =>
        {
            var emps = await _repo.GetEmpleadosAsync();
            Invoke(() => { foreach (var e in emps) cmbEmp.Items.Add(e); });
        });
        return page;
    }

    // ── Reporte Ventas ───────────────────────────────────────
    Panel BuildReporteVentasPage()
    {
        var page    = new Panel();
        var cmbAnio = Theme.MakeCombo(80);
        var cmbMes  = Theme.MakeCombo(120);
        var grid    = Theme.MakeGrid();

        int anioAct = DateTime.Now.Year;
        for (int a = anioAct; a >= anioAct - 5; a--) cmbAnio.Items.Add(a);
        cmbAnio.SelectedIndex = 0;
        cmbMes.Items.Add("Todos");
        string[] meses = { "Enero","Febrero","Marzo","Abril","Mayo","Junio",
                            "Julio","Agosto","Septiembre","Octubre","Noviembre","Diciembre" };
        foreach (var m in meses) cmbMes.Items.Add(m);
        cmbMes.SelectedIndex = 0;

        var toolbar = new FlowLayoutPanel
        {
            Height    = 44,
            Dock      = DockStyle.Top,
            BackColor = Color.White,
            Padding   = new Padding(0, 6, 0, 0),
        };
        toolbar.Controls.AddRange(new Control[]
        {
            new Label { Text = "Año:", AutoSize = true, Font = Theme.FontSmall, Margin = new Padding(0,8,4,0) },
            cmbAnio,
            new Label { Text = "Mes:", AutoSize = true, Font = Theme.FontSmall, Margin = new Padding(8,8,4,0) },
            cmbMes,
            Theme.MakeButton("🔍 Filtrar"),
        });
        ((Button)toolbar.Controls[4]).Click += async (_, _) =>
        {
            try
            {
                IEnumerable<ReporteVenta> data;
                if (cmbMes.SelectedIndex == 0)
                    data = await _repo.GetReporteVentasAsync();
                else
                    data = await _repo.GetReporteVentasMesAsync(
                        (int)cmbAnio.SelectedItem!, cmbMes.SelectedIndex);
                grid.DataSource = data.ToList();
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        grid.Dock = DockStyle.Fill;
        page.Controls.AddRange(new Control[] { grid, toolbar });
        _ = Task.Run(async () =>
        {
            var d = await _repo.GetReporteVentasAsync();
            Invoke(() => grid.DataSource = d.ToList());
        });
        return page;
    }

    // ── Reporte Produccion ───────────────────────────────────
    Panel BuildReporteProduccionPage()
    {
        var page    = new Panel();
        var cmbAnio = Theme.MakeCombo(80);
        var cmbMes  = Theme.MakeCombo(120);
        var cmbModo = Theme.MakeCombo(100);
        var grid    = Theme.MakeGrid();

        int anioAct = DateTime.Now.Year;
        for (int a = anioAct; a >= anioAct - 5; a--) cmbAnio.Items.Add(a);
        cmbAnio.SelectedIndex = 0;
        cmbMes.Items.Add("--");
        for (int m = 1; m <= 12; m++) cmbMes.Items.Add(m);
        cmbMes.SelectedIndex  = DateTime.Now.Month;
        cmbModo.Items.AddRange(new object[] { "MES", "ANIO", "RESUMEN" });
        cmbModo.SelectedIndex = 0;

        var toolbar = new FlowLayoutPanel
        {
            Height = 44, Dock = DockStyle.Top, BackColor = Color.White, Padding = new Padding(0, 6, 0, 0),
        };
        toolbar.Controls.AddRange(new Control[]
        {
            new Label { Text = "Año:",  AutoSize = true, Font = Theme.FontSmall, Margin = new Padding(0,8,4,0) },
            cmbAnio,
            new Label { Text = "Mes:",  AutoSize = true, Font = Theme.FontSmall, Margin = new Padding(8,8,4,0) },
            cmbMes,
            new Label { Text = "Modo:", AutoSize = true, Font = Theme.FontSmall, Margin = new Padding(8,8,4,0) },
            cmbModo,
            Theme.MakeButton("🔍 Consultar"),
        });
        ((Button)toolbar.Controls[6]).Click += async (_, _) =>
        {
            try
            {
                int anio = (int)cmbAnio.SelectedItem!;
                string modo = cmbModo.Text;
                if (modo == "RESUMEN")
                {
                    var d = await _repo.GetResumenProduccionAsync(anio);
                    grid.DataSource = d.ToList();
                }
                else
                {
                    int? mes = cmbMes.SelectedIndex > 0 ? (int?)cmbMes.SelectedItem : null;
                    var d = await _repo.GetReporteProduccionAsync(anio, mes, modo);
                    grid.DataSource = d.ToList();
                }
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        grid.Dock = DockStyle.Fill;
        page.Controls.AddRange(new Control[] { grid, toolbar });
        return page;
    }

    // ── Auditoria ────────────────────────────────────────────
    Panel BuildAuditoriaPage()
    {
        var page = new Panel();
        var grid = Theme.MakeGrid();
        var btn  = Theme.MakeButton("↻ Actualizar");
        btn.Location = new Point(0, 0);
        grid.Location = new Point(0, 44);
        grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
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

    // ── Transferencias ────────────────────────────────────────
    Panel BuildTransferenciasPage()
    {
        var page = new Panel();

        var lblHist = new Label { Text = "Historial de transferencias", Font = Theme.FontMedium,
            ForeColor = Theme.TextDark, AutoSize = true, Location = new Point(320, 0) };
        var grid = Theme.MakeGrid();
        grid.Location = new Point(320, 26);
        grid.Anchor   = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

        var lblTit  = new Label { Text = "Enviar productos a sucursal", Font = Theme.FontMedium,
            ForeColor = Theme.TextDark, AutoSize = true, Location = new Point(0, 0) };
        var lblS    = new Label { Text = "Sucursal destino:", AutoSize = true, Location = new Point(0, 32), Font = Theme.FontSmall, ForeColor = Theme.TextGray };
        var cmbSuc  = new ComboBox { Location = new Point(0, 50), Width = 280, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.FontNormal };
        var lblP    = new Label { Text = "Producto:", AutoSize = true, Location = new Point(0, 90), Font = Theme.FontSmall, ForeColor = Theme.TextGray };
        var cmbProd = new ComboBox { Location = new Point(0, 108), Width = 280, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.FontNormal };
        var lblStk  = new Label { Text = "Stock en CENTRAL: —", AutoSize = true, Location = new Point(0, 142), Font = Theme.FontSmall, ForeColor = Theme.TextGray };
        var lblC    = new Label { Text = "Cantidad a enviar:", AutoSize = true, Location = new Point(0, 162), Font = Theme.FontSmall, ForeColor = Theme.TextGray };
        var numCant = new NumericUpDown { Location = new Point(0, 180), Width = 120, Minimum = 1, Maximum = 99999, Font = Theme.FontNormal };
        var lblO    = new Label { Text = "Observación:", AutoSize = true, Location = new Point(0, 220), Font = Theme.FontSmall, ForeColor = Theme.TextGray };
        var txtObs  = new TextBox { Location = new Point(0, 238), Width = 280, Font = Theme.FontNormal };
        var btnEnv  = Theme.MakeButton("🚛 Enviar", Theme.Accent);
        btnEnv.Width    = 140;
        btnEnv.Location = new Point(0, 274);

        cmbProd.SelectedIndexChanged += async (_, _) =>
        {
            if (cmbProd.SelectedItem is Producto p)
            {
                var stock = await _repo.GetStockCentralAsync();
                var item  = stock.FirstOrDefault(s => s.ProductoId == p.Id);
                lblStk.Text      = $"Stock en CENTRAL: {item?.StockActual ?? 0}";
                lblStk.ForeColor = (item?.StockActual ?? 0) > 0 ? Theme.Success : Theme.Danger;
            }
        };

        btnEnv.Click += async (_, _) =>
        {
            if (cmbSuc.SelectedItem  is not Sucursal s) { Theme.ShowError("Seleccione sucursal destino."); return; }
            if (cmbProd.SelectedItem is not Producto p) { Theme.ShowError("Seleccione producto."); return; }
            if (!Theme.Confirm($"¿Enviar {numCant.Value} x {p.Nombre} a {s.Nombre}?")) return;
            try
            {
                await _repo.CrearTransferenciaAsync(s.Id, AppSession.EmpleadoId,
                    p.Id, (int)numCant.Value, txtObs.Text.Trim());
                Theme.ShowSuccess($"Transferencia creada.\n{numCant.Value} x {p.Nombre} → {s.Nombre}\nEstado: PENDIENTE hasta que la sucursal confirme.");
                txtObs.Clear();
                grid.DataSource = (await _repo.GetTransferenciasAsync()).ToList();
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        page.Controls.AddRange(new Control[]
        {
            lblTit, lblS, cmbSuc, lblP, cmbProd, lblStk, lblC, numCant, lblO, txtObs, btnEnv,
            lblHist, grid
        });
        page.Layout += (_, _) => { grid.Width = page.Width - 330; grid.Height = page.Height - 26; };

        _ = Task.Run(async () =>
        {
            try
            {
                var sucs  = await _repo.GetSucursalesAsync();
                var prods = await _repo.GetStockCentralAsync();
                var trans = await _repo.GetTransferenciasAsync();
                Invoke(() =>
                {
                    foreach (var s in sucs.Where(s => !s.EsCentral)) cmbSuc.Items.Add(s);
                    foreach (var s in prods.Where(s => s.StockActual > 0))
                        cmbProd.Items.Add(new Producto { Id = s.ProductoId, Nombre = s.Producto,
                            Categoria = s.Categoria });
                    grid.DataSource = trans.ToList();
                });
            }
            catch (Exception ex) { Invoke(() => Theme.ShowError(ex.Message)); }
        });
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

        var lblEmp = new Label { Text = "Empleado:", Font = Theme.FontSmall,
            ForeColor = Theme.TextGray, AutoSize = true, Location = new Point(0, 250) };
        var cmbEmp = new ComboBox { Location = new Point(0, 268), Width = 280,
            DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.FontNormal };
        var picEmp = new PictureBox { Location = new Point(0, 304), Width = 140, Height = 140,
            BorderStyle = BorderStyle.FixedSingle, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White };
        var btnSubirEmp = Theme.MakeButton("📤 Subir foto", Theme.Accent);
        btnSubirEmp.Width = 140; btnSubirEmp.Location = new Point(150, 304);

        // -- Columna derecha: facturas con tabs por tipo --
        var lblFact = new Label { Text = "Facturas (todas las sucursales)", Font = Theme.FontMedium,
            ForeColor = Theme.TextDark, AutoSize = true, Location = new Point(320, 0) };

        var tabs = new TabControl { Location = new Point(320, 30) };
        var tabVentas  = new TabPage("Ventas");
        var tabCompras = new TabPage("Compras");
        tabs.TabPages.Add(tabVentas);
        tabs.TabPages.Add(tabCompras);

        var gridVentas  = Theme.MakeGrid();
        var gridCompras = Theme.MakeGrid();
        var btnDescVentas  = Theme.MakeButton("⬇ Descargar PDF", Theme.Success);
        var btnDescCompras = Theme.MakeButton("⬇ Descargar PDF", Theme.Success);
        btnDescVentas.Width = 160; btnDescVentas.Location = new Point(0, 0);
        btnDescCompras.Width = 160; btnDescCompras.Location = new Point(0, 0);
        gridVentas.Location = new Point(0, 36);
        gridCompras.Location = new Point(0, 36);
        gridVentas.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        gridCompras.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        tabVentas.Controls.AddRange(new Control[] { btnDescVentas, gridVentas });
        tabCompras.Controls.AddRange(new Control[] { btnDescCompras, gridCompras });

        page.Layout += (_, _) =>
        {
            tabs.Width  = page.Width  - 330;
            tabs.Height = page.Height - 30;
            gridVentas.Width  = tabVentas.Width;
            gridVentas.Height = tabVentas.Height - 36;
            gridCompras.Width  = tabCompras.Width;
            gridCompras.Height = tabCompras.Height - 36;
        };

        // Fotos producto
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

        // Fotos empleado
        cmbEmp.SelectedIndexChanged += async (_, _) =>
        {
            if (cmbEmp.SelectedItem is not Empleado e) return;
            var bytes = await _repo.GetFotoEmpleadoAsync(e.Id);
            picEmp.Image = bytes != null ? ImageFromBytes(bytes) : null;
        };
        btnSubirEmp.Click += async (_, _) =>
        {
            if (cmbEmp.SelectedItem is not Empleado e) { Theme.ShowError("Seleccione un empleado."); return; }
            using var ofd = new OpenFileDialog { Filter = "Imagenes|*.jpg;*.jpeg;*.png" };
            if (ofd.ShowDialog() != DialogResult.OK) return;
            try
            {
                var bytes = await File.ReadAllBytesAsync(ofd.FileName);
                await _repo.SubirFotoEmpleadoAsync(e.Id, bytes);
                picEmp.Image = ImageFromBytes(bytes);
                Theme.ShowSuccess("Foto de empleado guardada en MongoDB.");
            }
            catch (Exception ex) { Theme.ShowError(ex.Message); }
        };

        // Facturas ventas (todas las sucursales)
        async Task LoadFacturasVentas()
        {
            try
            {
                var facturas = await _repo.ListarFacturasVentasAsync();
                gridVentas.DataSource = facturas.Select(f => new
                {
                    f.VentaId, f.SucursalNombre, f.Fecha, f.ClienteNombre, f.EmpleadoNombre, f.Total
                }).ToList();
            }
            catch (Exception ex) { Theme.ShowError($"Mongo: {ex.Message}"); }
        }
        btnDescVentas.Click += async (_, _) =>
        {
            if (gridVentas.SelectedRows.Count == 0) { Theme.ShowError("Seleccione una factura."); return; }
            dynamic row = gridVentas.SelectedRows[0].DataBoundItem!;
            int ventaId = (int)row.VentaId;
            int sucId   = (int)(await _repo.GetSucursalesAsync())
                .First(s => s.Nombre == (string)row.SucursalNombre).Id;
            try
            {
                var pdf = await _repo.GetPdfVentaAsync(ventaId, sucId);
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

        // Facturas compras
        async Task LoadFacturasCompras()
        {
            try
            {
                var facturas = await _repo.ListarFacturasComprasAsync();
                gridCompras.DataSource = facturas.Select(f => new
                {
                    f.CompraId, f.ProveedorNombre, f.Fecha, f.EmpleadoNombre, f.Total
                }).ToList();
            }
            catch (Exception ex) { Theme.ShowError($"Mongo: {ex.Message}"); }
        }
        btnDescCompras.Click += async (_, _) =>
        {
            if (gridCompras.SelectedRows.Count == 0) { Theme.ShowError("Seleccione una factura."); return; }
            dynamic row = gridCompras.SelectedRows[0].DataBoundItem!;
            int compraId = (int)row.CompraId;
            try
            {
                var pdf = await _repo.GetPdfCompraAsync(compraId);
                if (pdf == null) { Theme.ShowError("No se encontro el comprobante."); return; }
                using var sfd = new SaveFileDialog { FileName = $"factura_compra_{compraId}.png", Filter = "PNG|*.png" };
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
            lblEmp, cmbEmp, picEmp, btnSubirEmp,
            lblFact, tabs
        });

        _ = Task.Run(async () =>
        {
            try
            {
                var prods = await _repo.GetProductosAsync();
                var emps  = await _repo.GetEmpleadosAsync();
                Invoke(() =>
                {
                    foreach (var p in prods) cmbProd.Items.Add(p);
                    foreach (var e in emps)  cmbEmp.Items.Add(e);
                });
                await LoadFacturasVentas();
                await LoadFacturasCompras();
            }
            catch (Exception ex) { Invoke(() => Theme.ShowError(ex.Message)); }
        });

        return page;
    }

    // Helper: bytes -> Image
    static Image ImageFromBytes(byte[] bytes)
    {
        using var ms = new MemoryStream(bytes);
        return Image.FromStream(ms);
    }
}
