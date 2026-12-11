# 🏥 Clínica Vital — Sistema de gestión de una clínica especializada

Proyecto semestral de **Herramienta de Programación Aplicada III (HPA3)**. Clínica Vital es una aplicación web desarrollada en C# con ASP.NET Core y MySQL que permite gestionar los procesos administrativos y médicos de una clínica desde una misma plataforma, con acceso por roles, firmas digitales y control de integridad de los registros.

![Página principal de Clínica Vital](docs/capturas/principal.png)

## 🩷 Información del proyecto

| Información | Descripción |
| --- | --- |
| Universidad | Universidad Tecnológica de Panamá |
| Facultad | Ingeniería en Sistemas Computacionales |
| Carrera | Ingeniería de Software |
| Asignatura | Herramienta de Programación Aplicada III (1199) |
| Grupo | 1IL133 |
| Docente | Ana Gloria Cordero de Hernández, M.Sc. |
| Integrantes | Cristell Peters, Alisson Lacayo y Greisy Coronado |
| Período | II semestre de 2026 |

## 🩷 Objetivos

**Objetivo general:** Desarrollar un sistema de gestión clínica que permita organizar las citas, pacientes, expedientes, personal y recursos de la clínica, aplicando controles de acceso e integridad de la información.

**Objetivos específicos:**

- Organizar la disponibilidad médica y el seguimiento de las citas.
- Facilitar el registro de pacientes, anotaciones clínicas, expedientes y resultados de exámenes.
- Administrar los pagos, especialidades, personal y solicitudes de insumos.
- Proteger los registros mediante hash de contraseñas, firmas digitales, permisos y validaciones en C#.
- Generar reportes administrativos y financieros en Excel.
- Aplicar una arquitectura de cuatro capas, principios DRY y SOLID, y prácticas de seguridad OWASP.

## 🩷 Contenido del proyecto

El sistema cuenta con cuatro roles autenticados y un acceso para visitantes. Cada usuario dispone de funcionalidades de acuerdo con su responsabilidad dentro de la clínica.

| Usuario | Funcionalidades principales |
| --- | --- |
| Administración | Personal, especialidades, horarios, pacientes, citas, reasignaciones, pagos, insumos, reportes y supervisión de integridad. |
| Recepción | Gestión de citas y pacientes, confirmación, cancelación, pagos y solicitudes propias de insumos. |
| Médico | Agenda propia, atención, anotaciones, expedientes, exámenes, solicitudes propias y revisión de incidencias clínicas autorizadas. |
| Paciente | Reserva y consulta de citas propias, perfil y resultados de exámenes. |
| Visitante | Reserva y consulta de citas mediante verificación temporal de identidad, sin necesidad de crear una cuenta. |

## 🩷 Diseño de la aplicación

La interfaz utiliza HTML, CSS y JavaScript para presentar la información. El procesamiento de solicitudes, las reglas de negocio, la autenticación, los permisos y la criptografía se realizan en C#.

### Inicio de sesión

El acceso al sistema se realiza mediante credenciales. Se comprueba el estado de la cuenta y la integridad del personal firmado antes de permitir el ingreso.

![Formulario de inicio de sesión](docs/capturas/login.png)

### Panel de administración

Permite gestionar el funcionamiento de la clínica, revisar los estados de las citas, administrar el personal y consultar las incidencias de seguridad.

![Panel de administración](docs/capturas/administracion.png)

### Panel de recepción

Permite buscar pacientes, organizar citas y registrar pagos autorizados.

![Panel de recepción](docs/capturas/recepcion.png)

### Panel médico

El médico consulta su agenda, registra la atención, gestiona expedientes clínicos, publica resultados de exámenes y solicita insumos.

![Agenda del médico](docs/capturas/medico.png)

### Portal del paciente

El paciente consulta sus citas y resultados de exámenes sin acceder a información de otros pacientes.

![Portal del paciente](docs/capturas/paciente.png)

## 🩷 Arquitectura del sistema

El proyecto se encuentra organizado en cuatro capas para separar las responsabilidades de la aplicación.

| Capa | Responsabilidad |
| --- | --- |
| Presentación (`ClinicaWeb`) | Interfaz web, rutas HTTP y comunicación con los servicios. |
| Negocio (`Clinica.Negocio`) | Reglas, disponibilidad, pagos, atención, expedientes, firmas, integridad y reportes. |
| Datos (`Clinica.Datos`) | Conexión a MySQL, repositorios y operaciones de persistencia. |
| Entidades (`Clinica.Entidades`) | Modelos y estructuras de información utilizados por las capas. |

