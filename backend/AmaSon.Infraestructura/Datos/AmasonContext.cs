using System;
using System.Collections.Generic;
using AmaSon.Dominio.Entidades;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Infraestructura.Datos;

public partial class AmasonContext : DbContext
{
    public AmasonContext(DbContextOptions<AmasonContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Adjunto> Adjunto { get; set; }

    public virtual DbSet<Albaran> Albaran { get; set; }

    public virtual DbSet<Alerta> Alerta { get; set; }

    public virtual DbSet<Almacen> Almacen { get; set; }

    public virtual DbSet<AusenciaEmpleado> AusenciaEmpleado { get; set; }

    public virtual DbSet<Carrito> Carrito { get; set; }

    public virtual DbSet<Categoria> Categoria { get; set; }

    public virtual DbSet<Cliente> Cliente { get; set; }

    public virtual DbSet<ClienteFormaPago> ClienteFormaPago { get; set; }

    public virtual DbSet<Comision> Comision { get; set; }

    public virtual DbSet<Compra> Compra { get; set; }

    public virtual DbSet<Configuracion> Configuracion { get; set; }

    public virtual DbSet<ContactoExterno> ContactoExterno { get; set; }

    public virtual DbSet<ContenidoHistorial> ContenidoHistorial { get; set; }

    public virtual DbSet<CuentaCorreo> CuentaCorreo { get; set; }

    public virtual DbSet<Departamento> Departamento { get; set; }

    public virtual DbSet<Devolucion> Devolucion { get; set; }

    public virtual DbSet<Direccion> Direccion { get; set; }

    public virtual DbSet<Documento> Documento { get; set; }

    public virtual DbSet<DocumentoPermiso> DocumentoPermiso { get; set; }

    public virtual DbSet<DocumentoVersion> DocumentoVersion { get; set; }

    public virtual DbSet<Empleado> Empleado { get; set; }

    public virtual DbSet<Empresa> Empresa { get; set; }

    public virtual DbSet<EventoSeguimiento> EventoSeguimiento { get; set; }

    public virtual DbSet<Factura> Factura { get; set; }

    public virtual DbSet<Idioma> Idioma { get; set; }

    public virtual DbSet<Imagen> Imagen { get; set; }

    public virtual DbSet<ImagenProducto> ImagenProducto { get; set; }

    public virtual DbSet<ImagenTraduccion> ImagenTraduccion { get; set; }

    public virtual DbSet<IncidenciaPaquete> IncidenciaPaquete { get; set; }

    public virtual DbSet<Informe> Informe { get; set; }

    public virtual DbSet<LineaAlbaran> LineaAlbaran { get; set; }

    public virtual DbSet<LineaCarrito> LineaCarrito { get; set; }

    public virtual DbSet<LineaCompra> LineaCompra { get; set; }

    public virtual DbSet<LineaFactura> LineaFactura { get; set; }

    public virtual DbSet<LineaPedido> LineaPedido { get; set; }

    public virtual DbSet<MantenimientoVehiculo> MantenimientoVehiculo { get; set; }

    public virtual DbSet<ManualSeccion> ManualSeccion { get; set; }

    public virtual DbSet<ManualSeccionImagen> ManualSeccionImagen { get; set; }

    public virtual DbSet<ManualSeccionTraduccion> ManualSeccionTraduccion { get; set; }

    public virtual DbSet<ManualVersion> ManualVersion { get; set; }

    public virtual DbSet<Mensaje> Mensaje { get; set; }

    public virtual DbSet<MensajeDestinatario> MensajeDestinatario { get; set; }

    public virtual DbSet<MensajeRetenido> MensajeRetenido { get; set; }

    public virtual DbSet<MovimientoStock> MovimientoStock { get; set; }

    public virtual DbSet<NotificacionEmail> NotificacionEmail { get; set; }

    public virtual DbSet<Pago> Pago { get; set; }

    public virtual DbSet<Pantalla> Pantalla { get; set; }

    public virtual DbSet<Paquete> Paquete { get; set; }

    public virtual DbSet<Pedido> Pedido { get; set; }

    public virtual DbSet<Permiso> Permiso { get; set; }

    public virtual DbSet<PosicionVehiculo> PosicionVehiculo { get; set; }

    public virtual DbSet<Producto> Producto { get; set; }

    public virtual DbSet<Proveedor> Proveedor { get; set; }

    public virtual DbSet<PuntoColaborador> PuntoColaborador { get; set; }

    public virtual DbSet<Reclamacion> Reclamacion { get; set; }

    public virtual DbSet<ReclamacionSeguimiento> ReclamacionSeguimiento { get; set; }

    public virtual DbSet<RegistroActividad> RegistroActividad { get; set; }

    public virtual DbSet<Resena> Resena { get; set; }

    public virtual DbSet<Rol> Rol { get; set; }

    public virtual DbSet<RolPermiso> RolPermiso { get; set; }

    public virtual DbSet<Ruta> Ruta { get; set; }

    public virtual DbSet<Servicio> Servicio { get; set; }

    public virtual DbSet<Solicitud> Solicitud { get; set; }

    public virtual DbSet<Tarifa> Tarifa { get; set; }

    public virtual DbSet<Texto> Texto { get; set; }

    public virtual DbSet<TextoTraduccion> TextoTraduccion { get; set; }

    public virtual DbSet<TokenUsuario> TokenUsuario { get; set; }

    public virtual DbSet<TransaccionRedsys> TransaccionRedsys { get; set; }

    public virtual DbSet<Usuario> Usuario { get; set; }

    public virtual DbSet<UsuarioPermiso> UsuarioPermiso { get; set; }

    public virtual DbSet<VContenidoPendiente> VContenidoPendiente { get; set; }

    public virtual DbSet<VTexto> VTexto { get; set; }

    public virtual DbSet<Vehiculo> Vehiculo { get; set; }

    public virtual DbSet<Vendedor> Vendedor { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
            .UseCollation("utf8mb4_spanish_ci")
            .HasCharSet("utf8mb4");

        modelBuilder.Entity<Adjunto>(entity =>
        {
            entity.HasKey(e => e.IdAdjunto).HasName("PRIMARY");

            entity.ToTable("adjunto");

            entity.HasIndex(e => e.IdMensaje, "fk_adjunto_mensaje");

            entity.HasIndex(e => e.IdMensajeRetenido, "fk_adjunto_retenido");

            entity.HasIndex(e => e.IdSolicitud, "fk_adjunto_solicitud");

            entity.Property(e => e.IdAdjunto).HasColumnName("id_adjunto");
            entity.Property(e => e.IdMensaje).HasColumnName("id_mensaje");
            entity.Property(e => e.IdMensajeRetenido).HasColumnName("id_mensaje_retenido");
            entity.Property(e => e.IdSolicitud).HasColumnName("id_solicitud");
            entity.Property(e => e.NombreFichero)
                .HasMaxLength(150)
                .HasColumnName("nombre_fichero");
            entity.Property(e => e.RutaFichero)
                .HasMaxLength(255)
                .HasColumnName("ruta_fichero");
            entity.Property(e => e.TamanoBytes).HasColumnName("tamano_bytes");
            entity.Property(e => e.TipoMime)
                .HasMaxLength(100)
                .HasColumnName("tipo_mime");

            entity.HasOne(d => d.IdMensajeNavigation).WithMany(p => p.Adjunto)
                .HasForeignKey(d => d.IdMensaje)
                .HasConstraintName("fk_adjunto_mensaje");

            entity.HasOne(d => d.IdMensajeRetenidoNavigation).WithMany(p => p.Adjunto)
                .HasForeignKey(d => d.IdMensajeRetenido)
                .HasConstraintName("fk_adjunto_retenido");

            entity.HasOne(d => d.IdSolicitudNavigation).WithMany(p => p.Adjunto)
                .HasForeignKey(d => d.IdSolicitud)
                .HasConstraintName("fk_adjunto_solicitud");
        });

        modelBuilder.Entity<Albaran>(entity =>
        {
            entity.HasKey(e => e.IdAlbaran).HasName("PRIMARY");

            entity.ToTable("albaran");

            entity.HasIndex(e => e.IdPedido, "fk_albaran_pedido");

            entity.HasIndex(e => e.Numero, "numero").IsUnique();

            entity.Property(e => e.IdAlbaran).HasColumnName("id_albaran");
            entity.Property(e => e.Fecha).HasColumnName("fecha");
            entity.Property(e => e.IdPedido).HasColumnName("id_pedido");
            entity.Property(e => e.Numero)
                .HasMaxLength(20)
                .HasColumnName("numero");
            entity.Property(e => e.Observaciones)
                .HasColumnType("text")
                .HasColumnName("observaciones");

            entity.HasOne(d => d.IdPedidoNavigation).WithMany(p => p.Albaran)
                .HasForeignKey(d => d.IdPedido)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_albaran_pedido");
        });

        modelBuilder.Entity<Alerta>(entity =>
        {
            entity.HasKey(e => e.IdAlerta).HasName("PRIMARY");

            entity.ToTable("alerta");

            entity.HasIndex(e => e.IdDepartamento, "fk_alerta_departamento");

            entity.HasIndex(e => e.IdPaquete, "fk_alerta_paquete");

            entity.HasIndex(e => e.IdReclamacion, "fk_alerta_reclamacion");

            entity.HasIndex(e => new { e.IdUsuario, e.Leida }, "idx_alerta_usuario_leida");

            entity.Property(e => e.IdAlerta).HasColumnName("id_alerta");
            entity.Property(e => e.ClaveTexto)
                .HasMaxLength(150)
                .HasColumnName("clave_texto");
            entity.Property(e => e.Fecha)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha");
            entity.Property(e => e.IdDepartamento).HasColumnName("id_departamento");
            entity.Property(e => e.IdPaquete).HasColumnName("id_paquete");
            entity.Property(e => e.IdReclamacion).HasColumnName("id_reclamacion");
            entity.Property(e => e.IdUsuario).HasColumnName("id_usuario");
            entity.Property(e => e.Leida).HasColumnName("leida");
            entity.Property(e => e.Mensaje)
                .HasMaxLength(255)
                .HasColumnName("mensaje");
            entity.Property(e => e.Parametros)
                .HasColumnType("json")
                .HasColumnName("parametros");
            entity.Property(e => e.Tipo)
                .HasColumnType("enum('stock_bajo','factura_pendiente','cambio_datos','desvio_ruta','cambio_estado_paquete','pedido_cancelado','respuesta_solicitud','incidencia_paquete','paquete_sin_recoger','contacto_pendiente','reclamacion_nueva','reclamacion_vencida')")
                .HasColumnName("tipo");

            entity.HasOne(d => d.IdDepartamentoNavigation).WithMany(p => p.Alerta)
                .HasForeignKey(d => d.IdDepartamento)
                .HasConstraintName("fk_alerta_departamento");

            entity.HasOne(d => d.IdPaqueteNavigation).WithMany(p => p.Alerta)
                .HasForeignKey(d => d.IdPaquete)
                .HasConstraintName("fk_alerta_paquete");

            entity.HasOne(d => d.IdReclamacionNavigation).WithMany(p => p.Alerta)
                .HasForeignKey(d => d.IdReclamacion)
                .HasConstraintName("fk_alerta_reclamacion");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.Alerta)
                .HasForeignKey(d => d.IdUsuario)
                .HasConstraintName("fk_alerta_usuario");
        });

        modelBuilder.Entity<Almacen>(entity =>
        {
            entity.HasKey(e => e.IdAlmacen).HasName("PRIMARY");

            entity.ToTable("almacen");

            entity.HasIndex(e => e.Nombre, "nombre").IsUnique();

            entity.Property(e => e.IdAlmacen).HasColumnName("id_almacen");
            entity.Property(e => e.Activo)
                .IsRequired()
                .HasDefaultValueSql("'1'")
                .HasColumnName("activo");
            entity.Property(e => e.Ciudad)
                .HasMaxLength(100)
                .HasColumnName("ciudad");
            entity.Property(e => e.CodigoPostal)
                .HasMaxLength(5)
                .HasColumnName("codigo_postal");
            entity.Property(e => e.Direccion)
                .HasMaxLength(255)
                .HasColumnName("direccion");
            entity.Property(e => e.Latitud)
                .HasPrecision(9, 6)
                .HasColumnName("latitud");
            entity.Property(e => e.Longitud)
                .HasPrecision(9, 6)
                .HasColumnName("longitud");
            entity.Property(e => e.Nombre)
                .HasMaxLength(100)
                .HasColumnName("nombre");
        });

        modelBuilder.Entity<AusenciaEmpleado>(entity =>
        {
            entity.HasKey(e => e.IdAusenciaEmpleado).HasName("PRIMARY");

            entity.ToTable("ausencia_empleado");

            entity.HasIndex(e => e.IdUsuario, "fk_ausencia_empleado");

            entity.HasIndex(e => e.RegistradoPor, "fk_ausencia_registrado");

            entity.Property(e => e.IdAusenciaEmpleado).HasColumnName("id_ausencia_empleado");
            entity.Property(e => e.FechaFin).HasColumnName("fecha_fin");
            entity.Property(e => e.FechaInicio).HasColumnName("fecha_inicio");
            entity.Property(e => e.IdUsuario).HasColumnName("id_usuario");
            entity.Property(e => e.Motivo)
                .HasMaxLength(255)
                .HasColumnName("motivo");
            entity.Property(e => e.RegistradoPor).HasColumnName("registrado_por");
            entity.Property(e => e.Tipo)
                .HasColumnType("enum('baja','vacaciones','permiso')")
                .HasColumnName("tipo");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.AusenciaEmpleadoIdUsuarioNavigation)
                .HasForeignKey(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_ausencia_empleado");

            entity.HasOne(d => d.RegistradoPorNavigation).WithMany(p => p.AusenciaEmpleadoRegistradoPorNavigation)
                .HasForeignKey(d => d.RegistradoPor)
                .HasConstraintName("fk_ausencia_registrado");
        });

        modelBuilder.Entity<Carrito>(entity =>
        {
            entity.HasKey(e => e.IdCarrito).HasName("PRIMARY");

            entity.ToTable("carrito");

            entity.HasIndex(e => e.IdCliente, "id_cliente").IsUnique();

            entity.Property(e => e.IdCarrito).HasColumnName("id_carrito");
            entity.Property(e => e.FechaModificacion)
                .ValueGeneratedOnAddOrUpdate()
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_modificacion");
            entity.Property(e => e.IdCliente).HasColumnName("id_cliente");

            entity.HasOne(d => d.IdClienteNavigation).WithOne(p => p.Carrito)
                .HasForeignKey<Carrito>(d => d.IdCliente)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_carrito_cliente");
        });

        modelBuilder.Entity<Categoria>(entity =>
        {
            entity.HasKey(e => e.IdCategoria).HasName("PRIMARY");

            entity.ToTable("categoria");

            entity.HasIndex(e => e.Nombre, "nombre").IsUnique();

            entity.Property(e => e.IdCategoria).HasColumnName("id_categoria");
            entity.Property(e => e.Nombre)
                .HasMaxLength(50)
                .HasColumnName("nombre");
        });

        modelBuilder.Entity<Cliente>(entity =>
        {
            entity.HasKey(e => e.IdCliente).HasName("PRIMARY");

            entity.ToTable("cliente");

            entity.HasIndex(e => e.IdUsuario, "id_usuario").IsUnique();

            entity.HasIndex(e => e.NifCif, "nif_cif").IsUnique();

            entity.Property(e => e.IdCliente).HasColumnName("id_cliente");
            entity.Property(e => e.Activo)
                .IsRequired()
                .HasDefaultValueSql("'1'")
                .HasColumnName("activo");
            entity.Property(e => e.Ciudad)
                .HasMaxLength(100)
                .HasColumnName("ciudad");
            entity.Property(e => e.CodigoPostal)
                .HasMaxLength(5)
                .HasColumnName("codigo_postal");
            entity.Property(e => e.DiaCobro).HasColumnName("dia_cobro");
            entity.Property(e => e.Iban)
                .HasMaxLength(34)
                .HasColumnName("iban");
            entity.Property(e => e.FechaMandato).HasColumnName("fecha_mandato");
            entity.Property(e => e.Direccion)
                .HasMaxLength(255)
                .HasColumnName("direccion");
            entity.Property(e => e.Email)
                .HasMaxLength(150)
                .HasColumnName("email");
            entity.Property(e => e.Especial).HasColumnName("especial");
            entity.Property(e => e.FechaAlta)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_alta");
            entity.Property(e => e.IdUsuario).HasColumnName("id_usuario");
            entity.Property(e => e.ModalidadPago)
                .HasDefaultValueSql("'inmediato'")
                .HasColumnType("enum('inmediato','acumulado')")
                .HasColumnName("modalidad_pago");
            entity.Property(e => e.NifCif)
                .HasMaxLength(9)
                .HasColumnName("nif_cif");
            entity.Property(e => e.Nombre)
                .HasMaxLength(150)
                .HasColumnName("nombre");
            entity.Property(e => e.Telefono)
                .HasMaxLength(20)
                .HasColumnName("telefono");
            entity.Property(e => e.Tipo)
                .HasColumnType("enum('particular','empresa')")
                .HasColumnName("tipo");

            entity.HasOne(d => d.IdUsuarioNavigation).WithOne(p => p.Cliente)
                .HasForeignKey<Cliente>(d => d.IdUsuario)
                .HasConstraintName("fk_cliente_usuario");
        });

        modelBuilder.Entity<ClienteFormaPago>(entity =>
        {
            entity.HasKey(e => new { e.IdCliente, e.FormaPago })
                .HasName("PRIMARY")
                .HasAnnotation("MySql:IndexPrefixLength", new[] { 0, 0 });

            entity.ToTable("cliente_forma_pago");

            entity.HasIndex(e => e.AutorizadoPor, "fk_formapago_autorizado");

            entity.Property(e => e.IdCliente).HasColumnName("id_cliente");
            entity.Property(e => e.FormaPago)
                .HasColumnType("enum('plazos','fecha_indicada','fraccionado')")
                .HasColumnName("forma_pago");
            entity.Property(e => e.AutorizadoPor).HasColumnName("autorizado_por");
            entity.Property(e => e.FechaAutorizacion)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_autorizacion");

            entity.HasOne(d => d.AutorizadoPorNavigation).WithMany(p => p.ClienteFormaPago)
                .HasForeignKey(d => d.AutorizadoPor)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_formapago_autorizado");

            entity.HasOne(d => d.IdClienteNavigation).WithMany(p => p.ClienteFormaPago)
                .HasForeignKey(d => d.IdCliente)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_formapago_cliente");
        });

        modelBuilder.Entity<Comision>(entity =>
        {
            entity.HasKey(e => e.IdComision).HasName("PRIMARY");

            entity.ToTable("comision");

            entity.HasIndex(e => e.IdPaquete, "fk_comision_paquete");

            entity.HasIndex(e => e.IdPunto, "fk_comision_punto");

            entity.Property(e => e.IdComision).HasColumnName("id_comision");
            entity.Property(e => e.Fecha).HasColumnName("fecha");
            entity.Property(e => e.IdPaquete).HasColumnName("id_paquete");
            entity.Property(e => e.IdPunto).HasColumnName("id_punto");
            entity.Property(e => e.Importe)
                .HasPrecision(10, 2)
                .HasColumnName("importe");
            entity.Property(e => e.Pagada).HasColumnName("pagada");

            entity.HasOne(d => d.IdPaqueteNavigation).WithMany(p => p.Comision)
                .HasForeignKey(d => d.IdPaquete)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_comision_paquete");

            entity.HasOne(d => d.IdPuntoNavigation).WithMany(p => p.Comision)
                .HasForeignKey(d => d.IdPunto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_comision_punto");
        });

        modelBuilder.Entity<Compra>(entity =>
        {
            entity.HasKey(e => e.IdCompra).HasName("PRIMARY");

            entity.ToTable("compra");

            entity.HasIndex(e => e.IdProveedor, "fk_compra_proveedor");

            entity.HasIndex(e => e.RegistradoPor, "fk_compra_registrado");

            entity.HasIndex(e => e.Numero, "numero").IsUnique();

            entity.Property(e => e.IdCompra).HasColumnName("id_compra");
            entity.Property(e => e.Estado)
                .HasDefaultValueSql("'borrador'")
                .HasColumnType("enum('borrador','enviada','recibida','cancelada')")
                .HasColumnName("estado");
            entity.Property(e => e.Fecha)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha");
            entity.Property(e => e.FechaPrevista).HasColumnName("fecha_prevista");
            entity.Property(e => e.FechaRecepcion)
                .HasColumnType("datetime")
                .HasColumnName("fecha_recepcion");
            entity.Property(e => e.IdProveedor).HasColumnName("id_proveedor");
            entity.Property(e => e.Impuestos)
                .HasPrecision(10, 2)
                .HasColumnName("impuestos");
            entity.Property(e => e.Numero)
                .HasMaxLength(20)
                .HasColumnName("numero");
            entity.Property(e => e.Observaciones)
                .HasColumnType("text")
                .HasColumnName("observaciones");
            entity.Property(e => e.RegistradoPor).HasColumnName("registrado_por");
            entity.Property(e => e.Subtotal)
                .HasPrecision(10, 2)
                .HasColumnName("subtotal");
            entity.Property(e => e.Total)
                .HasPrecision(10, 2)
                .HasColumnName("total");

            entity.HasOne(d => d.IdProveedorNavigation).WithMany(p => p.Compra)
                .HasForeignKey(d => d.IdProveedor)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_compra_proveedor");

            entity.HasOne(d => d.RegistradoPorNavigation).WithMany(p => p.Compra)
                .HasForeignKey(d => d.RegistradoPor)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_compra_registrado");
        });

        modelBuilder.Entity<Configuracion>(entity =>
        {
            entity.HasKey(e => e.IdConfiguracion).HasName("PRIMARY");

            entity.ToTable("configuracion");

            entity.HasIndex(e => e.Clave, "clave").IsUnique();

            entity.HasIndex(e => e.ModificadoPor, "fk_configuracion_usuario");

            entity.Property(e => e.IdConfiguracion).HasColumnName("id_configuracion");
            entity.Property(e => e.Clave)
                .HasMaxLength(50)
                .HasColumnName("clave");
            entity.Property(e => e.Descripcion)
                .HasMaxLength(255)
                .HasColumnName("descripcion");
            entity.Property(e => e.FechaModificacion)
                .ValueGeneratedOnAddOrUpdate()
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_modificacion");
            entity.Property(e => e.ModificadoPor).HasColumnName("modificado_por");
            entity.Property(e => e.Valor)
                .HasMaxLength(255)
                .HasColumnName("valor");

            entity.HasOne(d => d.ModificadoPorNavigation).WithMany(p => p.Configuracion)
                .HasForeignKey(d => d.ModificadoPor)
                .HasConstraintName("fk_configuracion_usuario");
        });

        modelBuilder.Entity<ContactoExterno>(entity =>
        {
            entity.HasKey(e => e.IdContactoExterno).HasName("PRIMARY");

            entity.ToTable("contacto_externo");

            entity.HasIndex(e => e.IdCliente, "fk_contacto_cliente");

            entity.HasIndex(e => e.RevisadoPor, "fk_contacto_revisado");

            entity.HasIndex(e => e.SolicitadoPor, "fk_contacto_solicitado");

            entity.HasIndex(e => e.IdUsuario, "fk_contacto_usuario");

            entity.HasIndex(e => e.Estado, "idx_contacto_estado");

            entity.HasIndex(e => e.EmailBase, "uq_contacto_email_base").IsUnique();

            entity.Property(e => e.IdContactoExterno).HasColumnName("id_contacto_externo");
            entity.Property(e => e.Email)
                .HasMaxLength(150)
                .HasColumnName("email");
            entity.Property(e => e.EmailBase)
                .HasMaxLength(150)
                .HasComputedColumnSql("if((lower(substring_index(trim(`email`),_utf8mb4'@',-(1))) in (_utf8mb4'gmail.com',_utf8mb4'googlemail.com')),concat(replace(lower(substring_index(substring_index(trim(`email`),_utf8mb4'@',1),_utf8mb4'+',1)),_utf8mb4'.',_utf8mb4''),_utf8mb4'@gmail.com'),lower(concat(substring_index(substring_index(trim(`email`),_utf8mb4'@',1),_utf8mb4'+',1),_utf8mb4'@',substring_index(trim(`email`),_utf8mb4'@',-(1)))))", true)
                .HasColumnName("email_base");
            entity.Property(e => e.Estado)
                .HasDefaultValueSql("'pendiente'")
                .HasColumnType("enum('pendiente','aprobado','rechazado','revocado')")
                .HasColumnName("estado");
            entity.Property(e => e.FechaAlta)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_alta");
            entity.Property(e => e.FechaRevision)
                .HasColumnType("datetime")
                .HasColumnName("fecha_revision");
            entity.Property(e => e.IdCliente).HasColumnName("id_cliente");
            entity.Property(e => e.IdUsuario).HasColumnName("id_usuario");
            entity.Property(e => e.Motivo)
                .HasMaxLength(255)
                .HasColumnName("motivo");
            entity.Property(e => e.Nombre)
                .HasMaxLength(150)
                .HasColumnName("nombre");
            entity.Property(e => e.Origen)
                .HasColumnType("enum('correo_recibido','punto_recogida','cliente','manual','solicitud_empleado')")
                .HasColumnName("origen");
            entity.Property(e => e.RevisadoPor).HasColumnName("revisado_por");
            entity.Property(e => e.SolicitadoPor).HasColumnName("solicitado_por");

            entity.HasOne(d => d.IdClienteNavigation).WithMany(p => p.ContactoExterno)
                .HasForeignKey(d => d.IdCliente)
                .HasConstraintName("fk_contacto_cliente");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.ContactoExterno)
                .HasForeignKey(d => d.IdUsuario)
                .HasConstraintName("fk_contacto_usuario");

            entity.HasOne(d => d.RevisadoPorNavigation).WithMany(p => p.ContactoExternoRevisadoPorNavigation)
                .HasForeignKey(d => d.RevisadoPor)
                .HasConstraintName("fk_contacto_revisado");

            entity.HasOne(d => d.SolicitadoPorNavigation).WithMany(p => p.ContactoExternoSolicitadoPorNavigation)
                .HasForeignKey(d => d.SolicitadoPor)
                .HasConstraintName("fk_contacto_solicitado");
        });

        modelBuilder.Entity<ContenidoHistorial>(entity =>
        {
            entity.HasKey(e => e.IdContenidoHistorial).HasName("PRIMARY");

            entity.ToTable("contenido_historial");

            entity.HasIndex(e => e.IdIdioma, "fk_conthist_idioma");

            entity.HasIndex(e => e.IdImagen, "fk_conthist_imagen");

            entity.HasIndex(e => e.IdTexto, "fk_conthist_texto");

            entity.HasIndex(e => e.IdUsuario, "fk_conthist_usuario");

            entity.HasIndex(e => e.Fecha, "idx_conthist_fecha");

            entity.Property(e => e.IdContenidoHistorial).HasColumnName("id_contenido_historial");
            entity.Property(e => e.Campo)
                .HasMaxLength(50)
                .HasColumnName("campo");
            entity.Property(e => e.Fecha)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha");
            entity.Property(e => e.IdIdioma).HasColumnName("id_idioma");
            entity.Property(e => e.IdImagen).HasColumnName("id_imagen");
            entity.Property(e => e.IdTexto).HasColumnName("id_texto");
            entity.Property(e => e.IdUsuario).HasColumnName("id_usuario");
            entity.Property(e => e.ValorAnterior)
                .HasColumnType("text")
                .HasColumnName("valor_anterior");
            entity.Property(e => e.ValorNuevo)
                .HasColumnType("text")
                .HasColumnName("valor_nuevo");

            entity.HasOne(d => d.IdIdiomaNavigation).WithMany(p => p.ContenidoHistorial)
                .HasForeignKey(d => d.IdIdioma)
                .HasConstraintName("fk_conthist_idioma");

            entity.HasOne(d => d.IdImagenNavigation).WithMany(p => p.ContenidoHistorial)
                .HasForeignKey(d => d.IdImagen)
                .HasConstraintName("fk_conthist_imagen");

            entity.HasOne(d => d.IdTextoNavigation).WithMany(p => p.ContenidoHistorial)
                .HasForeignKey(d => d.IdTexto)
                .HasConstraintName("fk_conthist_texto");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.ContenidoHistorial)
                .HasForeignKey(d => d.IdUsuario)
                .HasConstraintName("fk_conthist_usuario");
        });

