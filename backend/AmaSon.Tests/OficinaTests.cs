using System.Net;
using System.Net.Http.Json;
using System.Text;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Autenticacion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Oficina;
using AmaSon.Aplicacion.Solicitudes;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Tests;

public class CsvTests
{
    [Theory]
    [InlineData("Moda Sur", "Moda Sur")]
    [InlineData("=HYPERLINK(\"x\")", "\"'=HYPERLINK(\"\"x\"\")\"")]
    [InlineData("Gil; Ramos", "\"Gil; Ramos\"")]
    [InlineData("-5", "'-5")]
    [InlineData(null, "")]
    public void Los_campos_del_csv_no_rompen_columnas_ni_se_ejecutan_como_formulas(string? texto, string esperado) =>
        Assert.Equal(esperado, ServicioInformes.Campo(texto));
}

/// <summary>Documentos, informes, solicitudes, empleados y ajustes. Lo que cambia datos va en una transacción que no se confirma.</summary>
public class OficinaTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    private const int Laura = 2, Carlos = 3, Elena = 6;

    [FactBd]
    public async Task El_rol_personalizado_conserva_los_permisos_guardados()
    {
        using var scope = api.Services.CreateScope();
        var bd = scope.ServiceProvider.GetRequiredService<AmasonContext>();
        await using var tx = await bd.Database.BeginTransactionAsync();
        var empleados = scope.ServiceProvider.GetRequiredService<ServicioEmpleados>();
        var id = await empleados.CrearPlantillaAsync(Carlos, new NuevaPlantilla("Ventas de prueba"));
        Assert.Equal(await bd.UsuarioPermiso.CountAsync(p => p.IdUsuario == Carlos), await bd.RolPermiso.CountAsync(p => p.IdRol == id));
        Assert.Contains(await empleados.RolesAsync(), r => r.Id == id && r.Nombre == "Ventas de prueba");
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => empleados.CrearPlantillaAsync(Carlos, new NuevaPlantilla("Ventas de prueba")))).Estado);
    }

    [FactBd]
    public async Task Solo_propietario_o_total_gestiona_el_documento_del_departamento()
    {
        using var scope = api.Services.CreateScope();
        var bd = scope.ServiceProvider.GetRequiredService<AmasonContext>();
        await using var tx = await bd.Database.BeginTransactionAsync();
        var docs = scope.ServiceProvider.GetRequiredService<ServicioDocumentos>();
        var id = await docs.SubirAsync(Laura, "Ajeno", "otro", 3, new MemoryStream([65]), "a.txt", 1);
        await docs.NuevaVersionAsync(Elena, id, new MemoryStream([66]), "b.txt", 1);
        Assert.Equal(403, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => docs.RenombrarAsync(Elena, id, "otro"))).Estado);
        Assert.Equal(403, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => docs.MoverAsync(Elena, id, new PeticionMover("")))).Estado);
        Assert.Equal(403, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => docs.EliminarAsync(Elena, id, true))).Estado);
        var propio = await docs.SubirAsync(Elena, "Propio", "otro", 3, new MemoryStream([65]), "a.txt", 1);
        await docs.RenombrarAsync(Elena, propio, "mío");
        await docs.EliminarAsync(Elena, propio, true);
        Assert.True((await bd.Documento.FindAsync(propio))!.Eliminado);
    }

    [FactBd]
    public async Task Cada_uno_ve_los_documentos_de_su_departamento_y_cada_fichero_nuevo_es_una_version()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var documentos = s.GetRequiredService<ServicioDocumentos>();

        var deElena = await documentos.ListarAsync(Elena, new FiltroDocumentos());
        Assert.False(deElena.VeTodos);
        Assert.All(deElena.Documentos, d => Assert.Equal(3, d.IdDepartamento));
        Assert.Contains(deElena.Documentos, d => d.Nombre == "Manual de reparto");
        var ajeno = await Assert.ThrowsAsync<ExcepcionNegocio>(() => documentos.VersionesAsync(Elena, 1));   // factura de Contabilidad
        Assert.Equal(404, ajeno.Estado);
        Assert.True((await documentos.ListarAsync(Laura, new FiltroDocumentos())).VeTodos);

        using var fichero = new MemoryStream(Encoding.UTF8.GetBytes("v1"));
        var subir = await Assert.ThrowsAsync<ExcepcionNegocio>(() => documentos.SubirAsync(Elena, "Plan", "otro", 6, fichero, "plan.txt", 2));
        Assert.Equal(403, subir.Estado);
        var id = await documentos.SubirAsync(Elena, "Plan de rutas", "otro", null, fichero, "plan.txt", 2);
        Assert.Equal(2, await documentos.NuevaVersionAsync(Elena, id, new MemoryStream(Encoding.UTF8.GetBytes("v2")), "plan.txt", 2));
        var versiones = await documentos.VersionesAsync(Elena, id);
        Assert.Equal([2, 1], versiones.Select(v => v.Version));

        var almacen = s.GetRequiredService<AlmacenAdjuntos>();
        foreach (var ruta in await bd.DocumentoVersion.Where(v => v.IdDocumento == id).Select(v => v.RutaFichero).ToListAsync())
            await almacen.BorrarAsync(ruta);
    }

    [FactBd]
    public async Task Un_documento_cambia_de_nombre_y_recupera_una_version_anterior_sin_perder_la_actual()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var documentos = s.GetRequiredService<ServicioDocumentos>();
        var id = await documentos.SubirAsync(Elena, "Tarifas", "otro", null, new MemoryStream("uno"u8.ToArray()), "tarifas.txt", 3);
        await documentos.NuevaVersionAsync(Elena, id, new MemoryStream("dos"u8.ToArray()), "tarifas.txt", 3);

        Assert.Equal(3, await documentos.RecuperarVersionAsync(Elena, id, 1));
        Assert.Equal("uno", Encoding.UTF8.GetString((await documentos.FicheroAsync(Elena, id, null)).Contenido));
        Assert.Equal("dos", Encoding.UTF8.GetString((await documentos.FicheroAsync(Elena, id, 2)).Contenido));
        Assert.Equal("Recuperada la versión 1", (await documentos.VersionesAsync(Elena, id))[0].Comentario);
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => documentos.RecuperarVersionAsync(Elena, id, 3))).Estado);
        Assert.Equal(404, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => documentos.RecuperarVersionAsync(Elena, id, 9))).Estado);

        await documentos.RenombrarAsync(Elena, id, "  Tarifas 2027 ");
        Assert.Contains((await documentos.ListarAsync(Elena, new FiltroDocumentos())).Documentos, d => d.Id == id && d.Nombre == "Tarifas 2027" && d.Version == 3);
        Assert.Equal(400, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => documentos.RenombrarAsync(Elena, id, " "))).Estado);
        Assert.Equal(404, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => documentos.RenombrarAsync(Elena, 1, "Ajeno"))).Estado);

        var almacen = s.GetRequiredService<AlmacenAdjuntos>();
        foreach (var ruta in await bd.DocumentoVersion.Where(v => v.IdDocumento == id).Select(v => v.RutaFichero).ToListAsync())
            await almacen.BorrarAsync(ruta);
    }

    [FactBd]
    public async Task Los_archivos_se_ordenan_en_carpetas_y_una_carpeta_con_documentos_no_se_borra()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var documentos = s.GetRequiredService<ServicioDocumentos>();
        var carpeta = "Prueba " + Guid.NewGuid().ToString("N")[..6];

        await documentos.CrearCarpetaAsync(Elena, new PeticionCarpetaArchivos(null, null, carpeta));
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => documentos.CrearCarpetaAsync(Elena, new PeticionCarpetaArchivos(null, null, carpeta)));
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => documentos.CrearCarpetaAsync(Elena, new PeticionCarpetaArchivos(null, null, "../fuera")));
        var ajena = await Assert.ThrowsAsync<ExcepcionNegocio>(() => documentos.CrearCarpetaAsync(Elena, new PeticionCarpetaArchivos(6, null, "Mía")));
        Assert.Equal(403, ajena.Estado);
        var exe = await Assert.ThrowsAsync<ExcepcionNegocio>(() => documentos.SubirAsync(Elena, "Virus", "otro", null, new MemoryStream([1]), "x.exe", 1));
        Assert.Equal(400, exe.Estado);

        var id = await documentos.SubirAsync(Elena, "Ruta norte", "otro", null, new MemoryStream(Encoding.UTF8.GetBytes("a")), "ruta.txt", 1, default, carpeta);
        var dentro = await documentos.ListarAsync(Elena, new FiltroDocumentos(Carpeta: carpeta));
        Assert.Equal(["Ruta norte"], dentro.Documentos.Select(d => d.Nombre));
        Assert.Contains(carpeta, dentro.Carpetas);
        Assert.DoesNotContain((await documentos.ListarAsync(Elena, new FiltroDocumentos())).Documentos, d => d.Id == id);
        Assert.Contains((await documentos.ListarAsync(Elena, new FiltroDocumentos(Buscar: "Ruta norte"))).Documentos, d => d.Id == id && d.Carpeta == carpeta);

        var llena = await Assert.ThrowsAsync<ExcepcionNegocio>(() => documentos.BorrarCarpetaAsync(Elena, null, carpeta));
        Assert.Equal(409, llena.Estado);
        await documentos.RenombrarCarpetaAsync(Elena, new PeticionCarpetaArchivos(null, carpeta, carpeta + " bis"));
        Assert.Equal(carpeta + " bis", (await documentos.ListarAsync(Elena, new FiltroDocumentos(Buscar: "Ruta norte"))).Documentos.Single(d => d.Id == id).Carpeta);
        await documentos.MoverAsync(Elena, id, new PeticionMover(""));
        var versiones = await documentos.VersionesAsync(Elena, id);
        Assert.Equal("Movido a la carpeta principal", versiones[0].Comentario);
        Assert.Equal("a", Encoding.UTF8.GetString((await documentos.FicheroAsync(Elena, id, null)).Contenido));
        await documentos.BorrarCarpetaAsync(Elena, null, carpeta + " bis");

        var almacen = s.GetRequiredService<AlmacenAdjuntos>();
        await almacen.BorrarAsync((await bd.Documento.AsNoTracking().SingleAsync(d => d.IdDocumento == id)).RutaFichero);
    }

    [FactBd]
    public async Task Lo_compartido_respeta_su_nivel_y_solo_lo_comparte_su_departamento()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var documentos = s.GetRequiredService<ServicioDocumentos>();
        static MemoryStream Texto(string t) => new(Encoding.UTF8.GetBytes(t));
        static async Task<int> Estado(Func<Task> hacer) => (await Assert.ThrowsAsync<ExcepcionNegocio>(hacer)).Estado;

        var id = await documentos.SubirAsync(Laura, "Tarifas", "otro", 6, Texto("v1"), "tarifas.txt", 2);
        Assert.Equal(404, await Estado(() => documentos.FicheroAsync(Elena, id, null)));
        await documentos.CompartirAsync(Laura, id, new PeticionCompartir(3, "leer"));
        Assert.Equal("v1", Encoding.UTF8.GetString((await documentos.FicheroAsync(Elena, id, null)).Contenido));
        Assert.Equal("leer", (await documentos.ListarAsync(Elena, new FiltroDocumentos(Compartidos: true))).Documentos.Single(d => d.Id == id).Nivel);
        Assert.Equal(403, await Estado(() => documentos.NuevaVersionAsync(Elena, id, Texto("no"), "tarifas.txt", 2)));
        Assert.Equal(403, await Estado(() => documentos.CompartirAsync(Elena, id, new PeticionCompartir(5, "leer"))));
        Assert.Equal(403, await Estado(() => documentos.MoverAsync(Elena, id, new PeticionMover(""))));

        await documentos.CompartirAsync(Laura, id, new PeticionCompartir(3, "editar"));   // cambia el nivel, no lo duplica
        Assert.Equal(2, await documentos.NuevaVersionAsync(Elena, id, Texto("a;b"), "tarifas.csv", 3));
        Assert.Equal(403, await Estado(() => documentos.EliminarAsync(Elena, id, true)));
        // La versión anterior se descarga tal como era, con su extensión
        Assert.Equal(["csv", "txt"], (await documentos.VersionesAsync(Elena, id)).Select(v => v.Extension));
        var anterior = await documentos.FicheroAsync(Elena, id, 1);
        Assert.Equal(("v1", "Tarifas v1.txt"), (Encoding.UTF8.GetString(anterior.Contenido), anterior.Nombre));
        // Y sigue ahí después de mover el documento
        var carpeta = "Prueba " + Guid.NewGuid().ToString("N")[..6];
        await documentos.CrearCarpetaAsync(Laura, new PeticionCarpetaArchivos(6, null, carpeta));
        await documentos.MoverAsync(Laura, id, new PeticionMover(carpeta));
        Assert.Equal("v1", Encoding.UTF8.GetString((await documentos.FicheroAsync(Elena, id, 1)).Contenido));
        Assert.Equal("a;b", Encoding.UTF8.GetString((await documentos.FicheroAsync(Elena, id, 2)).Contenido));

        var permiso = Assert.Single((await documentos.PermisosAsync(Laura, id)).Permisos);
        await documentos.DejarDeCompartirAsync(Laura, id, permiso.Id);
        Assert.Equal(404, await Estado(() => documentos.FicheroAsync(Elena, id, null)));

        // Alguien sin departamento no ve lo que se ha compartido con una persona concreta
        bd.DocumentoPermiso.Add(new DocumentoPermiso { IdDocumento = id, IdUsuario = Elena, Nivel = "leer", AsignadoPor = Laura, Fecha = DateTime.Now });
        await bd.SaveChangesAsync();
        Assert.Equal(404, await Estado(() => documentos.FicheroAsync(11, id, null)));
        await s.GetRequiredService<AlmacenAdjuntos>().BorrarCarpetaAsync(ServicioDocumentos.Ruta(6, carpeta));
    }

    [FactBd]
    public async Task Lo_que_se_genera_va_solo_a_la_carpeta_elegida_y_un_adjunto_no_pisa_a_otro()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var documentos = s.GetRequiredService<ServicioDocumentos>();
        var archivado = s.GetRequiredService<ServicioArchivado>();
        var facturas = s.GetRequiredService<ServicioFacturas>();
        var carpeta = "Prueba " + Guid.NewGuid().ToString("N")[..6];

        Assert.Equal(new DestinoArchivo("factura", 6, "Facturas"), (await archivado.DestinosAsync()).Single(d => d.Clase == "factura"));
        await archivado.GuardarDestinoAsync(Laura, "factura", new PeticionArchivar(6, carpeta));
        await documentos.RenombrarCarpetaAsync(Laura, new PeticionCarpetaArchivos(6, carpeta, carpeta + " bis"));   // el destino la sigue
        // Elena es de Logística: la guarda la aplicación aunque ella no pueda entrar en Contabilidad
        var id = await facturas.CrearManualAsync(Elena, new PeticionFacturaManual(1, "efectivo", [new LineaManual("Embalaje", 1, 10, 21)], null));
        Assert.True(await archivado.FacturaAsync(Elena, id));
        var numero = (await facturas.DetalleAsync(id)).Resumen.Numero;
        var sitio = (await archivado.FacturaGuardadaAsync(numero))!;
        Assert.Equal(("Contabilidad", carpeta + " bis", 1), (sitio.Departamento, sitio.Carpeta, sitio.Version));
        // Al descargarla no se repite si ya está; si falta su fichero, vuelve
        var (pdf, fichero) = await facturas.PdfAsync(id);
        Assert.True(await archivado.AlDescargarAsync(Elena, "factura", pdf, fichero));
        Assert.Equal(1, (await archivado.FacturaGuardadaAsync(numero))!.Version);
        await s.GetRequiredService<AlmacenAdjuntos>().BorrarAsync(await bd.Documento.Where(d => d.IdDocumento == sitio.Id).Select(d => d.RutaFichero).SingleAsync());
        Assert.True(await archivado.AlDescargarAsync(Elena, "factura", pdf, fichero));
        Assert.Equal(pdf, (await documentos.FicheroAsync(Laura, sitio.Id, null)).Contenido);
        // Lo último modificado va primero, aunque se subiera antes
        var nuevo = await documentos.GuardarCopiaAsync(Laura, "nuevo.txt", 6, carpeta + " bis", "x"u8.ToArray());
        await bd.DocumentoVersion.Where(v => v.IdDocumento == nuevo).ExecuteUpdateAsync(v => v.SetProperty(x => x.FechaSubida, DateTime.Now.AddHours(-1)));
        bd.ChangeTracker.Clear();
        Assert.Equal([sitio.Id, nuevo], (await documentos.ListarAsync(Laura, new FiltroDocumentos(Departamento: 6, Carpeta: carpeta + " bis"))).Documentos.Select(d => d.Id));
        // La carpeta de los informes se ve en su departamento antes de que llegue ninguno
        var informes = (await archivado.DestinosAsync()).Single(d => d.Clase == "informe");
        Assert.Contains(informes.Carpeta, (await documentos.ListarAsync(Laura, new FiltroDocumentos(Departamento: informes.Departamento))).Carpetas);
        // Movida a mano, la anulada es una versión nueva allí donde esté
        await documentos.MoverAsync(Laura, sitio.Id, new PeticionMover(""));
        await facturas.AnularAsync(id);
        Assert.True(await archivado.FacturaAsync(Laura, id));
        var despues = (await archivado.FacturaGuardadaAsync(numero))!;
        Assert.Equal((sitio.Id, "", 4), (despues.Id, despues.Carpeta, despues.Version));
        Assert.NotEqual((await documentos.FicheroAsync(Laura, sitio.Id, 2)).Contenido, (await documentos.FicheroAsync(Laura, sitio.Id, 4)).Contenido);
        Assert.DoesNotContain((await s.GetRequiredService<ServicioAjustes>().LeerAsync()).Generales, a => a.Clave.StartsWith("archivos_"));

        Task<int> Adjunto(string t, string nombre = "factura.txt") => documentos.GuardarCopiaAsync(Elena, nombre, null, carpeta, Encoding.UTF8.GetBytes(t));
        var uno = await Adjunto("de uno");
        Assert.Equal(uno, await Adjunto("de uno"));
        Assert.NotEqual(uno, await Adjunto("de otro"));
        Assert.Equal(["factura", "factura (2)"], (await documentos.ListarAsync(Elena, new FiltroDocumentos(Carpeta: carpeta, Orden: "nombre"))).Documentos.Select(d => d.Nombre));
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => Adjunto("x", "programa.exe"));
        Assert.Equal(403, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => documentos.GuardarCopiaAsync(Elena, "a.txt", 6, "", [65]))).Estado);

        var almacen = s.GetRequiredService<AlmacenAdjuntos>();
        foreach (var ruta in await bd.DocumentoVersion.Where(v => v.IdDocumento == sitio.Id).Select(v => v.RutaFichero).Distinct().ToListAsync()) await almacen.BorrarAsync(ruta);
        await almacen.BorrarCarpetaAsync(ServicioDocumentos.Ruta(6, carpeta + " bis"));
        await almacen.BorrarCarpetaAsync(ServicioDocumentos.Ruta(3, carpeta));
    }

    [FactBd]
    public async Task Los_informes_se_guardan_y_las_ventas_no_cuentan_los_pedidos_cancelados()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var informes = s.GetRequiredService<ServicioInformes>();

        var pedidos = await informes.DetalleAsync(await informes.GenerarAsync(5, new("historial_pedidos", new(2026, 11, 1), new(2026, 11, 30))));
        Assert.Equal(3, pedidos.Informe.NumeroPedidos);
        Assert.Equal(74.29m, pedidos.Informe.TotalVentas);
        Assert.Equal(["1", "3", "10"], pedidos.Filas.Select(f => f.Clave));

        var ventas = await informes.DetalleAsync(await informes.GenerarAsync(5, new("historial_ventas", new(2026, 12, 1), new(2026, 12, 10))));
        Assert.Equal(5, ventas.Informe.NumeroPedidos);   // el 6 está cancelado
        Assert.NotEmpty(ventas.Filas);

        var (csv, nombre) = await informes.CsvAsync(pedidos.Informe.Id);
        var texto = Encoding.UTF8.GetString(csv);
        Assert.StartsWith("﻿Pedido;Fecha;Cliente;Estado;Total", texto);
        Assert.Contains("74,29", texto);
        Assert.EndsWith(".csv", nombre);
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => informes.GenerarAsync(5, new("historial_pedidos", new(2026, 12, 2), new(2026, 12, 1))));
    }

    [FactBd]
    public async Task Se_corrigen_los_datos_de_un_empleado_sin_repetir_dni_ni_usuario()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var empleados = s.GetRequiredService<ServicioEmpleados>();

        var dniRepetido = await Assert.ThrowsAsync<ExcepcionNegocio>(() =>
            empleados.EditarAsync(3, new DatosEmpleado("Carlos", "Vidal Ortiz", "44444444A", null, null, "carlos")));
        Assert.Equal(409, dniRepetido.Estado);
        var usuarioRepetido = await Assert.ThrowsAsync<ExcepcionNegocio>(() =>
            empleados.EditarAsync(3, new DatosEmpleado("Carlos", "Vidal Ortiz", "33333333P", null, null, "marta")));
        Assert.Equal(409, usuarioRepetido.Estado);
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => empleados.EditarAsync(3, new DatosEmpleado(" ", null, null, null, null, null)));

        await empleados.EditarAsync(3, new DatosEmpleado("Carlos", "Vidal Ortiz", "33333333P", "611 222 333", "Comercial senior", "carlos.vidal"));
        bd.ChangeTracker.Clear();
        var ficha = await empleados.FichaAsync(3);
        Assert.Equal("611 222 333", ficha.Datos.Telefono);
        Assert.Equal("Comercial senior", ficha.Empleado.Puesto);
        Assert.Equal("carlos.vidal", ficha.Empleado.Usuario);
    }

    [FactBd]
    public async Task Un_empleado_nuevo_recibe_la_plantilla_de_su_rol_y_tiene_que_cambiar_la_contrasena_provisional()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var empleados = s.GetRequiredService<ServicioEmpleados>();

        var id = await empleados.CrearAsync(Laura, new PeticionEmpleado("Nora", "Prueba", null, null, "nora.prueba", "nora", "Provisional1", 8, "Comercial"));
        var ficha = await empleados.FichaAsync(id);
        Assert.True(ficha.Empleado.DebeCambiarPassword);
        Assert.Equal("Ventas", ficha.Empleado.Departamento);
        Assert.All(ficha.Permisos, p => Assert.Equal(p.Plantilla, p.Nivel));
        var repetida = await Assert.ThrowsAsync<ExcepcionNegocio>(() =>
            empleados.CrearAsync(Laura, new PeticionEmpleado("Otra", null, null, null, "nora.prueba", null, "Provisional1", 8, null)));
        Assert.Equal(409, repetida.Estado);

        var auth = s.GetRequiredService<ServicioAutenticacion>();
        var login = await auth.IniciarSesionAsync(new PeticionLogin("nora", "Provisional1"));
        Assert.Equal("", login.TokenAcceso);
        Assert.NotNull(login.TokenCambioPassword);
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => auth.RestablecerAsync(new PeticionRestablecer(login.TokenCambioPassword!, "Provisional1")));
        await auth.RestablecerAsync(new PeticionRestablecer(login.TokenCambioPassword!, "MiClave2026"));
        var despues = await auth.IniciarSesionAsync(new PeticionLogin("nora", "MiClave2026"));
        Assert.NotEqual("", despues.TokenAcceso);
        Assert.Null(despues.TokenCambioPassword);

        await empleados.GuardarPermisosAsync(Laura, id, new PeticionPermisos([new("pedidos", "leer")]));
        Assert.Equal(["leer"], await bd.UsuarioPermiso.Where(p => p.IdUsuario == id).Select(p => p.Nivel).ToListAsync());
        var propia = await Assert.ThrowsAsync<ExcepcionNegocio>(() => empleados.GuardarPermisosAsync(Laura, Laura, new PeticionPermisos([])));
        Assert.Equal(403, propia.Estado);
    }

    [FactBd]
    public async Task La_oficina_responde_solicitudes_y_los_ajustes_mantienen_su_tipo()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();

        var solicitudes = s.GetRequiredService<ServicioSolicitudes>();
        var id = await solicitudes.CrearAsync(7, new PeticionSolicitud("incidencia", "Furgoneta", "Hace un ruido raro."));
        await solicitudes.EnCursoAsync(id);
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => solicitudes.ResponderAsync(Elena, id, new PeticionRespuesta(" ")));
        await solicitudes.ResponderAsync(Elena, id, new PeticionRespuesta("La llevamos al taller el lunes."));
        Assert.Contains(await solicitudes.BandejaAsync("incidencia", "respondida"), x => x.Id == id && x.De.StartsWith("Pedro"));
        Assert.True(await bd.Alerta.AnyAsync(a => a.IdUsuario == 7 && a.Tipo == "respuesta_solicitud"));
        var otra = await Assert.ThrowsAsync<ExcepcionNegocio>(() => solicitudes.ResponderAsync(Elena, id, new PeticionRespuesta("Otra")));
        Assert.Equal(409, otra.Estado);

        var ajustes = s.GetRequiredService<ServicioAjustes>();
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => ajustes.GuardarAsync(Laura, "dias_entrega", new PeticionAjuste("tres")));
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => ajustes.GuardarAsync(Laura, "dias_entrega", new PeticionAjuste("2.5")));
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => ajustes.GuardarAsync(Laura, "hora_inicio_reparto", new PeticionAjuste("8")));
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => ajustes.GuardarAsync(Laura, "departamento_alertas_stock", new PeticionAjuste("Marketing")));
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => ajustes.GuardarAsync(Laura, "simulador_activo", new PeticionAjuste("true")));
        await ajustes.GuardarAsync(Laura, "coste_envio_punto", new PeticionAjuste("3,25"));
        Assert.Equal("3.25", await bd.Configuracion.Where(c => c.Clave == "coste_envio_punto").Select(c => c.Valor).SingleAsync());
    }

    [FactBd]
    public async Task Las_pantallas_de_oficina_solo_se_abren_con_su_permiso()
    {
        var carlos = await api.ClienteDeAsync("carlos");
        var laura = await api.ClienteDeAsync("laura");
        var javier = await api.ClienteDeAsync("javier");
        foreach (var ruta in new[] { "/api/empleados", "/api/ajustes", "/api/caja-negra", "/api/documentos", "/api/informes", "/api/bandeja-solicitudes" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await carlos.GetAsync(ruta)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await laura.GetAsync(ruta)).StatusCode);
        }
        var informes = await javier.GetFromJsonAsync<List<InformeVista>>("/api/informes");
        var csv = await javier.GetAsync($"/api/informes/{informes![0].Id}/csv");
        Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        Assert.Equal("text/csv", csv.Content.Headers.ContentType?.MediaType);
        // Nadie se cambia sus propios permisos
        var propia = await laura.PutAsJsonAsync($"/api/empleados/{Laura}/permisos", new PeticionPermisos([]));
        Assert.Equal(HttpStatusCode.Forbidden, propia.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await carlos.PutAsJsonAsync($"/api/empleados/{Carlos}/activo", new { activo = false })).StatusCode);
    }
}

