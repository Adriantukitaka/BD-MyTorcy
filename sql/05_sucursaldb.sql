-- ============================================================
--  05_sucursaldb.sql  –  Nodo Hijo (SucursalDB)
--
--  CAMBIOS vs version anterior:
--    - vw_stock_local usa SOLO tablas locales (100% offline)
--    - stock NO depende de txn_inventario_global ni de CENTRAL
--    - nodo_config agrega: modo_offline, ultima_sincronizacion,
--      ultima_replicacion, stock_minimo
--    - sp_sincronizar_a_central ahora empuja tambien el snapshot
--      de stock (stock_sucursal) a CENTRAL al sincronizar
--    - sp_replicar_desde_central separado en dos partes:
--        sp_replicar_full        (inicio del nodo)
--        sp_replicar_incremental (consume cola)
--    - sp_verificar_conexion_central (SQL Agent cada 5 min)
-- ============================================================

USE SucursalNorteDB;   -- cambiar por nombre real
GO

-- ============================================================
--  CONFIG DEL NODO
-- ============================================================
CREATE TABLE nodo_config (
    clave NVARCHAR(50)  NOT NULL PRIMARY KEY,
    valor NVARCHAR(200) NOT NULL
);
GO

INSERT INTO nodo_config (clave, valor) VALUES
    ('sucursal_id',          '2'),
    ('sucursal_nombre',      'SUCURSAL NORTE'),
    ('central_server',       'CENTRAL_SERVER'),
    ('modo_offline',         '0'),              -- 0=online | 1=offline
    ('ultima_sincronizacion',''),
    ('ultima_replicacion',   ''),
    ('stock_minimo',         '5');
GO


-- ============================================================
--  TABLAS REPLICADAS DESDE CENTRAL (sin identity, solo lectura)
-- ============================================================

CREATE TABLE tipo_txn (
    id     INT          NOT NULL PRIMARY KEY,
    nombre NVARCHAR(50) NOT NULL,
    valor  INT          NOT NULL,
    codigo NVARCHAR(30) NOT NULL CONSTRAINT uq_r_ttxn_cod UNIQUE
);
GO

CREATE TABLE tipo_producto (
    id        INT          NOT NULL PRIMARY KEY,
    nombre    NVARCHAR(50) NOT NULL,
    categoria NVARCHAR(20) NOT NULL
        CONSTRAINT ck_r_tp_cat CHECK (categoria IN ('BASE','TERMINADO','VENTA'))
);
GO

CREATE TABLE producto (
    id               INT           NOT NULL PRIMARY KEY,
    nombre           NVARCHAR(100) NOT NULL,
    precio           DECIMAL(10,2) NOT NULL,
    activo           BIT           NOT NULL DEFAULT 1,
    tipo_producto_id INT           NOT NULL,
    CONSTRAINT fk_r_prod_tipo FOREIGN KEY (tipo_producto_id) REFERENCES tipo_producto(id)
);
GO

CREATE TABLE rol (
    id          INT           NOT NULL PRIMARY KEY,
    nombre      NVARCHAR(50)  NOT NULL UNIQUE,
    descripcion NVARCHAR(200) NULL
);
GO

CREATE TABLE empleado (
    id          INT           NOT NULL PRIMARY KEY,
    nombre      NVARCHAR(100) NOT NULL,
    apellido    NVARCHAR(100) NOT NULL,
    nivel       INT           NOT NULL,
    jerarquia   NVARCHAR(100) NOT NULL,
    sucursal_id INT           NOT NULL,
    activo      BIT           NOT NULL DEFAULT 1
);
GO

CREATE TABLE empleado_rol (
    id           INT      NOT NULL PRIMARY KEY,
    empleado_id  INT      NOT NULL,
    rol_id       INT      NOT NULL,
    activo       BIT      NOT NULL DEFAULT 1,
    fecha_asign  DATETIME NOT NULL DEFAULT GETDATE(),
    asignado_por INT      NULL,
    CONSTRAINT fk_r_er_emp FOREIGN KEY (empleado_id) REFERENCES empleado(id),
    CONSTRAINT fk_r_er_rol FOREIGN KEY (rol_id)      REFERENCES rol(id)
);
GO


