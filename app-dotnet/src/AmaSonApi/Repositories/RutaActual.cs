namespace AmaSonApi.Repositories;

// Qué ruta le toca ahora a un repartidor: la misma regla en todas las consultas (la ruta es "r").
// Los repartos se terminan en el día. Lo que no, va antes que cualquier ruta que aún no haya salido.
internal static class RutaActual
{
    public const string ConPaquetes = """
        EXISTS (SELECT 1 FROM paquete q WHERE q.id_ruta = r.id_ruta AND q.estado IN ('en_preparacion', 'enviado', 'en_reparto'))
        """;

    public const string ConPendientes = $"""
        ({ConPaquetes} OR EXISTS (SELECT 1 FROM devolucion d WHERE d.id_ruta = r.id_ruta AND d.estado = 'pendiente'))
        """;

    // Las que se pueden hacer. Una planificada de otro día sin nada pendiente ya no cuenta.
    public const string Abierta = $"""
        (r.estado = 'en_curso' OR (r.estado = 'planificada' AND (r.fecha >= CURRENT_DATE OR {ConPendientes})))
        """;

    // La que ya está en la calle hoy; las atrasadas (antes las que ya salieron y las más antiguas); la de hoy;
    // y, al final, las terminadas que nadie ha cerrado.
    public const string Orden = $"""
        CASE
            WHEN r.estado = 'en_curso' AND r.fecha >= CURRENT_DATE AND {ConPendientes} THEN 0
            WHEN r.fecha < CURRENT_DATE AND {ConPendientes} THEN IF(r.estado = 'en_curso', 1, 2)
            WHEN r.estado = 'planificada' AND r.fecha = CURRENT_DATE THEN 3
            WHEN r.estado = 'en_curso' AND r.fecha >= CURRENT_DATE THEN 4
            WHEN r.estado = 'planificada' THEN 5
            ELSE 6
        END,
        IF({ConPendientes}, NULL, IF(r.fecha < CURRENT_DATE, r.fecha, NULL)) DESC,
        r.fecha, r.hora_inicio, r.id_ruta
        """;
}
