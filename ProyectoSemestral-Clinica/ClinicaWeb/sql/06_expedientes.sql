-- Ejecutar como root después de 05_correcciones_entrega.sql. Conserva todos los datos existentes.
USE clinica_vital_preliminar;
CREATE TABLE IF NOT EXISTS expediente (
 id INT AUTO_INCREMENT PRIMARY KEY,
 cita_id INT NOT NULL, cedula VARCHAR(30) NOT NULL, medico_id INT NOT NULL,
 titulo VARCHAR(120) NOT NULL, nota TEXT NOT NULL, archivo MEDIUMBLOB NULL,
 fecha DATETIME NOT NULL,
 FOREIGN KEY(cita_id) REFERENCES cita(id), FOREIGN KEY(cedula) REFERENCES paciente(cedula),
 FOREIGN KEY(medico_id) REFERENCES usuario(id), INDEX(cedula,medico_id)
) ENGINE=InnoDB;
