-- ============================================================
--  10_indices.sql
--  Indices para CentralDB y SucursalDB
--  Ejecutar:
--    - En localhost,1444 para CentralDB
--    - En localhost,1445 para SucursalNorteDB
--    - En localhost,1446 para SucursalSurDB
--
--  Criterios de seleccion:
--    1. Columnas usadas en WHERE frecuentes
--    2. Columnas usadas en JOIN
--    3. Columnas usadas en ORDER BY / GROUP BY
--    4. Columnas de las vistas vw_stock_global y vw_stock_local
--    5. FK sin indice (SQL Server no las indexa automaticamente)
-- ============================================================


-- ============================================================
--  SECCION A: CENTRALDB
--  Ejecutar conectado a localhost,1444
-- ============================================================

USE CentralDB;
GO

-- ------------------------------------------------------------
--  txn_inventario_global
--  La vista vw_stock_global hace:
--    WHERE sucursal_id = ?  (CROSS JOIN filtro)
--    JOIN datos_txn_global ON txn_inventario_id + sucursal_id
--  Indice mas importante del sistema
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_txng_sucursal_tipo
ON txn_inventario_global (sucursal_id, tipo_txn_id)
INCLUDE (empleado_id, fecha);
GO

-- Para buscar por fecha (reportes por mes/año)
CREATE NONCLUSTERED INDEX IX_txng_fecha
ON txn_inventario_global (fecha)
INCLUDE (sucursal_id, tipo_txn_id);
GO

-- ------------------------------------------------------------
--  datos_txn_global
--  JOIN clave en vw_stock_global:
--    ON d.txn_inventario_id = tx.id
--    AND d.sucursal_id = tx.sucursal_id
--    AND d.producto_id = p.id
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_dtg_txn_suc_prod
ON datos_txn_global (txn_inventario_id, sucursal_id, producto_id)
INCLUDE (cantidad, precio);
GO

-- Para calcular stock por producto en una sucursal especifica
CREATE NONCLUSTERED INDEX IX_dtg_prod_suc
ON datos_txn_global (producto_id, sucursal_id)
INCLUDE (cantidad, txn_inventario_id);
GO

-- ------------------------------------------------------------
--  ventas_global
--  JOIN en vw_reporte_ventas_global:
--    ON tx.id = v.txn_inventario_id AND tx.sucursal_id = v.sucursal_id
--  Filtros frecuentes: sucursal_id, fecha via txn
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_vg_suc_txn
ON ventas_global (sucursal_id, txn_inventario_id)
INCLUDE (cliente_id);
GO

CREATE NONCLUSTERED INDEX IX_vg_cliente
ON ventas_global (cliente_id);
GO

-- ------------------------------------------------------------
--  cliente_global
--  Busqueda por nombre y por sucursal
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_cg_sucursal
ON cliente_global (sucursal_id)
INCLUDE (nombre, activo);
GO

CREATE NONCLUSTERED INDEX IX_cg_nombre
ON cliente_global (nombre);
GO

-- ------------------------------------------------------------
--  usuario_global
--  sp_obtener_usuario busca por username
--  JOIN con empleado por empleado_id
-- ------------------------------------------------------------
-- username ya tiene UNIQUE constraint (indice implicito)
-- Agregar por empleado_id y sucursal_id
CREATE NONCLUSTERED INDEX IX_ug_empleado
ON usuario_global (empleado_id)
INCLUDE (sucursal_id, activo);
GO

CREATE NONCLUSTERED INDEX IX_ug_sucursal
ON usuario_global (sucursal_id)
INCLUDE (username, activo);
GO

-- ------------------------------------------------------------
--  empleado
--  Filtros frecuentes: sucursal_id, activo
--  JOIN con empleado_rol
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_emp_sucursal_activo
ON empleado (sucursal_id, activo)
INCLUDE (nombre, apellido, nivel, jerarquia);
GO

-- ------------------------------------------------------------
--  empleado_rol
--  sp_obtener_usuario:
--    WHERE empleado_id = ? AND activo = 1
--  sp_asignar_rol:
--    WHERE empleado_id = ? AND rol_id = ? AND activo = ?
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_er_empleado_activo
ON empleado_rol (empleado_id, activo)
INCLUDE (rol_id, fecha_asign);
GO