        modelBuilder.Entity<CuentaCorreo>(entity =>
        {
            entity.HasKey(e => e.IdCuentaCorreo).HasName("PRIMARY");

            entity.ToTable("cuenta_correo");

            entity.HasIndex(e => e.ActivaUnica, "uq_cuenta_correo_activa").IsUnique();

            entity.HasIndex(e => e.EmailBase, "uq_cuenta_correo_email_base").IsUnique();

            entity.Property(e => e.IdCuentaCorreo).HasColumnName("id_cuenta_correo");
            entity.Property(e => e.Activa)
                .IsRequired()
                .HasDefaultValueSql("'1'")
                .HasColumnName("activa");
            entity.Property(e => e.ActivaUnica)
                .HasComputedColumnSql("if(`activa`,1,NULL)", true)
                .HasColumnName("activa_unica");
            entity.Property(e => e.Email)
                .HasMaxLength(150)
                .HasColumnName("email");
            entity.Property(e => e.EmailBase)
                .HasMaxLength(150)
                .HasComputedColumnSql("if((lower(substring_index(trim(`email`),_utf8mb4'@',-(1))) in (_utf8mb4'gmail.com',_utf8mb4'googlemail.com')),concat(replace(lower(substring_index(substring_index(trim(`email`),_utf8mb4'@',1),_utf8mb4'+',1)),_utf8mb4'.',_utf8mb4''),_utf8mb4'@gmail.com'),lower(concat(substring_index(substring_index(trim(`email`),_utf8mb4'@',1),_utf8mb4'+',1),_utf8mb4'@',substring_index(trim(`email`),_utf8mb4'@',-(1)))))", true)
                .HasColumnName("email_base");
            entity.Property(e => e.UidValidityImap).HasColumnName("uid_validity_imap");
            entity.Property(e => e.UltimaSincronizacion)
                .HasColumnType("datetime")
                .HasColumnName("ultima_sincronizacion");
            entity.Property(e => e.UltimoUidImap).HasColumnName("ultimo_uid_imap");
        });

        modelBuilder.Entity<Departamento>(entity =>
        {
            entity.HasKey(e => e.IdDepartamento).HasName("PRIMARY");

            entity.ToTable("departamento");

            entity.HasIndex(e => e.Nombre, "nombre").IsUnique();

            entity.Property(e => e.IdDepartamento).HasColumnName("id_departamento");
            entity.Property(e => e.Descripcion)
                .HasMaxLength(255)
                .HasColumnName("descripcion");
            entity.Property(e => e.Nombre)
                .HasMaxLength(50)
                .HasColumnName("nombre");
        });

        modelBuilder.Entity<Devolucion>(entity =>
        {
            entity.HasKey(e => e.IdDevolucion).HasName("PRIMARY");

            entity.ToTable("devolucion");

            entity.HasIndex(e => e.IdPaquete, "fk_devolucion_paquete");

            entity.HasIndex(e => e.IdPunto, "fk_devolucion_punto");

            entity.HasIndex(e => e.ReembolsadoPor, "fk_devolucion_reembolsado");

            entity.HasIndex(e => e.IdRuta, "fk_devolucion_ruta");

            entity.Property(e => e.IdDevolucion).HasColumnName("id_devolucion");
            entity.Property(e => e.Estado)
                .HasDefaultValueSql("'pendiente'")
                .HasColumnType("enum('pendiente','recogida','recibida','reembolsada')")
                .HasColumnName("estado");
            entity.Property(e => e.FechaReembolso)
                .HasColumnType("datetime")
                .HasColumnName("fecha_reembolso");
            entity.Property(e => e.FechaSolicitud)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_solicitud");
            entity.Property(e => e.IdPaquete).HasColumnName("id_paquete");
            entity.Property(e => e.IdPunto).HasColumnName("id_punto");
            entity.Property(e => e.IdRuta).HasColumnName("id_ruta");
            entity.Property(e => e.Importe)
                .HasPrecision(10, 2)
                .HasColumnName("importe");
            entity.Property(e => e.ImporteReembolso)
                .HasPrecision(10, 2)
                .HasColumnName("importe_reembolso");
            entity.Property(e => e.Motivo)
                .HasMaxLength(255)
                .HasColumnName("motivo");
            entity.Property(e => e.OrdenRuta).HasColumnName("orden_ruta");
            entity.Property(e => e.ReembolsadoPor).HasColumnName("reembolsado_por");

            entity.HasOne(d => d.IdPaqueteNavigation).WithMany(p => p.Devolucion)
                .HasForeignKey(d => d.IdPaquete)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_devolucion_paquete");

            entity.HasOne(d => d.IdPuntoNavigation).WithMany(p => p.Devolucion)
                .HasForeignKey(d => d.IdPunto)
                .HasConstraintName("fk_devolucion_punto");

            entity.HasOne(d => d.IdRutaNavigation).WithMany(p => p.Devolucion)
                .HasForeignKey(d => d.IdRuta)
                .HasConstraintName("fk_devolucion_ruta");

            entity.HasOne(d => d.ReembolsadoPorNavigation).WithMany(p => p.Devolucion)
                .HasForeignKey(d => d.ReembolsadoPor)
                .HasConstraintName("fk_devolucion_reembolsado");
        });

        modelBuilder.Entity<Direccion>(entity =>
        {
            entity.HasKey(e => e.IdDireccion).HasName("PRIMARY");

            entity.ToTable("direccion");

            entity.HasIndex(e => e.IdCliente, "fk_direccion_cliente");

            entity.Property(e => e.IdDireccion).HasColumnName("id_direccion");
            entity.Property(e => e.Ciudad)
                .HasMaxLength(100)
                .HasColumnName("ciudad");
            entity.Property(e => e.CodigoPostal)
                .HasMaxLength(5)
                .HasColumnName("codigo_postal");
            entity.Property(e => e.Direccion1)
                .HasMaxLength(255)
                .HasColumnName("direccion");
            entity.Property(e => e.IdCliente).HasColumnName("id_cliente");
            entity.Property(e => e.Principal).HasColumnName("principal");
            entity.Property(e => e.Provincia)
                .HasMaxLength(100)
                .HasColumnName("provincia");

            entity.HasOne(d => d.IdClienteNavigation).WithMany(p => p.DireccionNavigation)
                .HasForeignKey(d => d.IdCliente)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_direccion_cliente");
        });

