-- ============================================================
--  06_sp_triggers_central.sql  (MODIFICADO)
--
--  CAMBIOS vs version anterior:
--    - trg_replicar_cliente_global: encola cliente SIN filtro
--      de sucursal → todas las sucursales lo reciben
--    - sp_txn_compra: devuelve compra_id para que el backend
--      pueda guardar la factura PDF en MongoDB
--    - sp_txn_venta (central): devuelve venta_id para PDF
-- ============================================================

USE CentralDB;
GO

CREATE TABLE cola_replicacion (
    id          INT IDENTITY(1,1) PRIMARY KEY,
    tabla       NVARCHAR(50)   NOT NULL,
    accion      NVARCHAR(10)   NOT NULL,
    registro_id INT            NOT NULL,
    payload     NVARCHAR(MAX)  NOT NULL,
    fecha       DATETIME       NOT NULL DEFAULT GETDATE(),
    procesado   BIT            NOT NULL DEFAULT 0
);
GO

-- ============================================================
--  A. SP DE ADMINISTRACION
-- ============================================================

CREATE OR ALTER PROCEDURE sp_agregar_sucursal
    @nombre NVARCHAR(100), @direccion NVARCHAR(200) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRANSACTION
    BEGIN TRY
        IF EXISTS (SELECT 1 FROM sucursal WHERE nombre = @nombre)
            RAISERROR('Ya existe una sucursal con ese nombre.', 16, 1);
        INSERT INTO sucursal (nombre, es_central, activo) VALUES (@nombre, 0, 1);
        COMMIT;
        SELECT SCOPE_IDENTITY() AS sucursal_id;
    END TRY
    BEGIN CATCH ROLLBACK; PRINT 'Error sp_agregar_sucursal: ' + ERROR_MESSAGE(); END CATCH
END;
GO

CREATE OR ALTER PROCEDURE sp_agregar_proveedor
    @nombre NVARCHAR(100), @contacto NVARCHAR(100) = NULL, @telefono NVARCHAR(20) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRANSACTION
    BEGIN TRY
        IF EXISTS (SELECT 1 FROM proveedor WHERE nombre = @nombre AND activo = 1)
            RAISERROR('Ya existe un proveedor activo con ese nombre.', 16, 1);
        INSERT INTO proveedor (nombre, contacto, telefono, activo) VALUES (@nombre, @contacto, @telefono, 1);
        COMMIT;
        SELECT SCOPE_IDENTITY() AS proveedor_id;
    END TRY
    BEGIN CATCH ROLLBACK; PRINT 'Error sp_agregar_proveedor: ' + ERROR_MESSAGE(); END CATCH
END;
GO

CREATE OR ALTER PROCEDURE sp_agregar_rol
    @nombre NVARCHAR(50), @descripcion NVARCHAR(200) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRANSACTION
    BEGIN TRY
        IF EXISTS (SELECT 1 FROM rol WHERE nombre = @nombre)
            RAISERROR('Ya existe un rol con ese nombre.', 16, 1);
        INSERT INTO rol (nombre, descripcion) VALUES (@nombre, @descripcion);
        COMMIT;
        SELECT SCOPE_IDENTITY() AS rol_id;
    END TRY
    BEGIN CATCH ROLLBACK; PRINT 'Error sp_agregar_rol: ' + ERROR_MESSAGE(); END CATCH
END;
GO

CREATE OR ALTER PROCEDURE sp_agregar_empleado
    @nombre NVARCHAR(100), @apellido NVARCHAR(100),
    @nivel INT, @jerarquia NVARCHAR(100), @sucursal_id INT
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRANSACTION
    BEGIN TRY
        IF NOT EXISTS (SELECT 1 FROM sucursal WHERE id = @sucursal_id AND activo = 1)
            RAISERROR('La sucursal no existe o esta inactiva.', 16, 1);
        INSERT INTO empleado (nombre, apellido, nivel, jerarquia, sucursal_id, activo)
        VALUES (@nombre, @apellido, @nivel, @jerarquia, @sucursal_id, 1);
        COMMIT;
        SELECT CAST(SCOPE_IDENTITY() AS INT) AS empleado_id;
    END TRY
    BEGIN CATCH ROLLBACK; PRINT 'Error sp_agregar_empleado: ' + ERROR_MESSAGE(); END CATCH
