// CentralRepo.cs
// CAMBIOS:
//   - RegistrarCompraAsync: genera factura PDF y la guarda en MongoDB
//   - GetProductosAsync: carga fotos desde MongoDB opcionales
//   - Metodos de foto para productos, clientes y empleados
//   - ListarFacturasVentasAsync: todas las sucursales
//   - ListarFacturasComprasAsync

using TorcyApp.Config;
using TorcyApp.Helpers;
using TorcyApp.Models;

namespace TorcyApp.Repositories;

public class CentralRepo
{
    // ── Catalogos ─────────────────────────────────────────────

    public Task<IEnumerable<Sucursal>> GetSucursalesAsync() =>
        DbHelper.QuerySqlAsync<Sucursal>(
            "SELECT id, nombre, ISNULL(direccion,'') AS direccion, es_central AS EsCentral, activo FROM sucursal");

    public Task<IEnumerable<Proveedor>> GetProveedoresAsync() =>
        DbHelper.QuerySqlAsync<Proveedor>(
            "SELECT id, nombre, ISNULL(contacto,'') AS contacto, ISNULL(telefono,'') AS telefono, activo FROM proveedor WHERE activo=1");

    public Task<IEnumerable<TipoProducto>> GetTiposProductoAsync() =>
        DbHelper.QuerySqlAsync<TipoProducto>(
            "SELECT id, nombre, categoria FROM tipo_producto");

