-- Ejecutar como root en instalación nueva o existente, después de 02_ampliacion.sql.
USE clinica_vital_preliminar;
CREATE TABLE IF NOT EXISTS especialidad (id INT AUTO_INCREMENT PRIMARY KEY,nombre VARCHAR(100) NOT NULL UNIQUE,activo TINYINT NOT NULL DEFAULT 1) ENGINE=InnoDB;
INSERT IGNORE INTO especialidad(nombre) VALUES ('Medicina General'),('Pediatría'),('Cardiología'),('Odontología');
INSERT IGNORE INTO especialidad(nombre) SELECT DISTINCT especialidad FROM usuario WHERE rol='medico' AND especialidad<>'';
CREATE TABLE IF NOT EXISTS necesidad (id INT AUTO_INCREMENT PRIMARY KEY, descripcion VARCHAR(200) NOT NULL,cantidad INT NOT NULL,solicitante_id INT NOT NULL,estado VARCHAR(20) NOT NULL DEFAULT 'pendiente',fecha DATETIME NOT NULL, FOREIGN KEY(solicitante_id) REFERENCES usuario(id)) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS auditoria_integridad (id INT AUTO_INCREMENT PRIMARY KEY,tipo VARCHAR(20) NOT NULL,registro_id INT NOT NULL,actor_id INT NOT NULL,decision VARCHAR(30) NOT NULL,justificacion VARCHAR(500) NOT NULL,anterior LONGBLOB NULL,actual LONGBLOB NOT NULL,fecha DATETIME NOT NULL, FOREIGN KEY(actor_id) REFERENCES usuario(id)) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS modalidad_cita (cita_id INT PRIMARY KEY,modalidad VARCHAR(12) NOT NULL, FOREIGN KEY(cita_id) REFERENCES cita(id)) ENGINE=InnoDB;
INSERT IGNORE INTO modalidad_cita SELECT id,'presencial' FROM cita;
CREATE TABLE IF NOT EXISTS tipo_examen (nombre VARCHAR(120) PRIMARY KEY) ENGINE=InnoDB;
INSERT IGNORE INTO tipo_examen VALUES ('Hemograma completo'),('Examen general de orina'),('Glucosa en sangre'),('Perfil lipídico');