END;
GO

CREATE OR ALTER PROCEDURE sp_agregar_usuario
    @empleado_id INT, @username NVARCHAR(50), @contra NVARCHAR(256)
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRANSACTION
    BEGIN TRY
        IF NOT EXISTS (SELECT 1 FROM empleado WHERE id = @empleado_id AND activo = 1)
            RAISERROR('El empleado no existe o esta inactivo.', 16, 1);
        IF EXISTS (SELECT 1 FROM usuario_global WHERE username = @username)
            RAISERROR('El username ya esta en uso.', 16, 1);
        IF EXISTS (SELECT 1 FROM usuario_global WHERE empleado_id = @empleado_id)
            RAISERROR('El empleado ya tiene un usuario asignado.', 16, 1);
        DECLARE @sucursal_id INT;
        SELECT @sucursal_id = sucursal_id FROM empleado WHERE id = @empleado_id;
        INSERT INTO usuario_global (empleado_id, sucursal_id, username, contra, activo)
        VALUES (@empleado_id, @sucursal_id, @username, @contra, 1);
        COMMIT;
        SELECT SCOPE_IDENTITY() AS usuario_id;
    END TRY
    BEGIN CATCH ROLLBACK; PRINT 'Error sp_agregar_usuario: ' + ERROR_MESSAGE(); END CATCH
END;
GO

-- ------------------------------------------------------------
--  sp_agregar_cliente_global
--  El trigger trg_replicar_cliente_global encola a TODAS
--  las sucursales automaticamente (sin filtro de sucursal_id)
-- ------------------------------------------------------------
CREATE OR ALTER PROCEDURE sp_agregar_cliente_global
    @nombre NVARCHAR(100), @sucursal_id INT
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRANSACTION
    BEGIN TRY
        IF NOT EXISTS (SELECT 1 FROM sucursal WHERE id = @sucursal_id AND activo = 1)
            RAISERROR('La sucursal no existe o esta inactiva.', 16, 1);
        INSERT INTO cliente_global (nombre, sucursal_id) VALUES (@nombre, @sucursal_id);
        COMMIT;
        SELECT SCOPE_IDENTITY() AS cliente_id;
    END TRY
    BEGIN CATCH ROLLBACK; PRINT 'Error sp_agregar_cliente_global: ' + ERROR_MESSAGE(); END CATCH
END;
GO

CREATE OR ALTER PROCEDURE sp_agregar_tipo_producto
    @nombre NVARCHAR(50), @categoria NVARCHAR(20)
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRANSACTION
    BEGIN TRY
        IF @categoria NOT IN ('BASE','TERMINADO','VENTA')
            RAISERROR('Categoria invalida. Usar: BASE, TERMINADO o VENTA.', 16, 1);
        IF EXISTS (SELECT 1 FROM tipo_producto WHERE nombre = @nombre)
            RAISERROR('Ya existe un tipo de producto con ese nombre.', 16, 1);
        INSERT INTO tipo_producto (nombre, categoria) VALUES (@nombre, @categoria);
        COMMIT;
        SELECT SCOPE_IDENTITY() AS tipo_producto_id;
    END TRY
    BEGIN CATCH ROLLBACK; PRINT 'Error sp_agregar_tipo_producto: ' + ERROR_MESSAGE(); END CATCH
END;
GO

