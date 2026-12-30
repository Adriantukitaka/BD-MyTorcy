-- ============================================================
--  04_centraldb.sql  –  Nodo CENTRAL (CentralDB)
--
--  CAMBIOS vs version anterior:
--    - stock de CENTRAL calculado solo con txn propias (sucursal_id=1)
--    - vw_stock_global ya NO hace CROSS JOIN con todas las sucursales
--      (el stock de cada sucursal lo calcula su propio nodo)
--    - vw_stock_central: solo inventario de CENTRAL
--    - vw_stock_consolidado: UNION de central + lo que las sucursales
--      enviaron via sincronizacion (snapshot en stock_sucursal)
--    - tabla stock_sucursal: snapshot del stock de cada sucursal
--      que se actualiza cuando sincronizan (no depende de linked server)
-- ============================================================

USE CentralDB;
GO

-- ============================================================
--  TABLAS MAESTRAS
-- ============================================================

CREATE TABLE sucursal (
    id         INT IDENTITY(1,1) PRIMARY KEY,
    nombre     NVARCHAR(100) NOT NULL,
    direccion  NVARCHAR(200) NULL,
    es_central BIT          NOT NULL DEFAULT 0,
    activo     BIT          NOT NULL DEFAULT 1
);
GO

INSERT INTO sucursal (nombre, es_central, activo)
VALUES ('CENTRAL', 1, 1);
GO

-- ------------------------------------------------------------
CREATE TABLE tipo_txn (
    id     INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(50) NOT NULL,
    valor  INT          NOT NULL,   -- 1=entrada | -1=salida
    codigo NVARCHAR(30) NOT NULL
        CONSTRAINT uq_tipo_txn_codigo UNIQUE
);
GO

INSERT INTO tipo_txn (nombre, valor, codigo) VALUES
    ('Compra',                  1,  'COMPRA'),
    ('Venta',                  -1,  'VENTA'),
    ('Transferencia Salida',   -1,  'TRANSFERENCIA_SALIDA'),
    ('Transferencia Entrada',   1,  'TRANSFERENCIA_ENTRADA'),
    ('Fabricacion Entrada',     1,  'FABRICACION_ENTRADA'),
    ('Fabricacion Consumo',    -1,  'FABRICACION_CONSUMO'),
    ('Ajuste Positivo',         1,  'AJUSTE_POSITIVO'),
    ('Ajuste Negativo',        -1,  'AJUSTE_NEGATIVO');
GO

-- ------------------------------------------------------------
CREATE TABLE tipo_producto (
    id        INT IDENTITY(1,1) PRIMARY KEY,
    nombre    NVARCHAR(50) NOT NULL,
    categoria NVARCHAR(20) NOT NULL DEFAULT 'VENTA'
        CONSTRAINT ck_tp_cat CHECK (categoria IN ('BASE','TERMINADO','VENTA'))
);
GO

-- ------------------------------------------------------------
CREATE TABLE producto (
    id               INT           IDENTITY(1,1) PRIMARY KEY,
    nombre           NVARCHAR(100) NOT NULL,
    precio           DECIMAL(10,2) NOT NULL,
    costo_produccion DECIMAL(10,2) NULL,
    activo           BIT           NOT NULL DEFAULT 1,
    tipo_producto_id INT           NOT NULL,
    CONSTRAINT fk_prod_tipo FOREIGN KEY (tipo_producto_id) REFERENCES tipo_producto(id)
);
GO

-- ------------------------------------------------------------
CREATE TABLE proveedor (
    id       INT IDENTITY(1,1) PRIMARY KEY,
    nombre   NVARCHAR(100) NOT NULL,
    contacto NVARCHAR(100) NULL,
    telefono NVARCHAR(20)  NULL,
    activo   BIT           NOT NULL DEFAULT 1
);
GO

-- ------------------------------------------------------------
CREATE TABLE rol (
    id          INT IDENTITY(1,1) PRIMARY KEY,
    nombre      NVARCHAR(50)  NOT NULL UNIQUE,
    descripcion NVARCHAR(200) NULL
);
GO

