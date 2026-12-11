namespace ClinicaWeb.Entidades;
public record Acceso(string Usuario,string Clave);
public record Registro(string Nombre,string Cedula,string Correo,string Telefono,string Usuario,string Clave,string? CodigoReserva=null,string? Permiso=null);
public record Reserva(long TurnoId,string Nombre,string Cedula,string Correo,string Telefono,string Motivo,string? Permiso=null,string Modalidad="presencial");
public record Cambio(string Estado,string Observacion);
public record AltaPersonal(string Nombre,string Usuario,string Clave,string Rol,string Especialidad);
public record Horario(long MedicoId,string Fecha,string Desde,string Hasta);
public record Nota(string Texto);
public record Pago(decimal Importe,string Metodo);
public record Consulta(string Codigo);
public record DatosPersonal(string Nombre,string Usuario,string? Clave,string Rol,string Especialidad,string Cedula,string Correo,string Telefono);
public record EstadoPersonal(bool Activo);

public record EspecialidadDatos(string Nombre,bool Activo);
public record NecesidadDatos(string Descripcion,int Cantidad);
public record NecesidadEstado(string Estado,string? Motivo=null);
public record Reasignacion(long TurnoId,string Motivo);
public record RevisionIntegridad(string Tipo,long Id,string Decision,string Justificacion,string Clave,string Huella);