CREATE OR ALTER PROCEDURE sp_agregar_producto
    @nombre NVARCHAR(100), @precio DECIMAL(10,2),
    @costo_produccion DECIMAL(10,2) = NULL, @tipo_producto_id INT
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRANSACTION
    BEGIN TRY
        IF @precio < 0 RAISERROR('El precio no puede ser negativo.', 16, 1);
        IF @costo_produccion IS NOT NULL AND @costo_produccion < 0
            RAISERROR('El costo no puede ser negativo.', 16, 1);
        IF NOT EXISTS (SELECT 1 FROM tipo_producto WHERE id = @tipo_producto_id)
            RAISERROR('El tipo de producto no existe.', 16, 1);
        DECLARE @categoria NVARCHAR(20);
        SELECT @categoria = categoria FROM tipo_producto WHERE id = @tipo_producto_id;
        IF @categoria = 'TERMINADO' AND @costo_produccion IS NULL
            RAISERROR('Los productos TERMINADO deben tener costo_produccion.', 16, 1);
        INSERT INTO producto (nombre, precio, costo_produccion, activo, tipo_producto_id)
        VALUES (@nombre, @precio, @costo_produccion, 1, @tipo_producto_id);
        COMMIT;
        SELECT SCOPE_IDENTITY() AS producto_id;
    END TRY
    BEGIN CATCH ROLLBACK; PRINT 'Error sp_agregar_producto: ' + ERROR_MESSAGE(); END CATCH
END;
GO

CREATE OR ALTER PROCEDURE sp_actualizar_precio_venta
    @producto_id INT, @nuevo_precio DECIMAL(10,2), @empleado_id INT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @precio_anterior DECIMAL(10,2);
    DECLARE @sucursal_central INT;
    SELECT @precio_anterior  = precio FROM producto WHERE id = @producto_id;
    SELECT @sucursal_central = id     FROM sucursal  WHERE es_central = 1;
    BEGIN TRANSACTION
    BEGIN TRY
        IF @nuevo_precio < 0 RAISERROR('El precio no puede ser negativo.', 16, 1);
        IF @precio_anterior IS NULL RAISERROR('El producto no existe.', 16, 1);
        UPDATE producto SET precio = @nuevo_precio WHERE id = @producto_id;
        INSERT INTO auditoria (sucursal_id, tabla_afectada, accion, registro_id,
            campo_modificado, valor_anterior, valor_nuevo, usuario_id)
        SELECT @sucursal_central, 'producto', 'UPDATE', @producto_id, 'precio',
               CAST(@precio_anterior AS NVARCHAR), CAST(@nuevo_precio AS NVARCHAR), u.id
        FROM usuario_global u WHERE u.empleado_id = @empleado_id;
        COMMIT;
    END TRY
    BEGIN CATCH ROLLBACK; PRINT 'Error sp_actualizar_precio_venta: ' + ERROR_MESSAGE(); END CATCH
END;
GO

CREATE OR ALTER PROCEDURE sp_actualizar_costo_produccion
    @producto_id INT, @nuevo_costo DECIMAL(10,2), @empleado_id INT, @motivo NVARCHAR(200) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @costo_anterior DECIMAL(10,2);
    DECLARE @sucursal_central INT;
    SELECT @costo_anterior   = costo_produccion FROM producto WHERE id = @producto_id;
    SELECT @sucursal_central = id               FROM sucursal  WHERE es_central = 1;
    BEGIN TRANSACTION
    BEGIN TRY
        IF @nuevo_costo < 0 RAISERROR('El costo no puede ser negativo.', 16, 1);
        UPDATE producto SET costo_produccion = @nuevo_costo WHERE id = @producto_id;
        INSERT INTO auditoria (sucursal_id, tabla_afectada, accion, registro_id,
            campo_modificado, valor_anterior, valor_nuevo, usuario_id)
        SELECT @sucursal_central, 'producto', 'UPDATE', @producto_id, 'costo_produccion',
               CAST(@costo_anterior AS NVARCHAR) + ISNULL(' | ' + @motivo, ''),
               CAST(@nuevo_costo AS NVARCHAR), u.id
        FROM usuario_global u WHERE u.empleado_id = @empleado_id;
        COMMIT;
    END TRY
    BEGIN CATCH ROLLBACK; PRINT 'Error sp_actualizar_costo_produccion: ' + ERROR_MESSAGE(); END CATCH
END;
GO