/// <summary>Factura escrita a mano: pedido entregado y albarán por detrás, totales bien calculados y PDF descargable.</summary>
public class FacturaManualTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    [FactBd]
    public async Task La_factura_manual_crea_pedido_y_albaran_y_se_descarga_en_pdf()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var facturas = s.GetRequiredService<AmaSon.Aplicacion.Administracion.ServicioFacturas>();
        const int Javier = 5, Cliente = 1, Elena = 6;

        var mala = await Assert.ThrowsAsync<ExcepcionNegocio>(() => facturas.CrearManualAsync(Javier,
            new(Cliente, "efectivo", [new("", 1, 10, null)], null)));
        Assert.Equal(400, mala.Estado);

        var id = await facturas.CrearManualAsync(Javier, new(Cliente, "efectivo",
            [new("Montaje de estanterías", 2, 30.005m, 21), new("Portes", 1, 10, 10)], null));
        var f = await bd.Factura.Include(x => x.IdAlbaranNavigation).ThenInclude(a => a.IdPedidoNavigation).FirstAsync(x => x.IdFactura == id);
        Assert.Equal(70.02m, f.BaseImponible);   // 2 × 30,01 + 10
        Assert.Equal(13.60m, f.Iva);             // 60,02 × 21 % + 10 × 10 %
        var conceptos = await facturas.BuscarConceptosAsync("Montaje");
        Assert.Contains(conceptos, c => c.Tipo == "anterior" && c.Concepto == "Montaje de estanterías" && c.Precio == 30.01m);
        Assert.Contains(await facturas.BuscarConceptosAsync("CAJ-S"), c => c.Tipo == "producto" && c.Detalle == "CAJ-S");
        Assert.Empty(await facturas.BuscarConceptosAsync("M"));
        Assert.Equal(83.62m, f.Total);
        Assert.Equal("entregado", f.IdAlbaranNavigation.IdPedidoNavigation.Estado);
        Assert.StartsWith("FAC-", f.Numero);

        var (pdf, nombre) = await facturas.PdfAsync(id);
        Assert.Equal(f.Numero + ".pdf", nombre);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));

        // Guardada dos veces en la misma carpeta: un solo documento, con dos versiones
        var documentos = s.GetRequiredService<ServicioDocumentos>();
        var carpeta = "Facturas " + Guid.NewGuid().ToString("N")[..6];
        var doc = await documentos.GuardarGeneradoAsync(Elena, f.Numero, "factura", null, carpeta, pdf, nombre);
        Assert.Equal(doc, await documentos.GuardarGeneradoAsync(Elena, f.Numero, "factura", null, carpeta, pdf, nombre));
        var guardado = await bd.Documento.AsNoTracking().SingleAsync(d => d.IdDocumento == doc);
        Assert.Equal(2, guardado.Version);
        Assert.Equal("factura", guardado.Tipo);
        Assert.Equal([f.Numero], (await documentos.ListarAsync(Elena, new FiltroDocumentos(Carpeta: carpeta))).Documentos.Select(d => d.Nombre));
        Assert.Equal("%PDF", Encoding.ASCII.GetString((await documentos.FicheroAsync(Elena, doc, null)).Contenido, 0, 4));
        await s.GetRequiredService<AlmacenAdjuntos>().BorrarAsync(guardado.RutaFichero);
    }
}
