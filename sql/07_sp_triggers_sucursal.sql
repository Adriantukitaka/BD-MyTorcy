-- ============================================================
--  07_sp_triggers_sucursal.sql
--
--  CAMBIOS vs version anterior:
--    - sp_sincronizar_a_central empuja snapshot de stock
--      a CENTRAL_SERVER.CentralDB.dbo.stock_sucursal (sin linked server activo
--      en operacion normal, solo al sincronizar)
--    - sp_replicar_full: replicacion completa al iniciar nodo
--    - sp_replicar_incremental: consume cola_replicacion
--    - sp_verificar_conexion_central: detecta si CENTRAL
--      volvio y sincroniza automaticamente (SQL Agent cada 5 min)
--    - sp_txn_venta: agrega validaciones adicionales
--    - Todos los SP de operacion local (venta, cliente) son
--      100% offline, no tocan CENTRAL
-- ============================================================

USE SucursalNorteDB;
GO


-- ============================================================
--  A. SP DE OPERACION LOCAL (100% offline)
-- ============================================================

SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE sp_txn_venta
    @cliente_id  INT,
    @empleado_id INT,
    @producto_id INT,
    @cantidad    INT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @sucursal_id INT;
    SELECT @sucursal_id = CAST(valor AS INT) FROM nodo_config WHERE clave = 'sucursal_id';

    BEGIN TRANSACTION
    BEGIN TRY

        IF @cantidad <= 0
            RAISERROR('La cantidad debe ser mayor a cero.', 16, 1);

        IF NOT EXISTS (SELECT 1 FROM cliente WHERE id = @cliente_id)
            RAISERROR('El cliente no existe en esta sucursal.', 16, 1);

        IF NOT EXISTS (SELECT 1 FROM empleado WHERE id = @empleado_id AND activo = 1)
            RAISERROR('El empleado no existe o esta inactivo.', 16, 1);

        -- Stock desde vista 100% local
        IF NOT EXISTS (
            SELECT 1 FROM vw_stock_local
            WHERE producto_id  = @producto_id
              AND stock_actual >= @cantidad
        )
            RAISERROR('Stock insuficiente para este producto.', 16, 1);

        DECLARE @tipo_id INT, @txn_id INT;
        SELECT @tipo_id = id FROM tipo_txn WHERE codigo = 'VENTA';

        INSERT INTO txn_inventario (tipo_txn_id, empleado_id, sucursal_id, sincronizado)
        VALUES (@tipo_id, @empleado_id, @sucursal_id, 0);
        SET @txn_id = SCOPE_IDENTITY();

        INSERT INTO datos_txn (txn_inventario_id, sucursal_id, producto_id, cantidad, precio)
        SELECT @txn_id, @sucursal_id, @producto_id, @cantidad, precio
        FROM producto WHERE id = @producto_id;

        INSERT INTO ventas (txn_inventario_id, cliente_id, sucursal_id)
        VALUES (@txn_id, @cliente_id, @sucursal_id);

        DECLARE @venta_id INT = SCOPE_IDENTITY();

        COMMIT;
        -- Backend usa estos IDs para guardar comprobante en MongoDB
        SELECT @venta_id AS VentaId, @txn_id AS TxnId, @sucursal_id AS SucursalId;
        PRINT 'Venta registrada.';

    END TRY
    BEGIN CATCH
        ROLLBACK;
        PRINT 'Error sp_txn_venta: ' + ERROR_MESSAGE();
    END CATCH
END;
GO

-- ------------------------------------------------------------
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE sp_agregar_cliente
    @nombre NVARCHAR(100)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @sucursal_id INT;
    SELECT @sucursal_id = CAST(valor AS INT) FROM nodo_config WHERE clave = 'sucursal_id';

    DECLARE @id INT = NEXT VALUE FOR dbo.seq_cliente_id;

    BEGIN TRANSACTION
    BEGIN TRY
        INSERT INTO cliente (id, nombre, sucursal_id) VALUES (@id, @nombre, @sucursal_id);
        COMMIT;
        SELECT @id AS cliente_id;
        PRINT 'Cliente registrado.';
    END TRY
    BEGIN CATCH
        ROLLBACK;
        PRINT 'Error sp_agregar_cliente: ' + ERROR_MESSAGE();
    END CATCH