        modelBuilder.Entity<Documento>(entity =>
        {
            entity.HasKey(e => e.IdDocumento).HasName("PRIMARY");

            entity.ToTable("documento");

            entity.HasIndex(e => e.IdDepartamento, "fk_documento_departamento");

            entity.HasIndex(e => e.SubidoPor, "fk_documento_usuario");

            entity.Property(e => e.IdDocumento).HasColumnName("id_documento");
            entity.Property(e => e.Eliminado).HasColumnName("eliminado");
            entity.Property(e => e.FechaSubida)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_subida");
            entity.Property(e => e.IdDepartamento).HasColumnName("id_departamento");
            entity.Property(e => e.Nombre)
                .HasMaxLength(150)
                .HasColumnName("nombre");
            entity.Property(e => e.RutaFichero)
                .HasMaxLength(255)
                .HasColumnName("ruta_fichero");
            entity.Property(e => e.SubidoPor).HasColumnName("subido_por");
            entity.Property(e => e.Tipo)
                .HasColumnType("enum('factura','albaran','reclamacion','otro')")
                .HasColumnName("tipo");
            entity.Property(e => e.Version)
                .HasDefaultValueSql("'1'")
                .HasColumnName("version");

            entity.HasOne(d => d.IdDepartamentoNavigation).WithMany(p => p.Documento)
                .HasForeignKey(d => d.IdDepartamento)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_documento_departamento");

            entity.HasOne(d => d.SubidoPorNavigation).WithMany(p => p.Documento)
                .HasForeignKey(d => d.SubidoPor)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_documento_usuario");
        });

        modelBuilder.Entity<DocumentoPermiso>(entity =>
        {
            entity.HasKey(e => e.IdDocumentoPermiso).HasName("PRIMARY");

            entity.ToTable("documento_permiso");

            entity.HasIndex(e => e.AsignadoPor, "fk_docpermiso_asignado");

            entity.HasIndex(e => e.IdDepartamento, "fk_docpermiso_departamento");

            entity.HasIndex(e => e.IdUsuario, "fk_docpermiso_usuario");

            entity.HasIndex(e => new { e.IdDocumento, e.IdDepartamento, e.IdUsuario }, "uq_docpermiso").IsUnique();

            entity.Property(e => e.IdDocumentoPermiso).HasColumnName("id_documento_permiso");
            entity.Property(e => e.AsignadoPor).HasColumnName("asignado_por");
            entity.Property(e => e.Fecha)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha");
            entity.Property(e => e.IdDepartamento).HasColumnName("id_departamento");
            entity.Property(e => e.IdDocumento).HasColumnName("id_documento");
            entity.Property(e => e.IdUsuario).HasColumnName("id_usuario");
            entity.Property(e => e.Nivel)
                .HasDefaultValueSql("'leer'")
                .HasColumnType("enum('leer','editar','total')")
                .HasColumnName("nivel");

            entity.HasOne(d => d.AsignadoPorNavigation).WithMany(p => p.DocumentoPermisoAsignadoPorNavigation)
                .HasForeignKey(d => d.AsignadoPor)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_docpermiso_asignado");

            entity.HasOne(d => d.IdDepartamentoNavigation).WithMany(p => p.DocumentoPermiso)
                .HasForeignKey(d => d.IdDepartamento)
                .HasConstraintName("fk_docpermiso_departamento");

            entity.HasOne(d => d.IdDocumentoNavigation).WithMany(p => p.DocumentoPermiso)
                .HasForeignKey(d => d.IdDocumento)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_docpermiso_documento");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.DocumentoPermisoIdUsuarioNavigation)
                .HasForeignKey(d => d.IdUsuario)
                .HasConstraintName("fk_docpermiso_usuario");
        });

        modelBuilder.Entity<DocumentoVersion>(entity =>
        {
            entity.HasKey(e => e.IdDocumentoVersion).HasName("PRIMARY");

            entity.ToTable("documento_version");

            entity.HasIndex(e => e.SubidoPor, "fk_docversion_usuario");

            entity.HasIndex(e => new { e.IdDocumento, e.Version }, "uq_documento_version").IsUnique();

            entity.Property(e => e.IdDocumentoVersion).HasColumnName("id_documento_version");
            entity.Property(e => e.Comentario)
                .HasMaxLength(255)
                .HasColumnName("comentario");
            entity.Property(e => e.FechaSubida)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_subida");
            entity.Property(e => e.IdDocumento).HasColumnName("id_documento");
            entity.Property(e => e.RutaFichero)
                .HasMaxLength(255)
                .HasColumnName("ruta_fichero");
            entity.Property(e => e.SubidoPor).HasColumnName("subido_por");
            entity.Property(e => e.Version).HasColumnName("version");

            entity.HasOne(d => d.IdDocumentoNavigation).WithMany(p => p.DocumentoVersion)
                .HasForeignKey(d => d.IdDocumento)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_docversion_documento");

            entity.HasOne(d => d.SubidoPorNavigation).WithMany(p => p.DocumentoVersion)
                .HasForeignKey(d => d.SubidoPor)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_docversion_usuario");
        });

