using System.Net;
using System.Net.Http.Json;
using System.Text;
using AmaSon.Aplicacion.Autenticacion;
using AmaSon.Aplicacion.CajaNegra;
using AmaSon.Aplicacion.Colaboradores;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Correo;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Aplicacion.Oficina;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Tests;

/// <summary>Necesita el servidor de correo de docker compose (ver README).</summary>
public sealed class FactCorreoAttribute : FactAttribute
{
    public static string? Password => Environment.GetEnvironmentVariable("AMASON_TEST_CORREO");

    public FactCorreoAttribute()
    {
        if (string.IsNullOrEmpty(Password)) Skip = "Define AMASON_TEST_CORREO con la contraseña del correo interno (ver README).";
    }
}

/// <summary>Flota, servicios por punto, dueño de los archivos, incidencias con foto, roles y caja negra. Lo que cambia datos no se confirma.</summary>
public class GuionTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    private const int Laura = 2, Carlos = 3, Marta = 4, Elena = 6, Lucia = 11, Kiosco = 16, Estanco = 17;
    private const string Png = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==";

    private static async Task FallaAsync(int estado, string mensaje, Func<Task> accion)
    {
        var ex = await Assert.ThrowsAsync<ExcepcionNegocio>(accion);
        Assert.Equal(estado, ex.Estado);
        Assert.Contains(mensaje, ex.Message);
    }

    [FactBd]
    public async Task Bases_y_vehiculos_se_crean_se_cambian_y_no_se_borran_si_estan_en_uso()
    {
        using var ambito = api.Services.CreateScope();
        var bd = ambito.ServiceProvider.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var flota = ambito.ServiceProvider.GetRequiredService<ServicioFlota>();

        var nave = new PeticionBase("Base de prueba", "Calle Mayor 1", "Madrid", "28013");
        var idBase = await flota.GuardarBaseAsync(null, nave);
        await FallaAsync(409, "Ya hay una base", () => flota.GuardarBaseAsync(null, nave));
        await FallaAsync(400, "código postal", () => flota.GuardarBaseAsync(null, nave with { Nombre = "Otra", CodigoPostal = "99999" }));

        var furgoneta = new PeticionVehiculo("0000 bbb", "furgoneta", 800, 1200, idBase);
        var id = await flota.GuardarVehiculoAsync(null, furgoneta);
        await FallaAsync(400, "furgoneta o monovolumen", () => flota.GuardarVehiculoAsync(null, furgoneta with { Matricula = "0001BBB", Tipo = "camion" }));
        await FallaAsync(400, "matrícula", () => flota.GuardarVehiculoAsync(null, furgoneta with { Matricula = "MAL" }));
        await FallaAsync(409, "esa matrícula", () => flota.GuardarVehiculoAsync(null, furgoneta));
        await FallaAsync(400, "base del vehículo", () => flota.GuardarVehiculoAsync(null, furgoneta with { Matricula = "0001BBB", IdBase = -1 }));
        await flota.GuardarVehiculoAsync(id, furgoneta with { Tipo = "monovolumen", Kilometros = 1500 });
        var v = (await flota.ListarAsync()).Vehiculos.Single(x => x.Id == id);
        Assert.Equal(("0000BBB", "monovolumen", 1500, "Base de prueba"), (v.Matricula, v.Tipo, v.Kilometros, v.Base));

        await FallaAsync(409, "tiene vehículos", () => flota.BorrarBaseAsync(idBase));
        var ruta = new Ruta { IdRepartidor = 7, IdVehiculo = id, Fecha = DateOnly.FromDateTime(DateTime.Today).AddDays(20), Estado = "planificada" };
        bd.Ruta.Add(ruta);
        await bd.SaveChangesAsync();
        await FallaAsync(409, "Dalo de baja", () => flota.BorrarVehiculoAsync(id));
        await FallaAsync(409, "rutas sin terminar", () => flota.GuardarVehiculoAsync(id, furgoneta with { DeBaja = true }));
        bd.Ruta.Remove(ruta);
        await bd.SaveChangesAsync();
        await flota.GuardarVehiculoAsync(id, furgoneta with { DeBaja = true });
        Assert.Equal("baja", (await bd.Vehiculo.AsNoTracking().SingleAsync(x => x.IdVehiculo == id)).Estado);
        await flota.BorrarVehiculoAsync(id);
        await flota.BorrarBaseAsync(idBase);

        // Los camiones que ya había siguen siendo camiones al cambiarles otra cosa
        var camion = await bd.Vehiculo.AsNoTracking().FirstOrDefaultAsync(x => x.Tipo == "camion");
        if (camion is not null)
            await flota.GuardarVehiculoAsync(camion.IdVehiculo, new PeticionVehiculo(camion.Matricula, "camion", camion.CapacidadKg, camion.Kilometros + 1,
                (await bd.Almacen.FirstAsync(a => a.Activo != false)).IdAlmacen));
    }

    [FactBd]
    public async Task El_codigo_de_servicio_vuelve_a_empezar_en_cada_punto()
    {
        using var ambito = api.Services.CreateScope();
        var bd = ambito.ServiceProvider.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        await bd.Servicio.ExecuteDeleteAsync();
        var puntos = ambito.ServiceProvider.GetRequiredService<ServicioAltaPuntos>();

        Assert.Equal(1, await puntos.CrearServicioAsync(Kiosco, new(null, "Recogida", null)));
        Assert.Equal(2, await puntos.CrearServicioAsync(Kiosco, new(null, "Devoluciones", null)));
        Assert.Equal(1, await puntos.CrearServicioAsync(Estanco, new(1, "Recogida", null)));   // el mismo código en otro punto
        await FallaAsync(409, "código 1", () => puntos.CrearServicioAsync(Kiosco, new(1, "Otro", null)));
        await FallaAsync(400, "nombre del servicio", () => puntos.CrearServicioAsync(Kiosco, new(null, " ", null)));
        await puntos.EditarServicioAsync(Kiosco, 1, new(null, "Entrega", "De 9 a 14"));
        await puntos.BorrarServicioAsync(Kiosco, 2);

        var lista = await puntos.ListarAsync("aprobada");
        Assert.Equal("Entrega", Assert.Single(lista.Single(p => p.Id == Kiosco).Servicios).Nombre);
        Assert.Equal(1, Assert.Single(lista.Single(p => p.Id == Estanco).Servicios).Codigo);
    }

    [FactBd]
    public async Task La_oficina_da_de_alta_un_punto_y_uno_con_pedidos_no_se_borra()
    {
        using var ambito = api.Services.CreateScope();
        var bd = ambito.ServiceProvider.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var puntos = ambito.ServiceProvider.GetRequiredService<ServicioAltaPuntos>();
        var peticion = new PeticionCrearPunto("Punto de prueba", "B12345674", "punto.guion@example.com", ApiAmason.PasswordPrueba, "600123123",
            "Calle de Goya 10", "Madrid", "28001", "L-V 9:00-20:00", 5);

        var id = await puntos.CrearAsync(peticion, Elena);
        bd.ChangeTracker.Clear();
        var punto = await bd.PuntoColaborador.Include(p => p.IdUsuarioNavigation).SingleAsync(p => p.IdUsuario == id);
        Assert.Equal("aprobada", punto.Estado);
        Assert.True(punto.IdUsuarioNavigation.DebeCambiarPassword);
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => puntos.CrearAsync(peticion, Elena));

        await puntos.CrearServicioAsync(id, new(null, "Recogida", null));
        await puntos.BorrarAsync(id);
        Assert.False(await bd.PuntoColaborador.AnyAsync(p => p.IdUsuario == id));
        var conPedidos = await bd.Paquete.Where(p => p.IdPunto != null).Select(p => p.IdPunto!.Value).FirstAsync();
        await FallaAsync(409, "pedidos asociados", () => puntos.BorrarAsync(conPedidos));
    }

    [FactBd]
    public async Task Un_envio_de_un_punto_a_otro_suma_en_los_contadores_de_los_dos()
    {
        using var ambito = api.Services.CreateScope();
        var bd = ambito.ServiceProvider.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var envios = ambito.ServiceProvider.GetRequiredService<ServicioEnvios>();
        var puntos = ambito.ServiceProvider.GetRequiredService<ServicioAltaPuntos>();
        var peticion = new PeticionEnvio("regalo", 3, 1, new("Lucía Fernández", "600111222", null, null, null), new("Marta Ruiz", "611222333", null, null, null),
            "marta@example.com", null, null, false, Kiosco, Estanco);

        await FallaAsync(400, "distintos", () => envios.CrearAsync(Lucia, peticion with { IdPuntoDestino = Kiosco }));
        await FallaAsync(400, "no está disponible", () => envios.CrearAsync(Lucia, peticion with { IdPuntoDestino = -1 }));
        var pedido = (await envios.CrearAsync(Lucia, peticion)).IdPedido;
        var p = await bd.Paquete.AsNoTracking().Include(x => x.IdPuntoNavigation).Include(x => x.IdPuntoOrigenNavigation).SingleAsync(x => x.IdPedido == pedido);
        Assert.Equal((Kiosco, Estanco, "punto_recogida"), (p.IdPuntoOrigen, p.IdPunto, p.TipoEntrega));
        Assert.StartsWith(p.IdPuntoOrigenNavigation!.Direccion, p.DireccionOrigen);
        Assert.StartsWith(p.IdPuntoNavigation!.Direccion, p.DireccionDestino);
        Assert.NotNull(p.FechaRecogida);   // sin día, la ruta no pasaría a por él

        async Task<(int Recogidos, int Entregados)> ContarAsync()
        {
            var lista = await puntos.ListarAsync("aprobada");
            return (lista.Single(x => x.Id == Kiosco).Recogidos, lista.Single(x => x.Id == Estanco).Entregados);
        }
        var antes = await ContarAsync();
        async Task PasarAAsync(string estado, int quien = 7)
        {
            bd.EventoSeguimiento.Add(new() { IdPaquete = p.IdPaquete, Fecha = DateTime.Now, Estado = estado, IdUsuario = quien, Origen = "manual" });
            await bd.SaveChangesAsync();
        }
        await PasarAAsync("enviado");
        await PasarAAsync("en_reparto");
        await PasarAAsync("en_punto_recogida");
        Assert.Equal((antes.Recogidos + 1, antes.Entregados), await ContarAsync());
        await bd.Paquete.Where(x => x.IdPaquete == p.IdPaquete)
            .ExecuteUpdateAsync(x => x.SetProperty(y => y.DniReceptor, "12345678Z").SetProperty(y => y.FirmaUrl, "firmas/prueba.png"));
        await PasarAAsync("entregado", Estanco);
        Assert.Equal((antes.Recogidos + 1, antes.Entregados + 1), await ContarAsync());
    }

    [FactBd]
    public async Task Con_escritura_se_cambia_lo_propio_y_no_lo_de_otro_y_la_administracion_puede_con_todo()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        // Marta (Compras) y Carlos (Ventas), los dos con escritura, en el mismo departamento
        var permiso = await bd.Permiso.Where(p => p.Codigo == "documentos").Select(p => p.IdPermiso).SingleAsync();
        await bd.UsuarioPermiso.Where(p => p.IdPermiso == permiso && (p.IdUsuario == Marta || p.IdUsuario == Carlos || p.IdUsuario == Elena)).ExecuteDeleteAsync();
        foreach (var id in new[] { Marta, Carlos, Elena })
            bd.UsuarioPermiso.Add(new UsuarioPermiso { IdUsuario = id, IdPermiso = permiso, Nivel = id == Elena ? "total" : "editar", AsignadoPor = Laura, FechaAsignacion = DateTime.Now });
        await bd.SaveChangesAsync();
        var compras = await bd.Empleado.Where(e => e.IdUsuario == Marta).Select(e => e.IdDepartamento).SingleAsync();
        await bd.Empleado.Where(e => e.IdUsuario == Carlos).ExecuteUpdateAsync(e => e.SetProperty(x => x.IdDepartamento, compras));
        bd.ChangeTracker.Clear();

        var documentos = s.GetRequiredService<ServicioDocumentos>();
        var carpeta = "Prueba " + Guid.NewGuid().ToString("N")[..8];
        await documentos.CrearCarpetaAsync(Marta, new(null, null, carpeta));
        var texto = Encoding.UTF8.GetBytes("hola");
        var doc = await documentos.SubirAsync(Marta, "De Marta", "otro", null, new MemoryStream(texto), "a.txt", texto.Length, carpeta: carpeta);
        try
        {
            async Task<string> NivelAsync(int quien) => (await documentos.ListarAsync(quien, new(compras, carpeta))).Documentos.Single(d => d.Id == doc).Nivel;
            Assert.Equal(("total", "editar", "total"), (await NivelAsync(Marta), await NivelAsync(Carlos), await NivelAsync(Elena)));

            await FallaAsync(403, "no es tuyo", () => documentos.RenombrarAsync(Carlos, doc, "Otro"));
            await FallaAsync(403, "no es tuyo", () => documentos.EliminarAsync(Carlos, doc, true));
            await FallaAsync(403, "no es tuyo", () => documentos.MoverAsync(Carlos, doc, new("")));
            await FallaAsync(403, "otras personas", () => documentos.RenombrarCarpetaAsync(Carlos, new(null, carpeta, carpeta + " bis")));
            // Subir una versión sí puede, y no lo convierte en dueño
            await documentos.NuevaVersionAsync(Carlos, doc, new MemoryStream(texto), "a.txt", texto.Length);
            await FallaAsync(403, "no es tuyo", () => documentos.RenombrarAsync(Carlos, doc, "Otro"));

            await documentos.RenombrarAsync(Marta, doc, "Cambiado");
            await documentos.EliminarAsync(Marta, doc, true);
            await documentos.EliminarAsync(Elena, doc, false);
            await documentos.RenombrarAsync(Elena, doc, "Por administración");

            // Compartido con una sola persona de otro departamento
            const int javier = 5;
            await FallaAsync(400, "un departamento o una persona", () => documentos.CompartirAsync(Marta, doc, new(null, "leer")));
            await documentos.CompartirAsync(Marta, doc, new(null, "leer", javier));
            Assert.Equal("leer", (await documentos.ListarAsync(javier, new(Compartidos: true))).Documentos.Single(d => d.Id == doc).Nivel);
        }
        finally
        {
            await s.GetRequiredService<AlmacenAdjuntos>().BorrarCarpetaAsync(ServicioDocumentos.Ruta(compras, carpeta));
        }
    }

    [FactBd]
    public async Task Una_entrega_fallida_guarda_la_foto_y_avisa_por_correo_a_logistica()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var paquete = await bd.Paquete.AsNoTracking().Include(p => p.IdRutaNavigation).FirstAsync(p => p.Estado == "en_reparto" && p.IdRutaNavigation!.Estado == "en_curso");
        var yo = paquete.IdRutaNavigation!.IdRepartidor;
        var reparto = s.GetRequiredService<ServicioReparto>();
        await FallaAsync(400, "JPG o PNG", () => reparto.IncidenciaAsync(paquete.IdPaquete, new("ausente", null, "data:image/png;base64,aG9sYQ=="), yo));
        await FallaAsync(400, "no se ha podido leer", () => reparto.IncidenciaAsync(paquete.IdPaquete, new("ausente", null, "hola"), yo));

        var r = await reparto.IncidenciaAsync(paquete.IdPaquete, new("ausente", "No abre nadie", Png), yo);

        Assert.True(r.Avisada);
        var ruta = (await bd.IncidenciaPaquete.AsNoTracking().SingleAsync(i => i.IdIncidenciaPaquete == r.Id)).FotoUrl!;
        try
        {
            Assert.StartsWith("incidencias/", ruta);
            var rutas = s.GetRequiredService<ServicioRutas>();
            Assert.True((await rutas.PruebaAsync(paquete.NumeroSeguimiento)).Incidencias.Single(i => i.Id == r.Id).TieneFoto);
            Assert.Equal("image/png", (await rutas.FotoIncidenciaAsync(r.Id)).Tipo);
            var aviso = await bd.Mensaje.Include(m => m.MensajeDestinatario).OrderByDescending(m => m.IdMensaje).FirstAsync();
            Assert.Equal($"Entrega fallida: {paquete.NumeroSeguimiento}", aviso.Asunto);
            Assert.Contains($"numero={paquete.NumeroSeguimiento}", aviso.Cuerpo);
            Assert.Contains(aviso.MensajeDestinatario, d => d.IdUsuario == Elena);
        }
        finally { await s.GetRequiredService<AlmacenAdjuntos>().BorrarAsync(ruta); }
    }

    [FactBd]
    public async Task Un_rol_propio_lleva_sus_permisos_y_los_de_la_aplicacion_no_se_borran()
    {
        using var ambito = api.Services.CreateScope();
        var bd = ambito.ServiceProvider.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var empleados = ambito.ServiceProvider.GetRequiredService<ServicioEmpleados>();
        var peticion = new PeticionRol("Solo lectura de prueba", null, 7, [new("documentos", "leer"), new("correo", "editar"), new("rutas", null)]);

        var id = await empleados.CrearRolAsync(peticion);
        Assert.Equal((true, 0, 2), (await empleados.RolesAsync()).Where(r => r.Id == id).Select(r => (r.Propio, r.Personas, r.Permisos)).Single());
        await FallaAsync(409, "ese nombre", () => empleados.CrearRolAsync(peticion));
        await FallaAsync(400, "al menos un permiso", () => empleados.CrearRolAsync(peticion with { Nombre = "Otro", Permisos = [] }));
        await FallaAsync(400, "no existe", () => empleados.CrearRolAsync(peticion with { Nombre = "Otro", Permisos = [new("inventado", "leer")] }));

        var quien = await empleados.CrearAsync(Laura, new("Prueba", "Guion", null, null, "prueba.guion", null, ApiAmason.PasswordPrueba, id, null));
        Assert.Equal(["correo", "documentos"], (await empleados.FichaAsync(quien)).Permisos.Where(p => p.Nivel is not null).Select(p => p.Codigo).Order());
        await FallaAsync(409, "personas con este rol", () => empleados.BorrarRolAsync(id));
        await FallaAsync(409, "de la aplicación", () => empleados.BorrarRolAsync(1));
        await bd.Usuario.Where(u => u.IdUsuario == quien).ExecuteUpdateAsync(u => u.SetProperty(x => x.IdRol, 3));
        bd.ChangeTracker.Clear();
        await empleados.BorrarRolAsync(id);
    }

    [FactBd]
    public async Task La_caja_negra_dice_quien_ha_fallado_al_entrar_y_quien_ha_salido_y_se_exporta_filtrada()
    {
        var laura = await api.ClienteDeAsync("laura");
        var antes = await api.Bd().RegistroActividad.MaxAsync(r => r.IdRegistro);
        var cuenta = "nadie." + Guid.NewGuid().ToString("N")[..8];
        await api.CreateClient().PostAsJsonAsync("/api/auth/login", new PeticionLogin(cuenta, "contrasena-secreta"));
        var sesion = await (await api.CreateClient().PostAsJsonAsync("/api/auth/login", new PeticionLogin("carlos", ApiAmason.PasswordPrueba))).Content.ReadFromJsonAsync<RespuestaSesion>();
        await api.CreateClient().PostAsJsonAsync("/api/auth/salir", new PeticionRefresh(sesion!.TokenRefresh));

        var nuevos = await api.Bd().RegistroActividad.Where(r => r.IdRegistro > antes).ToListAsync();
        var fallo = nuevos.Single(r => r.Resultado == "error");
        Assert.Contains(cuenta, fallo.Detalle);
        Assert.DoesNotContain("contrasena-secreta", fallo.Detalle);
        var salida = nuevos.Single(r => r.Accion.Contains("cerrar") || r.Accion.Contains("salir"));
        Assert.Equal(Carlos, salida.IdUsuario);

        var hoy = DateTime.Today.ToString("yyyy-MM-dd");
        var filtro = $"?desde={hoy}&hasta={hoy}&accion=iniciar_sesion&resultado=error";
        var csv = await laura.GetStringAsync("/api/caja-negra/csv" + filtro);
        Assert.Contains(cuenta, csv);
        Assert.All(csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Skip(1), l => Assert.Contains(";iniciar_sesion;", l));
        Assert.True(await api.Bd().RegistroActividad.AnyAsync(r => r.IdRegistro > antes && r.Accion == "exportar_caja_negra" && r.IdUsuario == Laura));
        var deCarlos = await ServicioCajaNegra.ConsultarAsync(api.Bd(), new(null, null, Carlos, null, Accion: salida.Accion));
        Assert.All(deCarlos.Registros, r => Assert.Equal((Carlos, salida.Accion), (r.IdUsuario, r.Accion)));
        Assert.NotEmpty((await laura.GetFromJsonAsync<OpcionesCajaNegra>("/api/caja-negra/opciones"))!.Usuarios);
    }

    [FactBd]
    public async Task Sin_permiso_no_se_entra_en_nada_de_lo_nuevo()
    {
        var sergio = await api.ClienteDeAsync("sergio");
        foreach (var ruta in new[] { "/api/logistica/flota", "/api/logistica/puntos", "/api/logistica/incidencias/1/foto", "/api/caja-negra/csv", "/api/caja-negra/opciones", "/api/documentos" })
        {
            Assert.Equal((ruta, HttpStatusCode.Forbidden), (ruta, (await sergio.GetAsync(ruta)).StatusCode));
            Assert.Equal((ruta, HttpStatusCode.Unauthorized), (ruta, (await api.CreateClient().GetAsync(ruta)).StatusCode));
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await sergio.PostAsJsonAsync("/api/logistica/flota/vehiculos", new PeticionVehiculo(null, null, null, null, null))).StatusCode);
    }

    /// <summary>Con el servidor de verdad: sale por SMTP, se recoge por POP3 con su adjunto y, si el servidor no está, no llega a nadie.</summary>
    [FactCorreo]
    public async Task El_correo_interno_va_y_vuelve_por_smtp_y_pop3()
    {
        static CorreoInterno Servidor(int puerto) => new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["CorreoInterno:Servidor"] = "localhost", ["CorreoInterno:Usuario"] = "amason", ["CorreoInterno:Password"] = FactCorreoAttribute.Password,
            ["CorreoInterno:PuertoSmtp"] = puerto.ToString(),
        }).Build());
        var correo = new CorreoSaliente("Prueba ñ", "Hola", ["carlos@amason.com"], null, [new AdjuntoSaliente("notas.txt", Encoding.UTF8.GetBytes("adjunto"))]);

        await Servidor(1025).EntregarAsync("Laura", "laura@amason.com", correo);

        await Assert.ThrowsAnyAsync<Exception>(() => Servidor(1).EntregarAsync("Laura", "laura@amason.com", correo));
    }

    [FactBd]
    public async Task Si_el_servidor_interno_falla_el_correo_no_llega_y_queda_en_borradores()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var falso = new InternoFalso();
        var correo = ActivatorUtilities.CreateInstance<ServicioCorreo>(s, (CorreoInterno)falso);
        var peticion = new PeticionCorreo(["carlos@amason.com"], "Guion " + Guid.NewGuid().ToString("N"), "Hola");

        falso.Fallar = true;
        await FallaAsync(502, "Borradores", () => correo.EnviarAsync(Laura, null, peticion));
        Assert.DoesNotContain(await correo.ListarAsync(Carlos, "entrada"), m => m.Asunto == peticion.Asunto);
        Assert.Contains(await correo.ListarAsync(Laura, "borradores"), m => m.Asunto == peticion.Asunto);

        falso.Fallar = false;
        var id = await correo.EnviarAsync(Laura, null, peticion);
        Assert.Equal(["carlos@amason.com"], Assert.Single(falso.Enviados).Para);
        Assert.Contains(await correo.ListarAsync(Carlos, "entrada"), m => m.Id == id);
    }

    private sealed class InternoFalso() : CorreoInterno(new ConfigurationBuilder().Build())
    {
        public bool Fallar { get; set; }
        public List<CorreoSaliente> Enviados { get; } = [];
        public override bool Configurado => true;

        public override Task EntregarAsync(string nombreRemitente, string remitente, CorreoSaliente correo, CancellationToken ct = default)
        {
            if (Fallar) throw new IOException("No responde");
            Enviados.Add(correo);
            return Task.CompletedTask;
        }
    }
}
