using System.Data.Common;
using MySqlConnector;
namespace ClinicaWeb.Datos;
public static class BD
{
    public static DbCommand Cmd(DbConnection c, string sql, DbTransaction? tx=null, params (string,object?)[] args)
    {
        var cmd=c.CreateCommand();cmd.CommandText=sql;cmd.Transaction=tx;
        foreach(var (k,v) in args){var p=cmd.CreateParameter();p.ParameterName="@"+k;p.Value=v??DBNull.Value;cmd.Parameters.Add(p);}return cmd;
    }
    public static List<Dictionary<string,object?>> Filas(DbConnection c,string sql,DbTransaction? tx=null,params (string,object?)[] args)
    {
        using var cmd=Cmd(c,sql,tx,args);using var r=cmd.ExecuteReader();var rows=new List<Dictionary<string,object?>>();
        while(r.Read()){var d=new Dictionary<string,object?>();for(int i=0;i<r.FieldCount;i++)d[r.GetName(i)]=r.IsDBNull(i)?null:r.GetValue(i);rows.Add(d);}return rows;
    }
    public static int Ejecutar(DbConnection c,string sql,DbTransaction? tx=null,params (string,object?)[] args)
    {using var cmd=Cmd(c,sql,tx,args);return cmd.ExecuteNonQuery();}
    public static bool EsDuplicado(DbException error) =>
        error is MySqlException { Number: 1062 };

    public static long Id(DbConnection c,DbTransaction? tx=null)
    {using var cmd=Cmd(c,"SELECT LAST_INSERT_ID()",tx);return Convert.ToInt64(cmd.ExecuteScalar());}
}