END;
GO

-- ------------------------------------------------------------
--  sp_recibir_transferencia_iniciar / _item
--  Al CONFIRMAR una transferencia (sp_transferencia_confirmar_simple
--  en CentralDB ya actualizo el ledger global), aqui se registra
--  el movimiento TRANSFERENCIA_ENTRADA en las tablas LOCALES
--  (txn_inventario/datos_txn) para que vw_stock_local aumente.
--  100% local, no requiere CENTRAL_SERVER.
-- ------------------------------------------------------------
SET QUOTED_IDENTIFIER ON;
GO

CREATE OR ALTER PROCEDURE sp_recibir_transferencia_iniciar
    @empleado_id          INT,
    @transferencia_ref_id INT,
    @sucursal_origen      INT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @sucursal_id INT;
    SELECT @sucursal_id = CAST(valor AS INT) FROM nodo_config WHERE clave = 'sucursal_id';

    DECLARE @tipo_id INT;
    SELECT @tipo_id = id FROM tipo_txn WHERE codigo = 'TRANSFERENCIA_ENTRADA';

    INSERT INTO txn_inventario
        (tipo_txn_id, empleado_id, sucursal_id, transferencia_ref_id, transferencia_ref_suc, sincronizado)
    VALUES (@tipo_id, @empleado_id, @sucursal_id, NULL, @sucursal_origen, 0);

    SELECT SCOPE_IDENTITY() AS txn_id;
END;
GO

CREATE OR ALTER PROCEDURE sp_recibir_transferencia_item
    @txn_id      INT,
    @producto_id INT,
    @cantidad    INT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @sucursal_id INT;
    SELECT @sucursal_id = CAST(valor AS INT) FROM nodo_config WHERE clave = 'sucursal_id';

    INSERT INTO datos_txn (txn_inventario_id, sucursal_id, producto_id, cantidad, precio)
    SELECT @txn_id, @sucursal_id, @producto_id, @cantidad, precio
    FROM producto WHERE id = @producto_id;
END;
GO

-- ------------------------------------------------------------
CREATE OR ALTER PROCEDURE sp_obtener_usuario
    @username NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP 1
        u.id            AS UsuarioId,
        u.empleado_id   AS EmpleadoId,
        u.username,
        u.contra,
        u.activo,
        u.sucursal_id   AS SucursalId,
        e.nivel,
        e.jerarquia,
        r.nombre        AS RolNombre
    FROM usuario u
    JOIN empleado e      ON e.id  = u.empleado_id
    JOIN empleado_rol er ON er.empleado_id = u.empleado_id AND er.activo = 1
    JOIN rol r           ON r.id  = er.rol_id
    WHERE u.username = @username
      AND u.activo   = 1
    ORDER BY r.id ASC;
END;
GO


-- ============================================================
--  B. SP DE SINCRONIZACION
-- ============================================================

