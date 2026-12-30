# MyTorcy

Sistema de gestión multi-sucursal para una tienda (inventario, ventas, compras, fabricación y transferencias). Aplicación de escritorio en **.NET 8 WinForms** sobre una arquitectura de datos distribuida: **SQL Server** (un nodo CENTRAL y un nodo por sucursal, con operación offline-first) y **MongoDB** (un único nodo para fotos y comprobantes).

## Arquitectura

| Capa | Tecnología | Rol |
|---|---|---|
| CENTRAL | SQL Server `CentralDB` (puerto 1433) | Catálogos, compras, fabricación, reportes globales, ledger global |
| Sucursal Norte | SQL Server `SucursalNorteDB` (1434) | Ventas, stock y clientes locales; funciona sin CENTRAL |
| Sucursal Sur | SQL Server `SucursalSurDB` (1435) | Ídem Norte |
| Multimedia | MongoDB `TorcyDB` (27017) | Fotos de productos/clientes/empleados y facturas (PNG) |

- Cada sucursal opera de forma independiente y sincroniza con CENTRAL mediante *linked server* (`sp_sincronizar_a_central`, `sp_replicar_full`, `sp_replicar_incremental`).
- Los ids de cliente se generan con una `SEQUENCE` por sucursal (Norte desde 4.000.000, Sur desde 3.000.000) para evitar colisiones sin depender de CENTRAL.
- MongoDB es deliberadamente un único nodo compartido: guarda contenido no crítico; si no está disponible, ventas y stock no se ven afectados.
- El menú se construye según el rol (`admin`, `gerente_sucursal`, `vendedor`, `cajero`, `comprador`, `fabricacion`).

## Estructura

```
src/TorcyApp/        Aplicación WinForms (Config, Forms, Helpers, Models, Repositories)
sql/                 Scripts de base de datos (esquema, SPs/triggers, índices, linked server)
sql/migrations/      Correcciones para bases ya desplegadas
docker-compose.yml   Contenedores: 3 × SQL Server + MongoDB
setup.sh             Inicialización de los nodos
docs/                Documentación del proyecto
```

## Puesta en marcha

Requisitos: Docker, .NET 8 SDK (Windows).

```bash
docker compose up -d
chmod +x setup.sh && ./setup.sh
```

Orden manual de scripts (si no usas `setup.sh`):

1. CENTRAL: `04_centraldb.sql` → `06_sp_triggers_central.sql` → `09_sp_transferencias.sql` → `10_indices_central.sql`
2. Norte: `05_sucursaldb.sql` → `07_sp_triggers_sucursal.sql` → `10_indices_sucursal.sql`
3. Sur: `05_sucursaldb_sur.sql` → `07_sp_triggers_sucursal_sur.sql` → `10_indices_sucursal_sur.sql`
4. Norte y Sur: `08_linked_server_sucursal.sql`

Aplicación:

```bash
cd src/TorcyApp
dotnet run
```

## Notas

- Las credenciales (`sa` / `Admin1234!`) son **solo para desarrollo local**. Para cualquier otro entorno, muévelas a variables de entorno o a un gestor de secretos.
- Los scripts de `sql/migrations/` solo son necesarios para bases creadas antes de estos cambios.
