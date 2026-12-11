using ClinicaWeb.Datos;
using ClinicaWeb.Entidades;
namespace ClinicaWeb.Negocio;
public sealed class PersonalServicio(FirmaDigitalServicio firma,IHashContrasena hash)
{
 public object Guardar(long actor,long? id,DatosPersonal p){
  var nombre=Reglas.Texto(p.Nombre,120,"nombre");var acceso=Reglas.Usuario(p.Usuario);
  Reglas.Exigir(new[]{"medico","recepcion","administrador"}.Contains(p.Rol),"Rol inválido.");
  var esp=p.Rol=="medico"?Reglas.Texto(p.Especialidad,100,"especialidad"):"";
  var ce=Reglas.Cedula(p.Cedula);var co=Reglas.Correo(p.Correo);var tel=Reglas.Telefono(p.Telefono);
  if(id is null||!string.IsNullOrEmpty(p.Clave))Reglas.Clave(p.Clave??"");
  using var c=Conexion.Abrir();using var tx=c.BeginTransaction();
  if(p.Rol=="medico")Reglas.Exigir(BD.Filas(c,"SELECT id FROM especialidad WHERE nombre=@n AND activo=1",tx,("n",esp)).Count==1,"Seleccione una especialidad activa.");
  Reglas.Exigir(BD.Filas(c,"SELECT id FROM usuario WHERE (acceso=@a OR cedula=@ce OR correo=@co) AND id<>@id",tx,("a",acceso),("ce",ce),("co",co),("id",id??0)).Count==0,"Usuario, cédula o correo duplicado.");
  if(id is null){BD.Ejecutar(c,"INSERT INTO usuario(nombre,acceso,hash,rol,especialidad,activo,cedula,correo,telefono) VALUES(@n,@a,@h,@r,@e,1,@ce,@co,@tel)",tx,("n",nombre),("a",acceso),("h",hash.Crear(p.Clave!)),("r",p.Rol),("e",esp),("ce",ce),("co",co),("tel",tel));id=BD.Id(c,tx);}
  else {var u=BD.Filas(c,"SELECT rol,hash,especialidad FROM usuario WHERE id=@id AND rol<>'paciente' FOR UPDATE",tx,("id",id)).FirstOrDefault();Reglas.Exigir(u is not null,"Usuario no encontrado.");firma.ExigirIntegro(c,tx,"usuario",id.Value);Reglas.Exigir(u!["rol"]!.ToString()==p.Rol,"No cambie el rol de una cuenta existente; cree otra cuenta si necesita un rol distinto.");if(p.Rol=="medico"&&u["especialidad"]?.ToString()!=esp)Reglas.Exigir(BD.Filas(c,"SELECT ci.id FROM cita ci JOIN turno t ON t.id=ci.turno_id WHERE t.medico_id=@id",tx,("id",id)).Count==0,"No cambie la especialidad de un médico con historial de citas; se debe conservar la clasificación histórica.");BD.Ejecutar(c,"UPDATE usuario SET nombre=@n,acceso=@a,hash=@h,especialidad=@e,cedula=@ce,correo=@co,telefono=@tel WHERE id=@id",tx,("n",nombre),("a",acceso),("h",string.IsNullOrEmpty(p.Clave)?u["hash"]:hash.Crear(p.Clave)),("e",esp),("ce",ce),("co",co),("tel",tel),("id",id));}
  firma.Sellar(c,tx,"usuario",id.Value,actor);tx.Commit();return new{mensaje="Usuario guardado y firmado."};
 }
 public object Estado(long actor,long id,bool activo){using var c=Conexion.Abrir();using var tx=c.BeginTransaction();var u=BD.Filas(c,"SELECT rol FROM usuario WHERE id=@id AND rol<>'paciente' FOR UPDATE",tx,("id",id)).FirstOrDefault();Reglas.Exigir(u is not null,"Usuario no encontrado.");firma.ExigirIntegro(c,tx,"usuario",id);Reglas.Exigir(activo||actor!=id,"No puede desactivar su propia cuenta.");if(!activo&&u!["rol"]!.ToString()=="administrador")Reglas.Exigir(BD.Filas(c,"SELECT id FROM usuario WHERE rol='administrador' AND activo=1 AND id<>@id FOR UPDATE",tx,("id",id)).Count>0,"Debe quedar un administrador activo.");if(!activo&&u!["rol"]!.ToString()=="medico")Reglas.Exigir(BD.Filas(c,"SELECT ci.id FROM cita ci JOIN turno t ON t.id=ci.turno_id WHERE t.medico_id=@id AND ci.inicio>@h AND ci.estado IN ('pendiente','confirmada')",tx,("id",id),("h",Reglas.Ahora)).Count==0,"Resuelva primero las citas futuras del médico.");BD.Ejecutar(c,"UPDATE usuario SET activo=@a WHERE id=@id",tx,("a",activo?1:0),("id",id));firma.Sellar(c,tx,"usuario",id,actor);tx.Commit();return new{mensaje="Estado actualizado y firmado."};}
 // Adopción explícita de los usuarios anteriores a la firma de personal. Solo una vez.
 public object Inicializar(long actor){using var c=Conexion.Abrir();using var tx=c.BeginTransaction();BD.Filas(c,"SELECT id FROM usuario WHERE id=@id FOR UPDATE",tx,("id",actor));Reglas.Exigir(BD.Filas(c,"SELECT id FROM sello WHERE tipo='inicio-personal'",tx).Count==0,"La inicialización ya se realizó.");foreach(var u in BD.Filas(c,"SELECT id FROM usuario WHERE rol<>'paciente' FOR UPDATE",tx)){long id=Convert.ToInt64(u["id"]);if(firma.Estado(c,tx,"usuario",id)=="sin firma")firma.Sellar(c,tx,"usuario",id,actor);}firma.Sellar(c,tx,"inicio-personal",actor,actor);tx.Commit();return new{mensaje="Personal previo inicializado. Verifique la integridad."};}
}
