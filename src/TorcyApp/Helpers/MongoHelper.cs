// MongoHelper.cs
// Maneja todas las operaciones con MongoDB:
//   - Fotos de productos, clientes y empleados
//   - Facturas PDF de ventas y compras separadas por sucursal
//
// Colecciones:
//   producto_media    → fotos de productos
//   cliente_media     → fotos de clientes
//   empleado_media    → fotos de empleados
//   facturas_ventas   → PDF de ventas (filtrable por sucursal_id)
//   facturas_compras  → PDF de compras (siempre sucursal_id=1 CENTRAL)

using MongoDB.Driver;
using MongoDB.Bson;
using TorcyApp.Config;
using TorcyApp.Models;

namespace TorcyApp.Helpers;

public static class MongoHelper
{
    static IMongoDatabase GetDb()
    {
        var client = new MongoClient(AppSession.MongoConnectionString);
        return client.GetDatabase(AppSession.MongoDatabaseName);
    }

    // ── Colecciones ──────────────────────────────────────────

    static IMongoCollection<ProductoMedia> ColProductoMedia()
        => GetDb().GetCollection<ProductoMedia>("producto_media");

    static IMongoCollection<ClienteMedia> ColClienteMedia()
        => GetDb().GetCollection<ClienteMedia>("cliente_media");

    static IMongoCollection<EmpleadoMedia> ColEmpleadoMedia()
        => GetDb().GetCollection<EmpleadoMedia>("empleado_media");

    static IMongoCollection<FacturaVenta> ColFacturasVentas()
        => GetDb().GetCollection<FacturaVenta>("facturas_ventas");

    static IMongoCollection<FacturaCompra> ColFacturasCompras()
        => GetDb().GetCollection<FacturaCompra>("facturas_compras");


    // ── FOTOS DE PRODUCTOS ───────────────────────────────────

    // Guarda o reemplaza la foto de un producto
    public static async Task GuardarFotoProductoAsync(int productoId, byte[] foto, string mimeType = "image/jpeg")
    {
        var col = ColProductoMedia();
        var filtro = Builders<ProductoMedia>.Filter.Eq(x => x.ProductoId, productoId);
        var doc = new ProductoMedia
        {
            ProductoId  = productoId,
            Foto        = foto,
            MimeType    = mimeType,
            FechaSubida = DateTime.UtcNow,
        };
        await col.ReplaceOneAsync(filtro, doc, new ReplaceOptions { IsUpsert = true });
    }

    // Devuelve los bytes de la foto o null si no existe
    public static async Task<byte[]?> GetFotoProductoAsync(int productoId)
    {
        var col = ColProductoMedia();
        var doc = await col.Find(x => x.ProductoId == productoId).FirstOrDefaultAsync();
        return doc?.Foto;
    }

    // Elimina la foto de un producto
    public static async Task EliminarFotoProductoAsync(int productoId)
    {
        var col = ColProductoMedia();
        await col.DeleteOneAsync(x => x.ProductoId == productoId);
    }


    // ── FOTOS DE CLIENTES ────────────────────────────────────

    public static async Task GuardarFotoClienteAsync(int clienteId, byte[] foto, string mimeType = "image/jpeg")
    {
        var col = ColClienteMedia();
        var filtro = Builders<ClienteMedia>.Filter.Eq(x => x.ClienteId, clienteId);
        var doc = new ClienteMedia
        {
            ClienteId   = clienteId,
            Foto        = foto,
            MimeType    = mimeType,
            FechaSubida = DateTime.UtcNow,
        };
        await col.ReplaceOneAsync(filtro, doc, new ReplaceOptions { IsUpsert = true });
    }

    public static async Task<byte[]?> GetFotoClienteAsync(int clienteId)
    {
        var col = ColClienteMedia();
        var doc = await col.Find(x => x.ClienteId == clienteId).FirstOrDefaultAsync();
        return doc?.Foto;
    }

    public static async Task EliminarFotoClienteAsync(int clienteId)
    {
        var col = ColClienteMedia();
        await col.DeleteOneAsync(x => x.ClienteId == clienteId);
    }


    // ── FOTOS DE EMPLEADOS ───────────────────────────────────

    public static async Task GuardarFotoEmpleadoAsync(int empleadoId, byte[] foto, string mimeType = "image/jpeg")
    {
        var col = ColEmpleadoMedia();
        var filtro = Builders<EmpleadoMedia>.Filter.Eq(x => x.EmpleadoId, empleadoId);
        var doc = new EmpleadoMedia
        {
            EmpleadoId  = empleadoId,
            Foto        = foto,
            MimeType    = mimeType,
            FechaSubida = DateTime.UtcNow,
        };
        await col.ReplaceOneAsync(filtro, doc, new ReplaceOptions { IsUpsert = true });
    }