INSERT INTO rol (nombre, descripcion) VALUES
    ('admin',            'acceso total al sistema'),
    ('vendedor',         'puede registrar ventas'),
    ('cajero',           'puede consultar y cobrar'),
    ('comprador',        'puede registrar compras'),
    ('gerente_sucursal', 'administra una sucursal'),
    ('fabricacion',      'registra fabricacion en central');
GO

-- ------------------------------------------------------------
CREATE TABLE empleado (
    id          INT IDENTITY(1,1) PRIMARY KEY,
    nombre      NVARCHAR(100) NOT NULL,
    apellido    NVARCHAR(100) NOT NULL,
    nivel       INT           NOT NULL,
    jerarquia   NVARCHAR(100) NOT NULL,
    sucursal_id INT           NOT NULL,
    activo      BIT           NOT NULL DEFAULT 1,
    CONSTRAINT fk_emp_suc FOREIGN KEY (sucursal_id) REFERENCES sucursal(id)
);
GO

-- ------------------------------------------------------------
CREATE TABLE empleado_rol (
    id           INT      IDENTITY(1,1) PRIMARY KEY,
    empleado_id  INT      NOT NULL,
    rol_id       INT      NOT NULL,
    activo       BIT      NOT NULL DEFAULT 1,
    fecha_asign  DATETIME NOT NULL DEFAULT GETDATE(),
    asignado_por INT      NULL,
    CONSTRAINT fk_er_emp FOREIGN KEY (empleado_id) REFERENCES empleado(id),
    CONSTRAINT fk_er_rol FOREIGN KEY (rol_id)      REFERENCES rol(id)
);
GO


-- ============================================================
--  TABLAS GLOBALES (consolidan datos sincronizados)
-- ============================================================

CREATE TABLE usuario_global (
    id             INT IDENTITY(1,1) PRIMARY KEY,
    empleado_id    INT           NOT NULL,
    sucursal_id    INT           NOT NULL,
    username       NVARCHAR(50)  NOT NULL UNIQUE,
    contra         NVARCHAR(256) NOT NULL,
    activo         BIT           NOT NULL DEFAULT 1,
    fecha_creacion DATETIME      NOT NULL DEFAULT GETDATE(),
    CONSTRAINT fk_ug_emp FOREIGN KEY (empleado_id) REFERENCES empleado(id),
    CONSTRAINT fk_ug_suc FOREIGN KEY (sucursal_id) REFERENCES sucursal(id)
);
GO

ALTER TABLE empleado_rol
    ADD CONSTRAINT fk_er_asig FOREIGN KEY (asignado_por) REFERENCES usuario_global(id);
GO

-- ------------------------------------------------------------
CREATE TABLE cliente_global (
    id          INT IDENTITY(1,1) PRIMARY KEY,
    nombre      NVARCHAR(100) NOT NULL,
    sucursal_id INT           NOT NULL,
    CONSTRAINT fk_cg_suc FOREIGN KEY (sucursal_id) REFERENCES sucursal(id)
);
GO

-- ------------------------------------------------------------
CREATE TABLE txn_inventario_global (
    id                    INT      NOT NULL,
    sucursal_id           INT      NOT NULL,
    tipo_txn_id           INT      NOT NULL,
    empleado_id           INT      NOT NULL,
    fecha                 DATETIME NOT NULL DEFAULT GETDATE(),
    transferencia_ref_id  INT      NULL,
    transferencia_ref_suc INT      NULL,
    CONSTRAINT pk_txng      PRIMARY KEY (id, sucursal_id),
    CONSTRAINT fk_txng_suc  FOREIGN KEY (sucursal_id) REFERENCES sucursal(id),
    CONSTRAINT fk_txng_tipo FOREIGN KEY (tipo_txn_id) REFERENCES tipo_txn(id),
    CONSTRAINT fk_txng_emp  FOREIGN KEY (empleado_id) REFERENCES empleado(id)
);
GO

-- ------------------------------------------------------------
CREATE TABLE datos_txn_global (
    id                INT           NOT NULL,
    sucursal_id       INT           NOT NULL,
    txn_inventario_id INT           NOT NULL,
    producto_id       INT           NOT NULL,
    cantidad          INT           NOT NULL,
    precio            DECIMAL(10,2) NOT NULL,
    CONSTRAINT pk_dtg      PRIMARY KEY (id, sucursal_id),
    CONSTRAINT fk_dtg_suc  FOREIGN KEY (sucursal_id) REFERENCES sucursal(id),
    CONSTRAINT fk_dtg_prod FOREIGN KEY (producto_id) REFERENCES producto(id)
);
GO

