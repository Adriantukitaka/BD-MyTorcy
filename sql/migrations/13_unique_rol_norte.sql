USE SucursalNorteDB;
GO
UPDATE empleado_rol SET rol_id = rol_id - 6 WHERE rol_id IN (7,8,9,10,11,12);
DELETE FROM rol WHERE id IN (7,8,9,10,11,12);
GO
IF NOT EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = 'uq_rol_nombre')
    ALTER TABLE rol ADD CONSTRAINT uq_rol_nombre UNIQUE (nombre);
GO
