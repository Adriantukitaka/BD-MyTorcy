#!/bin/bash
# ============================================================
#  setup.sh
#  Inicializa todos los nodos en orden:
#    1. Levanta los contenedores
#    2. Crea las bases de datos
#    3. Ejecuta los scripts SQL en cada nodo
#    4. Configura los Linked Servers entre nodos
#
#  Uso:
#    chmod +x setup.sh
#    ./setup.sh
# ============================================================

SA_PASS="Admin1234!"

# Funcion helper para ejecutar SQL en un contenedor
run_sql() {
  local container=$1
  local query=$2
  docker exec "$container" /opt/mssql-tools18/bin/sqlcmd \
    -S localhost -U sa -P "$SA_PASS" -No \
    -Q "$query"
}

run_sql_file() {
  local container=$1
  local file=$2
  echo "  → Ejecutando $file en $container..."
  docker exec "$container" /opt/mssql-tools18/bin/sqlcmd \
    -S localhost -U sa -P "$SA_PASS" -No \
    -i "/sql/$file"
}

echo "=============================="
echo " Levantando contenedores..."
echo "=============================="
docker compose up -d

echo ""
echo "Esperando que los contenedores esten listos..."
sleep 40

# ============================================================
#  CENTRAL: crear base y ejecutar scripts
# ============================================================
echo ""
echo "=============================="
echo " Inicializando CENTRAL..."
echo "=============================="

run_sql torcy_central "CREATE DATABASE CentralDB;"
sleep 3

run_sql_file torcy_central "04_centraldb.sql"
run_sql_file torcy_central "06_sp_triggers_central.sql"

# Insertar sucursales en CENTRAL (ids 2 y 3 para las sucursales)
run_sql torcy_central "
USE CentralDB;
EXEC sp_agregar_sucursal @nombre='SUCURSAL NORTE';
EXEC sp_agregar_sucursal @nombre='SUCURSAL SUR';
"

echo " CENTRAL lista."

# ============================================================
#  SUCURSAL 1: crear base y ejecutar scripts
# ============================================================
echo ""
echo "=============================="
echo " Inicializando SUCURSAL NORTE..."
echo "=============================="

run_sql torcy_sucursal1 "CREATE DATABASE SucursalNorteDB;"
sleep 3

# Cambiar nombre de base en el script antes de ejecutar
run_sql_file torcy_sucursal1 "05_sucursaldb.sql"
run_sql_file torcy_sucursal1 "07_sp_triggers_sucursal.sql"

# Configurar nodo_config correctamente
run_sql torcy_sucursal1 "
USE SucursalNorteDB;
UPDATE nodo_config SET valor='2'              WHERE clave='sucursal_id';
UPDATE nodo_config SET valor='SUCURSAL NORTE' WHERE clave='sucursal_nombre';
UPDATE nodo_config SET valor='central'        WHERE clave='central_server';
"

echo " SUCURSAL NORTE lista."

# ============================================================
#  SUCURSAL 2: crear base y ejecutar scripts
# ============================================================
echo ""
echo "=============================="
echo " Inicializando SUCURSAL SUR..."
echo "=============================="

run_sql torcy_sucursal2 "CREATE DATABASE SucursalSurDB;"
sleep 3

run_sql_file torcy_sucursal2 "05_sucursaldb_sur.sql"
run_sql_file torcy_sucursal2 "07_sp_triggers_sucursal_sur.sql"

run_sql torcy_sucursal2 "
USE SucursalSurDB;
UPDATE nodo_config SET valor='3'           WHERE clave='sucursal_id';
UPDATE nodo_config SET valor='SUCURSAL SUR' WHERE clave='sucursal_nombre';
UPDATE nodo_config SET valor='central'     WHERE clave='central_server';
"

echo " SUCURSAL SUR lista."

# ============================================================
#  LINKED SERVERS
#  Cada nodo debe conocer a los demas por nombre de hostname
#  Los hostnames son los definidos en docker-compose: central, sucursal1, sucursal2
# ============================================================
echo ""
echo "=============================="
echo " Configurando Linked Servers..."
echo "=============================="

# --- CENTRAL conoce a sucursal1 y sucursal2 ---
run_sql torcy_central "
EXEC sp_addlinkedserver
  @server     = N'sucursal1',
  @srvproduct = N'',
  @provider   = N'MSOLEDBSQL',
  @datasrc    = N'sucursal1,1433';

EXEC sp_addlinkedsrvlogin
  @rmtsrvname  = N'sucursal1',
  @useself     = N'false',
  @rmtuser     = N'sa',
  @rmtpassword = N'$SA_PASS';
"

run_sql torcy_central "
EXEC sp_addlinkedserver
  @server     = N'sucursal2',
  @srvproduct = N'',
  @provider   = N'MSOLEDBSQL',
  @datasrc    = N'sucursal2,1433';

EXEC sp_addlinkedsrvlogin
  @rmtsrvname  = N'sucursal2',
  @useself     = N'false',
  @rmtuser     = N'sa',
  @rmtpassword = N'$SA_PASS';
"

# --- SUCURSAL NORTE conoce a CENTRAL ---
run_sql torcy_sucursal1 "
EXEC sp_addlinkedserver
  @server     = N'CentralDB',
  @srvproduct = N'',
  @provider   = N'MSOLEDBSQL',
  @datasrc    = N'central,1433';

EXEC sp_addlinkedsrvlogin
  @rmtsrvname  = N'CentralDB',
  @useself     = N'false',
  @rmtuser     = N'sa',
  @rmtpassword = N'$SA_PASS';
"

# --- SUCURSAL SUR conoce a CENTRAL ---
run_sql torcy_sucursal2 "
EXEC sp_addlinkedserver
  @server     = N'CentralDB',
  @srvproduct = N'',
  @provider   = N'MSOLEDBSQL',
  @datasrc    = N'central,1433';

EXEC sp_addlinkedsrvlogin
  @rmtsrvname  = N'CentralDB',
  @useself     = N'false',
  @rmtuser     = N'sa',
  @rmtpassword = N'$SA_PASS';
"

echo " Linked Servers configurados."

# ============================================================
#  REPLICACION INICIAL
#  Cada sucursal descarga las tablas maestras desde CENTRAL
# ============================================================
echo ""
echo "=============================="
echo " Replicacion inicial..."
echo "=============================="

run_sql torcy_sucursal1 "USE SucursalNorteDB; EXEC sp_replicar_full;"
run_sql torcy_sucursal2 "USE SucursalSurDB;   EXEC sp_replicar_full;"

echo ""
echo "=============================="
echo " Setup completo."
echo ""
echo " Conexiones disponibles:"
echo "   CENTRAL      → localhost:1433  (CentralDB)"
echo "   SUC. NORTE   → localhost:1434  (SucursalNorteDB)"
echo "   SUC. SUR     → localhost:1435  (SucursalSurDB)"
echo "   Usuario: sa  Contraseña: Admin1234!"
echo "=============================="
