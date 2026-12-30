// Models.cs

using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace TorcyApp.Models;

// ── Autenticacion ────────────────────────────────────────────
public class UsuarioLogin
{
    public int    UsuarioId      { get; set; }
    public int    EmpleadoId     { get; set; }
    public string Username       { get; set; } = "";
    public string Contra         { get; set; } = "";
    public bool   Activo         { get; set; }
    public int    SucursalId     { get; set; }
    public string SucursalNombre { get; set; } = "";
    public bool   EsCentral      { get; set; }
    public string RolNombre      { get; set; } = "";
    public string Jerarquia      { get; set; } = "";
    public int    Nivel          { get; set; }
}

// ── Catalogos SQL ────────────────────────────────────────────
public class Sucursal
{
    public int    Id        { get; set; }
    public string Nombre    { get; set; } = "";
    public string Direccion { get; set; } = "";
    public bool   EsCentral { get; set; }
    public bool   Activo    { get; set; }
}

public class TipoProducto
{
    public int    Id        { get; set; }
    public string Nombre    { get; set; } = "";
    public string Categoria { get; set; } = "";
    public override string ToString() => $"{Nombre} [{Categoria}]";
}

public class Producto
{
    public int     Id               { get; set; }
    public string  Nombre           { get; set; } = "";
    public decimal Precio           { get; set; }
    public decimal? CostoProduccion { get; set; }
    public bool    Activo           { get; set; }
    public int     TipoProductoId   { get; set; }
    public string  TipoNombre       { get; set; } = "";
    public string  Categoria        { get; set; } = "";
    // Solo en memoria: foto cargada desde MongoDB
    public byte[]? FotoBytes        { get; set; }
}

public class Proveedor
{
    public int    Id       { get; set; }
    public string Nombre   { get; set; } = "";
    public string Contacto { get; set; } = "";
    public string Telefono { get; set; } = "";
    public bool   Activo   { get; set; }
    public override string ToString() => Nombre;
}