-- ------------------------------------------------------------
CREATE TABLE ventas_global (
    id                INT      NOT NULL,
    sucursal_id       INT      NOT NULL,
    txn_inventario_id INT      NOT NULL,
    cliente_id        INT      NOT NULL,
    fecha             DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT pk_vg     PRIMARY KEY (id, sucursal_id),
    CONSTRAINT fk_vg_suc FOREIGN KEY (sucursal_id) REFERENCES sucursal(id),
    CONSTRAINT fk_vg_cli FOREIGN KEY (cliente_id)  REFERENCES cliente_global(id)
);
GO

-- ------------------------------------------------------------
--  stock_sucursal: snapshot enviado por cada sucursal al sincronizar
--  CENTRAL nunca consulta linked servers para saber el stock de sucursales
--  Cada sucursal empuja su stock al sincronizar
-- ------------------------------------------------------------
CREATE TABLE stock_sucursal (
    sucursal_id  INT           NOT NULL,
    producto_id  INT           NOT NULL,
    stock_actual INT           NOT NULL DEFAULT 0,
    ultima_sync  DATETIME      NOT NULL DEFAULT GETDATE(),
    CONSTRAINT pk_ss      PRIMARY KEY (sucursal_id, producto_id),
    CONSTRAINT fk_ss_suc  FOREIGN KEY (sucursal_id) REFERENCES sucursal(id),
    CONSTRAINT fk_ss_prod FOREIGN KEY (producto_id) REFERENCES producto(id)
);
GO


-- ============================================================
--  TABLAS EXCLUSIVAS DE CENTRAL
-- ============================================================

CREATE TABLE compras (
    id                INT IDENTITY(1,1) PRIMARY KEY,
    txn_inventario_id INT      NOT NULL,
    sucursal_id       INT      NOT NULL DEFAULT 1,
    proveedor_id      INT      NOT NULL,
    fecha             DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT fk_comp_txn  FOREIGN KEY (txn_inventario_id, sucursal_id)
                            REFERENCES txn_inventario_global(id, sucursal_id),
    CONSTRAINT fk_comp_prov FOREIGN KEY (proveedor_id) REFERENCES proveedor(id)
);
GO

CREATE TABLE fabricacion (
    id                 INT IDENTITY(1,1) PRIMARY KEY,
    empleado_id        INT           NOT NULL,
    producto_id        INT           NOT NULL,
    cantidad_fabricada INT           NOT NULL
        CONSTRAINT ck_fab_cant CHECK (cantidad_fabricada > 0),
    costo_lote         DECIMAL(10,2) NOT NULL,
    costo_total        AS (cantidad_fabricada * costo_lote) PERSISTED,
    fecha              DATETIME      NOT NULL DEFAULT GETDATE(),
    txn_inventario_id  INT           NOT NULL,
    sucursal_id        INT           NOT NULL DEFAULT 1,
    observacion        NVARCHAR(300) NULL,
    CONSTRAINT fk_fab_emp  FOREIGN KEY (empleado_id) REFERENCES empleado(id),
    CONSTRAINT fk_fab_prod FOREIGN KEY (producto_id) REFERENCES producto(id),
    CONSTRAINT fk_fab_txn  FOREIGN KEY (txn_inventario_id, sucursal_id)
                           REFERENCES txn_inventario_global(id, sucursal_id)
);
GO

-- ------------------------------------------------------------
--  transferencia y detalle_transferencia
-- ------------------------------------------------------------
CREATE TABLE transferencia (
    id                 INT IDENTITY(1,1) PRIMARY KEY,
    sucursal_origen    INT           NOT NULL,
    sucursal_destino   INT           NOT NULL,
    empleado_id        INT           NOT NULL,
    fecha_creacion     DATETIME      NOT NULL DEFAULT GETDATE(),
    fecha_confirmacion DATETIME      NULL,
    estado             NVARCHAR(20)  NOT NULL DEFAULT 'PENDIENTE',
    txn_salida_id      INT           NULL,
    txn_entrada_id     INT           NULL,
    observacion        NVARCHAR(300) NULL,
    CONSTRAINT fk_trans_origen  FOREIGN KEY (sucursal_origen)  REFERENCES sucursal(id),
    CONSTRAINT fk_trans_destino FOREIGN KEY (sucursal_destino) REFERENCES sucursal(id),
    CONSTRAINT fk_trans_emp     FOREIGN KEY (empleado_id)      REFERENCES empleado(id)
);
GO