    // Productos + fotos desde MongoDB opcionales
    public async Task<IEnumerable<Producto>> GetProductosAsync(bool cargarFotos = false)
    {
        var productos = await DbHelper.QuerySqlAsync<Producto>(
            @"SELECT p.id, p.nombre, p.precio, p.costo_produccion AS CostoProduccion,
                     p.activo, p.tipo_producto_id AS TipoProductoId,
                     tp.nombre AS TipoNombre, tp.categoria
              FROM producto p
              JOIN tipo_producto tp ON tp.id = p.tipo_producto_id
              ORDER BY tp.categoria, p.nombre");

        if (cargarFotos)
        {
            var lista = productos.ToList();
            foreach (var p in lista)
                p.FotoBytes = await MongoHelper.GetFotoProductoAsync(p.Id);
            return lista;
        }
        return productos;
    }

    public Task<IEnumerable<Empleado>> GetEmpleadosAsync() =>
        DbHelper.QuerySqlAsync<Empleado>(
            "SELECT id, nombre, apellido, nivel, jerarquia, sucursal_id AS SucursalId, activo FROM empleado WHERE activo=1");

    public Task<IEnumerable<Rol>> GetRolesAsync() =>
        DbHelper.QuerySqlAsync<Rol>(
            "SELECT id, nombre, ISNULL(descripcion,'') AS descripcion FROM rol");

    // ── Agregar ───────────────────────────────────────────────

    public Task AgregarSucursalAsync(string nombre, string? direccion) =>
        DbHelper.ExecSpAsync("sp_agregar_sucursal", new { nombre, direccion });

    public Task AgregarProveedorAsync(string nombre, string? contacto, string? telefono) =>
        DbHelper.ExecSpAsync("sp_agregar_proveedor", new { nombre, contacto, telefono });

    public Task AgregarTipoProductoAsync(string nombre, string categoria) =>
        DbHelper.ExecSpAsync("sp_agregar_tipo_producto", new { nombre, categoria });

    public Task AgregarProductoAsync(string nombre, decimal precio,
        decimal? costoProduccion, int tipoProductoId) =>
        DbHelper.ExecSpAsync("sp_agregar_producto",
            new { nombre, precio, costo_produccion = costoProduccion, tipo_producto_id = tipoProductoId });

    public async Task<int> AgregarEmpleadoAsync(string nombre, string apellido,
        int nivel, string jerarquia, int sucursalId) =>
        (await DbHelper.ExecSpReturnAsync<int?>("sp_agregar_empleado",
            new { nombre, apellido, nivel, jerarquia, sucursal_id = sucursalId })) ?? 0;

    public Task AgregarUsuarioAsync(int empleadoId, string username, string contra) =>
        DbHelper.ExecSpAsync("sp_agregar_usuario",
            new { empleado_id = empleadoId, username, contra });

    public Task AgregarRolAsync(string nombre, string? descripcion) =>
        DbHelper.ExecSpAsync("sp_agregar_rol", new { nombre, descripcion });

    public Task AsignarRolAsync(int empleadoId, int rolId, int asignadoPor) =>
        DbHelper.ExecSpAsync("sp_asignar_rol",
            new { empleado_id = empleadoId, rol_id = rolId, asignado_por = asignadoPor });

    // ── Precios ───────────────────────────────────────────────

    public Task ActualizarPrecioVentaAsync(int productoId, decimal nuevoPrecio, int empleadoId) =>
        DbHelper.ExecSpAsync("sp_actualizar_precio_venta",
            new { producto_id = productoId, nuevo_precio = nuevoPrecio, empleado_id = empleadoId });

    public Task ActualizarCostoProduccionAsync(int productoId, decimal nuevoCosto,
        int empleadoId, string? motivo) =>
        DbHelper.ExecSpAsync("sp_actualizar_costo_produccion",
            new { producto_id = productoId, nuevo_costo = nuevoCosto,
                  empleado_id = empleadoId, motivo });

    // ── Inventario ────────────────────────────────────────────

    // Compra: SQL + genera factura en MongoDB
    public async Task<int> RegistrarCompraAsync(int proveedorId, int empleadoId,
        int productoId, int cantidad)
    {
        // 1. Registrar en SQL, obtener compra_id
        var resultado = await DbHelper.ExecSpReturnAsync<ResultadoTransaccion>("sp_txn_compra",
            new { proveedor_id = proveedorId, empleado_id = empleadoId,
                  producto_id = productoId, cantidad });

        if (resultado == null) return 0;

        // 2. Construir y guardar factura en MongoDB
        try
        {
            var proveedor = (await DbHelper.QuerySqlAsync<Proveedor>(
                "SELECT nombre FROM proveedor WHERE id = @id", new { id = proveedorId }))
                .FirstOrDefault();
            var empleado  = (await DbHelper.QuerySqlAsync<Empleado>(
                "SELECT nombre, apellido FROM empleado WHERE id = @id", new { id = empleadoId }))
                .FirstOrDefault();
            var producto  = (await DbHelper.QuerySqlAsync<Producto>(
                "SELECT nombre, precio FROM producto WHERE id = @id", new { id = productoId }))
                .FirstOrDefault();

            var linea = new FacturaLinea
            {
                Producto   = producto?.Nombre ?? "",
                Cantidad   = cantidad,
                PrecioUnit = producto?.Precio ?? 0,
                Subtotal   = (producto?.Precio ?? 0) * cantidad,
            };

            var factura = new FacturaCompra
            {
                CompraId        = resultado.CompraId,
                TxnId           = resultado.TxnId,
                SucursalId      = 1,   // siempre CENTRAL
                ProveedorNombre = proveedor?.Nombre ?? "",
                EmpleadoNombre  = empleado?.NombreCompleto ?? "",
                Fecha           = DateTime.Now,
                Lineas          = new List<FacturaLinea> { linea },
                Total           = linea.Subtotal,
            };
            factura.Pdf = PdfHelper.GenerarFacturaCompra(factura);

            await MongoHelper.GuardarFacturaCompraAsync(factura);
        }
        catch
        {
            // Si MongoDB falla, la compra igual quedo en SQL
        }

        return resultado.CompraId;
    }

    public Task RegistrarFabricacionAsync(int empleadoId, int productoId,
        int cantidadFabricada, string? observacion) =>
        DbHelper.ExecSpAsync("sp_fabricacion",
            new { empleado_id = empleadoId, producto_id = productoId,
                  cantidad_fabricada = cantidadFabricada, observacion });

    // ── Stock ─────────────────────────────────────────────────

    public Task<IEnumerable<StockItem>> GetStockGlobalAsync() =>
        DbHelper.QuerySqlAsync<StockItem>(
            @"SELECT sucursal_id AS SucursalId, sucursal, producto_id AS ProductoId,
                     producto, categoria, costo_referencia AS CostoReferencia,
                     stock_actual AS StockActual
              FROM vw_stock_consolidado
              WHERE stock_actual > 0
              ORDER BY sucursal, producto");

    public Task<IEnumerable<StockItem>> GetStockCentralAsync() =>
        DbHelper.QuerySqlAsync<StockItem>(
            @"SELECT 1 AS SucursalId, 'CENTRAL' AS Sucursal,
                     producto_id AS ProductoId, producto, categoria,
                     costo_referencia AS CostoReferencia, stock_actual AS StockActual
              FROM vw_stock_central
              WHERE stock_actual >= 0
              ORDER BY producto");

    // ── Reportes SQL ──────────────────────────────────────────

    public Task<IEnumerable<ReporteVenta>> GetReporteVentasAsync() =>
        DbHelper.QuerySqlAsync<ReporteVenta>(
            @"SELECT venta_id AS VentaId, sucursal, anio, mes_num AS MesNum, mes,
                     fecha, cliente, empleado, categoria, producto,
                     cantidad, precio_unit AS PrecioUnit, subtotal
              FROM vw_reporte_ventas_global ORDER BY fecha DESC");

    public Task<IEnumerable<ReporteVenta>> GetReporteVentasMesAsync(int anio, int mes) =>
        DbHelper.QuerySqlAsync<ReporteVenta>(
            @"SELECT venta_id AS VentaId, sucursal, anio, mes_num AS MesNum, mes,
                     fecha, cliente, empleado, categoria, producto,
                     cantidad, precio_unit AS PrecioUnit, subtotal
              FROM vw_reporte_ventas_global
              WHERE anio=@anio AND mes_num=@mes ORDER BY fecha DESC",
            new { anio, mes });

    public Task<IEnumerable<ReporteProduccion>> GetReporteProduccionAsync(
        int anio, int? mes, string modo) =>
        DbHelper.QuerySpAsync<ReporteProduccion>("sp_reporte_produccion",
            new { anio, mes, modo });

    public Task<IEnumerable<ReporteProduccionResumen>> GetResumenProduccionAsync(int anio) =>
        DbHelper.QuerySpAsync<ReporteProduccionResumen>("sp_reporte_produccion_resumen",
            new { anio });

    // ── Transferencias ────────────────────────────────────────
    // Todo dentro de CentralDB (tabla transferencia vive aqui)
    // No requiere linked server

    public Task<IEnumerable<Transferencia>> GetTransferenciasAsync() =>
        DbHelper.QuerySqlAsync<Transferencia>(
            @"SELECT t.id, t.sucursal_origen as SucursalOrigen,
                     so.nombre as OrigenNombre,
                     t.sucursal_destino as SucursalDestino,
                     sd.nombre as DestinoNombre,
                     e.nombre + ' ' + e.apellido as Empleado,
                     t.fecha_creacion as FechaCreacion,
                     t.estado,
                     t.observacion
              FROM transferencia t
              JOIN sucursal so ON so.id = t.sucursal_origen
              JOIN sucursal sd ON sd.id = t.sucursal_destino
              JOIN empleado e  ON e.id  = t.empleado_id
              ORDER BY t.fecha_creacion DESC");

    public Task<IEnumerable<DetalleTransferencia>> GetDetalleTransferenciaAsync(int transferenciaId) =>
        DbHelper.QuerySqlAsync<DetalleTransferencia>(
            @"SELECT dt.transferencia_id as TransferenciaId,
                     dt.producto_id as ProductoId,
                     p.nombre as Producto,
                     dt.cantidad
              FROM detalle_transferencia dt
              JOIN producto p ON p.id = dt.producto_id
              WHERE dt.transferencia_id = @id",
            new { id = transferenciaId });

    public Task CrearTransferenciaAsync(int sucursalDestino, int empleadoId,
        int productoId, int cantidad, string? observacion) =>
        DbHelper.ExecSpAsync("sp_transferencia_crear_simple",
            new { sucursal_destino = sucursalDestino,
                  empleado_id      = empleadoId,
                  producto_id      = productoId,
                  cantidad,
                  observacion });

    public Task<IEnumerable<Transferencia>> GetTransferenciasPendientesAsync() =>
        DbHelper.QuerySqlAsync<Transferencia>(
            @"SELECT t.id, t.sucursal_origen as SucursalOrigen,
                     so.nombre as OrigenNombre,
                     t.sucursal_destino as SucursalDestino,
                     sd.nombre as DestinoNombre,
                     e.nombre + ' ' + e.apellido as Empleado,
                     t.fecha_creacion as FechaCreacion,
                     t.estado, t.observacion
              FROM transferencia t
              JOIN sucursal so ON so.id = t.sucursal_origen
              JOIN sucursal sd ON sd.id = t.sucursal_destino
              JOIN empleado e  ON e.id  = t.empleado_id
              WHERE t.estado = 'PENDIENTE'
              ORDER BY t.fecha_creacion DESC");

    // ── Auditoria ─────────────────────────────────────────────

    public Task<IEnumerable<AuditoriaItem>> GetAuditoriaAsync(int? top = 500) =>
        DbHelper.QuerySqlAsync<AuditoriaItem>(
            @$"SELECT TOP (@top) id, sucursal_id AS SucursalId, tabla_afectada AS TablaAfectada,
                      accion, registro_id AS RegistroId, campo_modificado AS CampoModificado,
                      valor_anterior AS ValorAnterior, valor_nuevo AS ValorNuevo,
                      usuario_id AS UsuarioId, fecha
               FROM auditoria ORDER BY fecha DESC",
            new { top });

    // ── Fotos (MongoDB) ───────────────────────────────────────

    public Task SubirFotoProductoAsync(int productoId, byte[] foto)
        => MongoHelper.GuardarFotoProductoAsync(productoId, foto);

    public Task<byte[]?> GetFotoProductoAsync(int productoId)
        => MongoHelper.GetFotoProductoAsync(productoId);

    public Task SubirFotoEmpleadoAsync(int empleadoId, byte[] foto)
        => MongoHelper.GuardarFotoEmpleadoAsync(empleadoId, foto);

    public Task<byte[]?> GetFotoEmpleadoAsync(int empleadoId)
        => MongoHelper.GetFotoEmpleadoAsync(empleadoId);

    // ── Facturas (MongoDB) ────────────────────────────────────

    // Todas las facturas de ventas de todas las sucursales
    public Task<List<FacturaVenta>> ListarFacturasVentasAsync(
        DateTime? desde = null, DateTime? hasta = null)
        => MongoHelper.ListarTodasFacturasVentaAsync(desde, hasta);

    // Facturas de ventas de una sucursal especifica
    public Task<List<FacturaVenta>> ListarFacturasVentasSucursalAsync(
        int sucursalId, DateTime? desde = null, DateTime? hasta = null)
        => MongoHelper.ListarFacturasVentaAsync(sucursalId, desde, hasta);

    // Facturas de compras (siempre CENTRAL)
    public Task<List<FacturaCompra>> ListarFacturasComprasAsync(
        DateTime? desde = null, DateTime? hasta = null)
        => MongoHelper.ListarFacturasCompraAsync(desde, hasta);

    public Task<byte[]?> GetPdfVentaAsync(int ventaId, int sucursalId)
        => MongoHelper.GetPdfVentaAsync(ventaId, sucursalId);

    public Task<byte[]?> GetPdfCompraAsync(int compraId)
        => MongoHelper.GetPdfCompraAsync(compraId);
}