CREATE NONCLUSTERED INDEX IX_er_empleado_rol
ON empleado_rol (empleado_id, rol_id, activo);
GO

-- ------------------------------------------------------------
--  producto
--  Filtros frecuentes: activo, tipo_producto_id
--  JOIN en vistas y SP
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_prod_tipo_activo
ON producto (tipo_producto_id, activo)
INCLUDE (nombre, precio, costo_produccion);
GO

-- ------------------------------------------------------------
--  tipo_txn
--  sp_fabricacion, sp_txn_compra buscan por codigo
--  codigo ya tiene UNIQUE (indice implicito)
--  Agregar por valor para la vista
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_ttxn_valor
ON tipo_txn (valor)
INCLUDE (codigo, nombre);
GO

-- ------------------------------------------------------------
--  fabricacion
--  sp_reporte_produccion filtra por year(fecha) y month(fecha)
--  Indice en fecha para rangos de reporte
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_fab_fecha
ON fabricacion (fecha)
INCLUDE (producto_id, cantidad_fabricada, costo_lote, costo_total);
GO

CREATE NONCLUSTERED INDEX IX_fab_producto
ON fabricacion (producto_id)
INCLUDE (fecha, cantidad_fabricada, costo_lote);
GO

-- ------------------------------------------------------------
--  compras
--  FK sin indice: proveedor_id
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_comp_proveedor
ON compras (proveedor_id)
INCLUDE (txn_inventario_id, fecha);
GO

-- ------------------------------------------------------------
--  transferencia
--  Filtros frecuentes: estado, sucursal_destino
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_trans_estado
ON transferencia (estado)
INCLUDE (sucursal_origen, sucursal_destino, fecha_creacion);
GO

CREATE NONCLUSTERED INDEX IX_trans_destino_estado
ON transferencia (sucursal_destino, estado)
INCLUDE (sucursal_origen, empleado_id, fecha_creacion, txn_salida_id);
GO

-- ------------------------------------------------------------
--  detalle_transferencia
--  JOIN en confirmacion de transferencia
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_dt_transferencia
ON detalle_transferencia (transferencia_id)
INCLUDE (producto_id, cantidad);
GO

-- ------------------------------------------------------------
--  auditoria
--  Filtros: sucursal_id, fecha, tabla_afectada
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_aud_sucursal_fecha
ON auditoria (sucursal_id, fecha DESC)
INCLUDE (tabla_afectada, accion, registro_id);
GO

CREATE NONCLUSTERED INDEX IX_aud_tabla_fecha
ON auditoria (tabla_afectada, fecha DESC)
INCLUDE (accion, registro_id, valor_anterior, valor_nuevo);
GO

-- ------------------------------------------------------------
--  cola_replicacion
--  sp_replicar_desde_central filtra por tabla y procesado
-- ------------------------------------------------------------
CREATE NONCLUSTERED INDEX IX_cola_tabla_proc
ON cola_replicacion (tabla, procesado)
INCLUDE (registro_id, payload, fecha);
GO

PRINT 'Indices CentralDB creados correctamente.';
GO


-- ============================================================
--  SECCION B: SUCURSALDB
--  Ejecutar conectado a localhost,1445 (y repetir en 1446)
--  Cambiar USE SucursalNorteDB por el nombre de cada sucursal
-- ============================================================

USE SucursalNorteDB;   -- cambiar por SucursalSurDB en el otro nodo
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
INCLUDE (sucursal_id, activo);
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

-- ============================================================
--  INDICES ADICIONALES: stock_sucursal (CentralDB)
--  Tabla nueva que consolida snapshots de sucursales
-- ============================================================
USE CentralDB;
GO
CREATE NONCLUSTERED INDEX IX_ss_sucursal
ON stock_sucursal (sucursal_id)
INCLUDE (producto_id, stock_actual, ultima_sync);
GO
CREATE NONCLUSTERED INDEX IX_ss_producto
ON stock_sucursal (producto_id)
INCLUDE (sucursal_id, stock_actual);
GO
PRINT 'Indices stock_sucursal creados.';
GO