CREATE OR ALTER PROCEDURE sp_asignar_rol
    @empleado_id INT, @rol_id INT, @asignado_por INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM empleado WHERE id = @empleado_id AND activo = 1)
    BEGIN PRINT 'Error: el empleado no existe.'; RETURN; END
    IF NOT EXISTS (SELECT 1 FROM rol WHERE id = @rol_id)
    BEGIN PRINT 'Error: el rol no existe.'; RETURN; END
    IF NOT EXISTS (SELECT 1 FROM usuario_global WHERE id = @asignado_por AND activo = 1)
    BEGIN PRINT 'Error: el usuario que asigna no existe.'; RETURN; END
    IF EXISTS (SELECT 1 FROM empleado_rol WHERE empleado_id = @empleado_id AND rol_id = @rol_id AND activo = 1)
    BEGIN PRINT 'Info: el empleado ya tiene ese rol activo.'; RETURN; END
    IF EXISTS (SELECT 1 FROM empleado_rol WHERE empleado_id = @empleado_id AND rol_id = @rol_id AND activo = 0)
    BEGIN
        UPDATE empleado_rol SET activo = 1, fecha_asign = GETDATE(), asignado_por = @asignado_por
        WHERE empleado_id = @empleado_id AND rol_id = @rol_id;
        PRINT 'Rol reactivado.'; RETURN;
    END
    INSERT INTO empleado_rol (empleado_id, rol_id, activo, asignado_por)
    VALUES (@empleado_id, @rol_id, 1, @asignado_por);
    PRINT 'Rol asignado correctamente.';
END;
GO

CREATE OR ALTER PROCEDURE sp_desactivar_rol
    @empleado_id INT, @rol_id INT, @asignado_por INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM empleado_rol WHERE empleado_id = @empleado_id AND rol_id = @rol_id AND activo = 1)
    BEGIN PRINT 'Info: el empleado no tiene ese rol activo.'; RETURN; END
    UPDATE empleado_rol SET activo = 0, asignado_por = @asignado_por
    WHERE empleado_id = @empleado_id AND rol_id = @rol_id;
    PRINT 'Rol desactivado.';
END;
GO

CREATE OR ALTER PROCEDURE sp_roles_empleado
    @empleado_id INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT e.nombre + ' ' + e.apellido AS empleado, r.nombre AS rol, r.descripcion,
           er.activo, er.fecha_asign, u.username AS asignado_por
    FROM empleado_rol er
    JOIN empleado e         ON er.empleado_id = e.id
    JOIN rol r              ON er.rol_id      = r.id
    LEFT JOIN usuario_global u ON er.asignado_por = u.id
    WHERE er.empleado_id = @empleado_id
    ORDER BY er.fecha_asign DESC;
END;
GO

CREATE OR ALTER PROCEDURE sp_obtener_usuario
    @username NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 1
           u.id AS UsuarioId, u.empleado_id AS EmpleadoId, u.username, u.contra,
           u.activo,
           e.sucursal_id AS SucursalId, e.nivel, e.jerarquia,
           s.nombre AS SucursalNombre,
           s.es_central AS EsCentral,
           r.nombre AS RolNombre
    FROM usuario_global u
    JOIN empleado e      ON e.id = u.empleado_id
    JOIN sucursal s      ON s.id = e.sucursal_id
    JOIN empleado_rol er ON er.empleado_id = u.empleado_id AND er.activo = 1
    JOIN rol r           ON r.id = er.rol_id
    WHERE u.username = @username AND u.activo = 1
    ORDER BY r.id ASC;
END;
GO


-- ============================================================
--  B. SP DE INVENTARIO CENTRAL
-- ============================================================

