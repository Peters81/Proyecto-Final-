-- Ejecutar como root después de 04_actualizacion_final.sql. No borra datos.
USE clinica_vital_preliminar;
-- Únicamente para retirar un pago rechazado, después de guardar su auditoría firmada.
GRANT DELETE ON clinica_vital_preliminar.pago TO 'clinica_app'@'localhost';
SHOW GRANTS FOR 'clinica_app'@'localhost';
