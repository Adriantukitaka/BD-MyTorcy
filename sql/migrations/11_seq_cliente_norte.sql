USE SucursalNorteDB;
GO
IF NOT EXISTS (SELECT 1 FROM sys.sequences WHERE name = 'seq_cliente_id')
    CREATE SEQUENCE dbo.seq_cliente_id START WITH 4000000 INCREMENT BY 1;
GO
