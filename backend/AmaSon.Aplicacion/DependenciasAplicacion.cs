using AmaSon.Aplicacion.Autenticacion;
using AmaSon.Aplicacion.CajaNegra;
using AmaSon.Aplicacion.Permisos;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Aplicacion;

public static class DependenciasAplicacion
{
    public static IServiceCollection AddAplicacion(this IServiceCollection servicios, IConfiguration config)
    {
        servicios.AddInfraestructura(config);
        servicios.Configure<OpcionesJwt>(config.GetSection("Jwt"));
        servicios.AddSingleton<IPasswordHasher<Usuario>, Autenticacion.HasherCompatible>();
        servicios.AddSingleton<ServicioTokens>();
        servicios.AddSingleton<ServicioCajaNegra>();
        servicios.AddScoped<ServicioPermisos>();
        servicios.AddScoped<ServicioAutenticacion>();
        servicios.AddScoped<Registro.ServicioRegistro>();
        servicios.AddScoped<Registro.ServicioMisDatos>();
        servicios.AddScoped<Seguimiento.ServicioSeguimiento>();
        servicios.AddScoped<Publico.ServicioPublico>();
        servicios.AddScoped<Reclamaciones.ServicioReclamaciones>();
        servicios.AddSingleton<Logistica.EstadoSeguimiento>();
        servicios.AddScoped<Logistica.ServicioPosiciones>();
        servicios.AddScoped<Logistica.ServicioSimulador>();
        servicios.AddScoped<Logistica.ServicioMapa>();
        servicios.AddScoped<Logistica.ServicioRutas>();
        servicios.AddScoped<Logistica.ServicioFlota>();
        servicios.AddScoped<Logistica.ServicioReparto>();
        servicios.AddScoped<Logistica.ServicioEnviosLogistica>();
        servicios.AddScoped<Logistica.ServicioRepartidores>();
        servicios.AddScoped<Logistica.ServicioEmpresasCliente>();
        servicios.AddScoped<Logistica.ServicioDevoluciones>();
        servicios.AddScoped<Logistica.AvisoPuntoRecogida>();
        servicios.AddScoped<Solicitudes.ServicioSolicitudes>();
        servicios.AddScoped<Colaboradores.ServicioPunto>();
        servicios.AddScoped<Colaboradores.ServicioEmpresa>();
        servicios.AddScoped<Colaboradores.ServicioAltaPuntos>();
        servicios.AddScoped<Oficina.ServicioDocumentos>();
        servicios.AddScoped<Oficina.ServicioArchivado>();
        servicios.AddScoped<Oficina.ServicioInformes>();
        servicios.AddScoped<Oficina.ServicioEmpleados>();
        servicios.AddScoped<Oficina.ServicioAjustes>();
        servicios.AddScoped<Correo.ServicioDestinatarios>();
        servicios.AddScoped<Correo.ServicioCorreo>();
        servicios.AddScoped<Correo.ServicioListaConfianza>();
        servicios.AddScoped<Correo.ServicioRecepcion>();
        servicios.AddScoped<Contenidos.ServicioTextos>();
        servicios.AddScoped<Tienda.ServicioCatalogo>();
        servicios.AddScoped<Tienda.ServicioCarrito>();
        servicios.AddScoped<Tienda.ServicioPedidos>();
        servicios.AddScoped<Tienda.ServicioEnvios>();
        servicios.AddScoped<Marketplace.ServicioVendedores>();
        servicios.AddScoped<Marketplace.ServicioMarketplace>();
        servicios.AddScoped<Tienda.ServicioAvisos>();
        servicios.AddScoped<Marketplace.ServicioProductosVendedor>();
        servicios.AddScoped<Comun.BuzonEmpresa>();
        servicios.AddScoped<Comun.CorreoSistema>();
        servicios.AddScoped<Administracion.ServicioPanel>();
        servicios.AddScoped<Administracion.ServicioPedidosAdmin>();
        servicios.AddScoped<Administracion.ServicioFacturas>();
        servicios.AddScoped<Administracion.ServicioRecibos>();
        servicios.AddScoped<Administracion.ServicioComisiones>();
        servicios.AddScoped<Administracion.ServicioFichas>();
        servicios.AddScoped<Administracion.ServicioProductosAdmin>();
        return servicios;
    }
}
