-- ============================================================
--  08_linked_server_sucursal.sql
--  Configura un Linked Server llamado CENTRAL_SERVER que apunta
--  al contenedor torcy_central (hostname "central" en la red
--  docker, puerto 1433).
--
--  Ejecutar UNA VEZ en cada SQL Server de SUCURSAL:
--    - torcy_sucursal1 (NORTE)
--    - torcy_sucursal2 (SUR)
--
--  Despues de esto, las referencias en 07_sp_triggers_sucursal*.sql
--  usan CENTRAL_SERVER.CentralDB.dbo.tabla (4 partes) en vez de
--  CentralDB.dbo.tabla (3 partes, que solo funciona dentro del
--  mismo servidor).
-- ============================================================

-- Si ya existe (de un intento anterior), eliminar primero
IF EXISTS (SELECT 1 FROM sys.servers WHERE name = 'CENTRAL_SERVER')
BEGIN
    EXEC sp_dropserver 'CENTRAL_SERVER', 'droplogins';
END
GO

EXEC sp_addlinkedserver
    @server      = 'CENTRAL_SERVER',
    @srvproduct  = '',
    @provider    = 'SQLNCLI',
    @datasrc     = 'central',          -- hostname del contenedor CENTRAL en la red docker
    @provstr     = 'Network Library=DBMSSOCN';
GO

-- Login mapeado: usar sa/Admin1234! para todas las conexiones
EXEC sp_addlinkedsrvlogin
    @rmtsrvname  = 'CENTRAL_SERVER',
    @useself     = 'false',
    @locallogin  = NULL,
    @rmtuser     = 'sa',
    @rmtpassword = 'Admin1234!';
GO

-- Opciones recomendadas para evitar problemas de transacciones distribuidas
EXEC sp_serveroption 'CENTRAL_SERVER', 'rpc', 'true';
EXEC sp_serveroption 'CENTRAL_SERVER', 'rpc out', 'true';
EXEC sp_serveroption 'CENTRAL_SERVER', 'remote proc transaction promotion', 'false';
GO

-- Prueba: si esto devuelve filas, el linked server quedo OK
SELECT TOP 1 * FROM CENTRAL_SERVER.CentralDB.dbo.sucursal;
GO

PRINT 'Linked server CENTRAL_SERVER configurado correctamente.';
GO
