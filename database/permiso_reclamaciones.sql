-- Permiso para registrar y consultar reclamaciones (RF-28), para bases de datos con el esquema v11.
-- datos_prueba.sql (v9) ya lo trae. Se puede ejecutar varias veces sin duplicar nada.
-- Se lo da a la jefatura de administración; para más personas, añade su fila en usuario_permiso.
SET NAMES utf8mb4;

INSERT INTO permiso (codigo, modulo, descripcion)
SELECT 'reclamaciones', 'ventas', 'Reclamaciones' FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM permiso WHERE codigo = 'reclamaciones');

INSERT INTO rol_permiso (id_rol, id_permiso, nivel)
SELECT r.id_rol, p.id_permiso, 'total'
FROM rol r JOIN permiso p ON p.codigo = 'reclamaciones'
WHERE r.nombre = 'JefeAdministracion'
  AND NOT EXISTS (SELECT 1 FROM rol_permiso x WHERE x.id_rol = r.id_rol AND x.id_permiso = p.id_permiso);

INSERT INTO usuario_permiso (id_usuario, id_permiso, nivel, asignado_por)
SELECT u.id_usuario, p.id_permiso, 'total', u.id_usuario
FROM usuario u JOIN rol r ON r.id_rol = u.id_rol JOIN permiso p ON p.codigo = 'reclamaciones'
WHERE r.nombre = 'JefeAdministracion'
  AND NOT EXISTS (SELECT 1 FROM usuario_permiso x WHERE x.id_usuario = u.id_usuario AND x.id_permiso = p.id_permiso);
