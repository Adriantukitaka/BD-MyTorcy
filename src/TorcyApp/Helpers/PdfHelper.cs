// PdfHelper.cs
// Genera facturas PDF simples usando solo System.Drawing
// (incluido en .NET Windows Forms, sin NuGet extra)
// Si se quiere PDF mas elaborado: agregar QuestPDF o iTextSharp
//
// Uso:
//   var pdf = PdfHelper.GenerarFacturaVenta(factura);   → byte[]
//   var pdf = PdfHelper.GenerarFacturaCompra(factura);  → byte[]

using System.Drawing;
using System.Drawing.Printing;
using TorcyApp.Models;

namespace TorcyApp.Helpers;

public static class PdfHelper
{
    // Genera imagen PNG de la factura de venta
    // Devuelve bytes PNG que se guardan en MongoDB como "PDF"
    // Para PDF real: reemplazar este metodo con QuestPDF
    public static byte[] GenerarFacturaVenta(FacturaVenta f)
    {
        const int W = 600, H = 800;
        using var bmp = new Bitmap(W, H);
        using var g   = Graphics.FromImage(bmp);

        g.Clear(Color.White);

        var fTitle  = new Font("Segoe UI", 16f, FontStyle.Bold);
        var fHeader = new Font("Segoe UI", 11f, FontStyle.Bold);
        var fNormal = new Font("Segoe UI",  9f);
        var fSmall  = new Font("Segoe UI",  8f);
        var brush   = Brushes.Black;
        var grayBrush = Brushes.Gray;

        int y = 20;

        // Encabezado
        g.DrawString("TORCY", fTitle, brush, 20, y); y += 30;
        g.DrawString($"Sucursal: {f.SucursalNombre}", fNormal, brush, 20, y); y += 18;
        g.DrawString($"Fecha: {f.Fecha:dd/MM/yyyy HH:mm}", fNormal, brush, 20, y);
        g.DrawString($"Factura #V-{f.VentaId:D6}", fHeader, brush, 400, y); y += 28;

        g.DrawLine(Pens.LightGray, 20, y, W - 20, y); y += 10;

        g.DrawString("COMPROBANTE DE VENTA", fHeader, brush, 20, y); y += 24;
        g.DrawString($"Cliente:  {f.ClienteNombre}", fNormal, brush, 20, y); y += 18;
        g.DrawString($"Atendido: {f.EmpleadoNombre}", fNormal, brush, 20, y); y += 24;

        g.DrawLine(Pens.LightGray, 20, y, W - 20, y); y += 10;

        // Cabecera tabla
        g.FillRectangle(Brushes.LightSteelBlue, 20, y, W - 40, 22);
        g.DrawString("Producto",   fSmall, brush, 25,  y + 4);
        g.DrawString("Cant.",      fSmall, brush, 320, y + 4);
        g.DrawString("Precio U.",  fSmall, brush, 390, y + 4);
        g.DrawString("Subtotal",   fSmall, brush, 490, y + 4);
        y += 26;

        // Lineas
        foreach (var l in f.Lineas)
        {
            g.DrawString(l.Producto,                   fNormal, brush,     25,  y);
            g.DrawString(l.Cantidad.ToString(),        fNormal, brush,     320, y);
            g.DrawString($"{l.PrecioUnit:F2}",         fNormal, brush,     390, y);
            g.DrawString($"{l.Subtotal:F2}",           fNormal, brush,     490, y);
            y += 20;
        }

        y += 10;
        g.DrawLine(Pens.LightGray, 20, y, W - 20, y); y += 10;

        // Total
        g.DrawString($"TOTAL:  Bs. {f.Total:F2}", fHeader, brush, 390, y); y += 30;

        g.DrawLine(Pens.LightGray, 20, y, W - 20, y); y += 10;
        g.DrawString("Gracias por su compra", fSmall, grayBrush, 20, y);
        g.DrawString("Sistema Torcy", fSmall, grayBrush, 450, y);

        using var ms = new MemoryStream();
        bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        return ms.ToArray();
    }

    public static byte[] GenerarFacturaCompra(FacturaCompra f)
    {
        const int W = 600, H = 800;
        using var bmp = new Bitmap(W, H);
        using var g   = Graphics.FromImage(bmp);

        g.Clear(Color.White);

        var fTitle  = new Font("Segoe UI", 16f, FontStyle.Bold);
        var fHeader = new Font("Segoe UI", 11f, FontStyle.Bold);
        var fNormal = new Font("Segoe UI",  9f);
        var fSmall  = new Font("Segoe UI",  8f);
        var brush   = Brushes.Black;
        var grayBrush = Brushes.Gray;

        int y = 20;

        g.DrawString("TORCY", fTitle, brush, 20, y); y += 30;
        g.DrawString("CENTRAL", fNormal, brush, 20, y);
        g.DrawString($"Fecha: {f.Fecha:dd/MM/yyyy HH:mm}", fNormal, brush, 200, y);
        g.DrawString($"Compra #C-{f.CompraId:D6}", fHeader, brush, 400, y); y += 28;

        g.DrawLine(Pens.LightGray, 20, y, W - 20, y); y += 10;

        g.DrawString("ORDEN DE COMPRA", fHeader, brush, 20, y); y += 24;
        g.DrawString($"Proveedor: {f.ProveedorNombre}", fNormal, brush, 20, y); y += 18;
        g.DrawString($"Registrado por: {f.EmpleadoNombre}", fNormal, brush, 20, y); y += 24;

        g.DrawLine(Pens.LightGray, 20, y, W - 20, y); y += 10;

        g.FillRectangle(Brushes.LightSteelBlue, 20, y, W - 40, 22);
        g.DrawString("Producto",  fSmall, brush, 25,  y + 4);
        g.DrawString("Cant.",     fSmall, brush, 320, y + 4);
        g.DrawString("Precio U.", fSmall, brush, 390, y + 4);
        g.DrawString("Subtotal",  fSmall, brush, 490, y + 4);
        y += 26;

        foreach (var l in f.Lineas)
        {
            g.DrawString(l.Producto,           fNormal, brush, 25,  y);
            g.DrawString(l.Cantidad.ToString(),fNormal, brush, 320, y);
            g.DrawString($"{l.PrecioUnit:F2}", fNormal, brush, 390, y);
            g.DrawString($"{l.Subtotal:F2}",   fNormal, brush, 490, y);
            y += 20;
        }

        y += 10;
        g.DrawLine(Pens.LightGray, 20, y, W - 20, y); y += 10;
        g.DrawString($"TOTAL:  Bs. {f.Total:F2}", fHeader, brush, 390, y); y += 30;
        g.DrawLine(Pens.LightGray, 20, y, W - 20, y); y += 10;
        g.DrawString("Documento interno - Sistema Torcy", fSmall, grayBrush, 20, y);

        using var ms = new MemoryStream();
        bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        return ms.ToArray();
    }
}