CREATE TABLE detalle_transferencia (
    id               INT IDENTITY(1,1) PRIMARY KEY,
    transferencia_id INT NOT NULL,
    producto_id      INT NOT NULL,
    cantidad         INT NOT NULL,
    CONSTRAINT fk_dt_trans FOREIGN KEY (transferencia_id) REFERENCES transferencia(id),
    CONSTRAINT fk_dt_prod  FOREIGN KEY (producto_id)      REFERENCES producto(id)
);
GO


-- ============================================================
--  AUDITORIA CENTRAL
-- ============================================================
CREATE TABLE auditoria (
    id               INT IDENTITY(1,1) PRIMARY KEY,
    sucursal_id      INT           NOT NULL,
    tabla_afectada   NVARCHAR(50)  NOT NULL,
    accion           NVARCHAR(10)  NOT NULL
        CONSTRAINT ck_aud_acc CHECK (accion IN ('INSERT','UPDATE','DELETE')),
    registro_id      INT           NOT NULL,
    campo_modificado NVARCHAR(100) NULL,
    valor_anterior   NVARCHAR(500) NULL,
    valor_nuevo      NVARCHAR(500) NULL,
    usuario_id       INT           NULL,
    fecha            DATETIME      NOT NULL DEFAULT GETDATE(),
    CONSTRAINT fk_aud_suc FOREIGN KEY (sucursal_id) REFERENCES sucursal(id),
    CONSTRAINT fk_aud_usu FOREIGN KEY (usuario_id)  REFERENCES usuario_global(id)
);
GO

-- ============================================================
--  COLA DE REPLICACION
-- ============================================================
CREATE TABLE cola_replicacion (
    id          INT IDENTITY(1,1) PRIMARY KEY,
    tabla       NVARCHAR(50)  NOT NULL,
    accion      NVARCHAR(10)  NOT NULL,
    registro_id INT           NOT NULL,
    payload     NVARCHAR(MAX) NOT NULL,
    fecha       DATETIME      NOT NULL DEFAULT GETDATE(),
    procesado   BIT           NOT NULL DEFAULT 0
);
GO


-- ============================================================
--  SEQUENCES para ids de CENTRAL en tablas globales
-- ============================================================
CREATE SEQUENCE dbo.seq_txn_id START WITH 10000000 INCREMENT BY 1;
CREATE SEQUENCE dbo.seq_dtg_id START WITH 10000000 INCREMENT BY 1;
GO


-- ============================================================
--  VISTA: vw_stock_central
--  Stock SOLO de CENTRAL calculado con sus propias txn
--  No depende de ninguna sucursal ni linked server
-- ============================================================
CREATE VIEW dbo.vw_stock_central
AS
    SELECT
        p.id                                    AS producto_id,
        p.nombre                                AS producto,
        tp.categoria,
        p.costo_produccion                      AS costo_referencia,
        ISNULL(SUM(d.cantidad * t.valor), 0)    AS stock_actual
    FROM dbo.producto p
    JOIN dbo.tipo_producto tp ON tp.id = p.tipo_producto_id
    LEFT JOIN dbo.txn_inventario_global tx ON tx.sucursal_id = 1   -- solo CENTRAL
    LEFT JOIN dbo.datos_txn_global d       ON d.txn_inventario_id = tx.id
                                           AND d.sucursal_id      = tx.sucursal_id
                                           AND d.producto_id      = p.id
    LEFT JOIN dbo.tipo_txn t ON t.id = tx.tipo_txn_id
    WHERE p.activo = 1
    GROUP BY
        p.id, p.nombre,
        tp.categoria,
        p.costo_produccion;
GO

