--  SECCION B: SUCURSALDB
--  Ejecutar conectado a localhost,1445 (y repetir en 1446)
--  Cambiar USE SucursalNorteDB por el nombre de cada sucursal
-- ============================================================

USE SucursalNorteDB;   -- cambiar por SucursalSurDB en el otro nodo
GO

SET QUOTED_IDENTIFIER ON;
GO

-- ------------------------------------------------------------
--  txn_inventario
--  vw_stock_local JOIN aqui
--  Filtros: sucursal_id, tipo_txn_id
--  sincronizado=0 para el job de sincronizacion
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_txn_suc_tipo
ON txn_inventario (sucursal_id, tipo_txn_id)
INCLUDE (empleado_id, fecha, sincronizado);
GO

CREATE NONCLUSTERED INDEX IX_txn_sync
ON txn_inventario (sincronizado)
INCLUDE (sucursal_id, tipo_txn_id, empleado_id, fecha)
WHERE sincronizado = 0;   -- indice filtrado: solo pendientes
GO

CREATE NONCLUSTERED INDEX IX_txn_fecha
ON txn_inventario (fecha)
INCLUDE (sucursal_id, tipo_txn_id);
GO

-- ------------------------------------------------------------
--  datos_txn
--  JOIN clave en vw_stock_local:
--    ON d.producto_id = p.id
--    JOIN txn_inventario tx ON tx.id = d.txn_inventario_id
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_dt_txn_prod
ON datos_txn (txn_inventario_id, producto_id)
INCLUDE (cantidad, precio);
GO

CREATE NONCLUSTERED INDEX IX_dt_prod
ON datos_txn (producto_id)
INCLUDE (txn_inventario_id, cantidad);
GO

-- ------------------------------------------------------------
--  ventas
--  Filtros: cliente_id, txn_inventario_id
--  sincronizado via txn_inventario
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_ven_txn
ON ventas (txn_inventario_id)
INCLUDE (cliente_id, sucursal_id);
GO

CREATE NONCLUSTERED INDEX IX_ven_cliente
ON ventas (cliente_id)
INCLUDE (txn_inventario_id, fecha);
GO

-- ------------------------------------------------------------
--  cliente
--  Busqueda por nombre
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_cli_nombre
ON cliente (nombre)
INCLUDE (sucursal_id);
GO

-- ------------------------------------------------------------
--  usuario
--  sp_obtener_usuario busca por username y activo
--  username ya tiene UNIQUE (indice implicito)
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_usu_empleado
ON usuario (empleado_id)
INCLUDE (activo, sucursal_id);
GO

-- ------------------------------------------------------------
--  empleado
--  JOIN en sp_obtener_usuario y reportes
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_emp_suc_activo
ON empleado (sucursal_id, activo)
INCLUDE (nombre, apellido, nivel, jerarquia);
GO

-- ------------------------------------------------------------
--  empleado_rol
--  sp_obtener_usuario: WHERE empleado_id = ? AND activo = 1
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_er_emp_activo
ON empleado_rol (empleado_id, activo)
INCLUDE (rol_id);
GO

-- ------------------------------------------------------------
--  producto (replicada)
--  JOIN frecuente con tipo_producto
--  Filtros: activo, tipo_producto_id
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_prod_tipo_act
ON producto (tipo_producto_id, activo)
INCLUDE (nombre, precio);
GO

-- ------------------------------------------------------------
--  auditoria
--  sincronizado=0 para el job de sincronizacion
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_aud_sync
ON auditoria (sincronizado)
INCLUDE (sucursal_id, tabla_afectada, fecha)
WHERE sincronizado = 0;   -- indice filtrado: solo pendientes
GO

CREATE NONCLUSTERED INDEX IX_aud_fecha
ON auditoria (fecha DESC)
INCLUDE (tabla_afectada, accion, registro_id);
GO

PRINT 'Indices SucursalDB creados correctamente.';
GO
