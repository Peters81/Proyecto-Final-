using Microsoft.AspNetCore.DataProtection;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using ClinicaWeb.Datos;
using ClinicaWeb.Negocio;
using ClinicaWeb.Entidades;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(Environment.GetEnvironmentVariable("CLINICA_LISTEN") ?? "http://localhost:5080");

var privado = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "ClinicaVitalHPA3",
    "preliminar-mysql");
Directory.CreateDirectory(privado);

var dp = builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(privado, "proteccion")))
    .SetApplicationName("ClinicaVitalHPA3Mysql");
if (OperatingSystem.IsWindows()) dp.ProtectKeysWithDpapi();

builder.Services.AddSingleton(sp => new FirmaDigitalServicio(
    sp.GetRequiredService<IDataProtectionProvider>(),
    Path.Combine(privado, "firmas")));
builder.Services.AddSingleton<IHashContrasena, HashServicio>();
builder.Services.AddSingleton<ExamenServicio>();
builder.Services.AddSingleton<ExpedienteServicio>();
builder.Services.AddSingleton<PersonalServicio>();

// Evita imprimir cada petición; conserva avisos y errores.
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.Hosting.Lifetime", LogLevel.Information);

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = "ClinicaHPA3Preliminar";
    o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.ExpireTimeSpan = TimeSpan.FromHours(4);
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
});
builder.Services.AddAuthorization();
builder.Services.AddRazorPages();
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddPolicy("acceso", c => RateLimitPartition.GetFixedWindowLimiter(
        c.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 60,
            Window = TimeSpan.FromMinutes(1)
        }));
});

var app = builder.Build();
var firma = app.Services.GetRequiredService<FirmaDigitalServicio>();
var hash = app.Services.GetRequiredService<IHashContrasena>();

app.Use(async (c, next) =>
{
    try
    {
        c.Response.Headers["X-Content-Type-Options"] = "nosniff";
        c.Response.Headers["Content-Security-Policy"] =
            "default-src 'self'; style-src 'self'; script-src 'self'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";

        if (c.Request.Path.StartsWithSegments("/api"))
        {
            c.Response.Headers.CacheControl = "no-store";
            // Las peticiones que cambian datos deben venir de nuestra página (sin CORS).
            if (c.Request.Method != "GET" && c.Request.Headers["X-HPA3"] != "1")
            {
                c.Response.StatusCode = 403;
                await c.Response.WriteAsJsonAsync(new { error = "Solicitud no autorizada." });
                return;
            }
        }
        await next();
    }
    catch (ArgumentException e)
    {
        if (c.Response.HasStarted) return;
        string referencia = Guid.NewGuid().ToString("N");
        try
        {
            File.AppendAllText(
                Path.Combine(privado, "errores.log"),
                $"{DateTime.UtcNow:O} {referencia} validacion {c.Request.Method}\n");
        }
        catch { }
        c.Response.StatusCode = 400;
        await c.Response.WriteAsJsonAsync(new { error = e.Message, referencia });
    }
    catch (Exception e)
    {
        if (c.Response.HasStarted) return;
        string referencia = Guid.NewGuid().ToString("N");
        app.Logger.LogError("Fallo {Referencia}: {Tipo}", referencia, e.GetType().Name);
        try
        {
            File.AppendAllText(
                Path.Combine(privado, "errores.log"),
                $"{DateTime.UtcNow:O} {referencia} {e.GetType().Name}\n");
        }
        catch { }
        c.Response.StatusCode = 500;
        await c.Response.WriteAsJsonAsync(new { error = "No se pudo completar la operación." });
    }
});