-- ============================================================
--  TABLAS LOCALES
-- ============================================================

CREATE TABLE usuario (
    id             INT IDENTITY(1,1) PRIMARY KEY,
    empleado_id    INT           NOT NULL UNIQUE,
    sucursal_id    INT           NOT NULL,
    username       NVARCHAR(50)  NOT NULL UNIQUE,
    contra         NVARCHAR(256) NOT NULL,
    activo         BIT           NOT NULL DEFAULT 1,
    fecha_creacion DATETIME      NOT NULL DEFAULT GETDATE(),
    CONSTRAINT fk_u_emp FOREIGN KEY (empleado_id) REFERENCES empleado(id)
);
GO

CREATE TABLE cliente (
    id          INT           NOT NULL PRIMARY KEY,
    nombre      NVARCHAR(100) NOT NULL,
    sucursal_id INT           NOT NULL
);
GO

CREATE SEQUENCE dbo.seq_cliente_id START WITH 4000000 INCREMENT BY 1;
GO

CREATE TABLE txn_inventario (
    id                    INT IDENTITY(1,1) PRIMARY KEY,
    tipo_txn_id           INT      NOT NULL,
    empleado_id           INT      NOT NULL,
    sucursal_id           INT      NOT NULL,
    fecha                 DATETIME NOT NULL DEFAULT GETDATE(),
    transferencia_ref_id  INT      NULL,
    transferencia_ref_suc INT      NULL,
    sincronizado          BIT      NOT NULL DEFAULT 0,
    CONSTRAINT fk_txn_tipo FOREIGN KEY (tipo_txn_id) REFERENCES tipo_txn(id),
    CONSTRAINT fk_txn_emp  FOREIGN KEY (empleado_id) REFERENCES empleado(id),
    CONSTRAINT fk_txn_ref  FOREIGN KEY (transferencia_ref_id) REFERENCES txn_inventario(id)
);
GO

CREATE TABLE datos_txn (
    id                INT IDENTITY(1,1) PRIMARY KEY,
    txn_inventario_id INT           NOT NULL,
    sucursal_id       INT           NOT NULL,
    producto_id       INT           NOT NULL,
    cantidad          INT           NOT NULL,
    precio            DECIMAL(10,2) NOT NULL,
    CONSTRAINT fk_dt_txn  FOREIGN KEY (txn_inventario_id) REFERENCES txn_inventario(id),
    CONSTRAINT fk_dt_prod FOREIGN KEY (producto_id)       REFERENCES producto(id)
);
GO

CREATE TABLE ventas (
    id                INT IDENTITY(1,1) PRIMARY KEY,
    txn_inventario_id INT      NOT NULL,
    cliente_id        INT      NOT NULL,
    sucursal_id       INT      NOT NULL,
    fecha             DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT fk_v_txn FOREIGN KEY (txn_inventario_id) REFERENCES txn_inventario(id),
    CONSTRAINT fk_v_cli FOREIGN KEY (cliente_id)        REFERENCES cliente(id)
);
GO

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
    sincronizado     BIT           NOT NULL DEFAULT 0,
    CONSTRAINT fk_aud_usu FOREIGN KEY (usuario_id) REFERENCES usuario(id)
);
GO


-- ============================================================
--  VISTA: vw_stock_local
--  100% LOCAL: solo tablas de este nodo, sin linked servers
--  Funciona aunque CENTRAL este caido
-- ============================================================
CREATE VIEW dbo.vw_stock_local
AS
    SELECT
        p.id                                    AS producto_id,
        p.nombre                                AS producto,
        tp.categoria,
        ISNULL(SUM(d.cantidad * t.valor), 0)    AS stock_actual
    FROM dbo.producto p
    JOIN dbo.tipo_producto tp ON tp.id = p.tipo_producto_id
    LEFT JOIN dbo.datos_txn d       ON d.producto_id = p.id
    LEFT JOIN dbo.txn_inventario tx ON tx.id = d.txn_inventario_id
    LEFT JOIN dbo.tipo_txn t        ON t.id  = tx.tipo_txn_id
    WHERE p.activo     = 1
      AND tp.categoria IN ('VENTA', 'TERMINADO')
    GROUP BY p.id, p.nombre, tp.categoria;
GO