-- ------------------------------------------------------------
--  sp_sincronizar_a_central
--  Envia pendientes a CENTRAL + snapshot de stock
--  Solo corre cuando CENTRAL esta disponible
--  (llamado por sp_verificar_conexion_central)
-- ------------------------------------------------------------
CREATE OR ALTER PROCEDURE sp_sincronizar_a_central
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT OFF;

    DECLARE @sucursal_id INT;
    SELECT @sucursal_id = CAST(valor AS INT) FROM nodo_config WHERE clave = 'sucursal_id';

    BEGIN TRY

        -- 1. txn_inventario → txn_inventario_global
        INSERT INTO CENTRAL_SERVER.CentralDB.dbo.txn_inventario_global
            (id, sucursal_id, tipo_txn_id, empleado_id, fecha,
             transferencia_ref_id, transferencia_ref_suc)
        SELECT
            id, @sucursal_id, tipo_txn_id, empleado_id, fecha,
            transferencia_ref_id, transferencia_ref_suc
        FROM txn_inventario
        WHERE sincronizado = 0;

        -- 2. datos_txn → datos_txn_global
        INSERT INTO CENTRAL_SERVER.CentralDB.dbo.datos_txn_global
            (id, sucursal_id, txn_inventario_id, producto_id, cantidad, precio)
        SELECT d.id, @sucursal_id, d.txn_inventario_id, d.producto_id, d.cantidad, d.precio
        FROM datos_txn d
        JOIN txn_inventario tx ON tx.id = d.txn_inventario_id
        WHERE tx.sincronizado = 0;

        -- 3. ventas → ventas_global
        INSERT INTO CENTRAL_SERVER.CentralDB.dbo.ventas_global
            (id, sucursal_id, txn_inventario_id, cliente_id, fecha)
        SELECT v.id, @sucursal_id, v.txn_inventario_id, v.cliente_id, v.fecha
        FROM ventas v
        JOIN txn_inventario tx ON tx.id = v.txn_inventario_id
        WHERE tx.sincronizado = 0;

        -- 4. clientes nuevos → cliente_global
        INSERT INTO CENTRAL_SERVER.CentralDB.dbo.cliente_global (id, nombre, sucursal_id)
        SELECT c.id, c.nombre, @sucursal_id
        FROM cliente c
        WHERE NOT EXISTS (
            SELECT 1 FROM CENTRAL_SERVER.CentralDB.dbo.cliente_global cg
            WHERE cg.id = c.id AND cg.sucursal_id = @sucursal_id
        );

        -- 5. usuarios nuevos → usuario_global
        INSERT INTO CENTRAL_SERVER.CentralDB.dbo.usuario_global
            (empleado_id, sucursal_id, username, contra, activo, fecha_creacion)
        SELECT u.empleado_id, @sucursal_id, u.username, u.contra, u.activo, u.fecha_creacion
        FROM usuario u
        WHERE NOT EXISTS (
            SELECT 1 FROM CENTRAL_SERVER.CentralDB.dbo.usuario_global ug
            WHERE ug.username = u.username
        );

        -- 6. auditoria pendiente
        INSERT INTO CENTRAL_SERVER.CentralDB.dbo.auditoria (
            sucursal_id, tabla_afectada, accion, registro_id,
            campo_modificado, valor_anterior, valor_nuevo, usuario_id, fecha
        )
        SELECT
            @sucursal_id, tabla_afectada, accion, registro_id,
            campo_modificado, valor_anterior, valor_nuevo, usuario_id, fecha
        FROM auditoria
        WHERE sincronizado = 0;

        -- 7. NUEVO: snapshot de stock actual → stock_sucursal en CENTRAL
        --    Esto permite que CENTRAL vea el stock de sucursales
        --    sin depender de linked servers en tiempo real
        --    NOTA: MERGE no permite tabla remota como target (error 5315),
        --    por eso se separa en UPDATE + INSERT.
        UPDATE s
        SET s.stock_actual = v.stock_actual,
            s.ultima_sync  = GETDATE()
        FROM CENTRAL_SERVER.CentralDB.dbo.stock_sucursal s
        JOIN vw_stock_local v ON v.producto_id = s.producto_id
        WHERE s.sucursal_id = @sucursal_id;

        INSERT INTO CENTRAL_SERVER.CentralDB.dbo.stock_sucursal (sucursal_id, producto_id, stock_actual, ultima_sync)
        SELECT @sucursal_id, v.producto_id, v.stock_actual, GETDATE()
        FROM vw_stock_local v
        WHERE NOT EXISTS (
            SELECT 1 FROM CENTRAL_SERVER.CentralDB.dbo.stock_sucursal s
            WHERE s.sucursal_id = @sucursal_id AND s.producto_id = v.producto_id
        );

        -- 8. Marcar sincronizados
        UPDATE txn_inventario SET sincronizado = 1 WHERE sincronizado = 0;
        UPDATE auditoria        SET sincronizado = 1 WHERE sincronizado = 0;

        -- 9. Actualizar config local
        UPDATE nodo_config SET valor = CONVERT(NVARCHAR, GETDATE(), 120)
        WHERE clave = 'ultima_sincronizacion';

        PRINT 'Sincronizacion completada.';

    END TRY
    BEGIN CATCH
        PRINT 'Error sp_sincronizar_a_central: ' + ERROR_MESSAGE();
    END CATCH
END;
GO