-- ============================================================
--  VISTA: vw_stock_consolidado
--  CENTRAL propio + snapshot de sucursales (stock_sucursal)
--  NO usa linked servers, NO depende de que las sucursales esten online
-- ============================================================
CREATE VIEW dbo.vw_stock_consolidado
AS
    -- Stock de CENTRAL (calculado en tiempo real desde txn)
    SELECT
        1                                       AS sucursal_id,
        'CENTRAL'                               AS sucursal,
        p.id                                    AS producto_id,
        p.nombre                                AS producto,
        tp.categoria,
        p.costo_produccion                      AS costo_referencia,
        ISNULL(SUM(d.cantidad * t.valor), 0)    AS stock_actual
    FROM dbo.producto p
    JOIN dbo.tipo_producto tp ON tp.id = p.tipo_producto_id
    LEFT JOIN dbo.txn_inventario_global tx ON tx.sucursal_id = 1
    LEFT JOIN dbo.datos_txn_global d       ON d.txn_inventario_id = tx.id
                                           AND d.sucursal_id      = tx.sucursal_id
                                           AND d.producto_id      = p.id
    LEFT JOIN dbo.tipo_txn t ON t.id = tx.tipo_txn_id
    WHERE p.activo = 1
    GROUP BY p.id, p.nombre, tp.categoria, p.costo_produccion

    UNION ALL

    -- Stock de sucursales (snapshot enviado al sincronizar)
    SELECT
        s.id                    AS sucursal_id,
        s.nombre                AS sucursal,
        p.id                    AS producto_id,
        p.nombre                AS producto,
        tp.categoria,
        p.costo_produccion      AS costo_referencia,
        ISNULL(ss.stock_actual, 0) AS stock_actual
    FROM dbo.sucursal s
    CROSS JOIN dbo.producto p
    JOIN dbo.tipo_producto tp ON tp.id = p.tipo_producto_id
    LEFT JOIN dbo.stock_sucursal ss ON ss.sucursal_id = s.id
                                   AND ss.producto_id = p.id
    WHERE s.es_central = 0
      AND s.activo     = 1
      AND p.activo     = 1;
GO

-- ============================================================
--  VISTA: vw_reporte_ventas_global
--  Solo usa datos sincronizados, sin linked servers
-- ============================================================
CREATE VIEW dbo.vw_reporte_ventas_global
AS
    SELECT
        v.id                         AS venta_id,
        s.nombre                     AS sucursal,
        YEAR(tx.fecha)               AS anio,
        MONTH(tx.fecha)              AS mes_num,
        DATENAME(month, tx.fecha)    AS mes,
        tx.fecha,
        c.nombre                     AS cliente,
        e.nombre + ' ' + e.apellido  AS empleado,
        tp.nombre                    AS categoria,
        p.nombre                     AS producto,
        d.cantidad,
        d.precio                     AS precio_unit,
        d.cantidad * d.precio        AS subtotal
    FROM ventas_global v
    JOIN txn_inventario_global tx ON tx.id          = v.txn_inventario_id
                                  AND tx.sucursal_id = v.sucursal_id
    JOIN sucursal s               ON s.id   = v.sucursal_id
    JOIN empleado e               ON e.id   = tx.empleado_id
    JOIN cliente_global c         ON c.id   = v.cliente_id
    JOIN datos_txn_global d       ON d.txn_inventario_id = tx.id
                                  AND d.sucursal_id      = tx.sucursal_id
    JOIN producto p               ON p.id   = d.producto_id
    JOIN tipo_producto tp         ON tp.id  = p.tipo_producto_id;
GO

-- ============================================================
--  VISTA: vw_reporte_fabricacion
-- ============================================================
CREATE VIEW dbo.vw_reporte_fabricacion
AS
    SELECT
        f.id                          AS fabricacion_id,
        e.nombre + ' ' + e.apellido   AS empleado,
        p.nombre                      AS producto,
        tp.categoria,
        f.cantidad_fabricada,
        f.costo_lote,
        f.costo_total,
        p.costo_produccion            AS costo_referencia_actual,
        f.costo_total
            - (f.cantidad_fabricada * p.costo_produccion) AS diferencia_vs_actual,
        f.fecha,
        f.observacion
    FROM fabricacion f
    JOIN empleado e       ON e.id  = f.empleado_id
    JOIN producto p       ON p.id  = f.producto_id
    JOIN tipo_producto tp ON tp.id = p.tipo_producto_id;
GO