public class Rol
{
    public int    Id          { get; set; }
    public string Nombre      { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public override string ToString() => Nombre;
}

public class Empleado
{
    public int    Id          { get; set; }
    public string Nombre      { get; set; } = "";
    public string Apellido    { get; set; } = "";
    public int    Nivel       { get; set; }
    public string Jerarquia   { get; set; } = "";
    public int    SucursalId  { get; set; }
    public bool   Activo      { get; set; }
    public string NombreCompleto => $"{Nombre} {Apellido}";
    public override string ToString() => NombreCompleto;
    // Solo en memoria: foto cargada desde MongoDB
    public byte[]? FotoBytes  { get; set; }
}

public class Cliente
{
    public int    Id          { get; set; }
    public string Nombre      { get; set; } = "";
    public int    SucursalId  { get; set; }
    public override string ToString() => Nombre;
    // Solo en memoria: foto cargada desde MongoDB
    public byte[]? FotoBytes  { get; set; }
}

// ── Transferencias ───────────────────────────────────────────
public class Transferencia
{
    public int      Id              { get; set; }
    public int      SucursalOrigen  { get; set; }
    public string   OrigenNombre    { get; set; } = "";
    public int      SucursalDestino { get; set; }
    public string   DestinoNombre   { get; set; } = "";
    public string   Empleado        { get; set; } = "";
    public DateTime FechaCreacion   { get; set; }
    public string   Estado          { get; set; } = "";
    public string?  Observacion     { get; set; }
}

public class DetalleTransferencia
{
    public int    TransferenciaId { get; set; }
    public int    ProductoId      { get; set; }
    public string Producto        { get; set; } = "";
    public int    Cantidad        { get; set; }
}

// ── Inventario / Transacciones ───────────────────────────────
public class StockItem
{
    public int     SucursalId      { get; set; }
    public string  Sucursal        { get; set; } = "";
    public int     ProductoId      { get; set; }
    public string  Producto        { get; set; } = "";
    public string  Categoria       { get; set; } = "";
    public decimal? CostoReferencia { get; set; }
    public decimal StockActual     { get; set; }
}

// Resultado de sp_txn_venta y sp_txn_compra
// Usado para construir la factura PDF y guardarla en MongoDB
public class ResultadoTransaccion
{
    public int VentaId    { get; set; }
    public int CompraId   { get; set; }
    public int TxnId      { get; set; }
    public int SucursalId { get; set; }
}

// ── Reportes ─────────────────────────────────────────────────
public class ReporteVenta
{
    public int     VentaId    { get; set; }
    public string  Sucursal   { get; set; } = "";
    public int     Anio       { get; set; }
    public int     MesNum     { get; set; }
    public string  Mes        { get; set; } = "";
    public DateTime Fecha     { get; set; }
    public string  Cliente    { get; set; } = "";
    public string  Empleado   { get; set; } = "";
    public string  Categoria  { get; set; } = "";
    public string  Producto   { get; set; } = "";
    public int     Cantidad   { get; set; }
    public decimal PrecioUnit { get; set; }
    public decimal Subtotal   { get; set; }
}

public class ReporteProduccion
{
    public string  Producto      { get; set; } = "";
    public string  Categoria     { get; set; } = "";
    public int     TotalUnidades { get; set; }
    public decimal CostoUnitario { get; set; }
    public decimal GastoTotal    { get; set; }
    public int     Lotes         { get; set; }
    public string  Mes           { get; set; } = "";
    public int     Anio          { get; set; }
}

public class ReporteProduccionResumen
{
    public string  Producto          { get; set; } = "";
    public string  Categoria         { get; set; } = "";
    public int     TotalUnidades     { get; set; }
    public decimal GastoAnual        { get; set; }
    public decimal CostoPromedioLote { get; set; }
    public decimal CostoMinimo       { get; set; }
    public decimal CostoMaximo       { get; set; }
    public decimal VariacionCosto    { get; set; }
    public int     TotalLotes        { get; set; }
}

// ── Auditoria ────────────────────────────────────────────────
public class VentaHistorialItem
{
    public int      VentaId        { get; set; }
    public DateTime Fecha          { get; set; }
    public string   ClienteNombre  { get; set; } = "";
    public string   EmpleadoNombre { get; set; } = "";
    public string   Producto       { get; set; } = "";
    public int      Cantidad       { get; set; }
    public decimal  Precio         { get; set; }
    public decimal  Subtotal       { get; set; }
}

public class AuditoriaItem
{
    public int      Id              { get; set; }
    public int      SucursalId      { get; set; }
    public string   TablaAfectada   { get; set; } = "";
    public string   Accion          { get; set; } = "";
    public int      RegistroId      { get; set; }
    public string?  CampoModificado { get; set; }
    public string?  ValorAnterior   { get; set; }
    public string?  ValorNuevo      { get; set; }
    public int?     UsuarioId       { get; set; }
    public DateTime Fecha           { get; set; }
}

// ── Modelos MongoDB ──────────────────────────────────────────
// Estos modelos son usados por MongoHelper
// El vinculo con SQL siempre es el ID correspondiente

// Foto de producto o logo
public class ProductoMedia
{
    public string Id         { get; set; } = "";   // MongoDB _id
    public int    ProductoId { get; set; }           // FK a SQL producto.id
    public byte[] Foto       { get; set; } = Array.Empty<byte>();
    public string MimeType   { get; set; } = "image/jpeg";
    public DateTime FechaSubida { get; set; } = DateTime.UtcNow;
}

// Foto de cliente
public class ClienteMedia
{
    public string Id        { get; set; } = "";
    public int    ClienteId { get; set; }
    public byte[] Foto      { get; set; } = Array.Empty<byte>();
    public string MimeType  { get; set; } = "image/jpeg";
    public DateTime FechaSubida { get; set; } = DateTime.UtcNow;
}

// Foto de empleado
public class EmpleadoMedia
{
    public string Id         { get; set; } = "";
    public int    EmpleadoId { get; set; }
    public byte[] Foto       { get; set; } = Array.Empty<byte>();
    public string MimeType   { get; set; } = "image/jpeg";
    public DateTime FechaSubida { get; set; } = DateTime.UtcNow;
}

// Factura de venta (comprobante PDF)
// Separado por sucursal via SucursalId
public class FacturaVenta
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string   Id          { get; set; } = ObjectId.GenerateNewId().ToString();
    public int      VentaId     { get; set; }
    public int      TxnId       { get; set; }
    public int      SucursalId  { get; set; }
    public string   SucursalNombre { get; set; } = "";
    public string   ClienteNombre  { get; set; } = "";
    public string   EmpleadoNombre { get; set; } = "";
    public DateTime Fecha       { get; set; }
    public List<FacturaLinea> Lineas { get; set; } = new();
    public decimal  Total       { get; set; }
    public byte[]   Pdf         { get; set; } = Array.Empty<byte>();
}

// Factura de compra
public class FacturaCompra
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string   Id             { get; set; } = ObjectId.GenerateNewId().ToString();
    public int      CompraId       { get; set; }
    public int      TxnId          { get; set; }
    public int      SucursalId     { get; set; }   // siempre CENTRAL (1)
    public string   ProveedorNombre { get; set; } = "";
    public string   EmpleadoNombre  { get; set; } = "";
    public DateTime Fecha          { get; set; }
    public List<FacturaLinea> Lineas { get; set; } = new();
    public decimal  Total          { get; set; }
    public byte[]   Pdf            { get; set; } = Array.Empty<byte>();
}

public class FacturaLinea
{
    public string  Producto  { get; set; } = "";
    public int     Cantidad  { get; set; }
    public decimal PrecioUnit { get; set; }
    public decimal Subtotal  { get; set; }
}
