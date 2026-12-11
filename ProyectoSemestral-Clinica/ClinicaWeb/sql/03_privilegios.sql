-- Ejecutar como root. Cuentas de prueba academicas, no de produccion.
CREATE USER IF NOT EXISTS 'clinica_app'@'localhost' IDENTIFIED BY 'ClinicaApp2026!';
ALTER USER 'clinica_app'@'localhost' IDENTIFIED BY 'ClinicaApp2026!';
REVOKE ALL PRIVILEGES, GRANT OPTION FROM 'clinica_app'@'localhost';
GRANT SELECT, INSERT, UPDATE ON clinica_vital_preliminar.* TO 'clinica_app'@'localhost';
CREATE USER IF NOT EXISTS 'clinica_sin_privilegios'@'localhost' IDENTIFIED BY 'SinPrivilegios2026!';
ALTER USER 'clinica_sin_privilegios'@'localhost' IDENTIFIED BY 'SinPrivilegios2026!';
REVOKE ALL PRIVILEGES, GRANT OPTION FROM 'clinica_sin_privilegios'@'localhost';
SHOW GRANTS FOR 'clinica_app'@'localhost';
SHOW GRANTS FOR 'clinica_sin_privilegios'@'localhost';
