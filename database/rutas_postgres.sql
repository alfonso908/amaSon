-- Base de datos objeto-relacional (PostgreSQL): cómo quedó cada ruta al terminar.
-- Cada fila es un objeto entero: sus paradas son una lista de objetos, y cada parada lleva dentro su sitio.
-- Docker lo ejecuta solo la primera vez que crea la base. No tiene nada que ver con la de MySQL.

CREATE TYPE punto_ruta AS (
    latitud  DOUBLE PRECISION,
    longitud DOUBLE PRECISION
);

CREATE TYPE parada_ruta AS (
    orden  INT,
    tipo   TEXT,         -- paquete, devolucion o recogida
    numero TEXT,         -- número de seguimiento; sin nombres ni direcciones
    estado TEXT,         -- el que tenía al terminar la ruta
    cp     TEXT,         -- código postal
    sitio  punto_ruta
);

CREATE TABLE ruta_terminada (
    id_ruta      INT PRIMARY KEY,      -- el mismo que en MySQL
    fecha        DATE NOT NULL,
    repartidor   TEXT NOT NULL,
    matricula    TEXT NOT NULL,
    hora_inicio  TIME,
    hora_fin     TIME,
    distancia_km DOUBLE PRECISION,
    paradas      parada_ruta[] NOT NULL,
    recorrido    punto_ruta[]  NOT NULL
);

CREATE INDEX idx_ruta_terminada_fecha ON ruta_terminada (fecha);

-- Método del objeto: se usa como una columna más (SELECT r.sin_hacer FROM ruta_terminada r)
CREATE FUNCTION sin_hacer(r ruta_terminada) RETURNS INT LANGUAGE sql IMMUTABLE AS
$$ SELECT count(*)::INT FROM unnest(r.paradas) p WHERE p.estado NOT IN ('entregado', 'en_punto_recogida', 'recogida') $$;