var api = app.MapGroup("");
api.AddEndpointFilter(async (context, next) =>
{
    try
    {
        return await next(context);
    }
    catch (ArgumentException e)
    {
        var referencia = Guid.NewGuid().ToString("N");
        try
        {
            File.AppendAllText(
                Path.Combine(privado, "errores.log"),
                $"{DateTime.UtcNow:O} {referencia} validacion {context.HttpContext.Request.Method}\n");
        }
        catch { }
        return Results.BadRequest(new { error = e.Message, referencia });
    }
    catch (System.Data.Common.DbException e)
    {
        var referencia = Guid.NewGuid().ToString("N");
        try
        {
            File.AppendAllText(
                Path.Combine(privado, "errores.log"),
                $"{DateTime.UtcNow:O} {referencia} {e.GetType().Name}\n");
        }
        catch { }
        return BD.EsDuplicado(e)
            ? Results.Conflict(new { error = "El registro ya existe o el horario está ocupado.", referencia })
            : Results.Json(new { error = "No se pudo completar la operación de base de datos.", referencia }, statusCode: 503);
    }
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();

app.Use(async (ctx, next) =>
{
    if (ctx.User.Identity?.IsAuthenticated == true)
    {
        using var c = Conexion.Abrir();
        var u = BD.Filas(
            c,
            "SELECT id FROM usuario WHERE id=@id AND activo=1 AND rol=@r",
            null,
            ("id", ctx.User.FindFirstValue(ClaimTypes.NameIdentifier)),
            ("r", ctx.User.FindFirstValue(ClaimTypes.Role)));

        if (u.Count == 0 ||
            ((ctx.User.FindFirstValue(ClaimTypes.Role) != "paciente"
                || firma.Estado(c, null, "usuario", Convert.ToInt64(u[0]["id"])) != "sin firma")
             && (BD.Filas(c, "SELECT id FROM sello WHERE tipo='inicio-personal'").Count > 0
                || firma.Estado(c, null, "usuario", Convert.ToInt64(u[0]["id"])) != "sin firma")
             && firma.Estado(c, null, "usuario", Convert.ToInt64(u[0]["id"])) != "íntegro"))
        {
            await ctx.SignOutAsync();
            ctx.User = new ClaimsPrincipal(new ClaimsIdentity());
        }
    }
    await next();
});

app.UseAuthorization();
app.UseRateLimiter();

long Usuario(HttpContext c) => long.Parse(c.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
string Rol(HttpContext c) => c.User.FindFirstValue(ClaimTypes.Role) ?? "";

api.MapGet("/api/catalogo", () =>
{
    using var c = Conexion.Abrir();
    return DisponibilidadServicio.Catalogo(c, firma);
});

api.MapGet("/api/turnos", (long medico, string fecha) =>
{
    Reglas.Exigir(DateOnly.TryParseExact(fecha, "yyyy-MM-dd", out _), "Seleccione una fecha válida.");
    using var c = Conexion.Abrir();
    if (!DisponibilidadServicio.Habilitado(c, null, firma, medico))
        return new List<Dictionary<string, object?>>();
    return BD.Filas(
        c,
        "SELECT t.id,t.inicio FROM turno t JOIN usuario u ON u.id=t.medico_id WHERE t.medico_id=@m AND t.inicio>=@d AND t.inicio<@h AND t.inicio>@ahora AND t.ocupada=0 AND u.activo=1 ORDER BY t.inicio",
        null,
        ("m", medico),
        ("d", fecha + " 00:00:00"),
        ("h", fecha + " 23:59:59"),
        ("ahora", Reglas.Ahora.ToString("yyyy-MM-dd HH:mm:ss")));
});

api.MapPost("/api/registro", (Registro r) =>
{
    var nombre = Reglas.Texto(r.Nombre, 120, "nombre");
    var cedula = Reglas.Cedula(r.Cedula);
    var correo = Reglas.Correo(r.Correo);
    var telefono = Reglas.Telefono(r.Telefono);
    var usuario = Reglas.Usuario(r.Usuario);
    Reglas.Clave(r.Clave);

    using var c = Conexion.Abrir();
    using var tx = c.BeginTransaction();

    if (BD.Filas(c, "SELECT id FROM usuario WHERE cedula=@ce", tx, ("ce", cedula)).Count > 0)
        return Results.Conflict(new { error = "Ya existe una cuenta con esta cédula. Inicie sesión." });

    if (BD.Filas(c, "SELECT id FROM usuario WHERE acceso=@a OR correo=@co", tx, ("a", usuario), ("co", correo)).Count > 0)
        return Results.Conflict(new { error = "El usuario o correo ya está registrado. Inicie sesión o elija otro." });

    Reglas.Exigir(
        AccesoRapidoServicio.Autorizar(r.Permiso, cedula, correo),
        "Verifique primero su correo mediante el código temporal.");
    AccesoRapidoServicio.ComprobarCorreo(c, tx, cedula, correo);

    var previo = BD.Filas(c, "SELECT nombre,telefono FROM paciente WHERE cedula=@ce", tx, ("ce", cedula)).FirstOrDefault();
    if (previo is not null)
    {
        nombre = previo["nombre"]!.ToString()!;
        telefono = previo["telefono"]!.ToString()!;
    }

    try
    {
        BD.Ejecutar(
            c,
            "INSERT INTO usuario(nombre,cedula,correo,telefono,acceso,hash,rol,especialidad,activo) VALUES(@n,@ce,@co,@t,@a,@h,'paciente','',1)",
            tx,
            ("n", nombre), ("ce", cedula), ("co", correo), ("t", telefono), ("a", usuario), ("h", hash.Crear(r.Clave)));
        long cuenta = BD.Id(c, tx);

        PacientesRepositorio.Asegurar(c, tx, cedula, nombre, correo, telefono);
        BD.Ejecutar(
            c,
            "UPDATE paciente SET nombre=@n,correo=@co,telefono=@t,usuario_id=@u WHERE cedula=@ce AND usuario_id IS NULL",
            tx,
            ("n", nombre), ("co", correo), ("t", telefono), ("u", cuenta), ("ce", cedula));
        BD.Ejecutar(
            c,
            "UPDATE cita SET paciente_id=@u WHERE cedula=@ce AND paciente_id IS NULL",
            tx,
            ("u", cuenta), ("ce", cedula));

        tx.Commit();
        return Results.Ok(new { mensaje = "Cuenta creada y citas vinculadas. Ya puede iniciar sesión." });
    }
    catch (System.Data.Common.DbException error) when (BD.EsDuplicado(error))
    {
        tx.Rollback();
        return Results.Conflict(new { error = "La cédula, el usuario o el correo ya tiene una cuenta. Inicie sesión o revise sus datos." });
    }
}).RequireRateLimiting("acceso");

api.MapPost("/api/login", async (Acceso a, HttpContext ctx) =>
{
    var acceso = Reglas.Usuario(a.Usuario);
    Reglas.Exigir(a.Clave?.Length is > 0 and <= 128, "Ingrese su contraseña.");

    using var c = Conexion.Abrir();
    var u = BD.Filas(
        c,
        "SELECT id,nombre,rol,hash FROM usuario WHERE acceso=@a AND activo=1",
        null,
        ("a", acceso)).FirstOrDefault();

    if (u is null || !hash.Verificar(a.Clave!, u["hash"]!.ToString()!))
        return Results.Json(new { error = "Usuario o contraseña incorrectos." }, statusCode: 401);

    if ((u["rol"]?.ToString() != "paciente"
            || firma.Estado(c, null, "usuario", Convert.ToInt64(u["id"])) != "sin firma")
        && (BD.Filas(c, "SELECT id FROM sello WHERE tipo='inicio-personal'").Count > 0
            || firma.Estado(c, null, "usuario", Convert.ToInt64(u["id"])) != "sin firma")
        && firma.Estado(c, null, "usuario", Convert.ToInt64(u["id"])) != "íntegro")
        return Results.Json(new { error = "Cuenta sin integridad válida. Contacte administración." }, statusCode: 403);

    var identidad = new ClaimsIdentity(
        new[]
        {
            new Claim(ClaimTypes.NameIdentifier, u["id"]!.ToString()!),
            new Claim(ClaimTypes.Name, u["nombre"]!.ToString()!),
            new Claim(ClaimTypes.Role, u["rol"]!.ToString()!)
        },
        CookieAuthenticationDefaults.AuthenticationScheme);

    await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identidad));
    return Results.Ok(new { nombre = u["nombre"], rol = u["rol"] });
}).RequireRateLimiting("acceso");

api.MapPost("/api/logout", async (HttpContext c) =>
{
    await c.SignOutAsync();
    return Results.Ok();
});

api.MapGet("/api/sesion", (HttpContext c) => new
{
    autenticado = c.User.Identity?.IsAuthenticated ?? false,
    nombre = c.User.Identity?.Name,
    rol = Rol(c),
    id = c.User.FindFirstValue(ClaimTypes.NameIdentifier)
});

api.MapPost("/api/citas", (Reserva r, HttpContext ctx) =>
{
    var nombre = Reglas.Texto(r.Nombre, 120, "nombre");
    var cedula = Reglas.Cedula(r.Cedula);
    var correo = Reglas.Correo(r.Correo);
    var telefono = Reglas.Telefono(r.Telefono);
    var motivo = Reglas.Texto(r.Motivo, 500, "motivo");

    Reglas.Exigir(
        (Rol(ctx) is "paciente" or "recepcion" or "administrador")
            || AccesoRapidoServicio.Autorizar(r.Permiso, cedula, correo),
        "Verifique su correo antes de reservar.");
    Reglas.Exigir(Rol(ctx) != "medico", "El médico no puede reservar desde su panel.");

    using var c = Conexion.Abrir();
    using var tx = c.BeginTransaction();

    if (ctx.User.Identity?.IsAuthenticated != true)
        AccesoRapidoServicio.ComprobarCorreo(c, tx, cedula, correo);

    var turno = BD.Filas(c, "SELECT t.inicio,t.medico_id FROM turno t WHERE t.id=@id", tx, ("id", r.TurnoId)).FirstOrDefault();
    Reglas.Exigir(turno is not null, "El turno no existe.");

    if (!DisponibilidadServicio.Habilitado(c, tx, firma, Convert.ToInt64(turno!["medico_id"]), true))
        return Results.Conflict(new { error = "El médico ya no está disponible. Seleccione otro." });

    string inicio = Convert.ToDateTime(turno!["inicio"]).ToString("yyyy-MM-dd HH:mm:ss");
    Reglas.Exigir(DateTime.Parse(inicio) > Reglas.Ahora, "No puede reservar una cita pasada.");

    // Comprueba la cita del paciente antes de intentar insertar un duplicado.
    if (BD.Filas(c, "SELECT id FROM cita WHERE cedula=@ce AND inicio=@i AND bloque=1", tx, ("ce", cedula), ("i", inicio)).Count > 0)
        return Results.Conflict(new { error = "El paciente ya tiene una cita en esa fecha y hora. Seleccione otro horario." });

    if (BD.Ejecutar(c, "UPDATE turno SET ocupada=1 WHERE id=@id AND ocupada=0", tx, ("id", r.TurnoId)) != 1)
        return Results.BadRequest(new { error = "Ese horario acaba de ocuparse. Seleccione otro." });

    long? paciente = Rol(ctx) == "paciente" ? Usuario(ctx) : null;
    if ((Rol(ctx) is "recepcion" or "administrador") || !paciente.HasValue)
    {
        var registrado = BD.Filas(c, "SELECT usuario_id FROM paciente WHERE cedula=@ce", tx, ("ce", cedula)).FirstOrDefault();
        if (registrado?["usuario_id"] is not null)
            paciente = Convert.ToInt64(registrado["usuario_id"]);
    }

    if (paciente.HasValue)
    {
        var perfil = BD.Filas(c, "SELECT cedula FROM usuario WHERE id=@id", tx, ("id", paciente)).Single();
        Reglas.Exigir(perfil["cedula"]?.ToString() == cedula, "Use la cédula de su cuenta para reservar desde su sesión.");
    }

    PacientesRepositorio.Asegurar(c, tx, cedula, nombre, correo, telefono);

    {
        var perfil = BD.Filas(c, "SELECT nombre,correo,telefono FROM paciente WHERE cedula=@ce", tx, ("ce", cedula)).Single();
        nombre = perfil["nombre"]!.ToString()!;
        correo = perfil["correo"]!.ToString()!;
        telefono = perfil["telefono"]!.ToString()!;
    }

    Reglas.Exigir(r.Modalidad is "presencial" or "online", "Seleccione modalidad válida.");
    var codigo = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    try
    {
        BD.Ejecutar(
            c,
            "INSERT INTO cita(turno_id,paciente_id,nombre,cedula,correo,telefono,motivo,inicio,estado,bloque,codigo,observacion,nota,origen) VALUES(@t,@p,@n,@ce,@co,@tel,@m,@i,'pendiente',1,@cod,'','',@o)",
            tx,
            ("t", r.TurnoId), ("p", paciente), ("n", nombre), ("ce", cedula), ("co", correo),
            ("tel", telefono), ("m", motivo), ("i", inicio), ("cod", codigo),
            ("o", Rol(ctx) is "recepcion" or "administrador" ? "recepcion" : "web"));
    }
    catch (System.Data.Common.DbException error) when (BD.EsDuplicado(error))
    {
        // Si dos solicitudes coinciden, deshace la reserva y responde sin cerrar el formulario.
        tx.Rollback();
        return Results.Conflict(new { error = "El paciente ya tiene una cita en esa fecha y hora o el turno acaba de ocuparse. Seleccione otro horario." });
    }

    long nueva = BD.Id(c, tx);
    BD.Ejecutar(c, "INSERT INTO modalidad_cita(cita_id,modalidad) VALUES(@i,@m)", tx, ("i", nueva), ("m", r.Modalidad));

    long firmante = ctx.User.Identity?.IsAuthenticated == true ? Usuario(ctx) : 0;
    firma.Sellar(c, tx, "modalidad", nueva, firmante);
    firma.Sellar(c, tx, "cita", nueva, firmante);

    tx.Commit();
    return Results.Ok(new
    {
        codigo,
        mensaje = "Solicitud recibida. Consulte todas sus citas mediante su cédula y código temporal. Puede guardar el QR opcional."
    });
}).RequireRateLimiting("acceso");

api.MapPost("/api/acceso/solicitar", (SolicitudCodigo q) => Results.Ok(new
{
    reto = AccesoRapidoServicio.Solicitar(q.Cedula, q.Correo),
    mensaje = "Si el correo corresponde al registro, recibirá un código. En modo local de prueba, revise la consola."
})).RequireRateLimiting("acceso");

api.MapPost("/api/acceso/verificar", (ValidacionCodigo q) =>
{
    var permiso = AccesoRapidoServicio.Verificar(q.Reto, q.Codigo);
    if (permiso is null)
    {
        var referencia = Guid.NewGuid().ToString("N");
        try
        {
            File.AppendAllText(
                Path.Combine(privado, "errores.log"),
                $"{DateTime.UtcNow:O} {referencia} OTP rechazado\n");
        }
        catch { }
        return Results.BadRequest(new { error = "Código vencido o incorrecto. Solicite otro si es necesario.", referencia });
    }
    return Results.Ok(new { permiso });
}).RequireRateLimiting("acceso");

api.MapPost("/api/consulta", (ConsultaRapida q) =>
{
    string ce = Reglas.Cedula(q.Cedula);
    Reglas.Exigir(AccesoRapidoServicio.Autorizar(q.Permiso, ce), "Verifique su identidad.");

    using var c = Conexion.Abrir();
    var perfil = BD.Filas(c, "SELECT correo FROM paciente WHERE cedula=@ce", null, ("ce", ce)).FirstOrDefault();
    Reglas.Exigir(
        perfil is not null && AccesoRapidoServicio.Autorizar(q.Permiso, ce, perfil["correo"]?.ToString()),
        "Verifique su identidad.");

    var filas = BD.Filas(
        c,
        "SELECT ci.id,ci.inicio,ci.estado,ci.codigo,u.nombre AS medico,u.especialidad FROM cita ci JOIN turno t ON t.id=ci.turno_id JOIN usuario u ON u.id=t.medico_id WHERE ci.cedula=@ce ORDER BY ci.inicio DESC",
        null,
        ("ce", ce));
    foreach (var f in filas)
        f["integridad"] = firma.Estado(c, null, "cita", Convert.ToInt64(f["id"]));
    return Results.Ok(filas);
}).RequireRateLimiting("acceso");

// QR real: contiene una URL opaca. El comprobante público no revela datos personales.
api.MapGet("/qr/{codigo}", (string codigo, HttpContext ctx) =>
{
    Reglas.Exigir(codigo.Length == 32 && codigo.All(Uri.IsHexDigit), "QR inválido.");
    using var c = Conexion.Abrir();
    Reglas.Exigir(BD.Filas(c, "SELECT id FROM cita WHERE codigo=@c", null, ("c", codigo)).Count == 1, "QR no encontrado.");
    string baseUrl = Environment.GetEnvironmentVariable("CLINICA_PUBLIC_URL") ?? "http://localhost:5080";
    return Results.File(QrServicio.Generar(baseUrl.TrimEnd('/') + "/comprobante/" + codigo), "image/png");
}).RequireRateLimiting("acceso");

app.MapRazorPages().RequireRateLimiting("acceso");

// ---------- Expedientes ----------
api.MapGet("/api/expedientes", (HttpContext ctx, ExpedienteServicio servicio) =>
    servicio.Pacientes(Usuario(ctx)))
    .RequireAuthorization(p => p.RequireRole("medico"));

api.MapGet("/api/expedientes/historial", (string cedula, HttpContext ctx, ExpedienteServicio servicio) =>
    servicio.Historial(Usuario(ctx), cedula))
    .RequireAuthorization(p => p.RequireRole("medico"));

api.MapPost("/api/expedientes", (ExpedienteDatos d, HttpContext ctx, ExpedienteServicio servicio) =>
    servicio.Crear(Usuario(ctx), d))
    .RequireAuthorization(p => p.RequireRole("medico"));

api.MapGet("/api/expedientes/{id:long}/pdf", (long id, HttpContext ctx, ExpedienteServicio servicio) =>
    Results.File(servicio.Descargar(Usuario(ctx), id), "application/pdf", $"expediente-{id}.pdf"))
    .RequireAuthorization(p => p.RequireRole("medico"));

// ---------- Exámenes ----------
api.MapGet("/api/examenes/{id:long}/pdf", (long id, HttpContext ctx, ExamenServicio servicio) =>
    Results.File(servicio.Descargar(Usuario(ctx), Rol(ctx), id), "application/pdf", $"examen-{id}.pdf"))
    .RequireAuthorization(p => p.RequireRole("medico", "paciente"));

api.MapGet("/api/examenes", (HttpContext ctx, ExamenServicio servicio) =>
    servicio.Listar(Usuario(ctx), Rol(ctx)))
    .RequireAuthorization(p => p.RequireRole("medico", "paciente"));

api.MapPost("/api/examenes", (SolicitudExamen e, HttpContext ctx, ExamenServicio servicio) =>
    servicio.Crear(Usuario(ctx), e))
    .RequireAuthorization(p => p.RequireRole("medico"));

api.MapPost("/api/examenes/{id:long}/publicar", (long id, PublicacionExamen e, HttpContext ctx, ExamenServicio servicio) =>
    servicio.Publicar(Usuario(ctx), id, e))
    .RequireAuthorization(p => p.RequireRole("medico"));

// ---------- Panel de citas ----------
const string lista =
    "SELECT ci.id,ci.turno_id,ci.paciente_id,COALESCE(pa.nombre,ci.nombre) AS nombre,ci.cedula,ci.correo,ci.telefono,ci.motivo,ci.inicio,ci.estado,ci.bloque,ci.codigo,ci.observacion,ci.nota,ci.origen,u.nombre AS medico,u.especialidad,p.importe,p.metodo,CASE WHEN p.id IS NULL THEN 0 ELSE 1 END AS pagado " +
    "FROM cita ci JOIN turno t ON t.id=ci.turno_id JOIN usuario u ON u.id=t.medico_id LEFT JOIN paciente pa ON pa.cedula=ci.cedula LEFT JOIN pago p ON p.cita_id=ci.id ";

api.MapGet("/api/panel/citas", (HttpContext ctx) =>
{
    using var c = Conexion.Abrir();
    var rol = Rol(ctx);

    var filtro = rol == "paciente" ? "WHERE pa.usuario_id=@id "
        : rol == "medico" ? "WHERE t.medico_id=@id AND ci.estado IN ('confirmada','atendida') "
        : "";

    var filas = BD.Filas(c, lista + filtro + "ORDER BY ci.inicio DESC", null, ("id", Usuario(ctx)));

    foreach (var f in filas)
    {
        var turnoMedico = BD.Filas(c, "SELECT medico_id FROM turno WHERE id=@i", null, ("i", f["turno_id"])).Single();
        f["medico_disponible"] = DisponibilidadServicio.Habilitado(c, null, firma, Convert.ToInt64(turnoMedico["medico_id"]));
        f["modalidad"] = BD.Filas(c, "SELECT modalidad FROM modalidad_cita WHERE cita_id=@i", null, ("i", f["id"]))
            .FirstOrDefault()?["modalidad"] ?? "presencial";
        f["integridad"] = firma.Estado(c, null, "cita", Convert.ToInt64(f["id"]));

        if ((rol is "recepcion" or "administrador") || (string)f["integridad"]! != "íntegro")
            f["nota"] = "";

        if ((string)f["integridad"]! != "íntegro")
        {
            foreach (var k in new[] { "motivo", "correo", "telefono", "codigo", "observacion" })
                f[k] = "";
        }

        if (Convert.ToInt32(f["pagado"]) == 1)
        {
            var pago = BD.Filas(c, "SELECT id FROM pago WHERE cita_id=@id", null, ("id", f["id"])).Single();
            f["integridad_pago"] = firma.Estado(c, null, "pago", Convert.ToInt64(pago["id"]));
        }
    }
    return filas;
}).RequireAuthorization(p => p.RequireRole("administrador", "recepcion", "medico", "paciente"));

api.MapGet("/api/perfil", (HttpContext ctx) =>
{
    using var c = Conexion.Abrir();
    return BD.Filas(c, "SELECT nombre,cedula,correo,telefono FROM paciente WHERE usuario_id=@id", null, ("id", Usuario(ctx))).Single();
}).RequireAuthorization();

api.MapPost("/api/panel/citas/{id:long}/estado", (long id, Cambio cambio, HttpContext ctx) =>
{
    using var c = Conexion.Abrir();
    using var tx = c.BeginTransaction();

    var cita = BD.Filas(c, "SELECT * FROM cita WHERE id=@id" + " FOR UPDATE", tx, ("id", id)).FirstOrDefault();
    Reglas.Exigir(cita is not null, "Cita no encontrada.");
    firma.ExigirIntegro(c, tx, "cita", id);

    string anterior = cita!["estado"]!.ToString()!, estado = cambio.Estado;
    bool paciente = Rol(ctx) == "paciente";

    if (paciente)
    {
        Reglas.Exigir(
            BD.Filas(c, "SELECT cedula FROM paciente WHERE usuario_id=@u AND cedula=@ce", tx, ("u", Usuario(ctx)), ("ce", cita["cedula"])).Count == 1,
            "No puede modificar esa cita.");
        Reglas.Exigir(
            estado == "cancelada" && DateTime.Parse(cita["inicio"]!.ToString()!) > Reglas.Ahora,
            "Solo puede cancelar sus citas futuras.");
    }
    else
    {
        Reglas.Exigir(Rol(ctx) is "recepcion" or "administrador", "Su rol no puede cambiar el estado.");
    }

    Reglas.Exigir(
        (anterior == "pendiente" && estado is "confirmada" or "cancelada")
            || (anterior == "confirmada" && estado == "cancelada"),
        "Ese cambio de estado no está permitido.");
    Reglas.Exigir(
        BD.Filas(c, "SELECT id FROM pago WHERE cita_id=@id", tx, ("id", id)).Count == 0,
        "La cita tiene un pago registrado; no se puede cancelar en este avance.");

    string obs = (cambio.Observacion ?? "").Trim();
    Reglas.Exigir(obs.Length <= 500, "La observación admite hasta 500 caracteres.");

    Reglas.Exigir(
        BD.Ejecutar(
            c,
            "UPDATE cita SET estado=@e,observacion=@o,bloque=@b WHERE id=@id AND estado=@a",
            tx,
            ("e", estado), ("o", obs), ("b", estado == "cancelada" ? null : 1), ("id", id), ("a", anterior)) == 1,
        "La cita cambió; actualice la lista.");

    if (estado == "confirmada")
    {
        var medico = BD.Filas(c, "SELECT medico_id FROM turno WHERE id=@id", tx, ("id", cita["turno_id"])).Single();
        if (!DisponibilidadServicio.Habilitado(c, tx, firma, Convert.ToInt64(medico["medico_id"])))
            return Results.Conflict(new { error = "El médico no está disponible. Revise la cita antes de confirmarla." });
    }

    if (estado == "cancelada")
        BD.Ejecutar(c, "UPDATE turno SET ocupada=0 WHERE id=@t", tx, ("t", cita["turno_id"]));

    firma.Sellar(c, tx, "cita", id, Usuario(ctx));
    tx.Commit();
    return Results.Ok(new { mensaje = "Estado actualizado y firmado." });
}).RequireAuthorization();

api.MapPost("/api/medico/citas/{id:long}/atender", (long id, Nota n, HttpContext ctx) =>
{
    var texto = Reglas.Texto(n.Texto, 4000, "nota de atención");

    using var c = Conexion.Abrir();
    using var tx = c.BeginTransaction();

    BD.Filas(c, "SELECT id FROM cita WHERE id=@id" + " FOR UPDATE", tx, ("id", id));
    firma.ExigirIntegro(c, tx, "cita", id);
    Reglas.Exigir(DisponibilidadServicio.Habilitado(c, tx, firma, Usuario(ctx)), "Médico no disponible.");

    var datos = BD.Filas(
        c,
        "SELECT ci.estado,ci.inicio FROM cita ci JOIN turno t ON t.id=ci.turno_id WHERE ci.id=@id AND t.medico_id=@m",
        tx,
        ("id", id), ("m", Usuario(ctx))).FirstOrDefault();

    Reglas.Exigir(datos is not null && datos["estado"]!.ToString() == "confirmada", "Solo puede atender sus citas confirmadas.");
    Reglas.Exigir(Convert.ToDateTime(datos!["inicio"]) <= Reglas.Ahora, "La atención se registra cuando llegue la hora de la cita.");
    Reglas.Exigir(
        BD.Ejecutar(c, "UPDATE cita SET estado='atendida',nota=@n WHERE id=@id AND estado='confirmada'", tx, ("n", texto), ("id", id)) == 1,
        "La cita cambió. Actualice.");

    firma.Sellar(c, tx, "cita", id, Usuario(ctx));
    tx.Commit();
    return Results.Ok(new { mensaje = "Atención firmada. La nota no se sobrescribe." });
}).RequireAuthorization(p => p.RequireRole("medico"));

api.MapPost("/api/recepcion/citas/{id:long}/pago", (long id, Pago p, HttpContext ctx) =>
{
    Reglas.Exigir(
        p.Importe > 0 && p.Importe <= 10000 && decimal.Round(p.Importe, 2) == p.Importe,
        "Importe entre 0.01 y 10000 con máximo dos decimales.");
    Reglas.Exigir(new[] { "efectivo", "tarjeta", "transferencia" }.Contains(p.Metodo), "Método inválido.");

    using var c = Conexion.Abrir();
    using var tx = c.BeginTransaction();

    BD.Filas(c, "SELECT id FROM cita WHERE id=@id" + " FOR UPDATE", tx, ("id", id));
    firma.ExigirIntegro(c, tx, "cita", id);

    // Bloquea la cita durante el cobro, para que no se cancele simultáneamente.
    Reglas.Exigir(
        BD.Filas(c, "SELECT id FROM cita WHERE id=@id AND estado='atendida'", tx, ("id", id)).Count == 1,
        "Solo se cobran citas atendidas.");
    Reglas.Exigir(
        BD.Filas(c, "SELECT id FROM pago WHERE cita_id=@id", tx, ("id", id)).Count == 0,
        "La cita ya tiene un pago o una incidencia pendiente de revisión.");

    BD.Ejecutar(
        c,
        "INSERT INTO pago(cita_id,importe,metodo,fecha) VALUES(@id,@i,@m,@f)",
        tx,
        ("id", id), ("i", p.Importe), ("m", p.Metodo), ("f", Reglas.Ahora.ToString("yyyy-MM-dd HH:mm:ss")));
    firma.Sellar(c, tx, "pago", BD.Id(c, tx), Usuario(ctx));

    tx.Commit();
    return Results.Ok(new { mensaje = "Pago registrado y firmado." });
}).RequireAuthorization(p => p.RequireRole("recepcion", "administrador"));

// ---------- Administración de personal ----------
api.MapGet("/api/admin/personal/inicializacion", () =>
{
    using var c = Conexion.Abrir();
    return new { pendiente = BD.Filas(c, "SELECT id FROM sello WHERE tipo='inicio-personal'").Count == 0 };
}).RequireAuthorization(p => p.RequireRole("administrador"));

api.MapGet("/api/admin/personal", () =>
{
    using var c = Conexion.Abrir();
    var filas = BD.Filas(c, "SELECT id,nombre,acceso,rol,especialidad,activo,cedula,correo,telefono FROM usuario WHERE rol<>'paciente' ORDER BY nombre");
    foreach (var u in filas)
        u["integridad"] = firma.Estado(c, null, "usuario", Convert.ToInt64(u["id"]));
    return filas;
}).RequireAuthorization(p => p.RequireRole("administrador"));

api.MapPost("/api/admin/personal", (DatosPersonal p, HttpContext ctx, PersonalServicio servicio) =>
    servicio.Guardar(Usuario(ctx), null, p))
    .RequireAuthorization(p => p.RequireRole("administrador"));

api.MapPost("/api/admin/personal/{id:long}", (long id, DatosPersonal p, HttpContext ctx, PersonalServicio servicio) =>
    servicio.Guardar(Usuario(ctx), id, p))
    .RequireAuthorization(p => p.RequireRole("administrador"));

api.MapPost("/api/admin/personal/{id:long}/estado", (long id, EstadoPersonal p, HttpContext ctx, PersonalServicio servicio) =>
    servicio.Estado(Usuario(ctx), id, p.Activo))
    .RequireAuthorization(p => p.RequireRole("administrador"));

api.MapPost("/api/admin/personal/inicializar", (HttpContext ctx, PersonalServicio servicio) =>
    servicio.Inicializar(Usuario(ctx)))
    .RequireAuthorization(p => p.RequireRole("administrador"));

api.MapPost("/api/admin/horarios", (Horario h) =>
{
    Reglas.Exigir(
        DateOnly.TryParseExact(h.Fecha, "yyyy-MM-dd", out var dia)
            && dia >= DateOnly.FromDateTime(Reglas.Ahora)
            && dia <= DateOnly.FromDateTime(Reglas.Ahora.AddDays(90)),
        "Seleccione una fecha entre hoy y los próximos 90 días.");

    TimeOnly desde = default, hasta = default;
    Reglas.Exigir(
        TimeOnly.TryParseExact(h.Desde, "HH:mm", out desde)
            && TimeOnly.TryParseExact(h.Hasta, "HH:mm", out hasta)
            && desde < hasta
            && desde.Minute % 30 == 0
            && hasta.Minute % 30 == 0,
        "Use horas en intervalos de 30 minutos y fin posterior al inicio.");

    using var c = Conexion.Abrir();
    using var tx = c.BeginTransaction();

    if (!DisponibilidadServicio.Habilitado(c, tx, firma, h.MedicoId, true))
        return Results.BadRequest(new { error = "Seleccione un médico activo con integridad válida." });

    int creados = 0;
    for (var t = dia.ToDateTime(desde); t < dia.ToDateTime(hasta); t = t.AddMinutes(30))
    {
        if (t <= Reglas.Ahora) continue;
        string inicio = t.ToString("yyyy-MM-dd HH:mm:ss");
        if (BD.Filas(c, "SELECT id FROM turno WHERE medico_id=@m AND inicio=@i", tx, ("m", h.MedicoId), ("i", inicio)).Count == 0)
        {
            BD.Ejecutar(c, "INSERT INTO turno(medico_id,inicio,ocupada) VALUES(@m,@i,0)", tx, ("m", h.MedicoId), ("i", inicio));
            creados++;
        }
    }

    tx.Commit();
    return Results.Ok(new { mensaje = $"Se agregaron {creados} turnos de 30 minutos. Los existentes se conservaron." });
}).RequireAuthorization(p => p.RequireRole("administrador"));

// ---------- Reportes ----------
api.MapGet("/api/admin/resumen", () => ReporteServicio.Resumen(firma, privado))
    .RequireAuthorization(p => p.RequireRole("administrador"));

api.MapGet("/api/admin/reporte", IResult (int? mes, int? anio) =>
{
    if ((mes.HasValue && (mes.Value < 1 || mes.Value > 12))
        || (anio.HasValue && (anio.Value < 2000 || anio.Value > 2100)))
        return Results.BadRequest(new { error = "Mes o año inválido." });

    var resultado = ReporteServicio.Exportar(firma, mes, anio);
    return resultado.Archivo is null
        ? Results.Conflict(new { error = "Reporte bloqueado: existen registros sin integridad válida.", incidencias = resultado.Incidencias })
        : Results.File(resultado.Archivo, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "clinica-reporte.xlsx");
}).RequireAuthorization(p => p.RequireRole("administrador"));

// ---------- Especialidades ----------
api.MapGet("/api/especialidades", () => GestionServicio.Especialidades())
    .RequireAuthorization(p => p.RequireRole("administrador"));

api.MapPost("/api/especialidades", (EspecialidadDatos d) =>
    GestionServicio.GuardarEspecialidad(null, d.Nombre, d.Activo))
    .RequireAuthorization(p => p.RequireRole("administrador"));

api.MapPost("/api/especialidades/{id:long}", (long id, EspecialidadDatos d) =>
    GestionServicio.GuardarEspecialidad(id, d.Nombre, d.Activo))
    .RequireAuthorization(p => p.RequireRole("administrador"));

// ---------- Necesidades ----------
api.MapGet("/api/necesidades", (HttpContext ctx) =>
    GestionServicio.Necesidades(Usuario(ctx), Rol(ctx), firma))
    .RequireAuthorization(p => p.RequireRole("administrador", "recepcion", "medico"));

api.MapPost("/api/necesidades", (NecesidadDatos d, HttpContext ctx) =>
    GestionServicio.CrearNecesidad(Usuario(ctx), d.Descripcion, d.Cantidad, firma))
    .RequireAuthorization(p => p.RequireRole("administrador", "recepcion", "medico"));

api.MapPost("/api/necesidades/{id:long}/estado", (long id, NecesidadEstado d, HttpContext ctx) =>
    GestionServicio.EstadoNecesidad(Usuario(ctx), id, d.Estado, d.Motivo, firma))
    .RequireAuthorization(p => p.RequireRole("administrador"));

// ---------- Pacientes y catálogos ----------
api.MapGet("/api/pacientes", () => GestionServicio.Pacientes())
    .RequireAuthorization(p => p.RequireRole("administrador", "recepcion"));

api.MapGet("/api/tipos-examen", () =>
{
    using var c = Conexion.Abrir();
    return BD.Filas(c, "SELECT nombre FROM tipo_examen ORDER BY nombre");
}).RequireAuthorization(p => p.RequireRole("medico"));

// ---------- Integridad ----------
api.MapGet("/api/integridad", (HttpContext ctx) =>
    RevisionServicio.Listar(Usuario(ctx), Rol(ctx), firma))
    .RequireAuthorization(p => p.RequireRole("administrador", "medico"));

api.MapGet("/api/integridad/{tipo}/{id:long}", (string tipo, long id, HttpContext ctx) =>
    RevisionServicio.Detalle(Usuario(ctx), Rol(ctx), tipo, id, firma))
    .RequireAuthorization(p => p.RequireRole("administrador", "medico"));

api.MapPost("/api/integridad/resolver", (RevisionIntegridad d, HttpContext ctx) =>
    RevisionServicio.Resolver(Usuario(ctx), Rol(ctx), d, firma, hash))
    .RequireAuthorization(p => p.RequireRole("administrador", "medico"));

api.MapPost("/api/citas/{id:long}/reasignar", (long id, Reasignacion d, HttpContext ctx) =>
    RevisionServicio.Reasignar(Usuario(ctx), id, d, firma))
    .RequireAuthorization(p => p.RequireRole("administrador"));

app.Run();