-- ------------------------------------------------------------
--  sp_txn_compra
--  CAMBIO: devuelve compra_id y txn_id para que el backend
--  pueda guardar la factura PDF en MongoDB
-- ------------------------------------------------------------
CREATE OR ALTER PROCEDURE sp_txn_compra
    @proveedor_id INT, @empleado_id INT, @producto_id INT, @cantidad INT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @sucursal_central INT;
    SELECT @sucursal_central = id FROM sucursal WHERE es_central = 1;
    BEGIN TRANSACTION
    BEGIN TRY
        IF @cantidad <= 0 RAISERROR('La cantidad debe ser mayor a cero.', 16, 1);
        IF NOT EXISTS (SELECT 1 FROM proveedor WHERE id = @proveedor_id AND activo = 1)
            RAISERROR('El proveedor no existe o esta inactivo.', 16, 1);
        DECLARE @tipo_id INT, @txn_id INT, @dtg_id INT;
        SELECT @tipo_id = id FROM tipo_txn WHERE codigo = 'COMPRA';
        SET @txn_id = NEXT VALUE FOR dbo.seq_txn_id;
        SET @dtg_id = NEXT VALUE FOR dbo.seq_dtg_id;
        INSERT INTO txn_inventario_global (id, sucursal_id, tipo_txn_id, empleado_id, fecha)
        VALUES (@txn_id, @sucursal_central, @tipo_id, @empleado_id, GETDATE());
        INSERT INTO datos_txn_global (id, sucursal_id, txn_inventario_id, producto_id, cantidad, precio)
        SELECT @dtg_id, @sucursal_central, @txn_id, @producto_id, @cantidad, precio
        FROM producto WHERE id = @producto_id;
        INSERT INTO compras (txn_inventario_id, sucursal_id, proveedor_id)
        VALUES (@txn_id, @sucursal_central, @proveedor_id);
        DECLARE @compra_id INT = SCOPE_IDENTITY();
        COMMIT;
        -- Backend usa estos IDs para guardar factura en MongoDB
        SELECT @compra_id AS CompraId, @txn_id AS TxnId,
               @sucursal_central AS SucursalId;
    END TRY
    BEGIN CATCH ROLLBACK; PRINT 'Error sp_txn_compra: ' + ERROR_MESSAGE(); END CATCH
END;
GO

SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE sp_fabricacion
    @empleado_id INT, @producto_id INT,
    @cantidad_fabricada INT, @observacion NVARCHAR(300) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @sucursal_central INT;
    SELECT @sucursal_central = id FROM sucursal WHERE es_central = 1;
    BEGIN TRANSACTION
    BEGIN TRY
        IF @cantidad_fabricada <= 0 RAISERROR('La cantidad debe ser mayor a cero.', 16, 1);
        IF NOT EXISTS (SELECT 1 FROM empleado WHERE id = @empleado_id AND sucursal_id = @sucursal_central AND activo = 1)
            RAISERROR('Solo empleados activos de CENTRAL pueden registrar fabricacion.', 16, 1);
        IF NOT EXISTS (SELECT 1 FROM producto p JOIN tipo_producto tp ON tp.id = p.tipo_producto_id
                       WHERE p.id = @producto_id AND tp.categoria = 'TERMINADO' AND p.activo = 1)
            RAISERROR('El producto debe ser TERMINADO y estar activo.', 16, 1);
        DECLARE @costo_lote DECIMAL(10,2);
        SELECT @costo_lote = costo_produccion FROM producto WHERE id = @producto_id;
        IF @costo_lote IS NULL RAISERROR('El producto no tiene costo_produccion definido.', 16, 1);
        DECLARE @tipo_id INT, @txn_id INT, @dtg_id INT;
        SELECT @tipo_id = id FROM tipo_txn WHERE codigo = 'FABRICACION_ENTRADA';
        SET @txn_id = NEXT VALUE FOR dbo.seq_txn_id;
        SET @dtg_id = NEXT VALUE FOR dbo.seq_dtg_id;
        INSERT INTO txn_inventario_global (id, sucursal_id, tipo_txn_id, empleado_id, fecha)
        VALUES (@txn_id, @sucursal_central, @tipo_id, @empleado_id, GETDATE());
        INSERT INTO datos_txn_global (id, sucursal_id, txn_inventario_id, producto_id, cantidad, precio)
        VALUES (@dtg_id, @sucursal_central, @txn_id, @producto_id, @cantidad_fabricada, @costo_lote);
        INSERT INTO fabricacion (empleado_id, producto_id, cantidad_fabricada,
            costo_lote, txn_inventario_id, sucursal_id, observacion)
        VALUES (@empleado_id, @producto_id, @cantidad_fabricada,
            @costo_lote, @txn_id, @sucursal_central, @observacion);
        COMMIT;
        PRINT 'Fabricacion registrada correctamente.';
    END TRY
    BEGIN CATCH ROLLBACK; PRINT 'Error sp_fabricacion: ' + ERROR_MESSAGE(); END CATCH
