import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

/** Los datos entre [corchetes] están pendientes de completar o de confirmar. */
const ESTILOS = `
  .pagina { padding-block: 2.5rem; max-width: 48rem; }
  h1 { margin: 0 0 0.5rem; }
  h2 { margin: 2.5rem 0 0.75rem; font-size: var(--t-xl); }
  h3 { margin: 1.5rem 0 0.375rem; font-size: var(--t-l); }
  ul { margin: 0 0 1em; padding-left: 1.25rem; display: grid; gap: 0.375rem; max-width: 68ch; }
  .tabla { margin-bottom: 1em; }
  .formulario-desistimiento { margin: 0; padding: 1.25rem; border: 1px solid var(--borde); border-radius: var(--radio-panel); background: var(--verde-claro); }
  .formulario-desistimiento p:last-child { margin: 0; }
`;

@Component({
  selector: 'app-privacidad',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <article class="contenedor pagina">
      <h1>Política de privacidad</h1>
      <p class="secundario">Última actualización: [fecha]. amaSón es una empresa ficticia creada para un proyecto académico.</p>

      <h2>1. Responsable</h2>
      <p>[Razón social], NIF [NIF], con domicilio en [domicilio]. Correo: [correo]. Teléfono: [teléfono].</p>

      <h2>2. A quién se aplica</h2>
      <p>A visitantes, clientes, empresas colaboradoras, puntos de recogida y destinatarios. El personal dispone de un aviso propio.</p>

      <h2>3. Qué datos tratamos</h2>
      <ul>
        <li><strong>Cuenta:</strong> nombre, apellidos, DNI, NIE o CIF, correo, teléfono, direcciones y contraseña, que se guarda cifrada de forma irreversible.</li>
        <li><strong>Compras:</strong> productos, importes, forma y estado del pago, facturas, devoluciones y reseñas.</li>
        <li><strong>Entregas:</strong> nombre, dirección y teléfono del destinatario, seguimiento, DNI de quien recibe y firma.</li>
        <li><strong>Puntos de recogida:</strong> nombre comercial, CIF, contacto, dirección, horario y comisiones.</li>
        <li><strong>Comunicaciones:</strong> correos, peticiones y reclamaciones.</li>
        <li><strong>Uso y seguridad:</strong> accesos, acciones realizadas, errores y dirección IP.</li>
        <li><strong>Ubicación:</strong> solo si pulsa «Cerca de mí» y lo autoriza. Sirve para ordenar los puntos por cercanía y no se guarda en su cuenta.</li>
      </ul>
      <p><strong>No almacenamos los datos de su tarjeta.</strong> Los introduce en la pasarela de Redsys y nosotros conservamos la referencia y el resultado del pago.</p>

      <h2>4. De dónde proceden</h2>
      <p>De usted o de la empresa que le envía un paquete. En ese caso, recibimos los datos necesarios para entregarlo.</p>

      <h2>5. Para qué los usamos y con qué base legal</h2>
      <div class="tabla-contenedor">
        <table class="tabla">
          <thead><tr><th scope="col">Finalidad</th><th scope="col">Base legal</th></tr></thead>
          <tbody>
            <tr><td>Gestionar cuentas, pedidos, pagos, entregas y devoluciones</td><td>Ejecución del contrato</td></tr>
            <tr><td>Entregar paquetes de empresas colaboradoras</td><td>Interés legítimo en completar el envío, o encargo de la empresa remitente</td></tr>
            <tr><td>Comprobar la identidad y acreditar la entrega</td><td>Interés legítimo en evitar fraudes y entregas erróneas</td></tr>
            <tr><td>Emitir facturas y atender obligaciones fiscales y de consumo</td><td>Obligación legal</td></tr>
            <tr><td>Tramitar solicitudes de puntos de recogida</td><td>Medidas precontractuales y contrato</td></tr>
            <tr><td>Proteger la aplicación y registrar la actividad</td><td>Interés legítimo en la seguridad</td></tr>
            <tr><td>Mostrar puntos cercanos</td><td>Consentimiento</td></tr>
          </tbody>
        </table>
      </div>
      <p>No enviamos publicidad, no elaboramos perfiles comerciales ni tomamos decisiones exclusivamente automatizadas que le afecten de forma significativa.</p>
      <p>Los datos obligatorios están indicados en los formularios. Sin ellos no podremos crear la cuenta o realizar la entrega.</p>

      <h2>6. Quién puede recibirlos</h2>
      <ul>
        <li><strong>Puntos de recogida</strong>, para entregar paquetes y recibir devoluciones.</li>
        <li><strong>Empresas remitentes</strong>, para conocer el estado de sus envíos. No ven el código de recogida.</li>
        <li><strong>Redsys y entidades bancarias</strong>, para gestionar los pagos.</li>
        <li><strong>Google (Gmail)</strong>, para enviar y recibir correos.</li>
        <li><strong>OpenStreetMap</strong>, para mostrar mapas y localizar direcciones mediante Nominatim. Al abrir un mapa, recibe su dirección IP.</li>
        <li><strong>Administraciones, juzgados y fuerzas de seguridad</strong>, cuando la ley lo exija.</li>
      </ul>
      <p>No vendemos sus datos. La base de datos se aloja en servidores propios.</p>

      <h2>7. Transferencias internacionales</h2>
      <p>Google y OpenStreetMap pueden tratar datos fuera del Espacio Económico Europeo. En ese caso, se aplicarán decisiones de adecuación, cláusulas contractuales tipo u otra garantía legal.</p>

      <h2>8. Cuánto tiempo los conservamos</h2>
      <div class="tabla-contenedor">
        <table class="tabla">
          <thead><tr><th scope="col">Datos</th><th scope="col">Plazo orientativo</th></tr></thead>
          <tbody>
            <tr><td>Cuenta</td><td>Mientras esté activa; después, bloqueados hasta que prescriban las responsabilidades</td></tr>
            <tr><td>Pedidos y reclamaciones</td><td>[5 años]</td></tr>
            <tr><td>Facturas y contabilidad</td><td>[6 años]</td></tr>
            <tr><td>DNI del receptor y firma</td><td>[1 año desde la entrega]</td></tr>
            <tr><td>Posiciones de vehículos</td><td>[30 días]</td></tr>
            <tr><td>Registros de actividad</td><td>[1 año]</td></tr>
            <tr><td>Solicitudes de punto rechazadas</td><td>[1 año]</td></tr>
            <tr><td>Correos retenidos de remitentes no aprobados</td><td>[3 meses]</td></tr>
          </tbody>
        </table>
      </div>

      <h2>9. Sus derechos</h2>
      <p>Puede solicitar el acceso, rectificación, supresión, oposición, limitación y portabilidad de sus datos, y retirar su consentimiento en cualquier momento.</p>
      <p>Escriba a [correo] indicando qué derecho desea ejercer. Solo pediremos información adicional si hay dudas sobre su identidad. Responderemos en un mes, ampliable en dos más si la solicitud es compleja. También puede reclamar ante la <a href="https://www.aepd.es">Agencia Española de Protección de Datos</a>.</p>

      <h2>10. Cookies y almacenamiento</h2>
      <p>No usamos cookies de analítica ni publicidad. Guardamos en su navegador solo lo necesario para mantener la sesión y el carrito. Los datos de sesión se borran de su navegador al cerrarla.</p>

      <h2>11. Seguridad</h2>
      <p>Aplicamos permisos por usuario, contraseñas protegidas, límites de intentos de acceso y registros de actividad. Si una brecha supone un alto riesgo para usted, se lo comunicaremos.</p>

      <h2>12. Menores</h2>
      <p>Para crear una cuenta debe tener al menos 18 años.</p>

      <h2>13. Cambios</h2>
      <p>Publicaremos aquí cualquier cambio y le avisaremos si es importante.</p>
    </article>
  `,
  styles: ESTILOS,
})
export class Privacidad {}

@Component({
  selector: 'app-terminos',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  template: `
    <article class="contenedor pagina">
      <h1>Términos y condiciones</h1>
      <p class="secundario">Última actualización: [fecha]. amaSón es una empresa ficticia creada para un proyecto académico.</p>

      <h2>A. Condiciones generales</h2>
      <h3>1. Titular</h3>
      <p>[Razón social], NIF [NIF], [domicilio], [datos registrales], [correo], [teléfono].</p>
      <h3>2. Aceptación</h3>
      <p>Estas condiciones regulan el uso de la web, la tienda, el reparto y los puntos de recogida. Se aplicará la versión vigente en el momento de cada pedido. El uso de sus datos se explica en la <a routerLink="/privacidad">política de privacidad</a>.</p>
      <h3>3. Cuentas</h3>
      <p>Debe ser mayor de 18 años y facilitar datos correctos. Custodie su contraseña y avísenos si sospecha de un uso no autorizado. Las cuentas de empresas colaboradoras las crea nuestra oficina.</p>
      <h3>4. Uso correcto</h3>
      <p>No está permitido suplantar a otras personas, acceder a datos ajenos, alterar el servicio ni publicar reseñas falsas u ofensivas. Podemos suspender una cuenta por incumplimiento grave, informando del motivo siempre que sea posible.</p>

      <h2>B. Clientes de la tienda</h2>
      <h3>5. Productos y precios</h3>
      <p>En la tienda se venden productos propios de amaSón. Antes de pagar verá el precio, los gastos de envío, los impuestos y el total.</p>
      <h3>6. Pedidos</h3>
      <p>Seleccione los productos, elija la entrega y el pago, revise el resumen y confirme. Recibirá un acuse de recibo. El contrato se formaliza cuando nuestra oficina confirma el pedido. Si no podemos aceptarlo, le devolveremos lo pagado.</p>
      <h3>7. Pago</h3>
      <p>Puede pagar con tarjeta mediante Redsys o en efectivo cuando se ofrezca esa opción. El pago a plazos, en fecha indicada o fraccionado requiere autorización previa. Si el pago falla, el pedido no se considerará pagado.</p>
      <h3>8. Factura</h3>
      <p>Se emite tras la entrega. Puede solicitar una copia en [correo].</p>
      <h3>9. Entrega</h3>
      <ul>
        <li>Zona de reparto: [Comunidad de Madrid].</li>
        <li>Plazo orientativo: [3 días] desde la confirmación. El máximo legal es de 30 días, salvo acuerdo distinto.</li>
        <li>La hora mostrada es una estimación.</li>
        <li>Haremos hasta [2] intentos de entrega.</li>
        <li>En un punto de recogida, dispondrá de [7 días naturales] para retirar el paquete.</li>
        <li>Si no se entrega o recoge, volverá al almacén y contactaremos con usted.</li>
      </ul>
      <h3>10. Identificación</h3>
      <p>Para recibir un paquete deberá facilitar el código de cuatro cifras y el número de DNI, y firmar. No comparta el código con nadie que no vaya a recogerlo. Si los datos no coinciden, no se entregará.</p>
      <h3>11. Cancelación</h3>
      <p>Puede cancelar sin coste antes de la entrega. Le devolveremos lo pagado por el mismo medio.</p>
      <h3>12. Desistimiento</h3>
      <p>Si es consumidor, dispone de <strong>14 días naturales desde la recepción</strong> para devolver el producto sin dar explicaciones. Puede hacerlo desde su cuenta, por correo o con el formulario del anexo.</p>
      <ul>
        <li>Deberá enviarlo en los 14 días siguientes a su comunicación.</li>
        <li><strong>El coste de la devolución corre por su cuenta</strong>, y se lo mostraremos antes de confirmarla.</li>
        <li>Le reembolsaremos el producto y el envío estándar inicial en un máximo de 14 días. Podemos esperar hasta recibir el producto o una prueba de su envío.</li>
        <li>Puede probar el producto como en una tienda. Un uso mayor puede reducir el reembolso.</li>
        <li>No se aplica a las excepciones legales, como los productos personalizados.</li>
      </ul>
      <h3>13. Productos defectuosos o equivocados</h3>
      <p>Asumiremos los costes de devolución. Los productos nuevos tienen una garantía legal de <strong>tres años</strong>. Puede pedir la reparación o sustitución y, cuando proceda, una rebaja o el reembolso.</p>
      <h3>14. Pérdida o daños</h3>
      <p>En las compras de nuestra tienda respondemos hasta que usted reciba el producto. Si se pierde o llega dañado, lo sustituiremos o le devolveremos el dinero. Avísenos cuanto antes, si es posible con fotografías.</p>
      <h3>15. Reseñas</h3>
      <p>Solo puede valorar un producto quien lo haya comprado.</p>

      <h2>C. Empresas colaboradoras</h2>
      <h3>16. Servicio</h3>
      <p>Repartimos los paquetes entregados por la empresa según las tarifas acordadas. La empresa debe facilitar datos correctos, embalar adecuadamente e informar a los destinatarios del uso de sus datos para la entrega.</p>
      <h3>17. Límites</h3>
      <p>Peso máximo de [30 kg] y medidas máximas de [medidas] por paquete.</p>
      <h3>18. Objetos prohibidos</h3>
      <p>Mercancías peligrosas, explosivos, armas, drogas, productos ilegales, animales, restos humanos, dinero, joyas y alimentos que requieran frío.</p>
      <h3>19. Facturación</h3>
      <p>Los servicios se pagan por envío o acumulados hasta el día del mes acordado. El impago puede suspender nuevos envíos, previo aviso.</p>
      <h3>20. Responsabilidad</h3>
      <p>Los daños visibles deben comunicarse en la entrega y los ocultos, en los 7 días naturales siguientes. Salvo pacto o declaración de valor, se aplicarán los límites de la Ley 15/2009, del contrato de transporte terrestre. No se aplicarán cuando la ley los excluya, como en caso de dolo.</p>

      <h2>D. Puntos de recogida</h2>
      <h3>21. Alta</h3>
      <p>La solicitud queda pendiente hasta que Logística la apruebe o rechace. Enviarla no garantiza la aprobación.</p>
      <h3>22. Obligaciones</h3>
      <p>El punto debe:</p>
      <ul>
        <li>cumplir el horario publicado y custodiar los paquetes;</li>
        <li>comprobar el código y el DNI, y recoger la firma;</li>
        <li>no abrir paquetes ni usar los datos para otros fines;</li>
        <li>aceptar devoluciones y avisar de cualquier incidencia.</li>
      </ul>
      <h3>23. Comisión</h3>
      <p>Será el porcentaje acordado al aprobar el alta: [porcentaje y base de cálculo]. Se pagará [periodicidad] y podrá consultarse en la cuenta.</p>
      <h3>24. Baja</h3>
      <p>Cualquiera de las partes puede terminar la colaboración avisando con [30 días]. Antes deberán entregarse los paquetes y liquidarse las comisiones pendientes.</p>

      <h2>E. Disposiciones finales</h2>
      <h3>25. Disponibilidad</h3>
      <p>Procuramos que la web funcione siempre, pero puede haber interrupciones por mantenimiento o causas ajenas.</p>
      <h3>26. Responsabilidad</h3>
      <p>Nada en estas condiciones limita los derechos de los consumidores ni las responsabilidades que la ley no permite excluir.</p>
      <h3>27. Propiedad intelectual</h3>
      <p>La marca, los textos, el diseño y el software pertenecen a amaSón o a sus licenciantes.</p>
      <h3>28. Cambios</h3>
      <p>Las modificaciones no afectarán a los pedidos ya realizados.</p>
      <h3>29. Reclamaciones</h3>
      <p>Puede reclamar en [correo] o [teléfono]. También puede solicitar una hoja de reclamaciones o acudir a los servicios de consumo.</p>
      <h3>30. Ley y tribunales</h3>
      <p>Se aplica la ley española. Los consumidores pueden acudir a los tribunales de su domicilio. Para empresas y puntos serán competentes los de [Madrid].</p>

      <h2>Anexo: formulario de desistimiento</h2>
      <div class="formulario-desistimiento">
        <p>A la atención de [razón social], [domicilio], [correo]:</p>
        <p>Le comunico que desisto del contrato de venta del siguiente producto: ______</p>
        <p>Pedido n.º ______, recibido el ______</p>
        <p>Nombre y dirección: ______</p>
        <p>Fecha y firma (solo si se presenta en papel): ______</p>
      </div>
    </article>
  `,
  styles: ESTILOS,
})
export class Terminos {}