-- ------------------------------------------------------------
--  sp_replicar_full
--  Replicacion COMPLETA desde CENTRAL
--  Solo ejecutar al iniciar el nodo (CENTRAL requerido)
-- ------------------------------------------------------------
CREATE OR ALTER PROCEDURE sp_replicar_full
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @sucursal_id INT;
    SELECT @sucursal_id = CAST(valor AS INT) FROM nodo_config WHERE clave = 'sucursal_id';

    BEGIN TRANSACTION
    BEGIN TRY

        -- NOTA: se usa MERGE en vez de DELETE+INSERT porque hay FKs
        -- locales que referencian estas tablas (usuario.empleado_id,
        -- datos_txn.producto_id), y un DELETE fallaria en cuanto
        -- existan filas dependientes.

        MERGE INTO tipo_txn AS target
        USING (SELECT id, nombre, valor, codigo FROM CENTRAL_SERVER.CentralDB.dbo.tipo_txn) AS source
        ON target.id = source.id
        WHEN MATCHED THEN UPDATE SET target.nombre = source.nombre, target.valor = source.valor, target.codigo = source.codigo
        WHEN NOT MATCHED THEN INSERT (id, nombre, valor, codigo) VALUES (source.id, source.nombre, source.valor, source.codigo);

        MERGE INTO tipo_producto AS target
        USING (SELECT id, nombre, categoria FROM CENTRAL_SERVER.CentralDB.dbo.tipo_producto) AS source
        ON target.id = source.id
        WHEN MATCHED THEN UPDATE SET target.nombre = source.nombre, target.categoria = source.categoria
        WHEN NOT MATCHED THEN INSERT (id, nombre, categoria) VALUES (source.id, source.nombre, source.categoria);

        MERGE INTO producto AS target
        USING (
            SELECT p.id, p.nombre, p.precio, p.activo, p.tipo_producto_id
            FROM CENTRAL_SERVER.CentralDB.dbo.producto p
            JOIN CENTRAL_SERVER.CentralDB.dbo.tipo_producto tp ON tp.id = p.tipo_producto_id
            WHERE tp.categoria IN ('VENTA', 'TERMINADO') AND p.activo = 1
        ) AS source ON target.id = source.id
        WHEN MATCHED THEN UPDATE SET target.nombre = source.nombre, target.precio = source.precio,
                                     target.activo = source.activo, target.tipo_producto_id = source.tipo_producto_id
        WHEN NOT MATCHED THEN INSERT (id, nombre, precio, activo, tipo_producto_id)
                              VALUES (source.id, source.nombre, source.precio, source.activo, source.tipo_producto_id);

        MERGE INTO rol AS target
        USING (SELECT id, nombre, descripcion FROM CENTRAL_SERVER.CentralDB.dbo.rol) AS source
        ON target.id = source.id
        WHEN MATCHED THEN UPDATE SET target.nombre = source.nombre, target.descripcion = source.descripcion
        WHEN NOT MATCHED THEN INSERT (id, nombre, descripcion) VALUES (source.id, source.nombre, source.descripcion);

        MERGE INTO empleado AS target
        USING (
            SELECT id, nombre, apellido, nivel, jerarquia, sucursal_id, activo
            FROM CENTRAL_SERVER.CentralDB.dbo.empleado
            WHERE sucursal_id = @sucursal_id
        ) AS source ON target.id = source.id
        WHEN MATCHED THEN UPDATE SET target.nombre = source.nombre, target.apellido = source.apellido,
                                     target.nivel = source.nivel, target.jerarquia = source.jerarquia,
                                     target.activo = source.activo
        WHEN NOT MATCHED THEN INSERT (id, nombre, apellido, nivel, jerarquia, sucursal_id, activo)
                              VALUES (source.id, source.nombre, source.apellido, source.nivel, source.jerarquia, source.sucursal_id, source.activo);

        MERGE INTO empleado_rol AS target
        USING (
            SELECT er.id, er.empleado_id, er.rol_id, er.activo, er.fecha_asign, er.asignado_por
            FROM CENTRAL_SERVER.CentralDB.dbo.empleado_rol er
            JOIN empleado e ON e.id = er.empleado_id
        ) AS source ON target.id = source.id
        WHEN MATCHED THEN UPDATE SET target.rol_id = source.rol_id, target.activo = source.activo,
                                     target.fecha_asign = source.fecha_asign, target.asignado_por = source.asignado_por
        WHEN NOT MATCHED THEN INSERT (id, empleado_id, rol_id, activo, fecha_asign, asignado_por)
                              VALUES (source.id, source.empleado_id, source.rol_id, source.activo, source.fecha_asign, source.asignado_por);

        -- ── Usuarios (login) de esta sucursal creados desde CENTRAL ──
        -- MERGE (no DELETE) porque usuario.id es PK referenciada por auditoria.usuario_id
        MERGE INTO usuario AS target
        USING (
            SELECT empleado_id, sucursal_id, username, contra, activo, fecha_creacion
            FROM CENTRAL_SERVER.CentralDB.dbo.usuario_global
            WHERE sucursal_id = @sucursal_id
        ) AS source
        ON target.username = source.username
        WHEN MATCHED THEN
            UPDATE SET target.contra = source.contra, target.activo = source.activo
        WHEN NOT MATCHED THEN
            INSERT (empleado_id, sucursal_id, username, contra, activo, fecha_creacion)
            VALUES (source.empleado_id, source.sucursal_id, source.username, source.contra, source.activo, source.fecha_creacion);

        UPDATE nodo_config SET valor = CONVERT(NVARCHAR, GETDATE(), 120)
        WHERE clave = 'ultima_replicacion';

        COMMIT;
        PRINT 'Replicacion completa desde CENTRAL completada.';

    END TRY
    BEGIN CATCH
        ROLLBACK;
        PRINT 'Error sp_replicar_full: ' + ERROR_MESSAGE();
    END CATCH