![Diagrama de componentes y arquitectura](docs/capturas/arquitectura.png)

```text
ClinicaWebHPA3.sln
ClinicaWeb/
├── Program.cs
├── Datos/
│   ├── Conexion.cs
│   ├── BaseDatos.cs
│   └── PacientesRepositorio.cs
├── Entidades/
├── Negocio/
│   ├── FirmaDigitalServicio.cs
│   ├── DisponibilidadServicio.cs
│   ├── PersonalServicio.cs
│   ├── GestionServicio.cs
│   ├── ExamenServicio.cs
│   ├── ExpedienteServicio.cs
│   ├── RevisionGlobal.cs
│   └── ReporteServicio.cs
├── Pages/
├── sql/
└── wwwroot/
    ├── index.html
    ├── estilos.css
    └── app.js
README.md
PRUEBAS_ENTREGA.md
```

## 🩷 Base de datos MySQL

La base de datos `clinica_vital_preliminar` almacena la información del personal, pacientes, citas, turnos, pagos, exámenes, expedientes, especialidades, solicitudes y registros criptográficos. Las relaciones permiten vincular los datos clínicos y administrativos con sus responsables.

![Modelo entidad-relación actualizado](docs/capturas/modelo_er.png)

![Base de datos en MySQL Workbench](docs/capturas/base_datos.png)

### Conexión entre C# y MySQL

Se utiliza `MySqlConnector` y la clase `Conexion.cs`, ubicada en `ClinicaWeb/Datos/`. La aplicación emplea una cuenta limitada (`clinica_app`), no la cuenta `root` para sus operaciones normales.

La contraseña y el usuario pueden configurarse mediante las variables de entorno `CLINICA_DB_USER` y `CLINICA_DB_PASSWORD`. Las consultas parametrizadas ayudan a prevenir la inyección SQL.

## 🩷 Funcionalidades del sistema

### 1. Gestión del personal y especialidades

Administración puede registrar, consultar, editar, activar y desactivar el personal. También puede gestionar las especialidades médicas y los horarios de atención. La baja lógica permite conservar el historial de los usuarios.

![Gestión del personal y firmas digitales](docs/capturas/personal.png)

![Catálogo de especialidades](docs/capturas/especialidades.png)

### 2. Registro y búsqueda de pacientes

El sistema permite registrar y localizar pacientes mediante sus datos de identificación. Se reutiliza el perfil existente cuando corresponde, evitando registros de identidad inconsistentes.

![Listado y búsqueda de pacientes](docs/capturas/pacientes.png)

### 3. Gestión de citas y disponibilidad

El usuario selecciona una especialidad, médico y horario disponible. Se registran modalidades presencial y online como clasificación de la cita. La reserva no exige crear una cuenta al visitante; la identidad se comprueba mediante un código temporal.

![Formulario de reserva de citas](docs/capturas/agendar_cita.png)

![Calendario de citas y disponibilidad](docs/capturas/calendario.png)

Las citas pueden estar pendientes, confirmadas, atendidas o canceladas. Administración puede reasignarlas a otro médico autorizado y disponible cuando corresponda.

![Gestión y estados de las citas](docs/capturas/citas.png)

### 4. Atención y expedientes médicos

El médico puede consultar los pacientes relacionados con sus citas autorizadas, revisar fechas y anotaciones de atención, registrar nuevas notas y adjuntar documentos clínicos PDF vinculados a citas atendidas. El módulo integra el historial disponible y los exámenes correspondientes al médico.

Los documentos se protegen mediante firma digital y verificaciones de acceso e integridad. El acceso no incluye automáticamente el historial de otros médicos.

![Historial clínico y expedientes médicos](docs/capturas/expedientes.png)

![Registro de anotaciones y carga de expediente PDF](docs/capturas/expediente_documento.png)

### 5. Exámenes médicos

El médico puede solicitar exámenes, registrar resultados, adjuntar archivos PDF y publicar los resultados autorizados para que el paciente pueda consultarlos. Se verifica la integridad antes de permitir las operaciones protegidas.

![Solicitud y publicación de exámenes](docs/capturas/examenes_medico.png)

![Resultados de exámenes desde el portal del paciente](docs/capturas/examenes_paciente.png)

### 6. Registro de pagos

El pago se registra únicamente cuando la cita ha sido atendida, su integridad es válida y no tiene un pago previo que impida la operación. El importe debe ser válido y el registro queda protegido mediante firma digital.

