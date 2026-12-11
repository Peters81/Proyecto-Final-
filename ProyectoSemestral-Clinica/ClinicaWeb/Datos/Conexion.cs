using System.Data.Common;
using MySqlConnector;
namespace ClinicaWeb.Datos;
public static class Conexion
{
    private const string Servidor = "localhost";
    private const uint Puerto = 3306;
    private const string Base = "clinica_vital_preliminar";
    private const string Usuario = "clinica_app";
    private const string Clave = "ClinicaApp2026!";
    public static DbConnection Abrir()
    {
        DbConnection c = new MySqlConnection(new MySqlConnectionStringBuilder { Server=Servidor,Port=Puerto,Database=Base,UserID=Environment.GetEnvironmentVariable("CLINICA_DB_USER")??Usuario,Password=Environment.GetEnvironmentVariable("CLINICA_DB_PASSWORD")??Clave }.ConnectionString);
        c.Open(); return c;
    }
}