END;
GO


-- ============================================================
--  C. SP DE REPORTES (sin cambios)
-- ============================================================

CREATE OR ALTER PROCEDURE sp_reporte_produccion
    @anio INT, @mes INT = NULL, @modo NVARCHAR(4) = 'MES'
AS
BEGIN
    SET NOCOUNT ON;
    IF @modo = 'MES'
    BEGIN
        IF @mes IS NULL RAISERROR('Para modo MES debe indicar @mes.', 16, 1);
        SELECT p.nombre AS producto, tp.categoria,
               SUM(f.cantidad_fabricada) AS total_unidades, f.costo_lote AS costo_unitario,
               SUM(f.costo_total) AS gasto_total, COUNT(f.id) AS lotes,
               MONTH(f.fecha) AS mes, YEAR(f.fecha) AS anio
        FROM fabricacion f
        JOIN producto p ON p.id = f.producto_id
        JOIN tipo_producto tp ON tp.id = p.tipo_producto_id
        WHERE YEAR(f.fecha) = @anio AND MONTH(f.fecha) = @mes
        GROUP BY p.nombre, tp.categoria, f.costo_lote, MONTH(f.fecha), YEAR(f.fecha)
        ORDER BY gasto_total DESC;
    END
    ELSE IF @modo = 'ANIO'
    BEGIN
        SELECT p.nombre AS producto, tp.categoria, DATENAME(month, f.fecha) AS mes,
               MONTH(f.fecha) AS mes_num, SUM(f.cantidad_fabricada) AS total_unidades,
               SUM(f.costo_total) AS gasto_total, COUNT(f.id) AS lotes
        FROM fabricacion f
        JOIN producto p ON p.id = f.producto_id
        JOIN tipo_producto tp ON tp.id = p.tipo_producto_id
        WHERE YEAR(f.fecha) = @anio
        GROUP BY p.nombre, tp.categoria, DATENAME(month, f.fecha), MONTH(f.fecha)
        ORDER BY mes_num, gasto_total DESC;
    END
    ELSE RAISERROR('Modo invalido. Usar MES o ANIO.', 16, 1);
END;
GO

CREATE OR ALTER PROCEDURE sp_reporte_produccion_resumen
    @anio INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT p.nombre AS producto, tp.categoria,
           SUM(f.cantidad_fabricada) AS total_unidades, SUM(f.costo_total) AS gasto_anual,
           AVG(f.costo_lote) AS costo_promedio_lote, MIN(f.costo_lote) AS costo_minimo,
           MAX(f.costo_lote) AS costo_maximo, MAX(f.costo_lote) - MIN(f.costo_lote) AS variacion_costo,
           COUNT(f.id) AS total_lotes
    FROM fabricacion f
    JOIN producto p ON p.id = f.producto_id
    JOIN tipo_producto tp ON tp.id = p.tipo_producto_id
    WHERE YEAR(f.fecha) = @anio
    GROUP BY p.nombre, tp.categoria
    ORDER BY gasto_anual DESC;
END;
GO


-- ============================================================
--  D. TRIGGERS CENTRAL
-- ============================================================

CREATE OR ALTER TRIGGER trg_validar_producto
ON dbo.producto INSTEAD OF INSERT
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted WHERE precio < 0)
    BEGIN RAISERROR('Precio negativo no permitido.', 16, 1); RETURN; END
    IF EXISTS (SELECT 1 FROM inserted WHERE costo_produccion < 0)
    BEGIN RAISERROR('Costo negativo no permitido.', 16, 1); RETURN; END
    INSERT INTO producto (nombre, precio, costo_produccion, activo, tipo_producto_id)
    SELECT nombre, precio, costo_produccion, activo, tipo_producto_id FROM inserted;