![Registro de pago de una cita atendida](docs/capturas/pago.png)

### 7. Equipos e insumos

El personal puede solicitar equipos e insumos. Administración gestiona las solicitudes, aprueba o rechaza con justificación cuando corresponde y registra la recepción. Los médicos y recepcionistas solo pueden consultar sus propias solicitudes.

![Solicitudes de equipos e insumos en administración](docs/capturas/insumos_admin.png)

![Solicitudes propias del médico](docs/capturas/insumos_medico.png)

### 8. Reportes y exportación a Excel

Administración puede consultar información de citas e ingresos y exportar reportes. Los ingresos se agrupan por especialidad, mes y año; la exportación se restringe cuando existen incidencias de integridad relevantes.

![Resumen de ingresos y reportes](docs/capturas/reportes.png)

![Reporte de ingresos exportado a Excel](docs/capturas/excel.png)

## 🩷 Seguridad y criptografía

### Hash de contraseñas

Las contraseñas se almacenan mediante PBKDF2-SHA256 con sal e iteraciones, en lugar de guardarse en texto plano. El sistema verifica las credenciales ingresadas contra el hash almacenado.

![Evidencia de hash de contraseñas con datos de prueba](docs/capturas/hash.png)

### Firmas digitales

Se utilizan firmas RSA y SHA-256 para comprobar el contenido de los registros protegidos. La clave privada se utiliza para firmar y la pública para verificar. Los servicios e interfaces criptográficas separan estas responsabilidades del resto del sistema.

Los registros protegidos incluyen personal firmado, citas, pagos, exámenes, solicitudes de insumos, modalidades y expedientes. Los perfiles de pacientes, horarios y especialidades no disponen de sello individual en esta versión.

![Diagrama de contratos y servicios criptográficos](docs/capturas/criptografia.png)

### Control de integridad y auditoría

Si un registro protegido cambia fuera de la aplicación, la verificación permite identificar la alteración o la ausencia de una firma válida. Las operaciones afectadas se restringen. Según el tipo de registro y los permisos, un responsable puede revisar, restaurar contenido verificable, aprobar cambios permitidos o rechazar el registro, justificando su decisión. Los cambios sensibles y los archivos originales no recuperables requieren investigación.

| Indicador | Significado |
| --- | --- |
| Firma válida | El contenido coincide con una firma verificable. |
| Datos alterados | El contenido actual no coincide con el contenido firmado. |
| Sin firma válida | No existe una firma verificable que respalde el registro. |

![Registro con firma válida](docs/capturas/firma_valida.png)

![Detección de una alteración en un registro de prueba](docs/capturas/datos_alterados.png)

![Control de integridad y revisión de incidencias](docs/capturas/control_integridad.png)

### Control de acceso, OWASP, DRY y SOLID

- **Control de acceso:** los permisos y la propiedad de los registros se comprueban en el backend, no solamente en la interfaz.
- **OWASP:** se aplican controles de autenticación, almacenamiento seguro de contraseñas, parametrización y validación de entradas.
- **DRY:** se reutilizan servicios de validación, criptografía y reglas comunes.
- **SOLID:** se utilizan interfaces y servicios especializados, junto con la separación de responsabilidades por capas.
- **Manejo de errores:** se presentan mensajes controlados al usuario y se conserva información técnica para diagnóstico, sin exponer secretos.

![Ejemplo de validación o error controlado](docs/capturas/error_controlado.png)

## 🩷 Requisitos e instalación

### Herramientas necesarias

- Windows y Visual Studio compatible con .NET 10, con la carga de trabajo ASP.NET y desarrollo web.
- SDK de .NET 10.
- MySQL Server y MySQL Workbench.
- Navegador web.

### 1. Obtener el proyecto

Descargar el repositorio mediante **Code → Download ZIP**, descomprimirlo y abrir la carpeta que contiene `ClinicaWebHPA3.sln`.

### 2. Crear la base de datos

En MySQL Workbench, ingresar con una cuenta autorizada para instalar el esquema (por ejemplo, `root`) y ejecutar los archivos de `ClinicaWeb/sql/` en el siguiente orden para una instalación nueva:

| Orden | Archivo |
| --- | --- |
| 1 | `01_base.sql` |
| 2 | `04_ampliacion.sql` |
| 3 | `05_privilegios.sql` |
| 4 | `07_actualizacion_final.sql` |
| 5 | `08_correcciones_entrega.sql` |
| 6 | `09_expedientes.sql` |