        modelBuilder.Entity<Empleado>(entity =>
        {
            entity.HasKey(e => e.IdUsuario).HasName("PRIMARY");

            entity.ToTable("empleado");

            entity.HasIndex(e => e.IdDepartamento, "fk_empleado_departamento");

            entity.HasIndex(e => e.IdResponsable, "fk_empleado_responsable");

            entity.Property(e => e.IdUsuario)
                .ValueGeneratedNever()
                .HasColumnName("id_usuario");
            entity.Property(e => e.Disponibilidad)
                .HasColumnType("enum('disponible','baja','vacaciones')")
                .HasColumnName("disponibilidad");
            entity.Property(e => e.FechaContratacion).HasColumnName("fecha_contratacion");
            entity.Property(e => e.IdDepartamento).HasColumnName("id_departamento");
            entity.Property(e => e.IdResponsable).HasColumnName("id_responsable");
            entity.Property(e => e.Puesto)
                .HasMaxLength(100)
                .HasColumnName("puesto");

            entity.HasOne(d => d.IdDepartamentoNavigation).WithMany(p => p.Empleado)
                .HasForeignKey(d => d.IdDepartamento)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_empleado_departamento");

            entity.HasOne(d => d.IdResponsableNavigation).WithMany(p => p.InverseIdResponsableNavigation)
                .HasForeignKey(d => d.IdResponsable)
                .HasConstraintName("fk_empleado_responsable");

            entity.HasOne(d => d.IdUsuarioNavigation).WithOne(p => p.Empleado)
                .HasForeignKey<Empleado>(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_empleado_usuario");
        });

        modelBuilder.Entity<Empresa>(entity =>
        {
            entity.HasKey(e => e.IdEmpresa).HasName("PRIMARY");

            entity.ToTable("empresa");

            entity.HasIndex(e => e.Cif, "cif").IsUnique();

            entity.HasIndex(e => e.IdCliente, "id_cliente").IsUnique();

            entity.Property(e => e.IdEmpresa).HasColumnName("id_empresa");
            entity.Property(e => e.Activa)
                .IsRequired()
                .HasDefaultValueSql("'1'")
                .HasColumnName("activa");
            entity.Property(e => e.Cif)
                .HasMaxLength(9)
                .HasColumnName("cif");
            entity.Property(e => e.EmailContacto)
                .HasMaxLength(150)
                .HasColumnName("email_contacto");
            entity.Property(e => e.IdCliente).HasColumnName("id_cliente");
            entity.Property(e => e.Nombre)
                .HasMaxLength(150)
                .HasColumnName("nombre");
            entity.Property(e => e.Telefono)
                .HasMaxLength(20)
                .HasColumnName("telefono");
            entity.Property(e => e.Tipo)
                .HasColumnType("enum('propia','colaboradora')")
                .HasColumnName("tipo");

            entity.HasOne(d => d.IdClienteNavigation).WithOne(p => p.Empresa)
                .HasForeignKey<Empresa>(d => d.IdCliente)
                .HasConstraintName("fk_empresa_cliente");
        });

        modelBuilder.Entity<EventoSeguimiento>(entity =>
        {
            entity.HasKey(e => e.IdEvento).HasName("PRIMARY");

            entity.ToTable("evento_seguimiento");

            entity.HasIndex(e => e.IdUsuario, "fk_evento_usuario");

            entity.HasIndex(e => new { e.IdPaquete, e.Fecha }, "idx_evento_paquete_fecha");

            entity.Property(e => e.IdEvento).HasColumnName("id_evento");
            entity.Property(e => e.Ciudad)
                .HasMaxLength(100)
                .HasColumnName("ciudad");
            entity.Property(e => e.Estado)
                .HasColumnType("enum('en_preparacion','enviado','en_reparto','en_punto_recogida','entregado','cancelado','devuelto')")
                .HasColumnName("estado");
            entity.Property(e => e.Fecha)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha");
            entity.Property(e => e.IdPaquete).HasColumnName("id_paquete");
            entity.Property(e => e.IdUsuario).HasColumnName("id_usuario");
            entity.Property(e => e.Latitud)
                .HasPrecision(9, 6)
                .HasColumnName("latitud");
            entity.Property(e => e.Longitud)
                .HasPrecision(9, 6)
                .HasColumnName("longitud");
            entity.Property(e => e.Origen)
                .HasDefaultValueSql("'escaneo_qr'")
                .HasColumnType("enum('escaneo_qr','manual','sistema')")
                .HasColumnName("origen");

            entity.HasOne(d => d.IdPaqueteNavigation).WithMany(p => p.EventoSeguimiento)
                .HasForeignKey(d => d.IdPaquete)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_evento_paquete");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.EventoSeguimiento)
                .HasForeignKey(d => d.IdUsuario)
                .HasConstraintName("fk_evento_usuario");
        });

        modelBuilder.Entity<Factura>(entity =>
        {
            entity.HasKey(e => e.IdFactura).HasName("PRIMARY");

            entity.ToTable("factura");

            entity.HasIndex(e => e.IdCliente, "fk_factura_cliente");

            entity.HasIndex(e => e.IdAlbaran, "id_albaran").IsUnique();

            entity.HasIndex(e => e.Numero, "numero").IsUnique();

            entity.Property(e => e.IdFactura).HasColumnName("id_factura");
            entity.Property(e => e.BaseImponible)
                .HasPrecision(10, 2)
                .HasColumnName("base_imponible");
            entity.Property(e => e.Estado)
                .HasDefaultValueSql("'pendiente'")
                .HasColumnType("enum('pendiente','pagada','vencida','anulada')")
                .HasColumnName("estado");
            entity.Property(e => e.FechaEmision).HasColumnName("fecha_emision");
            entity.Property(e => e.FechaVencimiento).HasColumnName("fecha_vencimiento");
            entity.Property(e => e.FormaPago)
                .HasColumnType("enum('tarjeta','efectivo','plazos','fecha_indicada','fraccionado')")
                .HasColumnName("forma_pago");
            entity.Property(e => e.IdAlbaran).HasColumnName("id_albaran");
            entity.Property(e => e.IdCliente).HasColumnName("id_cliente");
            entity.Property(e => e.Iva)
                .HasPrecision(10, 2)
                .HasColumnName("iva");
            entity.Property(e => e.Numero)
                .HasMaxLength(20)
                .HasColumnName("numero");
            entity.Property(e => e.Total)
                .HasPrecision(10, 2)
                .HasColumnName("total");

            entity.HasOne(d => d.IdAlbaranNavigation).WithOne(p => p.Factura)
                .HasForeignKey<Factura>(d => d.IdAlbaran)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_factura_albaran");

            entity.HasOne(d => d.IdClienteNavigation).WithMany(p => p.Factura)
                .HasForeignKey(d => d.IdCliente)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_factura_cliente");
        });

        modelBuilder.Entity<Idioma>(entity =>
        {
            entity.HasKey(e => e.IdIdioma).HasName("PRIMARY");

            entity.ToTable("idioma");

            entity.HasIndex(e => e.Codigo, "codigo").IsUnique();

            entity.HasIndex(e => e.DefectoUnico, "uq_idioma_defecto").IsUnique();

            entity.Property(e => e.IdIdioma).HasColumnName("id_idioma");
            entity.Property(e => e.Activo)
                .IsRequired()
                .HasDefaultValueSql("'1'")
                .HasColumnName("activo");
            entity.Property(e => e.Codigo)
                .HasMaxLength(5)
                .HasColumnName("codigo");
            entity.Property(e => e.DefectoUnico)
                .HasComputedColumnSql("if(`por_defecto`,1,NULL)", true)
                .HasColumnName("defecto_unico");
            entity.Property(e => e.Nombre)
                .HasMaxLength(50)
                .HasColumnName("nombre");
            entity.Property(e => e.PorDefecto).HasColumnName("por_defecto");
        });

        modelBuilder.Entity<Imagen>(entity =>
        {
            entity.HasKey(e => e.IdImagen).HasName("PRIMARY");

            entity.ToTable("imagen");

            entity.HasIndex(e => e.Clave, "clave").IsUnique();

            entity.HasIndex(e => e.IdPantalla, "fk_imagen_pantalla");

            entity.HasIndex(e => e.SubidoPor, "fk_imagen_usuario");

            entity.Property(e => e.IdImagen).HasColumnName("id_imagen");
            entity.Property(e => e.Activa)
                .IsRequired()
                .HasDefaultValueSql("'1'")
                .HasColumnName("activa");
            entity.Property(e => e.AltoPx).HasColumnName("alto_px");
            entity.Property(e => e.AnchoPx).HasColumnName("ancho_px");
            entity.Property(e => e.Clave)
                .HasMaxLength(150)
                .HasColumnName("clave");
            entity.Property(e => e.FechaModificacion)
                .ValueGeneratedOnAddOrUpdate()
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_modificacion");
            entity.Property(e => e.FechaSubida)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_subida");
            entity.Property(e => e.IdPantalla).HasColumnName("id_pantalla");
            entity.Property(e => e.RutaFichero)
                .HasMaxLength(255)
                .HasColumnName("ruta_fichero");
            entity.Property(e => e.SubidoPor).HasColumnName("subido_por");
            entity.Property(e => e.TamanoBytes).HasColumnName("tamano_bytes");
            entity.Property(e => e.Tipo)
                .HasColumnType("enum('logo','ilustracion','icono','fondo','foto','captura_manual','otro')")
                .HasColumnName("tipo");
            entity.Property(e => e.TipoMime)
                .HasMaxLength(100)
                .HasColumnName("tipo_mime");

            entity.HasOne(d => d.IdPantallaNavigation).WithMany(p => p.Imagen)
                .HasForeignKey(d => d.IdPantalla)
                .HasConstraintName("fk_imagen_pantalla");

            entity.HasOne(d => d.SubidoPorNavigation).WithMany(p => p.Imagen)
                .HasForeignKey(d => d.SubidoPor)
                .HasConstraintName("fk_imagen_usuario");
        });

        modelBuilder.Entity<ImagenProducto>(entity =>
        {
            entity.HasKey(e => e.IdImagenProducto).HasName("PRIMARY");

            entity.ToTable("imagen_producto");

            entity.HasIndex(e => new { e.IdProducto, e.Orden }, "uq_imagen_producto_orden").IsUnique();

            entity.Property(e => e.IdImagenProducto).HasColumnName("id_imagen_producto");
            entity.Property(e => e.IdProducto).HasColumnName("id_producto");
            entity.Property(e => e.Orden)
                .HasDefaultValueSql("'1'")
                .HasColumnName("orden");
            entity.Property(e => e.TextoAlternativo)
                .HasMaxLength(150)
                .HasColumnName("texto_alternativo");
            entity.Property(e => e.Url)
                .HasMaxLength(255)
                .HasColumnName("url");

            entity.HasOne(d => d.IdProductoNavigation).WithMany(p => p.ImagenProducto)
                .HasForeignKey(d => d.IdProducto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_imagen_producto");
        });

        modelBuilder.Entity<ImagenTraduccion>(entity =>
        {
            entity.HasKey(e => new { e.IdImagen, e.IdIdioma })
                .HasName("PRIMARY")
                .HasAnnotation("MySql:IndexPrefixLength", new[] { 0, 0 });

            entity.ToTable("imagen_traduccion");

            entity.HasIndex(e => e.IdIdioma, "fk_imagentrad_idioma");

            entity.HasIndex(e => e.ModificadoPor, "fk_imagentrad_usuario");

            entity.Property(e => e.IdImagen).HasColumnName("id_imagen");
            entity.Property(e => e.IdIdioma).HasColumnName("id_idioma");
            entity.Property(e => e.FechaModificacion)
                .ValueGeneratedOnAddOrUpdate()
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_modificacion");
            entity.Property(e => e.ModificadoPor).HasColumnName("modificado_por");
            entity.Property(e => e.Pie)
                .HasMaxLength(255)
                .HasColumnName("pie");
            entity.Property(e => e.RutaFichero)
                .HasMaxLength(255)
                .HasColumnName("ruta_fichero");
            entity.Property(e => e.TextoAlternativo)
                .HasMaxLength(255)
                .HasColumnName("texto_alternativo");

            entity.HasOne(d => d.IdIdiomaNavigation).WithMany(p => p.ImagenTraduccion)
                .HasForeignKey(d => d.IdIdioma)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_imagentrad_idioma");

            entity.HasOne(d => d.IdImagenNavigation).WithMany(p => p.ImagenTraduccion)
                .HasForeignKey(d => d.IdImagen)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_imagentrad_imagen");

            entity.HasOne(d => d.ModificadoPorNavigation).WithMany(p => p.ImagenTraduccion)
                .HasForeignKey(d => d.ModificadoPor)
                .HasConstraintName("fk_imagentrad_usuario");
        });

        modelBuilder.Entity<IncidenciaPaquete>(entity =>
        {
            entity.HasKey(e => e.IdIncidenciaPaquete).HasName("PRIMARY");

            entity.ToTable("incidencia_paquete");

            entity.HasIndex(e => e.IdPaquete, "fk_incidencia_paquete");

            entity.HasIndex(e => e.IdUsuario, "fk_incidencia_usuario");

            entity.Property(e => e.IdIncidenciaPaquete).HasColumnName("id_incidencia_paquete");
            entity.Property(e => e.Descripcion)
                .HasMaxLength(255)
                .HasColumnName("descripcion");
            entity.Property(e => e.Fecha)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha");
            entity.Property(e => e.FotoUrl)
                .HasMaxLength(255)
                .HasColumnName("foto_url");
            entity.Property(e => e.IdPaquete).HasColumnName("id_paquete");
            entity.Property(e => e.IdUsuario).HasColumnName("id_usuario");
            entity.Property(e => e.Latitud)
                .HasPrecision(9, 6)
                .HasColumnName("latitud");
            entity.Property(e => e.Longitud)
                .HasPrecision(9, 6)
                .HasColumnName("longitud");
            entity.Property(e => e.Resuelta).HasColumnName("resuelta");
            entity.Property(e => e.Tipo)
                .HasColumnType("enum('ausente','direccion_incorrecta','rechazado','danado','perdido','otro')")
                .HasColumnName("tipo");

            entity.HasOne(d => d.IdPaqueteNavigation).WithMany(p => p.IncidenciaPaquete)
                .HasForeignKey(d => d.IdPaquete)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_incidencia_paquete");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.IncidenciaPaquete)
                .HasForeignKey(d => d.IdUsuario)
                .HasConstraintName("fk_incidencia_usuario");
        });

        modelBuilder.Entity<Informe>(entity =>
        {
            entity.HasKey(e => e.IdInforme).HasName("PRIMARY");

            entity.ToTable("informe");

            entity.HasIndex(e => e.GeneradoPor, "fk_informe_usuario");

            entity.Property(e => e.IdInforme).HasColumnName("id_informe");
            entity.Property(e => e.Contenido)
                .HasColumnType("json")
                .HasColumnName("contenido");
            entity.Property(e => e.FechaFin).HasColumnName("fecha_fin");
            entity.Property(e => e.FechaGeneracion)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_generacion");
            entity.Property(e => e.FechaInicio).HasColumnName("fecha_inicio");
            entity.Property(e => e.GeneradoPor).HasColumnName("generado_por");
            entity.Property(e => e.NumeroPedidos).HasColumnName("numero_pedidos");
            entity.Property(e => e.Tipo)
                .HasColumnType("enum('historial_pedidos','historial_ventas')")
                .HasColumnName("tipo");
            entity.Property(e => e.TotalVentas)
                .HasPrecision(12, 2)
                .HasColumnName("total_ventas");

            entity.HasOne(d => d.GeneradoPorNavigation).WithMany(p => p.Informe)
                .HasForeignKey(d => d.GeneradoPor)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_informe_usuario");
        });

        modelBuilder.Entity<LineaAlbaran>(entity =>
        {
            entity.HasKey(e => new { e.IdAlbaran, e.IdProducto })
                .HasName("PRIMARY")
                .HasAnnotation("MySql:IndexPrefixLength", new[] { 0, 0 });

            entity.ToTable("linea_albaran");

            entity.HasIndex(e => e.IdProducto, "fk_lineaalbaran_producto");

            entity.Property(e => e.IdAlbaran).HasColumnName("id_albaran");
            entity.Property(e => e.IdProducto).HasColumnName("id_producto");
            entity.Property(e => e.Cantidad).HasColumnName("cantidad");

            entity.HasOne(d => d.IdAlbaranNavigation).WithMany(p => p.LineaAlbaran)
                .HasForeignKey(d => d.IdAlbaran)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_lineaalbaran_albaran");

            entity.HasOne(d => d.IdProductoNavigation).WithMany(p => p.LineaAlbaran)
                .HasForeignKey(d => d.IdProducto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_lineaalbaran_producto");
        });

        modelBuilder.Entity<LineaCarrito>(entity =>
        {
            entity.HasKey(e => new { e.IdCarrito, e.IdProducto })
                .HasName("PRIMARY")
                .HasAnnotation("MySql:IndexPrefixLength", new[] { 0, 0 });

            entity.ToTable("linea_carrito");

            entity.HasIndex(e => e.IdProducto, "fk_lineacarrito_producto");

            entity.Property(e => e.IdCarrito).HasColumnName("id_carrito");
            entity.Property(e => e.IdProducto).HasColumnName("id_producto");
            entity.Property(e => e.Cantidad)
                .HasDefaultValueSql("'1'")
                .HasColumnName("cantidad");
            entity.Property(e => e.Seleccionado)
                .IsRequired()
                .HasDefaultValueSql("'1'")
                .HasColumnName("seleccionado");

            entity.HasOne(d => d.IdCarritoNavigation).WithMany(p => p.LineaCarrito)
                .HasForeignKey(d => d.IdCarrito)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_lineacarrito_carrito");

            entity.HasOne(d => d.IdProductoNavigation).WithMany(p => p.LineaCarrito)
                .HasForeignKey(d => d.IdProducto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_lineacarrito_producto");
        });

        modelBuilder.Entity<LineaCompra>(entity =>
        {
            entity.HasKey(e => new { e.IdCompra, e.IdProducto })
                .HasName("PRIMARY")
                .HasAnnotation("MySql:IndexPrefixLength", new[] { 0, 0 });

            entity.ToTable("linea_compra");

            entity.HasIndex(e => e.IdProducto, "fk_lineacompra_producto");

            entity.Property(e => e.IdCompra).HasColumnName("id_compra");
            entity.Property(e => e.IdProducto).HasColumnName("id_producto");
            entity.Property(e => e.Cantidad).HasColumnName("cantidad");
            entity.Property(e => e.PrecioUnitario)
                .HasPrecision(10, 2)
                .HasColumnName("precio_unitario");

            entity.HasOne(d => d.IdCompraNavigation).WithMany(p => p.LineaCompra)
                .HasForeignKey(d => d.IdCompra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_lineacompra_compra");

            entity.HasOne(d => d.IdProductoNavigation).WithMany(p => p.LineaCompra)
                .HasForeignKey(d => d.IdProducto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_lineacompra_producto");
        });

        modelBuilder.Entity<LineaFactura>(entity =>
        {
            entity.HasKey(e => e.IdLineaFactura).HasName("PRIMARY");

            entity.ToTable("linea_factura");

            entity.HasIndex(e => e.IdFactura, "fk_lineafactura_factura");

            entity.HasIndex(e => e.IdProducto, "fk_lineafactura_producto");

            entity.Property(e => e.IdLineaFactura).HasColumnName("id_linea_factura");
            entity.Property(e => e.Cantidad)
                .HasPrecision(10, 2)
                .HasColumnName("cantidad");
            entity.Property(e => e.Concepto)
                .HasMaxLength(200)
                .HasColumnName("concepto");
            entity.Property(e => e.IdFactura).HasColumnName("id_factura");
            entity.Property(e => e.IdProducto).HasColumnName("id_producto");
            entity.Property(e => e.Importe)
                .HasPrecision(10, 2)
                .HasColumnName("importe");
            entity.Property(e => e.IvaPorcentaje)
                .HasPrecision(5, 2)
                .HasColumnName("iva_porcentaje");
            entity.Property(e => e.PrecioUnitario)
                .HasPrecision(10, 2)
                .HasColumnName("precio_unitario");

            entity.HasOne(d => d.IdFacturaNavigation).WithMany(p => p.LineaFactura)
                .HasForeignKey(d => d.IdFactura)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_lineafactura_factura");

            entity.HasOne(d => d.IdProductoNavigation).WithMany(p => p.LineaFactura)
                .HasForeignKey(d => d.IdProducto)
                .HasConstraintName("fk_lineafactura_producto");
        });

        modelBuilder.Entity<LineaPedido>(entity =>
        {
            entity.HasKey(e => new { e.IdPedido, e.IdProducto })
                .HasName("PRIMARY")
                .HasAnnotation("MySql:IndexPrefixLength", new[] { 0, 0 });

            entity.ToTable("linea_pedido");

            entity.HasIndex(e => e.IdProducto, "fk_linea_producto");

            entity.Property(e => e.IdPedido).HasColumnName("id_pedido");
            entity.Property(e => e.IdProducto).HasColumnName("id_producto");
            entity.Property(e => e.Cantidad).HasColumnName("cantidad");
            entity.Property(e => e.PrecioUnitario)
                .HasPrecision(10, 2)
                .HasColumnName("precio_unitario");
            entity.Property(e => e.IdPaquete).HasColumnName("id_paquete");

            entity.HasOne(d => d.IdPaqueteNavigation).WithMany(p => p.LineaPedido)
                .HasForeignKey(d => d.IdPaquete)
                .HasConstraintName("fk_linea_paquete");

            entity.HasOne(d => d.IdPedidoNavigation).WithMany(p => p.LineaPedido)
                .HasForeignKey(d => d.IdPedido)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_linea_pedido");

            entity.HasOne(d => d.IdProductoNavigation).WithMany(p => p.LineaPedido)
                .HasForeignKey(d => d.IdProducto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_linea_producto");
        });

        modelBuilder.Entity<MantenimientoVehiculo>(entity =>
        {
            entity.HasKey(e => e.IdMantenimientoVehiculo).HasName("PRIMARY");

            entity.ToTable("mantenimiento_vehiculo");

            entity.HasIndex(e => e.RegistradoPor, "fk_mantenimiento_registrado");

            entity.HasIndex(e => e.IdVehiculo, "fk_mantenimiento_vehiculo");

            entity.Property(e => e.IdMantenimientoVehiculo).HasColumnName("id_mantenimiento_vehiculo");
            entity.Property(e => e.Coste)
                .HasPrecision(10, 2)
                .HasColumnName("coste");
            entity.Property(e => e.FechaEntrada).HasColumnName("fecha_entrada");
            entity.Property(e => e.FechaSalida).HasColumnName("fecha_salida");
            entity.Property(e => e.IdVehiculo).HasColumnName("id_vehiculo");
            entity.Property(e => e.Kilometros).HasColumnName("kilometros");
            entity.Property(e => e.Motivo)
                .HasMaxLength(255)
                .HasColumnName("motivo");
            entity.Property(e => e.RegistradoPor).HasColumnName("registrado_por");

            entity.HasOne(d => d.IdVehiculoNavigation).WithMany(p => p.MantenimientoVehiculo)
                .HasForeignKey(d => d.IdVehiculo)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_mantenimiento_vehiculo");

            entity.HasOne(d => d.RegistradoPorNavigation).WithMany(p => p.MantenimientoVehiculo)
                .HasForeignKey(d => d.RegistradoPor)
                .HasConstraintName("fk_mantenimiento_registrado");
        });

        modelBuilder.Entity<ManualSeccion>(entity =>
        {
            entity.HasKey(e => e.IdManualSeccion).HasName("PRIMARY");

            entity.ToTable("manual_seccion");

            entity.HasIndex(e => e.Codigo, "codigo").IsUnique();

            entity.HasIndex(e => e.IdPantalla, "fk_manual_pantalla");

            entity.HasIndex(e => new { e.IdSeccionPadre, e.Orden }, "idx_manual_padre_orden");

            entity.Property(e => e.IdManualSeccion).HasColumnName("id_manual_seccion");
            entity.Property(e => e.Area)
                .HasColumnType("enum('general','publica','cliente','empresa','punto','repartidor','logistica','administracion','gestion_contenidos')")
                .HasColumnName("area");
            entity.Property(e => e.Codigo)
                .HasMaxLength(80)
                .HasColumnName("codigo");
            entity.Property(e => e.FechaModificacion)
                .ValueGeneratedOnAddOrUpdate()
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_modificacion");
            entity.Property(e => e.IdPantalla).HasColumnName("id_pantalla");
            entity.Property(e => e.IdSeccionPadre).HasColumnName("id_seccion_padre");
            entity.Property(e => e.Orden)
                .HasDefaultValueSql("'1'")
                .HasColumnName("orden");
            entity.Property(e => e.Plataforma)
                .HasDefaultValueSql("'ambas'")
                .HasColumnType("enum('web','android','ambas')")
                .HasColumnName("plataforma");
            entity.Property(e => e.Publicada).HasColumnName("publicada");

            entity.HasOne(d => d.IdPantallaNavigation).WithMany(p => p.ManualSeccion)
                .HasForeignKey(d => d.IdPantalla)
                .HasConstraintName("fk_manual_pantalla");

            entity.HasOne(d => d.IdSeccionPadreNavigation).WithMany(p => p.InverseIdSeccionPadreNavigation)
                .HasForeignKey(d => d.IdSeccionPadre)
                .HasConstraintName("fk_manual_padre");
        });

        modelBuilder.Entity<ManualSeccionImagen>(entity =>
        {
            entity.HasKey(e => new { e.IdManualSeccion, e.IdImagen })
                .HasName("PRIMARY")
                .HasAnnotation("MySql:IndexPrefixLength", new[] { 0, 0 });

            entity.ToTable("manual_seccion_imagen");

            entity.HasIndex(e => e.IdImagen, "fk_manualimg_imagen");

            entity.Property(e => e.IdManualSeccion).HasColumnName("id_manual_seccion");
            entity.Property(e => e.IdImagen).HasColumnName("id_imagen");
            entity.Property(e => e.Orden)
                .HasDefaultValueSql("'1'")
                .HasColumnName("orden");

            entity.HasOne(d => d.IdImagenNavigation).WithMany(p => p.ManualSeccionImagen)
                .HasForeignKey(d => d.IdImagen)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_manualimg_imagen");

            entity.HasOne(d => d.IdManualSeccionNavigation).WithMany(p => p.ManualSeccionImagen)
                .HasForeignKey(d => d.IdManualSeccion)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_manualimg_seccion");
        });

        modelBuilder.Entity<ManualSeccionTraduccion>(entity =>
        {
            entity.HasKey(e => new { e.IdManualSeccion, e.IdIdioma })
                .HasName("PRIMARY")
                .HasAnnotation("MySql:IndexPrefixLength", new[] { 0, 0 });

            entity.ToTable("manual_seccion_traduccion");

            entity.HasIndex(e => e.IdIdioma, "fk_manualtrad_idioma");

            entity.HasIndex(e => e.ModificadoPor, "fk_manualtrad_usuario");

            entity.Property(e => e.IdManualSeccion).HasColumnName("id_manual_seccion");
            entity.Property(e => e.IdIdioma).HasColumnName("id_idioma");
            entity.Property(e => e.Contenido)
                .HasColumnType("mediumtext")
                .HasColumnName("contenido");
            entity.Property(e => e.FechaModificacion)
                .ValueGeneratedOnAddOrUpdate()
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_modificacion");
            entity.Property(e => e.ModificadoPor).HasColumnName("modificado_por");
            entity.Property(e => e.Resumen)
                .HasMaxLength(255)
                .HasColumnName("resumen");
            entity.Property(e => e.Revisado).HasColumnName("revisado");
            entity.Property(e => e.Titulo)
                .HasMaxLength(200)
                .HasColumnName("titulo");

            entity.HasOne(d => d.IdIdiomaNavigation).WithMany(p => p.ManualSeccionTraduccion)
                .HasForeignKey(d => d.IdIdioma)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_manualtrad_idioma");

            entity.HasOne(d => d.IdManualSeccionNavigation).WithMany(p => p.ManualSeccionTraduccion)
                .HasForeignKey(d => d.IdManualSeccion)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_manualtrad_seccion");

            entity.HasOne(d => d.ModificadoPorNavigation).WithMany(p => p.ManualSeccionTraduccion)
                .HasForeignKey(d => d.ModificadoPor)
                .HasConstraintName("fk_manualtrad_usuario");
        });

        modelBuilder.Entity<ManualVersion>(entity =>
        {
            entity.HasKey(e => e.IdManualVersion).HasName("PRIMARY");

            entity.ToTable("manual_version");

            entity.HasIndex(e => e.PublicadoPor, "fk_manualver_usuario");

            entity.HasIndex(e => new { e.IdIdioma, e.Version }, "uq_manual_version").IsUnique();

            entity.Property(e => e.IdManualVersion).HasColumnName("id_manual_version");
            entity.Property(e => e.FechaPublicacion)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_publicacion");
            entity.Property(e => e.IdIdioma).HasColumnName("id_idioma");
            entity.Property(e => e.Notas)
                .HasColumnType("text")
                .HasColumnName("notas");
            entity.Property(e => e.PublicadoPor).HasColumnName("publicado_por");
            entity.Property(e => e.RutaFichero)
                .HasMaxLength(255)
                .HasColumnName("ruta_fichero");
            entity.Property(e => e.Version)
                .HasMaxLength(20)
                .HasColumnName("version");

            entity.HasOne(d => d.IdIdiomaNavigation).WithMany(p => p.ManualVersion)
                .HasForeignKey(d => d.IdIdioma)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_manualver_idioma");

            entity.HasOne(d => d.PublicadoPorNavigation).WithMany(p => p.ManualVersion)
                .HasForeignKey(d => d.PublicadoPor)
                .HasConstraintName("fk_manualver_usuario");
        });

        modelBuilder.Entity<Mensaje>(entity =>
        {
            entity.HasKey(e => e.IdMensaje).HasName("PRIMARY");

            entity.ToTable("mensaje");

            entity.HasIndex(e => e.IdContactoExterno, "fk_mensaje_contacto");

            entity.HasIndex(e => e.IdRespuestaA, "fk_mensaje_respuesta");

            entity.HasIndex(e => new { e.IdRemitente, e.CarpetaRemitente }, "idx_mensaje_remitente");

            entity.HasIndex(e => e.MessageId, "message_id").IsUnique();

            entity.Property(e => e.IdMensaje).HasColumnName("id_mensaje");
            entity.Property(e => e.Asunto)
                .HasMaxLength(200)
                .HasColumnName("asunto");
            entity.Property(e => e.Borrador).HasColumnName("borrador");
            entity.Property(e => e.CarpetaRemitente)
                .HasDefaultValueSql("'enviados'")
                .HasColumnType("enum('enviados','archivados','papelera')")
                .HasColumnName("carpeta_remitente");
            entity.Property(e => e.Cuerpo)
                .HasColumnType("text")
                .HasColumnName("cuerpo");
            entity.Property(e => e.Fecha)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha");
            entity.Property(e => e.IdContactoExterno).HasColumnName("id_contacto_externo");
            entity.Property(e => e.IdRemitente).HasColumnName("id_remitente");
            entity.Property(e => e.IdRespuestaA).HasColumnName("id_respuesta_a");
            entity.Property(e => e.MessageId).HasColumnName("message_id");
            entity.Property(e => e.Sentido)
                .HasColumnType("enum('interno','saliente','entrante')")
                .HasColumnName("sentido");

            entity.HasOne(d => d.IdContactoExternoNavigation).WithMany(p => p.Mensaje)
                .HasForeignKey(d => d.IdContactoExterno)
                .HasConstraintName("fk_mensaje_contacto");

            entity.HasOne(d => d.IdRemitenteNavigation).WithMany(p => p.Mensaje)
                .HasForeignKey(d => d.IdRemitente)
                .HasConstraintName("fk_mensaje_remitente");

            entity.HasOne(d => d.IdRespuestaANavigation).WithMany(p => p.InverseIdRespuestaANavigation)
                .HasForeignKey(d => d.IdRespuestaA)
                .HasConstraintName("fk_mensaje_respuesta");
        });

        modelBuilder.Entity<MensajeDestinatario>(entity =>
        {
            entity.HasKey(e => e.IdMensajeDestinatario).HasName("PRIMARY");

            entity.ToTable("mensaje_destinatario");

            entity.HasIndex(e => e.IdContactoExterno, "fk_destinatario_contacto");

            entity.HasIndex(e => e.IdMensaje, "fk_destinatario_mensaje");

            entity.HasIndex(e => e.IdUsuario, "fk_destinatario_usuario");

            entity.Property(e => e.IdMensajeDestinatario).HasColumnName("id_mensaje_destinatario");
            entity.Property(e => e.Carpeta)
                .HasDefaultValueSql("'entrada'")
                .HasColumnType("enum('entrada','archivados','papelera')")
                .HasColumnName("carpeta");
            entity.Property(e => e.DireccionEnvio)
                .HasMaxLength(150)
                .HasColumnName("direccion_envio");
            entity.Property(e => e.IdContactoExterno).HasColumnName("id_contacto_externo");
            entity.Property(e => e.IdMensaje).HasColumnName("id_mensaje");
            entity.Property(e => e.IdUsuario).HasColumnName("id_usuario");
            entity.Property(e => e.Leido).HasColumnName("leido");

            entity.HasOne(d => d.IdContactoExternoNavigation).WithMany(p => p.MensajeDestinatario)
                .HasForeignKey(d => d.IdContactoExterno)
                .HasConstraintName("fk_destinatario_contacto");

            entity.HasOne(d => d.IdMensajeNavigation).WithMany(p => p.MensajeDestinatario)
                .HasForeignKey(d => d.IdMensaje)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_destinatario_mensaje");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.MensajeDestinatario)
                .HasForeignKey(d => d.IdUsuario)
                .HasConstraintName("fk_destinatario_usuario");
        });

        modelBuilder.Entity<MensajeRetenido>(entity =>
        {
            entity.HasKey(e => e.IdMensajeRetenido).HasName("PRIMARY");

            entity.ToTable("mensaje_retenido");

            entity.HasIndex(e => e.IdContactoExterno, "fk_retenido_contacto");

            entity.HasIndex(e => e.IdCuentaCorreo, "fk_retenido_cuenta");

            entity.HasIndex(e => e.IdDestinatario, "fk_retenido_destinatario");

            entity.HasIndex(e => e.IdMensaje, "fk_retenido_mensaje");

            entity.HasIndex(e => new { e.Estado, e.IdDestinatario }, "idx_retenido_estado");

            entity.HasIndex(e => e.MessageId, "message_id").IsUnique();

            entity.Property(e => e.IdMensajeRetenido).HasColumnName("id_mensaje_retenido");
            entity.Property(e => e.Asunto)
                .HasMaxLength(200)
                .HasColumnName("asunto");
            entity.Property(e => e.Cuerpo)
                .HasColumnType("text")
                .HasColumnName("cuerpo");
            entity.Property(e => e.DireccionPara)
                .HasMaxLength(150)
                .HasColumnName("direccion_para");
            entity.Property(e => e.Estado)
                .HasDefaultValueSql("'retenido'")
                .HasColumnType("enum('retenido','entregado','descartado')")
                .HasColumnName("estado");
            entity.Property(e => e.FechaRecepcion)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_recepcion");
            entity.Property(e => e.IdContactoExterno).HasColumnName("id_contacto_externo");
            entity.Property(e => e.IdCuentaCorreo).HasColumnName("id_cuenta_correo");
            entity.Property(e => e.IdDestinatario).HasColumnName("id_destinatario");
            entity.Property(e => e.IdMensaje).HasColumnName("id_mensaje");
            entity.Property(e => e.MessageId).HasColumnName("message_id");

            entity.HasOne(d => d.IdContactoExternoNavigation).WithMany(p => p.MensajeRetenido)
                .HasForeignKey(d => d.IdContactoExterno)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_retenido_contacto");

            entity.HasOne(d => d.IdCuentaCorreoNavigation).WithMany(p => p.MensajeRetenido)
                .HasForeignKey(d => d.IdCuentaCorreo)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_retenido_cuenta");

            entity.HasOne(d => d.IdDestinatarioNavigation).WithMany(p => p.MensajeRetenido)
                .HasForeignKey(d => d.IdDestinatario)
                .HasConstraintName("fk_retenido_destinatario");

            entity.HasOne(d => d.IdMensajeNavigation).WithMany(p => p.MensajeRetenido)
                .HasForeignKey(d => d.IdMensaje)
                .HasConstraintName("fk_retenido_mensaje");
        });

        modelBuilder.Entity<MovimientoStock>(entity =>
        {
            entity.HasKey(e => e.IdMovimientoStock).HasName("PRIMARY");

            entity.ToTable("movimiento_stock");

            entity.HasIndex(e => e.IdCompra, "fk_movimiento_compra");

            entity.HasIndex(e => e.IdPedido, "fk_movimiento_pedido");

            entity.HasIndex(e => e.IdUsuario, "fk_movimiento_usuario");

            entity.HasIndex(e => new { e.IdProducto, e.Fecha }, "idx_movimiento_producto_fecha");

            entity.Property(e => e.IdMovimientoStock).HasColumnName("id_movimiento_stock");
            entity.Property(e => e.Cantidad).HasColumnName("cantidad");
            entity.Property(e => e.Fecha)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha");
            entity.Property(e => e.IdCompra).HasColumnName("id_compra");
            entity.Property(e => e.IdPedido).HasColumnName("id_pedido");
            entity.Property(e => e.IdProducto).HasColumnName("id_producto");
            entity.Property(e => e.IdUsuario).HasColumnName("id_usuario");
            entity.Property(e => e.Motivo)
                .HasMaxLength(255)
                .HasColumnName("motivo");
            entity.Property(e => e.Tipo)
                .HasColumnType("enum('entrada','salida','ajuste')")
                .HasColumnName("tipo");

            entity.HasOne(d => d.IdCompraNavigation).WithMany(p => p.MovimientoStock)
                .HasForeignKey(d => d.IdCompra)
                .HasConstraintName("fk_movimiento_compra");

            entity.HasOne(d => d.IdPedidoNavigation).WithMany(p => p.MovimientoStock)
                .HasForeignKey(d => d.IdPedido)
                .HasConstraintName("fk_movimiento_pedido");

            entity.HasOne(d => d.IdProductoNavigation).WithMany(p => p.MovimientoStock)
                .HasForeignKey(d => d.IdProducto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_movimiento_producto");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.MovimientoStock)
                .HasForeignKey(d => d.IdUsuario)
                .HasConstraintName("fk_movimiento_usuario");
        });

        modelBuilder.Entity<NotificacionEmail>(entity =>
        {
            entity.HasKey(e => e.IdNotificacionEmail).HasName("PRIMARY");

            entity.ToTable("notificacion_email");

            entity.HasIndex(e => e.IdIdioma, "fk_notificacion_idioma");

            entity.HasIndex(e => e.IdPaquete, "fk_notificacion_paquete");

            entity.HasIndex(e => e.Estado, "idx_notificacion_estado");

            entity.Property(e => e.IdNotificacionEmail).HasColumnName("id_notificacion_email");
            entity.Property(e => e.Asunto)
                .HasMaxLength(200)
                .HasColumnName("asunto");
            entity.Property(e => e.ClaveTexto)
                .HasMaxLength(150)
                .HasColumnName("clave_texto");
            entity.Property(e => e.Cuerpo)
                .HasColumnType("text")
                .HasColumnName("cuerpo");
            entity.Property(e => e.EmailDestino)
                .HasMaxLength(150)
                .HasColumnName("email_destino");
            entity.Property(e => e.Error)
                .HasMaxLength(255)
                .HasColumnName("error");
            entity.Property(e => e.Estado)
                .HasDefaultValueSql("'pendiente'")
                .HasColumnType("enum('pendiente','enviada','error')")
                .HasColumnName("estado");
            entity.Property(e => e.FechaCreacion)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_creacion");
            entity.Property(e => e.FechaEnvio)
                .HasColumnType("datetime")
                .HasColumnName("fecha_envio");
            entity.Property(e => e.IdIdioma).HasColumnName("id_idioma");
            entity.Property(e => e.IdPaquete).HasColumnName("id_paquete");
            entity.Property(e => e.Intentos).HasColumnName("intentos");
            entity.Property(e => e.Parametros)
                .HasColumnType("json")
                .HasColumnName("parametros");

            entity.HasOne(d => d.IdIdiomaNavigation).WithMany(p => p.NotificacionEmail)
                .HasForeignKey(d => d.IdIdioma)
                .HasConstraintName("fk_notificacion_idioma");

            entity.HasOne(d => d.IdPaqueteNavigation).WithMany(p => p.NotificacionEmail)
                .HasForeignKey(d => d.IdPaquete)
                .HasConstraintName("fk_notificacion_paquete");
        });

        modelBuilder.Entity<Pago>(entity =>
        {
            entity.HasKey(e => e.IdPago).HasName("PRIMARY");

            entity.ToTable("pago");

            entity.HasIndex(e => e.IdDevolucion, "fk_pago_devolucion");

            entity.HasIndex(e => e.IdFactura, "fk_pago_factura");

            entity.HasIndex(e => e.IdPedido, "fk_pago_pedido");

            entity.Property(e => e.IdPago).HasColumnName("id_pago");
            entity.Property(e => e.Estado)
                .HasDefaultValueSql("'pendiente'")
                .HasColumnType("enum('pendiente','pagado','fallido','reembolsado')")
                .HasColumnName("estado");
            entity.Property(e => e.Fecha)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha");
            entity.Property(e => e.FechaPrevista).HasColumnName("fecha_prevista");
            entity.Property(e => e.IdDevolucion).HasColumnName("id_devolucion");
            entity.Property(e => e.IdFactura).HasColumnName("id_factura");
            entity.Property(e => e.IdPedido).HasColumnName("id_pedido");
            entity.Property(e => e.Importe)
                .HasPrecision(10, 2)
                .HasColumnName("importe");
            entity.Property(e => e.Metodo)
                .HasColumnType("enum('efectivo','tarjeta','transferencia')")
                .HasColumnName("metodo");
            entity.Property(e => e.NumeroPlazo).HasColumnName("numero_plazo");
            entity.Property(e => e.ReferenciaRedsys)
                .HasMaxLength(50)
                .HasColumnName("referencia_redsys");

            entity.HasOne(d => d.IdDevolucionNavigation).WithMany(p => p.Pago)
                .HasForeignKey(d => d.IdDevolucion)
                .HasConstraintName("fk_pago_devolucion");

            entity.HasOne(d => d.IdFacturaNavigation).WithMany(p => p.Pago)
                .HasForeignKey(d => d.IdFactura)
                .HasConstraintName("fk_pago_factura");

            entity.HasOne(d => d.IdPedidoNavigation).WithMany(p => p.Pago)
                .HasForeignKey(d => d.IdPedido)
                .HasConstraintName("fk_pago_pedido");
        });

        modelBuilder.Entity<Pantalla>(entity =>
        {
            entity.HasKey(e => e.IdPantalla).HasName("PRIMARY");

            entity.ToTable("pantalla");

            entity.HasIndex(e => e.Codigo, "codigo").IsUnique();

            entity.Property(e => e.IdPantalla).HasColumnName("id_pantalla");
            entity.Property(e => e.Area)
                .HasColumnType("enum('comun','publica','cliente','empresa','punto','repartidor','logistica','administracion')")
                .HasColumnName("area");
            entity.Property(e => e.Codigo)
                .HasMaxLength(60)
                .HasColumnName("codigo");
            entity.Property(e => e.Descripcion)
                .HasMaxLength(255)
                .HasColumnName("descripcion");
            entity.Property(e => e.Nombre)
                .HasMaxLength(100)
                .HasColumnName("nombre");
            entity.Property(e => e.Orden).HasColumnName("orden");
            entity.Property(e => e.Plataforma)
                .HasDefaultValueSql("'ambas'")
                .HasColumnType("enum('web','android','ambas')")
                .HasColumnName("plataforma");
            entity.Property(e => e.Ruta)
                .HasMaxLength(150)
                .HasColumnName("ruta");
        });

        modelBuilder.Entity<Paquete>(entity =>
        {
            entity.HasKey(e => e.IdPaquete).HasName("PRIMARY");

            entity.ToTable("paquete");

            entity.HasIndex(e => e.CodigoQr, "codigo_qr").IsUnique();

            entity.HasIndex(e => e.IdCliente, "fk_paquete_cliente");

            entity.HasIndex(e => e.IdEmpresa, "fk_paquete_empresa");

            entity.HasIndex(e => e.IdPedido, "fk_paquete_pedido");

            entity.HasIndex(e => e.IdPunto, "fk_paquete_punto");

            entity.HasIndex(e => e.IdRuta, "fk_paquete_ruta");

            entity.HasIndex(e => e.IdTarifa, "fk_paquete_tarifa");

            entity.HasIndex(e => e.NumeroSeguimiento, "numero_seguimiento").IsUnique();

            entity.Property(e => e.IdPaquete).HasColumnName("id_paquete");
            entity.Property(e => e.CodigoQr)
                .HasMaxLength(64)
                .HasDefaultValueSql("uuid()")
                .HasColumnName("codigo_qr");
            entity.Property(e => e.CodigoRecogida)
                .HasMaxLength(4)
                .IsFixedLength()
                .HasColumnName("codigo_recogida");
            entity.Property(e => e.CpDestino)
                .HasMaxLength(5)
                .HasColumnName("cp_destino");
            entity.Property(e => e.CpOrigen)
                .HasMaxLength(5)
                .HasColumnName("cp_origen");
            entity.Property(e => e.DireccionOrigen)
                .HasMaxLength(255)
                .HasColumnName("direccion_origen");
            entity.Property(e => e.OrdenRecogida).HasColumnName("orden_recogida");
            entity.Property(e => e.Contenido)
                .HasColumnType("enum('carta','regalo','otro')")
                .HasColumnName("contenido");
            entity.Property(e => e.NombreOrigen)
                .HasMaxLength(150)
                .HasColumnName("nombre_origen");
            entity.Property(e => e.TelefonoOrigen)
                .HasMaxLength(20)
                .HasColumnName("telefono_origen");
            entity.Property(e => e.FechaRecogida).HasColumnName("fecha_recogida");
            entity.Property(e => e.IdPuntoOrigen).HasColumnName("id_punto_origen");
            entity.Property(e => e.FranjaRecogida)
                .HasColumnType("enum('manana','tarde')")
                .HasColumnName("franja_recogida");
            entity.Property(e => e.DireccionDestino)
                .HasMaxLength(255)
                .HasColumnName("direccion_destino");
            entity.Property(e => e.DniDestinatario)
                .HasMaxLength(9)
                .HasColumnName("dni_destinatario");
            entity.Property(e => e.DniReceptor)
                .HasMaxLength(9)
                .HasColumnName("dni_receptor");
            entity.Property(e => e.EmailDestinatario)
                .HasMaxLength(150)
                .HasColumnName("email_destinatario");
            entity.Property(e => e.EntregadoEn)
                .HasColumnType("enum('domicilio','punto_recogida')")
                .HasColumnName("entregado_en");
            entity.Property(e => e.Estado)
                .HasDefaultValueSql("'en_preparacion'")
                .HasColumnType("enum('en_preparacion','enviado','en_reparto','en_punto_recogida','entregado','cancelado','devuelto')")
                .HasColumnName("estado");
            entity.Property(e => e.FechaEntrega)
                .HasColumnType("datetime")
                .HasColumnName("fecha_entrega");
            entity.Property(e => e.FechaEstimada)
                .HasColumnType("datetime")
                .HasColumnName("fecha_estimada");
            entity.Property(e => e.FirmaUrl)
                .HasMaxLength(255)
                .HasColumnName("firma_url");
            entity.Property(e => e.HoraEstimada)
                .HasColumnType("time")
                .HasColumnName("hora_estimada");
            entity.Property(e => e.IdCliente).HasColumnName("id_cliente");
            entity.Property(e => e.IdEmpresa).HasColumnName("id_empresa");
            entity.Property(e => e.IdPedido).HasColumnName("id_pedido");
            entity.Property(e => e.IdPunto).HasColumnName("id_punto");
            entity.Property(e => e.IdRuta).HasColumnName("id_ruta");
            entity.Property(e => e.IdTarifa).HasColumnName("id_tarifa");
            entity.Property(e => e.NombreDestinatario)
                .HasMaxLength(150)
                .HasColumnName("nombre_destinatario");
            entity.Property(e => e.NumeroSeguimiento)
                .HasMaxLength(20)
                .HasColumnName("numero_seguimiento");
            entity.Property(e => e.OrdenRuta).HasColumnName("orden_ruta");
            entity.Property(e => e.PesoKg)
                .HasPrecision(6, 2)
                .HasColumnName("peso_kg");
            entity.Property(e => e.TelefonoDestino)
                .HasMaxLength(20)
                .HasColumnName("telefono_destino");
            entity.Property(e => e.TipoEntrega)
                .HasDefaultValueSql("'domicilio'")
                .HasColumnType("enum('domicilio','punto_recogida')")
                .HasColumnName("tipo_entrega");

            entity.HasOne(d => d.IdClienteNavigation).WithMany(p => p.Paquete)
                .HasForeignKey(d => d.IdCliente)
                .HasConstraintName("fk_paquete_cliente");

            entity.HasOne(d => d.IdEmpresaNavigation).WithMany(p => p.Paquete)
                .HasForeignKey(d => d.IdEmpresa)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_paquete_empresa");

            entity.HasOne(d => d.IdPedidoNavigation).WithMany(p => p.Paquete)
                .HasForeignKey(d => d.IdPedido)
                .HasConstraintName("fk_paquete_pedido");

            entity.HasOne(d => d.IdPuntoNavigation).WithMany(p => p.Paquete)
                .HasForeignKey(d => d.IdPunto)
                .HasConstraintName("fk_paquete_punto");

            entity.HasOne(d => d.IdPuntoOrigenNavigation).WithMany(p => p.PaqueteOrigen)
                .HasForeignKey(d => d.IdPuntoOrigen)
                .HasConstraintName("fk_paquete_punto_origen");

            entity.HasOne(d => d.IdRutaNavigation).WithMany(p => p.Paquete)
                .HasForeignKey(d => d.IdRuta)
                .HasConstraintName("fk_paquete_ruta");

            entity.HasOne(d => d.IdTarifaNavigation).WithMany(p => p.Paquete)
                .HasForeignKey(d => d.IdTarifa)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_paquete_tarifa");
        });

        modelBuilder.Entity<Pedido>(entity =>
        {
            entity.HasKey(e => e.IdPedido).HasName("PRIMARY");

            entity.ToTable("pedido");

            entity.HasIndex(e => e.IdCliente, "fk_pedido_cliente");

            entity.HasIndex(e => e.RegistradoPor, "fk_pedido_registrado");

            entity.HasIndex(e => e.RevisadoPor, "fk_pedido_revisado");

            entity.Property(e => e.IdPedido).HasColumnName("id_pedido");
            entity.Property(e => e.Canal)
                .HasColumnType("enum('telefono','web')")
                .HasColumnName("canal");
            entity.Property(e => e.CosteEnvio)
                .HasPrecision(10, 2)
                .HasColumnName("coste_envio");
            entity.Property(e => e.Estado)
                .HasDefaultValueSql("'pendiente'")
                .HasColumnType("enum('pendiente','en_curso','entregado','cancelado')")
                .HasColumnName("estado");
            entity.Property(e => e.Fecha)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha");
            entity.Property(e => e.FormaPago)
                .HasColumnType("enum('tarjeta','efectivo','plazos','fecha_indicada','fraccionado')")
                .HasColumnName("forma_pago");
            entity.Property(e => e.IdCliente).HasColumnName("id_cliente");
            entity.Property(e => e.Impuestos)
                .HasPrecision(10, 2)
                .HasColumnName("impuestos");
            entity.Property(e => e.RegistradoPor).HasColumnName("registrado_por");
            entity.Property(e => e.RevisadoPor).HasColumnName("revisado_por");
            entity.Property(e => e.Subtotal)
                .HasPrecision(10, 2)
                .HasColumnName("subtotal");
            entity.Property(e => e.Tipo)
                .HasDefaultValueSql("'compra'")
                .HasColumnType("enum('compra','envio')")
                .HasColumnName("tipo");
            entity.Property(e => e.Total)
                .HasPrecision(10, 2)
                .HasColumnName("total");

            entity.HasOne(d => d.IdClienteNavigation).WithMany(p => p.Pedido)
                .HasForeignKey(d => d.IdCliente)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_pedido_cliente");

            entity.HasOne(d => d.RegistradoPorNavigation).WithMany(p => p.PedidoRegistradoPorNavigation)
                .HasForeignKey(d => d.RegistradoPor)
                .HasConstraintName("fk_pedido_registrado");

            entity.HasOne(d => d.RevisadoPorNavigation).WithMany(p => p.PedidoRevisadoPorNavigation)
                .HasForeignKey(d => d.RevisadoPor)
                .HasConstraintName("fk_pedido_revisado");
        });

        modelBuilder.Entity<Permiso>(entity =>
        {
            entity.HasKey(e => e.IdPermiso).HasName("PRIMARY");

            entity.ToTable("permiso");

            entity.HasIndex(e => e.Codigo, "codigo").IsUnique();

            entity.Property(e => e.IdPermiso).HasColumnName("id_permiso");
            entity.Property(e => e.Codigo)
                .HasMaxLength(50)
                .HasColumnName("codigo");
            entity.Property(e => e.Descripcion)
                .HasMaxLength(255)
                .HasColumnName("descripcion");
            entity.Property(e => e.Modulo)
                .HasMaxLength(50)
                .HasColumnName("modulo");
        });

        modelBuilder.Entity<PosicionVehiculo>(entity =>
        {
            entity.HasKey(e => e.IdPosicion).HasName("PRIMARY");

            entity.ToTable("posicion_vehiculo");

            entity.HasIndex(e => e.IdRuta, "fk_posicion_ruta");

            entity.HasIndex(e => new { e.IdVehiculo, e.FechaHora }, "idx_posicion_vehiculo_fecha");

            entity.Property(e => e.IdPosicion).HasColumnName("id_posicion");
            entity.Property(e => e.FechaHora)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_hora");
            entity.Property(e => e.IdRuta).HasColumnName("id_ruta");
            entity.Property(e => e.IdVehiculo).HasColumnName("id_vehiculo");
            entity.Property(e => e.Latitud)
                .HasPrecision(9, 6)
                .HasColumnName("latitud");
            entity.Property(e => e.Longitud)
                .HasPrecision(9, 6)
                .HasColumnName("longitud");
            entity.Property(e => e.Simulada).HasColumnName("simulada");

            entity.HasOne(d => d.IdRutaNavigation).WithMany(p => p.PosicionVehiculo)
                .HasForeignKey(d => d.IdRuta)
                .HasConstraintName("fk_posicion_ruta");

            entity.HasOne(d => d.IdVehiculoNavigation).WithMany(p => p.PosicionVehiculo)
                .HasForeignKey(d => d.IdVehiculo)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_posicion_vehiculo");
        });

        modelBuilder.Entity<Producto>(entity =>
        {
            entity.HasKey(e => e.IdProducto).HasName("PRIMARY");

            entity.ToTable("producto");

            entity.HasIndex(e => e.IdCategoria, "fk_producto_categoria");

            entity.HasIndex(e => e.IdProveedor, "fk_producto_proveedor");

            entity.HasIndex(e => new { e.IdEmpresa, e.Sku }, "uq_producto_empresa_sku").IsUnique();

            entity.Property(e => e.IdProducto).HasColumnName("id_producto");
            entity.Property(e => e.Activo)
                .IsRequired()
                .HasDefaultValueSql("'1'")
                .HasColumnName("activo");
            entity.Property(e => e.AltoCm)
                .HasPrecision(6, 2)
                .HasColumnName("alto_cm");
            entity.Property(e => e.AnchoCm)
                .HasPrecision(6, 2)
                .HasColumnName("ancho_cm");
            entity.Property(e => e.Descripcion)
                .HasColumnType("text")
                .HasColumnName("descripcion");
            entity.Property(e => e.Fragil).HasColumnName("fragil");
            entity.Property(e => e.IdCategoria).HasColumnName("id_categoria");
            entity.Property(e => e.IdEmpresa).HasColumnName("id_empresa");
            entity.Property(e => e.IdProveedor).HasColumnName("id_proveedor");
            entity.Property(e => e.ImagenUrl)
                .HasMaxLength(255)
                .HasColumnName("imagen_url");
            entity.Property(e => e.IvaPorcentaje)
                .HasPrecision(5, 2)
                .HasDefaultValueSql("'21.00'")
                .HasColumnName("iva_porcentaje");
            entity.Property(e => e.LargoCm)
                .HasPrecision(6, 2)
                .HasColumnName("largo_cm");
            entity.Property(e => e.Nombre)
                .HasMaxLength(150)
                .HasColumnName("nombre");
            entity.Property(e => e.PesoKg)
                .HasPrecision(6, 2)
                .HasColumnName("peso_kg");
            entity.Property(e => e.Precio)
                .HasPrecision(10, 2)
                .HasColumnName("precio");
            entity.Property(e => e.Sku)
                .HasMaxLength(50)
                .HasColumnName("sku");
            entity.Property(e => e.OrigenEnvio)
                .HasDefaultValueSql("'amason'")
                .HasColumnType("enum('amason','vendedor')")
                .HasColumnName("origen_envio");
            entity.Property(e => e.Stock).HasColumnName("stock");
            entity.Property(e => e.StockMinimo).HasColumnName("stock_minimo");

            entity.HasOne(d => d.IdCategoriaNavigation).WithMany(p => p.Producto)
                .HasForeignKey(d => d.IdCategoria)
                .HasConstraintName("fk_producto_categoria");

            entity.HasOne(d => d.IdEmpresaNavigation).WithMany(p => p.Producto)
                .HasForeignKey(d => d.IdEmpresa)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_producto_empresa");

            entity.HasOne(d => d.IdProveedorNavigation).WithMany(p => p.Producto)
                .HasForeignKey(d => d.IdProveedor)
                .HasConstraintName("fk_producto_proveedor");
        });

        modelBuilder.Entity<Vendedor>(entity =>
        {
            entity.HasKey(e => e.IdCliente).HasName("PRIMARY");

            entity.ToTable("vendedor");

            entity.Property(e => e.IdCliente).ValueGeneratedNever().HasColumnName("id_cliente");
            entity.Property(e => e.Descripcion).HasMaxLength(1000).HasColumnName("descripcion");
            entity.Property(e => e.DireccionAlmacen).HasMaxLength(255).HasColumnName("direccion_almacen");
            entity.Property(e => e.CiudadAlmacen).HasMaxLength(100).HasColumnName("ciudad_almacen");
            entity.Property(e => e.CpAlmacen).HasMaxLength(5).HasColumnName("cp_almacen");
            entity.Property(e => e.Estado).HasColumnType("enum('pendiente','aprobada','rechazada')").HasColumnName("estado");
            entity.Property(e => e.MotivoRechazo).HasMaxLength(255).HasColumnName("motivo_rechazo");
            entity.Property(e => e.FechaSolicitud).HasColumnType("datetime").HasColumnName("fecha_solicitud");
            entity.Property(e => e.FechaRevision).HasColumnType("datetime").HasColumnName("fecha_revision");
            entity.Property(e => e.RevisadoPor).HasColumnName("revisado_por");

            entity.HasOne(d => d.IdClienteNavigation).WithOne(p => p.Vendedor)
                .HasForeignKey<Vendedor>(d => d.IdCliente)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_vendedor_cliente");

            entity.HasOne(d => d.RevisadoPorNavigation).WithMany()
                .HasForeignKey(d => d.RevisadoPor)
                .HasConstraintName("fk_vendedor_revisado");
        });

        modelBuilder.Entity<Proveedor>(entity =>
        {
            entity.HasKey(e => e.IdProveedor).HasName("PRIMARY");

            entity.ToTable("proveedor");

            entity.HasIndex(e => e.Cif, "cif").IsUnique();

            entity.Property(e => e.IdProveedor).HasColumnName("id_proveedor");
            entity.Property(e => e.Activo)
                .IsRequired()
                .HasDefaultValueSql("'1'")
                .HasColumnName("activo");
            entity.Property(e => e.Cif)
                .HasMaxLength(9)
                .HasColumnName("cif");
            entity.Property(e => e.Direccion)
                .HasMaxLength(255)
                .HasColumnName("direccion");
            entity.Property(e => e.Email)
                .HasMaxLength(150)
                .HasColumnName("email");
            entity.Property(e => e.Nombre)
                .HasMaxLength(150)
                .HasColumnName("nombre");
            entity.Property(e => e.Telefono)
                .HasMaxLength(20)
                .HasColumnName("telefono");
        });

        modelBuilder.Entity<PuntoColaborador>(entity =>
        {
            entity.HasKey(e => e.IdUsuario).HasName("PRIMARY");

            entity.ToTable("punto_colaborador");

            entity.HasIndex(e => e.Cif, "cif").IsUnique();

            entity.HasIndex(e => e.AprobadoPor, "fk_punto_aprobado");

            entity.Property(e => e.IdUsuario)
                .ValueGeneratedNever()
                .HasColumnName("id_usuario");
            entity.Property(e => e.Activo)
                .IsRequired()
                .HasDefaultValueSql("'1'")
                .HasColumnName("activo");
            entity.Property(e => e.AprobadoPor).HasColumnName("aprobado_por");
            entity.Property(e => e.Cif)
                .HasMaxLength(9)
                .HasColumnName("cif");
            entity.Property(e => e.Ciudad)
                .HasMaxLength(100)
                .HasColumnName("ciudad");
            entity.Property(e => e.CodigoPostal)
                .HasMaxLength(5)
                .HasColumnName("codigo_postal");
            entity.Property(e => e.Direccion)
                .HasMaxLength(255)
                .HasColumnName("direccion");
            entity.Property(e => e.Estado)
                .HasDefaultValueSql("'pendiente'")
                .HasColumnType("enum('pendiente','aprobada','rechazada')")
                .HasColumnName("estado");
            entity.Property(e => e.FechaAprobacion)
                .HasColumnType("datetime")
                .HasColumnName("fecha_aprobacion");
            entity.Property(e => e.FechaSolicitud)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_solicitud");
            entity.Property(e => e.Horario)
                .HasMaxLength(100)
                .HasColumnName("horario");
            entity.Property(e => e.Latitud)
                .HasPrecision(9, 6)
                .HasColumnName("latitud");
            entity.Property(e => e.Longitud)
                .HasPrecision(9, 6)
                .HasColumnName("longitud");
            entity.Property(e => e.NombreComercial)
                .HasMaxLength(150)
                .HasColumnName("nombre_comercial");
            entity.Property(e => e.PorcentajeComision)
                .HasPrecision(5, 2)
                .HasColumnName("porcentaje_comision");
            entity.Property(e => e.Propio).HasColumnName("propio");
            entity.Property(e => e.Telefono)
                .HasMaxLength(20)
                .HasColumnName("telefono");

            entity.HasOne(d => d.AprobadoPorNavigation).WithMany(p => p.PuntoColaborador)
                .HasForeignKey(d => d.AprobadoPor)
                .HasConstraintName("fk_punto_aprobado");

            entity.HasOne(d => d.IdUsuarioNavigation).WithOne(p => p.PuntoColaborador)
                .HasForeignKey<PuntoColaborador>(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_punto_usuario");
        });

        modelBuilder.Entity<Reclamacion>(entity =>
        {
            entity.HasKey(e => e.IdReclamacion).HasName("PRIMARY");

            entity.ToTable("reclamacion");

            entity.HasIndex(e => e.AsignadoA, "fk_reclamacion_asignado");

            entity.HasIndex(e => e.IdCliente, "fk_reclamacion_cliente");

            entity.HasIndex(e => e.IdDocumento, "fk_reclamacion_documento");

            entity.HasIndex(e => e.IdPaquete, "fk_reclamacion_paquete");

            entity.HasIndex(e => e.IdPedido, "fk_reclamacion_pedido");

            entity.HasIndex(e => e.IdProducto, "fk_reclamacion_producto");

            entity.HasIndex(e => e.RegistradoPor, "fk_reclamacion_registrado");

            entity.HasIndex(e => new { e.IdDepartamento, e.Estado }, "idx_reclamacion_departamento");

            entity.HasIndex(e => new { e.Estado, e.Prioridad }, "idx_reclamacion_estado");

            entity.HasIndex(e => e.Numero, "numero").IsUnique();

            entity.Property(e => e.IdReclamacion).HasColumnName("id_reclamacion");
            entity.Property(e => e.AsignadoA).HasColumnName("asignado_a");
            entity.Property(e => e.Asunto)
                .HasMaxLength(200)
                .HasColumnName("asunto");
            entity.Property(e => e.Canal)
                .HasColumnType("enum('telefono','email','web','presencial')")
                .HasColumnName("canal");
            entity.Property(e => e.Descripcion)
                .HasColumnType("text")
                .HasColumnName("descripcion");
            entity.Property(e => e.Estado)
                .HasDefaultValueSql("'abierta'")
                .HasColumnType("enum('abierta','en_curso','resuelta','rechazada')")
                .HasColumnName("estado");
            entity.Property(e => e.Fecha)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha");
            entity.Property(e => e.FechaLimite).HasColumnName("fecha_limite");
            entity.Property(e => e.FechaResolucion)
                .HasColumnType("datetime")
                .HasColumnName("fecha_resolucion");
            entity.Property(e => e.IdCliente).HasColumnName("id_cliente");
            entity.Property(e => e.IdDepartamento).HasColumnName("id_departamento");
            entity.Property(e => e.IdDocumento).HasColumnName("id_documento");
            entity.Property(e => e.IdPaquete).HasColumnName("id_paquete");
            entity.Property(e => e.IdPedido).HasColumnName("id_pedido");
            entity.Property(e => e.IdProducto).HasColumnName("id_producto");
            entity.Property(e => e.ImporteCompensacion)
                .HasPrecision(10, 2)
                .HasColumnName("importe_compensacion");
            entity.Property(e => e.Motivo)
                .HasColumnType("enum('retraso','paquete_danado','paquete_perdido','producto_defectuoso','producto_equivocado','cobro_incorrecto','atencion_recibida','otro')")
                .HasColumnName("motivo");
            entity.Property(e => e.Numero)
                .HasMaxLength(20)
                .HasColumnName("numero");
            entity.Property(e => e.Prioridad)
                .HasDefaultValueSql("'media'")
                .HasColumnType("enum('baja','media','alta','urgente')")
                .HasColumnName("prioridad");
            entity.Property(e => e.RegistradoPor).HasColumnName("registrado_por");
            entity.Property(e => e.Resolucion)
                .HasColumnType("text")
                .HasColumnName("resolucion");
            entity.Property(e => e.TipoResolucion)
                .HasColumnType("enum('reembolso','reenvio','sustitucion','compensacion','sin_accion')")
                .HasColumnName("tipo_resolucion");

            entity.HasOne(d => d.AsignadoANavigation).WithMany(p => p.ReclamacionAsignadoANavigation)
                .HasForeignKey(d => d.AsignadoA)
                .HasConstraintName("fk_reclamacion_asignado");

            entity.HasOne(d => d.IdClienteNavigation).WithMany(p => p.Reclamacion)
                .HasForeignKey(d => d.IdCliente)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_reclamacion_cliente");

            entity.HasOne(d => d.IdDepartamentoNavigation).WithMany(p => p.Reclamacion)
                .HasForeignKey(d => d.IdDepartamento)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_reclamacion_departamento");

            entity.HasOne(d => d.IdDocumentoNavigation).WithMany(p => p.Reclamacion)
                .HasForeignKey(d => d.IdDocumento)
                .HasConstraintName("fk_reclamacion_documento");

            entity.HasOne(d => d.IdPaqueteNavigation).WithMany(p => p.Reclamacion)
                .HasForeignKey(d => d.IdPaquete)
                .HasConstraintName("fk_reclamacion_paquete");

            entity.HasOne(d => d.IdPedidoNavigation).WithMany(p => p.Reclamacion)
                .HasForeignKey(d => d.IdPedido)
                .HasConstraintName("fk_reclamacion_pedido");

            entity.HasOne(d => d.IdProductoNavigation).WithMany(p => p.Reclamacion)
                .HasForeignKey(d => d.IdProducto)
                .HasConstraintName("fk_reclamacion_producto");

            entity.HasOne(d => d.RegistradoPorNavigation).WithMany(p => p.ReclamacionRegistradoPorNavigation)
                .HasForeignKey(d => d.RegistradoPor)
                .HasConstraintName("fk_reclamacion_registrado");
        });

        modelBuilder.Entity<ReclamacionSeguimiento>(entity =>
        {
            entity.HasKey(e => e.IdReclamacionSeguimiento).HasName("PRIMARY");

            entity.ToTable("reclamacion_seguimiento");

            entity.HasIndex(e => e.AsignadoA, "fk_recseg_asignado");

            entity.HasIndex(e => e.IdDepartamento, "fk_recseg_departamento");

            entity.HasIndex(e => e.IdUsuario, "fk_recseg_usuario");

            entity.HasIndex(e => new { e.IdReclamacion, e.Fecha }, "idx_recseg_reclamacion");

            entity.Property(e => e.IdReclamacionSeguimiento).HasColumnName("id_reclamacion_seguimiento");
            entity.Property(e => e.AsignadoA).HasColumnName("asignado_a");
            entity.Property(e => e.Comentario)
                .HasColumnType("text")
                .HasColumnName("comentario");
            entity.Property(e => e.EstadoAnterior)
                .HasColumnType("enum('abierta','en_curso','resuelta','rechazada')")
                .HasColumnName("estado_anterior");
            entity.Property(e => e.EstadoNuevo)
                .HasColumnType("enum('abierta','en_curso','resuelta','rechazada')")
                .HasColumnName("estado_nuevo");
            entity.Property(e => e.Fecha)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha");
            entity.Property(e => e.IdDepartamento).HasColumnName("id_departamento");
            entity.Property(e => e.IdReclamacion).HasColumnName("id_reclamacion");
            entity.Property(e => e.IdUsuario).HasColumnName("id_usuario");
            entity.Property(e => e.Tipo)
                .HasColumnType("enum('comentario','cambio_estado','reasignacion','contacto_cliente')")
                .HasColumnName("tipo");
            entity.Property(e => e.VisibleCliente).HasColumnName("visible_cliente");

            entity.HasOne(d => d.AsignadoANavigation).WithMany(p => p.ReclamacionSeguimiento)
                .HasForeignKey(d => d.AsignadoA)
                .HasConstraintName("fk_recseg_asignado");

            entity.HasOne(d => d.IdDepartamentoNavigation).WithMany(p => p.ReclamacionSeguimiento)
                .HasForeignKey(d => d.IdDepartamento)
                .HasConstraintName("fk_recseg_departamento");

            entity.HasOne(d => d.IdReclamacionNavigation).WithMany(p => p.ReclamacionSeguimiento)
                .HasForeignKey(d => d.IdReclamacion)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_recseg_reclamacion");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.ReclamacionSeguimiento)
                .HasForeignKey(d => d.IdUsuario)
                .HasConstraintName("fk_recseg_usuario");
        });

        modelBuilder.Entity<RegistroActividad>(entity =>
        {
            entity.HasKey(e => e.IdRegistro).HasName("PRIMARY");

            entity.ToTable("registro_actividad");

            entity.HasIndex(e => e.IdUsuario, "fk_registro_usuario");

            entity.HasIndex(e => e.Fecha, "idx_registro_fecha");

            entity.Property(e => e.IdRegistro).HasColumnName("id_registro");
            entity.Property(e => e.Accion)
                .HasMaxLength(50)
                .HasColumnName("accion");
            entity.Property(e => e.Detalle)
                .HasColumnType("text")
                .HasColumnName("detalle");
            entity.Property(e => e.Fecha)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha");
            entity.Property(e => e.IdAfectado).HasColumnName("id_afectado");
            entity.Property(e => e.IdUsuario).HasColumnName("id_usuario");
            entity.Property(e => e.Resultado)
                .HasDefaultValueSql("'correcto'")
                .HasColumnType("enum('correcto','error')")
                .HasColumnName("resultado");
            entity.Property(e => e.TablaAfectada)
                .HasMaxLength(50)
                .HasColumnName("tabla_afectada");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.RegistroActividad)
                .HasForeignKey(d => d.IdUsuario)
                .HasConstraintName("fk_registro_usuario");
        });

        modelBuilder.Entity<Resena>(entity =>
        {
            entity.HasKey(e => e.IdResena).HasName("PRIMARY");

            entity.ToTable("resena");

            entity.HasIndex(e => e.IdProducto, "fk_resena_producto");

            entity.HasIndex(e => new { e.IdCliente, e.IdProducto }, "uq_resena_cliente_producto").IsUnique();

            entity.Property(e => e.IdResena).HasColumnName("id_resena");
            entity.Property(e => e.Comentario)
                .HasColumnType("text")
                .HasColumnName("comentario");
            entity.Property(e => e.Fecha)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha");
            entity.Property(e => e.IdCliente).HasColumnName("id_cliente");
            entity.Property(e => e.IdProducto).HasColumnName("id_producto");
            entity.Property(e => e.Puntuacion).HasColumnName("puntuacion");

            entity.HasOne(d => d.IdClienteNavigation).WithMany(p => p.Resena)
                .HasForeignKey(d => d.IdCliente)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_resena_cliente");

            entity.HasOne(d => d.IdProductoNavigation).WithMany(p => p.Resena)
                .HasForeignKey(d => d.IdProducto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_resena_producto");
        });

        modelBuilder.Entity<Rol>(entity =>
        {
            entity.HasKey(e => e.IdRol).HasName("PRIMARY");

            entity.ToTable("rol");

            entity.HasIndex(e => e.IdDepartamento, "fk_rol_departamento");

            entity.HasIndex(e => e.Nombre, "nombre").IsUnique();

            entity.Property(e => e.IdRol).HasColumnName("id_rol");
            entity.Property(e => e.Descripcion)
                .HasMaxLength(255)
                .HasColumnName("descripcion");
            entity.Property(e => e.EsDeSistema).HasColumnName("es_de_sistema");
            entity.Property(e => e.IdDepartamento).HasColumnName("id_departamento");
            entity.Property(e => e.Nombre)
                .HasMaxLength(50)
                .HasColumnName("nombre");

            entity.HasOne(d => d.IdDepartamentoNavigation).WithMany(p => p.Rol)
                .HasForeignKey(d => d.IdDepartamento)
                .HasConstraintName("fk_rol_departamento");
        });

        modelBuilder.Entity<RolPermiso>(entity =>
        {
            entity.HasKey(e => new { e.IdRol, e.IdPermiso })
                .HasName("PRIMARY")
                .HasAnnotation("MySql:IndexPrefixLength", new[] { 0, 0 });

            entity.ToTable("rol_permiso");

            entity.HasIndex(e => e.IdPermiso, "fk_rolpermiso_permiso");

            entity.Property(e => e.IdRol).HasColumnName("id_rol");
            entity.Property(e => e.IdPermiso).HasColumnName("id_permiso");
            entity.Property(e => e.Nivel)
                .HasDefaultValueSql("'leer'")
                .HasColumnType("enum('leer','editar','total')")
                .HasColumnName("nivel");

            entity.HasOne(d => d.IdPermisoNavigation).WithMany(p => p.RolPermiso)
                .HasForeignKey(d => d.IdPermiso)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_rolpermiso_permiso");

            entity.HasOne(d => d.IdRolNavigation).WithMany(p => p.RolPermiso)
                .HasForeignKey(d => d.IdRol)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_rolpermiso_rol");
        });

        modelBuilder.Entity<Ruta>(entity =>
        {
            entity.HasKey(e => e.IdRuta).HasName("PRIMARY");

            entity.ToTable("ruta");

            entity.HasIndex(e => e.IdAlmacen, "fk_ruta_almacen");

            entity.HasIndex(e => e.IdRepartidor, "fk_ruta_repartidor");

            entity.HasIndex(e => e.RevisadaPor, "fk_ruta_revisada");

            entity.HasIndex(e => e.IdVehiculo, "fk_ruta_vehiculo");

            entity.HasIndex(e => e.Fecha, "idx_ruta_fecha");

            entity.Property(e => e.IdRuta).HasColumnName("id_ruta");
            entity.Property(e => e.DistanciaKm)
                .HasPrecision(7, 2)
                .HasColumnName("distancia_km");
            entity.Property(e => e.Estado)
                .HasDefaultValueSql("'planificada'")
                .HasColumnType("enum('planificada','en_curso','finalizada')")
                .HasColumnName("estado");
            entity.Property(e => e.Fecha).HasColumnName("fecha");
            entity.Property(e => e.HoraFin)
                .HasColumnType("time")
                .HasColumnName("hora_fin");
            entity.Property(e => e.HoraInicio)
                .HasColumnType("time")
                .HasColumnName("hora_inicio");
            entity.Property(e => e.IdAlmacen).HasColumnName("id_almacen");
            entity.Property(e => e.IdRepartidor).HasColumnName("id_repartidor");
            entity.Property(e => e.IdVehiculo).HasColumnName("id_vehiculo");
            entity.Property(e => e.RecorridoPrevisto)
                .HasColumnType("json")
                .HasColumnName("recorrido_previsto");
            entity.Property(e => e.RevisadaPor).HasColumnName("revisada_por");

            entity.HasOne(d => d.IdAlmacenNavigation).WithMany(p => p.Ruta)
                .HasForeignKey(d => d.IdAlmacen)
                .HasConstraintName("fk_ruta_almacen");

            entity.HasOne(d => d.IdRepartidorNavigation).WithMany(p => p.RutaIdRepartidorNavigation)
                .HasForeignKey(d => d.IdRepartidor)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_ruta_repartidor");

            entity.HasOne(d => d.IdVehiculoNavigation).WithMany(p => p.Ruta)
                .HasForeignKey(d => d.IdVehiculo)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_ruta_vehiculo");

            entity.HasOne(d => d.RevisadaPorNavigation).WithMany(p => p.RutaRevisadaPorNavigation)
                .HasForeignKey(d => d.RevisadaPor)
                .HasConstraintName("fk_ruta_revisada");
        });

        modelBuilder.Entity<Solicitud>(entity =>
        {
            entity.HasKey(e => e.IdSolicitud).HasName("PRIMARY");

            entity.ToTable("solicitud");

            entity.HasIndex(e => e.RespondidoPor, "fk_solicitud_respondido");

            entity.HasIndex(e => e.IdUsuario, "fk_solicitud_usuario");

            entity.HasIndex(e => new { e.Etiqueta, e.Estado }, "idx_solicitud_etiqueta_estado");

            entity.Property(e => e.IdSolicitud).HasColumnName("id_solicitud");
            entity.Property(e => e.Asunto)
                .HasMaxLength(200)
                .HasColumnName("asunto");
            entity.Property(e => e.Estado)
                .HasDefaultValueSql("'enviada'")
                .HasColumnType("enum('enviada','en_curso','respondida')")
                .HasColumnName("estado");
            entity.Property(e => e.Etiqueta)
                .HasDefaultValueSql("'otro'")
                .HasColumnType("enum('presupuesto','cambio_datos','incidencia','otro')")
                .HasColumnName("etiqueta");
            entity.Property(e => e.Fecha)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha");
            entity.Property(e => e.FechaRespuesta)
                .HasColumnType("datetime")
                .HasColumnName("fecha_respuesta");
            entity.Property(e => e.IdUsuario).HasColumnName("id_usuario");
            entity.Property(e => e.Mensaje)
                .HasColumnType("text")
                .HasColumnName("mensaje");
            entity.Property(e => e.RespondidoPor).HasColumnName("respondido_por");
            entity.Property(e => e.Respuesta)
                .HasColumnType("text")
                .HasColumnName("respuesta");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.Solicitud)
                .HasForeignKey(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_solicitud_usuario");

            entity.HasOne(d => d.RespondidoPorNavigation).WithMany(p => p.Solicitud)
                .HasForeignKey(d => d.RespondidoPor)
                .HasConstraintName("fk_solicitud_respondido");
        });

        modelBuilder.Entity<Tarifa>(entity =>
        {
            entity.HasKey(e => e.IdTarifa).HasName("PRIMARY");

            entity.ToTable("tarifa");

            entity.Property(e => e.IdTarifa).HasColumnName("id_tarifa");
            entity.Property(e => e.Activa)
                .IsRequired()
                .HasDefaultValueSql("'1'")
                .HasColumnName("activa");
            entity.Property(e => e.PesoMaxKg)
                .HasPrecision(6, 2)
                .HasColumnName("peso_max_kg");
            entity.Property(e => e.Precio)
                .HasPrecision(10, 2)
                .HasColumnName("precio");
            entity.Property(e => e.Tamano)
                .HasColumnType("enum('S','M','L','XL')")
                .HasColumnName("tamano");
            entity.Property(e => e.TipoEnvio)
                .HasColumnType("enum('carta','paquete')")
                .HasColumnName("tipo_envio");
        });

        modelBuilder.Entity<Texto>(entity =>
        {
            entity.HasKey(e => e.IdTexto).HasName("PRIMARY");

            entity.ToTable("texto");

            entity.HasIndex(e => e.Clave, "clave").IsUnique();

            entity.HasIndex(e => e.IdPantalla, "fk_texto_pantalla");

            entity.Property(e => e.IdTexto).HasColumnName("id_texto");
            entity.Property(e => e.Activo)
                .IsRequired()
                .HasDefaultValueSql("'1'")
                .HasColumnName("activo");
            entity.Property(e => e.Clave)
                .HasMaxLength(150)
                .HasColumnName("clave");
            entity.Property(e => e.Descripcion)
                .HasMaxLength(255)
                .HasColumnName("descripcion");
            entity.Property(e => e.Editable)
                .IsRequired()
                .HasDefaultValueSql("'1'")
                .HasColumnName("editable");
            entity.Property(e => e.IdPantalla).HasColumnName("id_pantalla");
            entity.Property(e => e.LongitudMaxima).HasColumnName("longitud_maxima");
            entity.Property(e => e.Tipo)
                .HasColumnType("enum('titulo','subtitulo','parrafo','etiqueta','boton','enlace','menu','mensaje','error','ayuda','estado','aviso','email','otro')")
                .HasColumnName("tipo");

            entity.HasOne(d => d.IdPantallaNavigation).WithMany(p => p.Texto)
                .HasForeignKey(d => d.IdPantalla)
                .HasConstraintName("fk_texto_pantalla");
        });

        modelBuilder.Entity<TextoTraduccion>(entity =>
        {
            entity.HasKey(e => new { e.IdTexto, e.IdIdioma })
                .HasName("PRIMARY")
                .HasAnnotation("MySql:IndexPrefixLength", new[] { 0, 0 });

            entity.ToTable("texto_traduccion");

            entity.HasIndex(e => e.IdIdioma, "fk_textotrad_idioma");

            entity.HasIndex(e => e.ModificadoPor, "fk_textotrad_usuario");

            entity.Property(e => e.IdTexto).HasColumnName("id_texto");
            entity.Property(e => e.IdIdioma).HasColumnName("id_idioma");
            entity.Property(e => e.FechaModificacion)
                .ValueGeneratedOnAddOrUpdate()
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_modificacion");
            entity.Property(e => e.ModificadoPor).HasColumnName("modificado_por");
            entity.Property(e => e.Revisado).HasColumnName("revisado");
            entity.Property(e => e.Valor)
                .HasColumnType("text")
                .HasColumnName("valor");

            entity.HasOne(d => d.IdIdiomaNavigation).WithMany(p => p.TextoTraduccion)
                .HasForeignKey(d => d.IdIdioma)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_textotrad_idioma");

            entity.HasOne(d => d.IdTextoNavigation).WithMany(p => p.TextoTraduccion)
                .HasForeignKey(d => d.IdTexto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_textotrad_texto");

            entity.HasOne(d => d.ModificadoPorNavigation).WithMany(p => p.TextoTraduccion)
                .HasForeignKey(d => d.ModificadoPor)
                .HasConstraintName("fk_textotrad_usuario");
        });

        modelBuilder.Entity<TokenUsuario>(entity =>
        {
            entity.HasKey(e => e.IdTokenUsuario).HasName("PRIMARY");

            entity.ToTable("token_usuario");

            entity.HasIndex(e => new { e.IdUsuario, e.Tipo }, "idx_token_usuario_tipo");

            entity.HasIndex(e => e.TokenHash, "token_hash").IsUnique();

            entity.Property(e => e.IdTokenUsuario).HasColumnName("id_token_usuario");
            entity.Property(e => e.FechaCaducidad)
                .HasColumnType("datetime")
                .HasColumnName("fecha_caducidad");
            entity.Property(e => e.FechaCreacion)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_creacion");
            entity.Property(e => e.FechaUso)
                .HasColumnType("datetime")
                .HasColumnName("fecha_uso");
            entity.Property(e => e.IdUsuario).HasColumnName("id_usuario");
            entity.Property(e => e.Ip)
                .HasMaxLength(45)
                .HasColumnName("ip");
            entity.Property(e => e.Revocado).HasColumnName("revocado");
            entity.Property(e => e.Tipo)
                .HasColumnType("enum('refresco','recuperacion_password')")
                .HasColumnName("tipo");
            entity.Property(e => e.TokenHash).HasColumnName("token_hash");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.TokenUsuario)
                .HasForeignKey(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_token_usuario");
        });

        modelBuilder.Entity<TransaccionRedsys>(entity =>
        {
            entity.HasKey(e => e.IdTransaccionRedsys).HasName("PRIMARY");

            entity.ToTable("transaccion_redsys");

            entity.HasIndex(e => e.DsOrder, "ds_order").IsUnique();

            entity.HasIndex(e => e.IdPago, "fk_transaccion_pago");

            entity.Property(e => e.IdTransaccionRedsys).HasColumnName("id_transaccion_redsys");
            entity.Property(e => e.CodigoAutorizacion)
                .HasMaxLength(20)
                .HasColumnName("codigo_autorizacion");
            entity.Property(e => e.CodigoRespuesta)
                .HasMaxLength(10)
                .HasColumnName("codigo_respuesta");
            entity.Property(e => e.DatosRespuesta)
                .HasColumnType("json")
                .HasColumnName("datos_respuesta");
            entity.Property(e => e.DsOrder)
                .HasMaxLength(12)
                .HasColumnName("ds_order");
            entity.Property(e => e.Estado)
                .HasDefaultValueSql("'iniciada'")
                .HasColumnType("enum('iniciada','autorizada','denegada','error')")
                .HasColumnName("estado");
            entity.Property(e => e.Fecha)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha");
            entity.Property(e => e.IdPago).HasColumnName("id_pago");
            entity.Property(e => e.Importe)
                .HasPrecision(10, 2)
                .HasColumnName("importe");
            entity.Property(e => e.Tipo)
                .HasDefaultValueSql("'pago'")
                .HasColumnType("enum('pago','devolucion')")
                .HasColumnName("tipo");

            entity.HasOne(d => d.IdPagoNavigation).WithMany(p => p.TransaccionRedsys)
                .HasForeignKey(d => d.IdPago)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_transaccion_pago");
        });

        modelBuilder.Entity<Usuario>(entity =>
        {
            entity.HasKey(e => e.IdUsuario).HasName("PRIMARY");

            entity.ToTable("usuario");

            entity.HasIndex(e => e.Dni, "dni").IsUnique();

            entity.HasIndex(e => e.Email, "email").IsUnique();

            entity.HasIndex(e => e.EtiquetaCorreo, "etiqueta_correo").IsUnique();

            entity.HasIndex(e => e.IdIdioma, "fk_usuario_idioma");

            entity.HasIndex(e => e.IdRol, "fk_usuario_rol");

            entity.HasIndex(e => e.NombreUsuario, "nombre_usuario").IsUnique();

            entity.HasIndex(e => e.EmailBase, "uq_usuario_email_base").IsUnique();

            entity.Property(e => e.IdUsuario).HasColumnName("id_usuario");
            entity.Property(e => e.Activo)
                .IsRequired()
                .HasDefaultValueSql("'1'")
                .HasColumnName("activo");
            entity.Property(e => e.Apellidos)
                .HasMaxLength(150)
                .HasColumnName("apellidos");
            entity.Property(e => e.BloqueadoHasta)
                .HasColumnType("datetime")
                .HasColumnName("bloqueado_hasta");
            entity.Property(e => e.DebeCambiarPassword).HasColumnName("debe_cambiar_password");
            entity.Property(e => e.Dni)
                .HasMaxLength(9)
                .HasColumnName("dni");
            entity.Property(e => e.Email)
                .HasMaxLength(150)
                .HasColumnName("email");
            entity.Property(e => e.EmailBase)
                .HasMaxLength(150)
                .HasComputedColumnSql("if((lower(substring_index(trim(`email`),_utf8mb4'@',-(1))) in (_utf8mb4'gmail.com',_utf8mb4'googlemail.com')),concat(replace(lower(substring_index(substring_index(trim(`email`),_utf8mb4'@',1),_utf8mb4'+',1)),_utf8mb4'.',_utf8mb4''),_utf8mb4'@gmail.com'),lower(concat(substring_index(substring_index(trim(`email`),_utf8mb4'@',1),_utf8mb4'+',1),_utf8mb4'@',substring_index(trim(`email`),_utf8mb4'@',-(1)))))", true)
                .HasColumnName("email_base");
            entity.Property(e => e.EtiquetaCorreo)
                .HasMaxLength(64)
                .HasColumnName("etiqueta_correo");
            entity.Property(e => e.FechaAceptacionPrivacidad)
                .HasColumnType("datetime")
                .HasColumnName("fecha_aceptacion_privacidad");
            entity.Property(e => e.FechaAlta)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_alta");
            entity.Property(e => e.IdIdioma).HasColumnName("id_idioma");
            entity.Property(e => e.IdRol).HasColumnName("id_rol");
            entity.Property(e => e.IntentosFallidos).HasColumnName("intentos_fallidos");
            entity.Property(e => e.Nombre)
                .HasMaxLength(100)
                .HasColumnName("nombre");
            entity.Property(e => e.NombreUsuario)
                .HasMaxLength(50)
                .HasColumnName("nombre_usuario");
            entity.Property(e => e.PasswordHash)
                .HasMaxLength(255)
                .HasColumnName("password_hash");
            entity.Property(e => e.SelloSeguridad)
                .HasMaxLength(64)
                .HasColumnName("sello_seguridad");
            entity.Property(e => e.Telefono)
                .HasMaxLength(20)
                .HasColumnName("telefono");
            entity.Property(e => e.TipoEmail)
                .HasColumnType("enum('corporativo','personal')")
                .HasColumnName("tipo_email");
            entity.Property(e => e.UltimoAcceso)
                .HasColumnType("datetime")
                .HasColumnName("ultimo_acceso");
            entity.Property(e => e.Validado).HasColumnName("validado");

            entity.HasOne(d => d.IdIdiomaNavigation).WithMany(p => p.Usuario)
                .HasForeignKey(d => d.IdIdioma)
                .HasConstraintName("fk_usuario_idioma");

            entity.HasOne(d => d.IdRolNavigation).WithMany(p => p.Usuario)
                .HasForeignKey(d => d.IdRol)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_usuario_rol");
        });

        modelBuilder.Entity<UsuarioPermiso>(entity =>
        {
            entity.HasKey(e => new { e.IdUsuario, e.IdPermiso })
                .HasName("PRIMARY")
                .HasAnnotation("MySql:IndexPrefixLength", new[] { 0, 0 });

            entity.ToTable("usuario_permiso");

            entity.HasIndex(e => e.AsignadoPor, "fk_usuariopermiso_asignado");

            entity.HasIndex(e => e.IdPermiso, "fk_usuariopermiso_permiso");

            entity.Property(e => e.IdUsuario).HasColumnName("id_usuario");
            entity.Property(e => e.IdPermiso).HasColumnName("id_permiso");
            entity.Property(e => e.AsignadoPor).HasColumnName("asignado_por");
            entity.Property(e => e.FechaAsignacion)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("datetime")
                .HasColumnName("fecha_asignacion");
            entity.Property(e => e.Nivel)
                .HasDefaultValueSql("'leer'")
                .HasColumnType("enum('leer','editar','total')")
                .HasColumnName("nivel");

            entity.HasOne(d => d.AsignadoPorNavigation).WithMany(p => p.UsuarioPermisoAsignadoPorNavigation)
                .HasForeignKey(d => d.AsignadoPor)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_usuariopermiso_asignado");

            entity.HasOne(d => d.IdPermisoNavigation).WithMany(p => p.UsuarioPermiso)
                .HasForeignKey(d => d.IdPermiso)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_usuariopermiso_permiso");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.UsuarioPermisoIdUsuarioNavigation)
                .HasForeignKey(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_usuariopermiso_usuario");
        });

        modelBuilder.Entity<VContenidoPendiente>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_contenido_pendiente");

            entity.Property(e => e.Elemento)
                .HasMaxLength(150)
                .HasDefaultValueSql("''")
                .HasColumnName("elemento");
            entity.Property(e => e.Idioma)
                .HasMaxLength(5)
                .HasDefaultValueSql("''")
                .HasColumnName("idioma");
            entity.Property(e => e.Situacion)
                .HasMaxLength(21)
                .HasDefaultValueSql("''")
                .HasColumnName("situacion")
                .UseCollation("utf8mb4_0900_ai_ci");
            entity.Property(e => e.Tipo)
                .HasMaxLength(6)
                .HasDefaultValueSql("''")
                .HasColumnName("tipo")
                .UseCollation("utf8mb4_0900_ai_ci");
        });

        modelBuilder.Entity<VTexto>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_texto");

            entity.Property(e => e.Clave)
                .HasMaxLength(150)
                .HasColumnName("clave");
            entity.Property(e => e.Idioma)
                .HasMaxLength(5)
                .HasColumnName("idioma");
            entity.Property(e => e.Pantalla)
                .HasMaxLength(60)
                .HasColumnName("pantalla");
            entity.Property(e => e.SinTraducir).HasColumnName("sin_traducir");
            entity.Property(e => e.Tipo)
                .HasColumnType("enum('titulo','subtitulo','parrafo','etiqueta','boton','enlace','menu','mensaje','error','ayuda','estado','aviso','email','otro')")
                .HasColumnName("tipo");
            entity.Property(e => e.Valor)
                .HasColumnType("mediumtext")
                .HasColumnName("valor");
        });

        modelBuilder.Entity<Servicio>(entity =>
        {
            entity.HasKey(e => new { e.IdPunto, e.Codigo }).HasName("PRIMARY");

            entity.ToTable("servicio");

            entity.Property(e => e.IdPunto).HasColumnName("id_punto").ValueGeneratedNever();
            entity.Property(e => e.Codigo).HasColumnName("codigo").ValueGeneratedNever();
            entity.Property(e => e.Descripcion).HasMaxLength(255).HasColumnName("descripcion");
            entity.Property(e => e.Nombre).HasMaxLength(100).HasColumnName("nombre");

            entity.HasOne(d => d.IdPuntoNavigation).WithMany(p => p.Servicio)
                .HasForeignKey(d => d.IdPunto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_servicio_punto");
        });

        modelBuilder.Entity<Vehiculo>(entity =>
        {
            entity.HasKey(e => e.IdVehiculo).HasName("PRIMARY");

            entity.ToTable("vehiculo");

            entity.HasIndex(e => e.Matricula, "matricula").IsUnique();

            entity.Property(e => e.IdVehiculo).HasColumnName("id_vehiculo");
            entity.Property(e => e.CapacidadKg)
                .HasPrecision(8, 2)
                .HasColumnName("capacidad_kg");
            entity.Property(e => e.Estado)
                .HasDefaultValueSql("'disponible'")
                .HasColumnType("enum('disponible','en_ruta','taller','baja')")
                .HasColumnName("estado");
            entity.Property(e => e.Kilometros).HasColumnName("kilometros");
            entity.Property(e => e.Matricula)
                .HasMaxLength(10)
                .HasColumnName("matricula");
            entity.Property(e => e.Tipo)
                .HasColumnType("enum('furgoneta','moto','camion','monovolumen')")
                .HasColumnName("tipo");
            entity.Property(e => e.IdAlmacen).HasColumnName("id_almacen");

            entity.HasOne(d => d.IdAlmacenNavigation).WithMany(p => p.Vehiculo)
                .HasForeignKey(d => d.IdAlmacen)
                .HasConstraintName("fk_vehiculo_almacen");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
