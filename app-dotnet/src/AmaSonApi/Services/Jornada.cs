using AmaSon.Shared.Dtos;

namespace AmaSonApi.Services;

internal static class Jornada
{
    public static string? Validar(RutaRepartoDto ruta, ActualizarJornadaRequest peticion)
    {
        return peticion.Accion switch
        {
            AccionJornada.Empezar when ruta.Estado is "planificada" or "en_curso" => null,
            AccionJornada.Cerrar when ruta.Estado == "finalizada" => null,
            _ when ruta.Estado != "en_curso" => "La ruta debe estar en curso.",
            AccionJornada.Cerrar when ruta.Entregas.Count > 0
                || ruta.Incidencias.Any(i => i.Estado == EstadoIncidencia.PorDevolver)
                => "Todavía tienes entregas o devoluciones pendientes.",
            AccionJornada.Cerrar => null,
            AccionJornada.ConfirmarEnBase when ruta.Incidencias.Any(i => i.Paquete.IdPaquete == peticion.IdPaquete
                && i.Estado is EstadoIncidencia.PorDevolver or EstadoIncidencia.Devuelto) => null,
            AccionJornada.Reintentar or AccionJornada.LlevarABase
                when ruta.Entregas.Any(p => p.IdPaquete == peticion.IdPaquete) => null,
            AccionJornada.LlevarABase when ruta.Incidencias.Any(i => i.Paquete.IdPaquete == peticion.IdPaquete
                && i.Estado == EstadoIncidencia.PorDevolver) => null,
            _ => "El paquete ya no está disponible para esta acción."
        };
    }

    public static EstadoIncidencia EstadoDe(AccionJornada accion) => accion switch
    {
        AccionJornada.Reintentar => EstadoIncidencia.Reintento,
        AccionJornada.LlevarABase => EstadoIncidencia.PorDevolver,
        AccionJornada.ConfirmarEnBase => EstadoIncidencia.Devuelto,
        _ => throw new ArgumentOutOfRangeException(nameof(accion))
    };
}
