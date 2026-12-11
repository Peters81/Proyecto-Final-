-- Base nueva para la versión web. No borra ni modifica la base del proyecto WinForms.
CREATE DATABASE IF NOT EXISTS clinica_vital_preliminar CHARACTER SET utf8mb4;
USE clinica_vital_preliminar;
CREATE TABLE IF NOT EXISTS usuario (
 id INT NOT NULL AUTO_INCREMENT PRIMARY KEY, nombre VARCHAR(120) NOT NULL,
 cedula VARCHAR(30) NULL UNIQUE, correo VARCHAR(150) NULL UNIQUE, telefono VARCHAR(20) NULL,
 acceso VARCHAR(50) NOT NULL UNIQUE, hash VARCHAR(255) NOT NULL,
 rol VARCHAR(20) NOT NULL CHECK(rol IN ('administrador','recepcion','medico','paciente')),
 especialidad VARCHAR(100) NOT NULL DEFAULT '', activo INTEGER NOT NULL DEFAULT 1 CHECK(activo IN (0,1))
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS turno (
 id INT NOT NULL AUTO_INCREMENT PRIMARY KEY, medico_id INT NOT NULL, inicio DATETIME NOT NULL,
 ocupada INTEGER NOT NULL DEFAULT 0 CHECK(ocupada IN (0,1)),
 FOREIGN KEY(medico_id) REFERENCES usuario(id), UNIQUE(medico_id,inicio)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS cita (
 id INT NOT NULL AUTO_INCREMENT PRIMARY KEY, turno_id INT NOT NULL, paciente_id INT NULL,
 nombre VARCHAR(120) NOT NULL, cedula VARCHAR(30) NOT NULL, correo VARCHAR(150) NOT NULL,
 telefono VARCHAR(20) NOT NULL, motivo VARCHAR(500) NOT NULL, inicio DATETIME NOT NULL,
 estado VARCHAR(20) NOT NULL CHECK(estado IN ('pendiente','confirmada','cancelada','atendida')),
 bloque INTEGER NULL DEFAULT 1 CHECK(bloque IS NULL OR bloque=1), codigo VARCHAR(32) NOT NULL UNIQUE,
 observacion VARCHAR(500) NOT NULL DEFAULT '', nota TEXT NOT NULL, origen VARCHAR(20) NOT NULL,
 FOREIGN KEY(turno_id) REFERENCES turno(id), FOREIGN KEY(paciente_id) REFERENCES usuario(id),
 UNIQUE(turno_id,bloque), UNIQUE(cedula,inicio,bloque)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS pago (
 id INT NOT NULL AUTO_INCREMENT PRIMARY KEY, cita_id INT NOT NULL UNIQUE,
 importe DECIMAL(10,2) NOT NULL CHECK(importe>0 AND importe<=10000), metodo VARCHAR(20) NOT NULL, fecha DATETIME NOT NULL,
 FOREIGN KEY(cita_id) REFERENCES cita(id), CHECK(metodo IN ('efectivo','tarjeta','transferencia'))
) ENGINE=InnoDB;

-- Ejecutar estas cuentas una sola vez en una base nueva.
INSERT INTO usuario(id,nombre,cedula,correo,telefono,acceso,hash,rol,especialidad,activo) VALUES(1,'Karla Rodríguez','8-100-1','karla@example.com','6000-0001','karla','PBKDF2-SHA256$600000$yk0QW7Vo2TUNKzUXV0aJRA==$BzsxDk/vF9lYFJk6Zwttg8dYLMw2RQDTuntST834iGE=','administrador','',1);
INSERT INTO usuario(id,nombre,cedula,correo,telefono,acceso,hash,rol,especialidad,activo) VALUES(2,'Ana Gómez','8-100-2','ana@example.com','6000-0002','ana','PBKDF2-SHA256$600000$ywTYXhf2AOPon4Cov2BRVw==$1YBx6VpLsBNo9A0Q/Ntu8AbpKXUH63Kw9KTeQhyJONc=','recepcion','',1);
INSERT INTO usuario(id,nombre,cedula,correo,telefono,acceso,hash,rol,especialidad,activo) VALUES(3,'Juan Pérez','8-100-3','juan@example.com','6000-0003','juan','PBKDF2-SHA256$600000$ty/U5LzTG7RR1lOmIwugow==$4XNvjkAbeifziOPHBbEix8SDh29n03HgA3beKInItD0=','medico','Medicina General',1);
INSERT INTO usuario(id,nombre,cedula,correo,telefono,acceso,hash,rol,especialidad,activo) VALUES(4,'Laura Díaz','8-100-4','laura@example.com','6000-0004','laura','PBKDF2-SHA256$600000$XSHq42WXliPoZqhJz9tbmg==$brblF5k2GN/jgXZY0IFKEn0TBA+OQbBmyrBHX2n+T48=','medico','Pediatría',1);
INSERT INTO usuario(id,nombre,cedula,correo,telefono,acceso,hash,rol,especialidad,activo) VALUES(5,'Carlos Ruiz','8-100-5','carlos@example.com','6000-0005','carlos','PBKDF2-SHA256$600000$HeIr9sduvfq+BGu/NFeDyA==$Y5PAbqkO9BzfMpeffvjovBDMP22283WYiio5jDdusn0=','paciente','',1);

-- Los turnos se crean desde Administración > Horarios.

-- Perfil único de paciente.
CREATE TABLE IF NOT EXISTS paciente (
    cedula VARCHAR(30) PRIMARY KEY,
    nombre VARCHAR(120) NOT NULL,
    correo VARCHAR(150) NOT NULL,
    telefono VARCHAR(20) NOT NULL,
    usuario_id INT NULL UNIQUE,
    FOREIGN KEY (usuario_id) REFERENCES usuario(id)
) ENGINE=InnoDB;

-- Primero conserva los perfiles que ya tienen una cuenta de paciente.
INSERT IGNORE INTO paciente (cedula,nombre,correo,telefono,usuario_id)
SELECT cedula,nombre,COALESCE(correo,''),COALESCE(telefono,''),id
FROM usuario WHERE rol='paciente' AND cedula IS NOT NULL;

-- Luego incorpora pacientes sin cuenta; una cédula genera un solo paciente.
INSERT IGNORE INTO paciente (cedula,nombre,correo,telefono)
SELECT cedula,nombre,correo,telefono FROM cita ORDER BY id;

-- Las citas de invitado se vinculan después comprobando su código privado.