END;
GO

-- ------------------------------------------------------------
--  sp_replicar_incremental
--  Consume cola_replicacion de CENTRAL (cambios incrementales)
--  Solo ejecutar cuando CENTRAL esta disponible
-- ------------------------------------------------------------
CREATE OR ALTER PROCEDURE sp_replicar_incremental
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @sucursal_id INT;
    SELECT @sucursal_id = CAST(valor AS INT) FROM nodo_config WHERE clave = 'sucursal_id';

    BEGIN TRANSACTION
    BEGIN TRY

        -- Nuevos o actualizados tipo_producto
        MERGE INTO tipo_producto AS target
        USING (
            SELECT
                CAST(JSON_VALUE(cr.payload, '$.id')        AS INT)          AS id,
                CAST(JSON_VALUE(cr.payload, '$.nombre')    AS NVARCHAR(50)) AS nombre,
                CAST(JSON_VALUE(cr.payload, '$.categoria') AS NVARCHAR(20)) AS categoria
            FROM CENTRAL_SERVER.CentralDB.dbo.cola_replicacion cr
            WHERE cr.tabla     = 'tipo_producto'
              AND cr.procesado = 0
        ) AS source ON target.id = source.id
        WHEN MATCHED THEN
            UPDATE SET target.nombre = source.nombre, target.categoria = source.categoria
        WHEN NOT MATCHED THEN
            INSERT (id, nombre, categoria) VALUES (source.id, source.nombre, source.categoria);

        -- Nuevos o actualizados producto (solo VENTA y TERMINADO)
        MERGE INTO producto AS target
        USING (
            SELECT
                CAST(JSON_VALUE(cr.payload, '$.id')               AS INT)           AS id,
                CAST(JSON_VALUE(cr.payload, '$.nombre')           AS NVARCHAR(100)) AS nombre,
                CAST(JSON_VALUE(cr.payload, '$.precio')           AS DECIMAL(10,2)) AS precio,
                CAST(JSON_VALUE(cr.payload, '$.activo')           AS BIT)           AS activo,
                CAST(JSON_VALUE(cr.payload, '$.tipo_producto_id') AS INT)           AS tipo_producto_id
            FROM CENTRAL_SERVER.CentralDB.dbo.cola_replicacion cr
            JOIN CENTRAL_SERVER.CentralDB.dbo.producto p    ON p.id  = CAST(JSON_VALUE(cr.payload, '$.id') AS INT)
            JOIN CENTRAL_SERVER.CentralDB.dbo.tipo_producto tp ON tp.id = p.tipo_producto_id
            WHERE cr.tabla     = 'producto'
              AND cr.procesado = 0
              AND tp.categoria IN ('VENTA','TERMINADO')
        ) AS source ON target.id = source.id
        WHEN MATCHED THEN
            UPDATE SET
                target.nombre           = source.nombre,
                target.precio           = source.precio,
                target.activo           = source.activo,
                target.tipo_producto_id = source.tipo_producto_id
        WHEN NOT MATCHED THEN
            INSERT (id, nombre, precio, activo, tipo_producto_id)
            VALUES (source.id, source.nombre, source.precio, source.activo, source.tipo_producto_id);

        -- TODOS los clientes de TODAS las sucursales
        -- Sin filtro de sucursal_id: cliente creado en cualquier nodo
        -- llega a todos los demas al replicar
        MERGE INTO cliente AS target
        USING (
            SELECT
                CAST(JSON_VALUE(cr.payload, '$.id')          AS INT)           AS id,
                CAST(JSON_VALUE(cr.payload, '$.nombre')      AS NVARCHAR(100)) AS nombre,
                CAST(JSON_VALUE(cr.payload, '$.sucursal_id') AS INT)           AS sucursal_id
            FROM CENTRAL_SERVER.CentralDB.dbo.cola_replicacion cr
            WHERE cr.tabla     = 'cliente_global'
              AND cr.procesado = 0
        ) AS source ON target.id = source.id
        WHEN NOT MATCHED THEN
            INSERT (id, nombre, sucursal_id)
            VALUES (source.id, source.nombre, source.sucursal_id);

        -- ── Usuarios (login) de esta sucursal creados/actualizados desde CENTRAL ──
        MERGE INTO usuario AS target
        USING (
            SELECT empleado_id, sucursal_id, username, contra, activo, fecha_creacion
            FROM CENTRAL_SERVER.CentralDB.dbo.usuario_global
            WHERE sucursal_id = @sucursal_id
        ) AS source
        ON target.username = source.username
        WHEN MATCHED THEN
            UPDATE SET target.contra = source.contra, target.activo = source.activo
        WHEN NOT MATCHED THEN
            INSERT (empleado_id, sucursal_id, username, contra, activo, fecha_creacion)
            VALUES (source.empleado_id, source.sucursal_id, source.username, source.contra, source.activo, source.fecha_creacion);

        -- Marcar como procesados
        UPDATE CENTRAL_SERVER.CentralDB.dbo.cola_replicacion
        SET procesado = 1
        WHERE procesado = 0;

        UPDATE nodo_config SET valor = CONVERT(NVARCHAR, GETDATE(), 120)
        WHERE clave = 'ultima_replicacion';

        COMMIT;
        PRINT 'Replicacion incremental completada.';

    END TRY
    BEGIN CATCH
        ROLLBACK;
        PRINT 'Error sp_replicar_incremental: ' + ERROR_MESSAGE();
    END CATCH
