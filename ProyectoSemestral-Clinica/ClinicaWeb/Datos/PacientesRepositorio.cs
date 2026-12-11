using System.Data.Common;
namespace ClinicaWeb.Datos;
public static class PacientesRepositorio
{
    public static void Preparar(DbConnection c)
    {
        using var tx=c.BeginTransaction();
        BD.Ejecutar(c,"CREATE TABLE IF NOT EXISTS paciente (cedula VARCHAR(30) PRIMARY KEY,nombre VARCHAR(120) NOT NULL,correo VARCHAR(150) NOT NULL,telefono VARCHAR(20) NOT NULL,usuario_id INT NULL UNIQUE,FOREIGN KEY(usuario_id) REFERENCES usuario(id))",tx);
        var insertar="INSERT IGNORE";
        BD.Ejecutar(c,insertar+" INTO paciente(cedula,nombre,correo,telefono,usuario_id) SELECT cedula,nombre,COALESCE(correo,''),COALESCE(telefono,''),id FROM usuario WHERE rol='paciente' AND cedula IS NOT NULL",tx);
        BD.Ejecutar(c,insertar+" INTO paciente(cedula,nombre,correo,telefono) SELECT cedula,nombre,correo,telefono FROM cita ORDER BY id",tx);
        tx.Commit();
    }
    public static void Asegurar(DbConnection c,DbTransaction tx,string cedula,string nombre,string correo,string telefono)
    {
        if(BD.Filas(c,"SELECT cedula FROM paciente WHERE cedula=@ce",tx,("ce",cedula)).Count==0)
            BD.Ejecutar(c,"INSERT INTO paciente(cedula,nombre,correo,telefono) VALUES(@ce,@n,@co,@t)",tx,("ce",cedula),("n",nombre),("co",correo),("t",telefono));
    }
}