    public static async Task<byte[]?> GetFotoEmpleadoAsync(int empleadoId)
    {
        var col = ColEmpleadoMedia();
        var doc = await col.Find(x => x.EmpleadoId == empleadoId).FirstOrDefaultAsync();
        return doc?.Foto;
    }


    // ── FACTURAS DE VENTAS ───────────────────────────────────

    // Guarda la factura PDF de una venta
    // SucursalId permite filtrar facturas por sucursal
    public static async Task GuardarFacturaVentaAsync(FacturaVenta factura)
    {
        var col = ColFacturasVentas();
        await col.InsertOneAsync(factura);
    }

    // Obtiene PDF de una venta especifica
    public static async Task<byte[]?> GetPdfVentaAsync(int ventaId, int sucursalId)
    {
        var col = ColFacturasVentas();
        var doc = await col.Find(x => x.VentaId == ventaId && x.SucursalId == sucursalId)
                           .FirstOrDefaultAsync();
        return doc?.Pdf;
    }

    // Lista facturas de una sucursal especifica (sin PDF para no cargar todo)
    public static async Task<List<FacturaVenta>> ListarFacturasVentaAsync(
        int sucursalId, DateTime? desde = null, DateTime? hasta = null)
    {
        var col = ColFacturasVentas();
        var filtro = Builders<FacturaVenta>.Filter.Eq(x => x.SucursalId, sucursalId);

        if (desde.HasValue)
            filtro &= Builders<FacturaVenta>.Filter.Gte(x => x.Fecha, desde.Value);
        if (hasta.HasValue)
            filtro &= Builders<FacturaVenta>.Filter.Lte(x => x.Fecha, hasta.Value);

        // Proyeccion: excluir el PDF del listado para no cargar megas en memoria
        var proyeccion = Builders<FacturaVenta>.Projection
            .Exclude(x => x.Pdf);

        return await col.Find(filtro)
                        .Project<FacturaVenta>(proyeccion)
                        .SortByDescending(x => x.Fecha)
                        .ToListAsync();
    }

    // Lista facturas de TODAS las sucursales (para CENTRAL)
    public static async Task<List<FacturaVenta>> ListarTodasFacturasVentaAsync(
        DateTime? desde = null, DateTime? hasta = null)
    {
        var col = ColFacturasVentas();
        var filtro = Builders<FacturaVenta>.Filter.Empty;

        if (desde.HasValue)
            filtro &= Builders<FacturaVenta>.Filter.Gte(x => x.Fecha, desde.Value);
        if (hasta.HasValue)
            filtro &= Builders<FacturaVenta>.Filter.Lte(x => x.Fecha, hasta.Value);

        var proyeccion = Builders<FacturaVenta>.Projection.Exclude(x => x.Pdf);

        return await col.Find(filtro)
                        .Project<FacturaVenta>(proyeccion)
                        .SortByDescending(x => x.Fecha)
                        .ToListAsync();
    }


    // ── FACTURAS DE COMPRAS ──────────────────────────────────

    // Guarda la factura PDF de una compra (solo CENTRAL)
    public static async Task GuardarFacturaCompraAsync(FacturaCompra factura)
    {
        var col = ColFacturasCompras();
        await col.InsertOneAsync(factura);
    }

    // Obtiene PDF de una compra especifica
    public static async Task<byte[]?> GetPdfCompraAsync(int compraId)
    {
        var col = ColFacturasCompras();
        var doc = await col.Find(x => x.CompraId == compraId).FirstOrDefaultAsync();
        return doc?.Pdf;
    }

    // Lista facturas de compras (sin PDF)
    public static async Task<List<FacturaCompra>> ListarFacturasCompraAsync(
        DateTime? desde = null, DateTime? hasta = null)
    {
        var col = ColFacturasCompras();
        var filtro = Builders<FacturaCompra>.Filter.Empty;

        if (desde.HasValue)
            filtro &= Builders<FacturaCompra>.Filter.Gte(x => x.Fecha, desde.Value);
        if (hasta.HasValue)
            filtro &= Builders<FacturaCompra>.Filter.Lte(x => x.Fecha, hasta.Value);

        var proyeccion = Builders<FacturaCompra>.Projection.Exclude(x => x.Pdf);

        return await col.Find(filtro)
                        .Project<FacturaCompra>(proyeccion)
                        .SortByDescending(x => x.Fecha)
                        .ToListAsync();
    }

    // ── UTILIDAD: test de conexion ───────────────────────────
    public static async Task<bool> TestAsync()
    {
        try
        {
            var db = GetDb();
            await db.RunCommandAsync((Command<BsonDocument>)"{ping:1}");
            return true;
        }
        catch { return false; }
    }
}
