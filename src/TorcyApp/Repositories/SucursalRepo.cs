// SucursalRepo.cs
// CAMBIOS:
//   - RegistrarVentaAsync: genera factura PDF y la guarda en MongoDB
//   - AgregarClienteAsync: devuelve cliente_id para subir foto
//   - GetClientesAsync: carga fotos desde MongoDB en memoria
//   - GetProductosAsync: carga fotos desde MongoDB en memoria
//   - Metodos de foto: SubirFotoProductoAsync, SubirFotoClienteAsync

using TorcyApp.Config;
using TorcyApp.Helpers;
using TorcyApp.Models;

namespace TorcyApp.Repositories;

public class SucursalRepo
{
    // ── Catalogos locales ────────────────────────────────────

    // Productos locales + fotos desde MongoDB
    public async Task<IEnumerable<Producto>> GetProductosAsync(bool cargarFotos = false)
    {
        var productos = await DbHelper.QuerySqlAsync<Producto>(
            @"SELECT p.id, p.nombre, p.precio, p.activo, p.tipo_producto_id AS TipoProductoId,
                     tp.nombre AS TipoNombre, tp.categoria
              FROM producto p
              JOIN tipo_producto tp ON tp.id = p.tipo_producto_id
              WHERE p.activo = 1
              ORDER BY p.nombre");

        if (cargarFotos)
        {
            var lista = productos.ToList();
            foreach (var p in lista)
                p.FotoBytes = await MongoHelper.GetFotoProductoAsync(p.Id);
            return lista;
        }
        return productos;
    }

    // Clientes locales (todas las sucursales gracias a replicacion)
    // + fotos desde MongoDB
    public async Task<IEnumerable<Cliente>> GetClientesAsync(bool cargarFotos = false)
    {
        var clientes = await DbHelper.QuerySqlAsync<Cliente>(
            "SELECT id, nombre, sucursal_id AS SucursalId FROM cliente ORDER BY nombre");

        if (cargarFotos)
        {
            var lista = clientes.ToList();
            foreach (var c in lista)
                c.FotoBytes = await MongoHelper.GetFotoClienteAsync(c.Id);
            return lista;
        }
        return clientes;
    }

    public Task<IEnumerable<Empleado>> GetEmpleadosAsync() =>
        DbHelper.QuerySqlAsync<Empleado>(
            "SELECT id, nombre, apellido, nivel, jerarquia, sucursal_id AS SucursalId, activo FROM empleado WHERE activo=1");

    // ── Stock local (100% offline) ───────────────────────────

    public Task<IEnumerable<StockItem>> GetStockAsync() =>
        DbHelper.QuerySqlAsync<StockItem>(
            @"SELECT producto_id AS ProductoId, producto, categoria,
                     stock_actual AS StockActual
              FROM vw_stock_local
              ORDER BY producto");

    // ── Venta: SQL + PDF en MongoDB ──────────────────────────

    public async Task<int> RegistrarVentaAsync(int clienteId, int empleadoId,
        int productoId, int cantidad)
    {
        // 1. Registrar en SQL, obtener venta_id
        var resultado = await DbHelper.ExecSpReturnAsync<ResultadoTransaccion>("sp_txn_venta",
            new { cliente_id = clienteId, empleado_id = empleadoId,
                  producto_id = productoId, cantidad });

        if (resultado == null) return 0;

        // 2. Construir y guardar factura en MongoDB
        try
        {
            var cliente  = (await DbHelper.QuerySqlAsync<Cliente>(
                "SELECT nombre FROM cliente WHERE id = @id", new { id = clienteId }))
                .FirstOrDefault();
            var empleado = (await DbHelper.QuerySqlAsync<Empleado>(
                "SELECT nombre, apellido FROM empleado WHERE id = @id", new { id = empleadoId }))
                .FirstOrDefault();
            var producto = (await DbHelper.QuerySqlAsync<Producto>(
                "SELECT nombre, precio FROM producto WHERE id = @id", new { id = productoId }))
                .FirstOrDefault();

            var linea = new FacturaLinea
            {
                Producto  = producto?.Nombre ?? "",
                Cantidad  = cantidad,
                PrecioUnit = producto?.Precio ?? 0,
                Subtotal  = (producto?.Precio ?? 0) * cantidad,
            };

            var factura = new FacturaVenta
            {
                VentaId        = resultado.VentaId,
                TxnId          = resultado.TxnId,
                SucursalId     = AppSession.SucursalId,
                SucursalNombre = AppSession.SucursalNombre,
                ClienteNombre  = cliente?.Nombre ?? "",
                EmpleadoNombre = empleado?.NombreCompleto ?? "",
                Fecha          = DateTime.Now,
                Lineas         = new List<FacturaLinea> { linea },
                Total          = linea.Subtotal,
            };
            factura.Pdf = PdfHelper.GenerarFacturaVenta(factura);

            await MongoHelper.GuardarFacturaVentaAsync(factura);
        }
        catch
        {
            // Si MongoDB falla, la venta igual quedo en SQL
            // El PDF se puede regenerar despues
        }

        return resultado.VentaId;
    }

    // ── Clientes ─────────────────────────────────────────────

    public async Task<int> AgregarClienteAsync(string nombre)
    {
        // El SP inserta en cliente local y encola sync a central
        // al sincronizar llega a todas las sucursales
        await DbHelper.ExecSpAsync("sp_agregar_cliente", new { nombre });
        var result = await DbHelper.QuerySqlAsync<int>(
            "SELECT TOP 1 id FROM cliente ORDER BY id DESC");
        return result.FirstOrDefault();
    }

    // ── Transferencias (consulta directa a CentralDB) ────────
    // La tabla transferencia vive en CentralDB. En lugar de
    // linked server, abrimos una segunda conexion directa a
    // CentralDB usando centralConnStr (de AppSession.Nodos).
    // Si CENTRAL esta caido, esto simplemente falla y se captura
    // en la UI con el mensaje de error correspondiente.

    public Task<IEnumerable<Transferencia>> GetTransferenciasPendientesAsync(string centralConnStr) =>
        DbHelper.QuerySqlAsync<Transferencia>(
            @"SELECT t.id,
                     t.sucursal_origen  as SucursalOrigen,
                     so.nombre          as OrigenNombre,
                     t.sucursal_destino as SucursalDestino,
                     sd.nombre          as DestinoNombre,
                     e.nombre + ' ' + e.apellido as Empleado,
                     t.fecha_creacion   as FechaCreacion,
                     t.estado,
                     t.observacion
              FROM transferencia t
              JOIN sucursal so ON so.id = t.sucursal_origen
              JOIN sucursal sd ON sd.id = t.sucursal_destino
              JOIN empleado e  ON e.id  = t.empleado_id
              WHERE t.sucursal_destino = @suc_id
                AND t.estado = 'PENDIENTE'
              ORDER BY t.fecha_creacion DESC",
            new { suc_id = AppSession.SucursalId },
            centralConnStr);

    public Task<IEnumerable<DetalleTransferencia>> GetDetalleTransferenciaAsync(
        string centralConnStr, int transferenciaId) =>
        DbHelper.QuerySqlAsync<DetalleTransferencia>(
            @"SELECT dt.transferencia_id as TransferenciaId,
                     dt.producto_id      as ProductoId,
                     p.nombre            as Producto,
                     dt.cantidad
              FROM detalle_transferencia dt
              JOIN producto p ON p.id = dt.producto_id
              WHERE dt.transferencia_id = @id",
            new { id = transferenciaId },
            centralConnStr);

    // Ejecuta sp_transferencia_confirmar_simple directamente en CentralDB
    // Todo el SP opera dentro de CentralDB (sin MSDTC, sin linked server)
    public async Task ConfirmarTransferenciaAsync(string centralConnStr, Transferencia t)
    {
        // 1. Traer detalle ANTES de confirmar (mientras sigue PENDIENTE)
        var detalle = (await GetDetalleTransferenciaAsync(centralConnStr, t.Id)).ToList();

        // 2. Confirmar en CentralDB (actualiza ledger global + estado=CONFIRMADA)
        await DbHelper.ExecSpAsync("sp_transferencia_confirmar_simple",
            new { transferencia_id = t.Id, empleado_id = AppSession.EmpleadoId },
            centralConnStr);

        // 3. Registrar entrada LOCAL (100% local, sin CENTRAL_SERVER)
        //    para que vw_stock_local refleje el aumento de stock
        var txnId = (await DbHelper.ExecSpReturnAsync<int?>("sp_recibir_transferencia_iniciar",
            new { empleado_id = AppSession.EmpleadoId, transferencia_ref_id = t.Id, sucursal_origen = t.SucursalOrigen })) ?? 0;

        foreach (var item in detalle)
        {
            await DbHelper.ExecSpAsync("sp_recibir_transferencia_item",
                new { txn_id = txnId, producto_id = item.ProductoId, cantidad = item.Cantidad });
        }
    }

    // ── Fotos (MongoDB) ──────────────────────────────────────

    public Task SubirFotoProductoAsync(int productoId, byte[] foto)
        => MongoHelper.GuardarFotoProductoAsync(productoId, foto);

    public Task<byte[]?> GetFotoProductoAsync(int productoId)
        => MongoHelper.GetFotoProductoAsync(productoId);

    public Task SubirFotoClienteAsync(int clienteId, byte[] foto)
        => MongoHelper.GuardarFotoClienteAsync(clienteId, foto);

    public Task<byte[]?> GetFotoClienteAsync(int clienteId)
        => MongoHelper.GetFotoClienteAsync(clienteId);

    // ── Facturas (MongoDB) ───────────────────────────────────

    public Task<byte[]?> GetPdfVentaAsync(int ventaId)
        => MongoHelper.GetPdfVentaAsync(ventaId, AppSession.SucursalId);

    public Task<List<FacturaVenta>> ListarFacturasAsync(DateTime? desde = null, DateTime? hasta = null)
        => MongoHelper.ListarFacturasVentaAsync(AppSession.SucursalId, desde, hasta);

    // ── Sincronizacion ───────────────────────────────────────

    public async Task<bool> SincronizarAsync(string centralConnStr)
    {
        var disponible = await DbHelper.VerificarCentralAsync(centralConnStr);
        if (!disponible) return false;
        await DbHelper.ExecSpAsync("sp_sincronizar_a_central");
        return true;
    }

    public async Task<bool> ReplicarFullAsync(string centralConnStr)
    {
        var disponible = await DbHelper.VerificarCentralAsync(centralConnStr);
        if (!disponible) return false;
        await DbHelper.ExecSpAsync("sp_replicar_full");
        return true;
    }

    public async Task<bool> ReplicarIncrementalAsync(string centralConnStr)
    {
        var disponible = await DbHelper.VerificarCentralAsync(centralConnStr);
        if (!disponible) return false;
        await DbHelper.ExecSpAsync("sp_replicar_incremental");
        return true;
    }

    public async Task<bool> VerificarConexionCentralAsync(string centralConnStr)
    {
        var disponible = await DbHelper.VerificarCentralAsync(centralConnStr);
        if (!disponible) return false;
        await DbHelper.ExecSpAsync("sp_verificar_conexion_central");
        return true;
    }

    // ── Auditoria ────────────────────────────────────────────

    public Task<IEnumerable<AuditoriaItem>> GetAuditoriaAsync() =>
        DbHelper.QuerySqlAsync<AuditoriaItem>(
            @"SELECT TOP 200 id, sucursal_id AS SucursalId,
                     tabla_afectada AS TablaAfectada, accion,
                     registro_id AS RegistroId,
                     campo_modificado AS CampoModificado,
                     valor_anterior AS ValorAnterior,
                     valor_nuevo AS ValorNuevo,
                     usuario_id AS UsuarioId, fecha
              FROM auditoria ORDER BY fecha DESC");

    // ── Historial de ventas (local) ──────────────────────────
    public Task<IEnumerable<VentaHistorialItem>> GetHistorialVentasAsync() =>
        DbHelper.QuerySqlAsync<VentaHistorialItem>(
            @"SELECT v.id AS VentaId, tx.fecha,
                     c.nombre AS ClienteNombre,
                     e.nombre + ' ' + e.apellido AS EmpleadoNombre,
                     p.nombre AS Producto, d.cantidad, d.precio,
                     d.cantidad * d.precio AS Subtotal
              FROM ventas v
              JOIN txn_inventario tx ON tx.id = v.txn_inventario_id
              JOIN cliente c         ON c.id  = v.cliente_id
              JOIN empleado e        ON e.id  = tx.empleado_id
              JOIN datos_txn d       ON d.txn_inventario_id = tx.id
              JOIN producto p        ON p.id  = d.producto_id
              ORDER BY tx.fecha DESC");
}