END;
GO

-- ------------------------------------------------------------
--  sp_verificar_conexion_central
--  Ejecutar via SQL Agent cada 5 minutos
--  Detecta si CENTRAL esta disponible y sincroniza
--  Si CENTRAL esta caido: actualiza modo_offline=1 y retorna
--  Si CENTRAL volvio:     sincroniza pendientes y replica cambios
-- ------------------------------------------------------------
CREATE OR ALTER PROCEDURE sp_verificar_conexion_central
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @disponible BIT = 0;

    -- Intentar conectar a CENTRAL sin explotar si falla
    BEGIN TRY
        SELECT TOP 1 @disponible = 1
        FROM CENTRAL_SERVER.CentralDB.dbo.sucursal
        WHERE es_central = 1;
    END TRY
    BEGIN CATCH
        SET @disponible = 0;
    END CATCH

    IF @disponible = 0
    BEGIN
        UPDATE nodo_config SET valor = '1' WHERE clave = 'modo_offline';
        PRINT 'CENTRAL no disponible. Modo offline activo.';
        RETURN;
    END

    -- CENTRAL disponible: actualizar flag y sincronizar
    UPDATE nodo_config SET valor = '0' WHERE clave = 'modo_offline';

    -- Sincronizar pendientes acumulados
    EXEC sp_sincronizar_a_central;

    -- Aplicar cambios de tablas maestras
    EXEC sp_replicar_incremental;

    PRINT 'Conexion a CENTRAL OK. Sincronizacion completada.';
