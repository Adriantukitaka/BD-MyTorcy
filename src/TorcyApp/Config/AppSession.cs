// AppSession.cs

using TorcyApp.Helpers;

namespace TorcyApp.Config;

public static class AppSession
{
    public static string ConnectionString { get; set; } = "";
    public static string DatabaseName     { get; set; } = "";

    // MongoDB: una sola instancia para todos los nodos
    public static string MongoConnectionString { get; set; } = "mongodb://localhost:27017";
    public static string MongoDatabaseName     { get; set; } = "TorcyDB";

    public static int    UsuarioId      { get; set; }
    public static int    EmpleadoId     { get; set; }
    public static string Username       { get; set; } = "";
    public static string RolNombre      { get; set; } = "";
    public static int    SucursalId     { get; set; }
    public static string SucursalNombre { get; set; } = "";
    public static bool   EsCentral      { get; set; }
    public static string Jerarquia      { get; set; } = "";
    public static int    Nivel          { get; set; }

    // true = CENTRAL caido, operar con datos locales
    public static bool ModoOffline { get; set; } = false;

    public static List<NodoInfo> Nodos { get; set; } = new();

    public static void Clear()
    {
        ConnectionString = "";
        DatabaseName     = "";
        UsuarioId        = 0;
        EmpleadoId       = 0;
        Username         = "";
        RolNombre        = "";
        SucursalId       = 0;
        SucursalNombre   = "";
        EsCentral        = false;
        Jerarquia        = "";
        Nivel            = 0;
        ModoOffline      = false;
    }
}

public class NodoInfo
{
    public string Nombre    { get; set; } = "";
    public string Host      { get; set; } = "localhost";
    public int    Puerto    { get; set; } = 1433;
    public string Database  { get; set; } = "";
    public bool   EsCentral { get; set; }

    public string ConnectionString =>
        $"Server={Host},{Puerto};Database={Database};" +
        $"User Id=sa;Password=Admin1234!;" +
        $"Encrypt=False;TrustServerCertificate=True;Connect Timeout=10;";

    public override string ToString() => Nombre;

    public static List<NodoInfo> Default() => new()
    {
        new NodoInfo { Nombre="CENTRAL",        Host="localhost", Puerto=1433, Database="CentralDB",        EsCentral=true  },
        new NodoInfo { Nombre="SUCURSAL NORTE",  Host="localhost", Puerto=1434, Database="SucursalNorteDB", EsCentral=false },
        new NodoInfo { Nombre="SUCURSAL SUR",    Host="localhost", Puerto=1435, Database="SucursalSurDB",   EsCentral=false },
    };

    public async Task<bool> TestConexionAsync()
    {
        var testStr = $"Server={Host},{Puerto};Database={Database};" +
                      $"User Id=sa;Password=Admin1234!;" +
                      $"Encrypt=False;TrustServerCertificate=True;Connect Timeout=10;";
        return await DbHelper.TestAsync(testStr);
    }
}
