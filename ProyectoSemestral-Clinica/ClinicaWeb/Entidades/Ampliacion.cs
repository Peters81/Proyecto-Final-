namespace ClinicaWeb.Entidades;
public record SolicitudCodigo(string Cedula,string? Correo);
public record ValidacionCodigo(string Reto,string Codigo);
public record ConsultaRapida(string Cedula,string Permiso);
public record SolicitudExamen(long CitaId,string Tipo);
public record PublicacionExamen(string Resultado,string? PdfBase64=null);
public record ExpedienteDatos(long CitaId,string Titulo,string Nota,string? PdfBase64=null);
