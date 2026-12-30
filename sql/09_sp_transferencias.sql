-- ============================================================
--  Ejecutar en CentralDB
--  SP simplificado para crear transferencias desde la app
-- ============================================================

USE CentralDB;
GO

-- Tabla transferencia si no existe
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'transferencia')
BEGIN
    CREATE TABLE transferencia (
        id                 int identity(1,1) primary key,
        sucursal_origen    int          not null,
        sucursal_destino   int          not null,
        empleado_id        int          not null,
        fecha_creacion     datetime     not null default getdate(),
        fecha_confirmacion datetime     null,
        estado             nvarchar(20) not null default 'PENDIENTE',
        txn_salida_id      int          null,
        txn_entrada_id     int          null,
        observacion        nvarchar(300) null,
        constraint fk_trans_origen  foreign key (sucursal_origen)  references sucursal(id),
        constraint fk_trans_destino foreign key (sucursal_destino) references sucursal(id),
        constraint fk_trans_emp     foreign key (empleado_id)      references empleado(id)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'detalle_transferencia')
BEGIN
    CREATE TABLE detalle_transferencia (
        id               int identity(1,1) primary key,
        transferencia_id int not null,
        producto_id      int not null,
        cantidad         int not null,
        constraint fk_dt_trans foreign key (transferencia_id) references transferencia(id),
        constraint fk_dt_prod  foreign key (producto_id)      references producto(id)
    );
END
GO

CREATE OR ALTER PROCEDURE sp_transferencia_crear_simple
    @sucursal_destino int,
    @empleado_id      int,
    @producto_id      int,
    @cantidad         int,
    @observacion      nvarchar(300) = null
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @sucursal_origen int;
    SELECT @sucursal_origen = id FROM sucursal WHERE es_central = 1;

    BEGIN TRANSACTION
    BEGIN TRY

        IF @cantidad <= 0
            THROW 50001, 'La cantidad debe ser mayor a cero.', 1;

        IF NOT EXISTS (SELECT 1 FROM sucursal WHERE id = @sucursal_destino AND activo = 1)
            THROW 50002, 'Sucursal destino invalida.', 1;

        -- Verificar stock suficiente en central
        DECLARE @stock_actual decimal(10,2);
        SELECT @stock_actual = ISNULL(stock_actual, 0)
        FROM vw_stock_central
        WHERE producto_id = @producto_id;

        IF @stock_actual < @cantidad
            THROW 50003, 'Stock insuficiente en CENTRAL para esta transferencia.', 1;

        DECLARE @tipo_sal int, @txn_sal int, @dtg_sal int, @trans_id int;

        SELECT @tipo_sal = id FROM tipo_txn WHERE codigo = 'TRANSFERENCIA_SALIDA';
        SET @txn_sal = NEXT VALUE FOR dbo.seq_txn_id;
        SET @dtg_sal = NEXT VALUE FOR dbo.seq_dtg_id;

        -- Movimiento de SALIDA en central
        INSERT INTO txn_inventario_global (id, sucursal_id, tipo_txn_id, empleado_id, fecha)
        VALUES (@txn_sal, @sucursal_origen, @tipo_sal, @empleado_id, GETDATE());

        INSERT INTO datos_txn_global (id, sucursal_id, txn_inventario_id, producto_id, cantidad, precio)
        SELECT @dtg_sal, @sucursal_origen, @txn_sal, @producto_id, @cantidad, precio
        FROM producto WHERE id = @producto_id;

        -- Cabecera transferencia
        INSERT INTO transferencia (sucursal_origen, sucursal_destino, empleado_id,
                                   estado, txn_salida_id, observacion)
        VALUES (@sucursal_origen, @sucursal_destino, @empleado_id,
                'PENDIENTE', @txn_sal, @observacion);

        SET @trans_id = SCOPE_IDENTITY();

        -- Detalle
        INSERT INTO detalle_transferencia (transferencia_id, producto_id, cantidad)
        VALUES (@trans_id, @producto_id, @cantidad);

        COMMIT;
        SELECT @trans_id as transferencia_id;

    END TRY
    BEGIN CATCH
        ROLLBACK;
        THROW;
    END CATCH
END;
GO

-- SP para confirmar recepcion en sucursal
-- Este SP se ejecuta desde la sucursal via linked server
-- O directamente en CentralDB cuando la sucursal confirma
CREATE OR ALTER PROCEDURE sp_transferencia_confirmar_simple
    @transferencia_id int,
    @empleado_id      int
AS
BEGIN
    SET NOCOUNT ON;

    BEGIN TRANSACTION
    BEGIN TRY

        DECLARE @estado nvarchar(20), @suc_dest int;
        SELECT @estado = estado, @suc_dest = sucursal_destino
        FROM transferencia WHERE id = @transferencia_id;

        IF @estado IS NULL THROW 50001, 'Transferencia no encontrada.', 1;
        IF @estado <> 'PENDIENTE' THROW 50002, 'La transferencia no esta PENDIENTE.', 1;

        DECLARE @tipo_ent int, @txn_ent int, @dtg_ent int;
        SELECT @tipo_ent = id FROM tipo_txn WHERE codigo = 'TRANSFERENCIA_ENTRADA';
        SET @txn_ent = NEXT VALUE FOR dbo.seq_txn_id;
        SET @dtg_ent = NEXT VALUE FOR dbo.seq_dtg_id;

        -- Movimiento de ENTRADA en destino
        INSERT INTO txn_inventario_global (id, sucursal_id, tipo_txn_id, empleado_id, fecha)
        VALUES (@txn_ent, @suc_dest, @tipo_ent, @empleado_id, GETDATE());

        INSERT INTO datos_txn_global (id, sucursal_id, txn_inventario_id, producto_id, cantidad, precio)
        SELECT @dtg_ent, @suc_dest, @txn_ent, dt.producto_id, dt.cantidad, p.precio
        FROM detalle_transferencia dt
        JOIN producto p ON p.id = dt.producto_id
        WHERE dt.transferencia_id = @transferencia_id;

        UPDATE transferencia
        SET estado = 'CONFIRMADA', txn_entrada_id = @txn_ent, fecha_confirmacion = GETDATE()
        WHERE id = @transferencia_id;

        COMMIT;

    END TRY
    BEGIN CATCH
        ROLLBACK;
        THROW;
    END CATCH
END;
GO