END;
GO


-- ============================================================
--  C. TRIGGERS SUCURSAL
-- ============================================================

CREATE OR ALTER TRIGGER trg_validar_venta_stock
ON dbo.datos_txn
INSTEAD OF INSERT
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM inserted i
        JOIN txn_inventario tx ON tx.id = i.txn_inventario_id
        JOIN tipo_txn t        ON t.id  = tx.tipo_txn_id
        WHERE t.codigo = 'VENTA'
          AND i.cantidad > (
              SELECT ISNULL(SUM(d2.cantidad * t2.valor), 0)
              FROM datos_txn d2
              JOIN txn_inventario tx2 ON tx2.id = d2.txn_inventario_id
              JOIN tipo_txn t2        ON t2.id  = tx2.tipo_txn_id
              WHERE d2.producto_id = i.producto_id
          )
    )
    BEGIN
        RAISERROR('Stock insuficiente. No se puede registrar la venta.', 16, 1);
        RETURN;
    END

    INSERT INTO datos_txn (txn_inventario_id, sucursal_id, producto_id, cantidad, precio)
    SELECT txn_inventario_id, sucursal_id, producto_id, cantidad, precio
    FROM inserted;
END;
GO

-- ------------------------------------------------------------
CREATE OR ALTER TRIGGER trg_auditoria_ventas
ON dbo.ventas
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO auditoria (
        sucursal_id, tabla_afectada, accion, registro_id,
        campo_modificado, valor_nuevo, usuario_id, sincronizado
    )
    SELECT
        i.sucursal_id, 'ventas', 'INSERT', i.id,
        'txn_inventario_id',
        CAST(i.txn_inventario_id AS NVARCHAR),
        u.id, 0
    FROM inserted i
    JOIN txn_inventario tx ON tx.id = i.txn_inventario_id
    LEFT JOIN usuario u     ON u.empleado_id = tx.empleado_id;
END;
GO

-- ------------------------------------------------------------
CREATE OR ALTER TRIGGER trg_auditoria_cliente
ON dbo.cliente
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @sucursal_id INT;
    SELECT @sucursal_id = CAST(valor AS INT) FROM nodo_config WHERE clave = 'sucursal_id';

    INSERT INTO auditoria (
        sucursal_id, tabla_afectada, accion, registro_id,
        campo_modificado, valor_nuevo, sincronizado
    )
    SELECT @sucursal_id, 'cliente', 'INSERT', i.id, 'nombre', i.nombre, 0
    FROM inserted i;
END;
GO

-- ------------------------------------------------------------
CREATE OR ALTER TRIGGER trg_stock_bajo
ON dbo.datos_txn
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @umbral INT;
    SELECT @umbral = ISNULL(CAST(valor AS INT), 5)
    FROM nodo_config WHERE clave = 'stock_minimo';

    DECLARE @producto_id  INT;
    DECLARE @stock_actual INT;
    DECLARE @nombre_prod  NVARCHAR(100);

    DECLARE cur CURSOR FOR
        SELECT DISTINCT producto_id FROM inserted;

    OPEN cur;
    FETCH NEXT FROM cur INTO @producto_id;

    WHILE @@FETCH_STATUS = 0
    BEGIN
        SELECT @stock_actual = ISNULL(SUM(d.cantidad * t.valor), 0)
        FROM datos_txn d
        JOIN txn_inventario tx ON tx.id = d.txn_inventario_id
        JOIN tipo_txn t        ON t.id  = tx.tipo_txn_id
        WHERE d.producto_id = @producto_id;

        SELECT @nombre_prod = nombre FROM producto WHERE id = @producto_id;

        IF @stock_actual < @umbral
            PRINT 'ALERTA STOCK BAJO: ' + @nombre_prod
                  + ' | Stock actual: ' + CAST(@stock_actual AS NVARCHAR)
                  + ' | Minimo: '       + CAST(@umbral       AS NVARCHAR);

        FETCH NEXT FROM cur INTO @producto_id;
    END

    CLOSE cur;
    DEALLOCATE cur;
END;
GO