Si ya se tiene instalada la versión anterior con los scripts hasta el 08, realizar un respaldo y ejecutar únicamente `09_expedientes.sql`. No recrear la base si contiene datos que se necesitan conservar.

### 3. Configurar y ejecutar

Abrir `ClinicaWebHPA3.sln`, configurar la cuenta de MySQL limitada desde las variables de entorno o revisar `ClinicaWeb/Datos/Conexion.cs`, restaurar las dependencias y ejecutar con **F5**. También puede ejecutarse desde la raíz del proyecto con:

```bash
dotnet restore ClinicaWebHPA3.sln
dotnet run --project ClinicaWeb/ClinicaWeb.csproj
```

Abrir el navegador en [http://localhost:5080](http://localhost:5080). En una base nueva, iniciar sesión como administradora, inicializar una sola vez las firmas del personal inicial y configurar los horarios. No utilizar la inicialización para legitimar registros manipulados.

### 4. Usuarios de demostración

Las cuentas ficticias iniciales son `karla` (administración), `ana` (recepción), `juan` y `laura` (médicos) y `carlos` (paciente). Las credenciales de prueba se encuentran en el script de instalación y la guía del equipo. No publicar credenciales reales. Los códigos temporales se consultan en la consola en el modo local de demostración.

### 5. Respaldo y claves

Las claves locales de firma y Data Protection se almacenan fuera de MySQL, en `%LOCALAPPDATA%/ClinicaVitalHPA3/preliminar-mysql`. Un respaldo SQL por sí solo no garantiza la verificación de firmas en otra instalación. Conservar el material de claves mediante un procedimiento seguro y autorizado; no subir claves privadas, credenciales ni datos clínicos reales al repositorio.

## 🩷 Pruebas del sistema

Las comprobaciones se realizan con información ficticia. El archivo [PRUEBAS_ENTREGA.md](PRUEBAS_ENTREGA.md) contiene los pasos y los resultados esperados para las validaciones finales. Las capturas deben corresponder a pruebas efectivamente ejecutadas.

| Prueba | Resultado esperado |
| --- | --- |
| Login incorrecto | Acceso rechazado. |
| Alteración externa de un registro firmado | Indicador de integridad inválida y restricciones. |
| Inserción externa de un pago sin firma | Incidencia de integridad detectada. |
| Pago de cita no atendida | Operación rechazada. |
| Consulta de insumos por otro solicitante | No se muestran solicitudes ajenas. |
| Expediente de paciente no autorizado | Acceso rechazado. |
| Reporte con citas o pagos no íntegros | Exportación restringida. |

![Prueba de acceso a MySQL con privilegios limitados](docs/capturas/privilegios.png)

## 🩷 Documentación y enlaces de entrega

La documentación técnica incluye requisitos funcionales y no funcionales, reglas de negocio, casos de uso, diagramas de clases, componentes, actividades, estados y secuencias, modelo entidad-relación, diccionario de datos y pruebas.

- [Documentación final del proyecto](docs/Documentacion_Final_Clinica_Vital_HPA3_Expedientes.docx)
- [Guía de pruebas](PRUEBAS_ENTREGA.md)
- **Repositorio:** pendiente de insertar la URL real de GitHub.
- **Respaldo de MySQL:** pendiente de insertar el enlace al respaldo autorizado con datos ficticios.
- **Video explicativo:** pendiente de insertar el enlace al video del equipo.

## 🩷 Herramientas utilizadas

| Herramienta | Uso |
| --- | --- |
| C# y ASP.NET Core (.NET 10) | Backend y aplicación web. |
| HTML, CSS y JavaScript | Interfaz y presentación. |
| MySQL y MySQL Workbench | Persistencia, consultas y pruebas de base de datos. |
| MySqlConnector | Conexión entre C# y MySQL. |
| Visual Studio | Desarrollo y ejecución. |
| Excel | Consulta de reportes exportados. |
| Git y GitHub | Control de versiones y entrega del proyecto. |

## 🩷 Alcance y futuras actualizaciones

Clínica Vital es un proyecto académico para ejecución local con datos ficticios. La modalidad online clasifica las citas, pero no incluye videollamada. El envío real por SMTP y el QR desde dispositivos móviles requieren validación adicional. La aplicación no procesa pagos bancarios reales ni está certificada para uso clínico.

---

**Universidad Tecnológica de Panamá — II semestre de 2026**  
Cristell Peters · Alisson Lacayo · Greisy Coronado