END;
GO

CREATE OR ALTER TRIGGER trg_replicar_producto
ON dbo.producto AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO cola_replicacion (tabla, accion, registro_id, payload)
    SELECT 'producto',
           CASE WHEN EXISTS (SELECT 1 FROM deleted d WHERE d.id = i.id) THEN 'UPDATE' ELSE 'INSERT' END,
           i.id,
           (SELECT i.id AS id, i.nombre AS nombre, i.precio AS precio,
                   i.activo AS activo, i.tipo_producto_id AS tipo_producto_id
            FOR JSON PATH, WITHOUT_ARRAY_WRAPPER)
    FROM inserted i;
END;
GO

CREATE OR ALTER TRIGGER trg_replicar_tipo_producto
ON dbo.tipo_producto AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO cola_replicacion (tabla, accion, registro_id, payload)
    SELECT 'tipo_producto',
           CASE WHEN EXISTS (SELECT 1 FROM deleted d WHERE d.id = i.id) THEN 'UPDATE' ELSE 'INSERT' END,
           i.id,
           (SELECT i.id AS id, i.nombre AS nombre, i.categoria AS categoria
            FOR JSON PATH, WITHOUT_ARRAY_WRAPPER)
    FROM inserted i;
END;
GO

-- ------------------------------------------------------------
--  trg_replicar_cliente_global  (MODIFICADO)
--  SIN filtro de sucursal_id en el payload
--  sp_replicar_incremental en CADA sucursal consume este registro
--  y lo inserta en su tabla cliente local
--  Resultado: cliente creado en sucursal A aparece en sucursal B
-- ------------------------------------------------------------
CREATE OR ALTER TRIGGER trg_replicar_cliente_global
ON dbo.cliente_global AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO cola_replicacion (tabla, accion, registro_id, payload)
    SELECT 'cliente_global', 'INSERT', i.id,
           (SELECT i.id AS id, i.nombre AS nombre, i.sucursal_id AS sucursal_id
            FOR JSON PATH, WITHOUT_ARRAY_WRAPPER)
    FROM inserted i;
END;
GO

CREATE OR ALTER TRIGGER trg_auditoria_producto
ON dbo.producto AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @sucursal_central INT;
    SELECT @sucursal_central = id FROM sucursal WHERE es_central = 1;
    IF UPDATE(precio)
    BEGIN
        INSERT INTO auditoria (sucursal_id, tabla_afectada, accion, registro_id,
            campo_modificado, valor_anterior, valor_nuevo)
        SELECT @sucursal_central, 'producto', 'UPDATE', i.id, 'precio',
               CAST(d.precio AS NVARCHAR), CAST(i.precio AS NVARCHAR)
        FROM inserted i JOIN deleted d ON d.id = i.id WHERE i.precio <> d.precio;
    END
    IF UPDATE(costo_produccion)
    BEGIN
        INSERT INTO auditoria (sucursal_id, tabla_afectada, accion, registro_id,
            campo_modificado, valor_anterior, valor_nuevo)
        SELECT @sucursal_central, 'producto', 'UPDATE', i.id, 'costo_produccion',
               CAST(d.costo_produccion AS NVARCHAR), CAST(i.costo_produccion AS NVARCHAR)
        FROM inserted i JOIN deleted d ON d.id = i.id
        WHERE ISNULL(i.costo_produccion, -1) <> ISNULL(d.costo_produccion, -1);
    END
END;
GO

CREATE OR ALTER TRIGGER trg_auditoria_txn_inventario_global
ON dbo.txn_inventario_global AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO auditoria (sucursal_id, tabla_afectada, accion, registro_id, campo_modificado, valor_nuevo)
    SELECT i.sucursal_id, 'txn_inventario_global', 'INSERT', i.id, 'tipo_txn', t.codigo
    FROM inserted i JOIN tipo_txn t ON t.id = i.tipo_txn_id;
END;
GO
