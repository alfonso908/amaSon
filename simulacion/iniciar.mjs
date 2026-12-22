// Simulación de envíos (README, sección "Simular envíos con la API"). Una copia local de la base, su API, su web y la consola.
// Nunca usa la base del .env: solo el MySQL de docker, en la base amason_simulacion.
// Con --web-normal solo abre la consola, unida a la API que ya está en marcha (5065) y por tanto a su base de datos.
import http from 'node:http';
import { spawn, spawnSync } from 'node:child_process';
import { existsSync, readFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { randomBytes } from 'node:crypto';

const aqui = dirname(fileURLToPath(import.meta.url));
const raiz = dirname(aqui);
const BASE = 'amason_simulacion';
const NORMAL = process.argv.includes('--web-normal');
const API = NORMAL ? 5065 : 5070;
const PUERTO = NORMAL ? 5072 : 5071;

const enMysql = (orden, entrada = '') => {
  const r = spawnSync('docker', ['exec', '-i', 'amason-mysql', 'sh', '-c', `export MYSQL_PWD="$MYSQL_ROOT_PASSWORD"; ${orden}`], { input: entrada, encoding: 'utf8' });
  return { bien: r.status === 0, texto: (r.stdout || r.stderr || r.error?.message || '').trim() };
};
const sql = (texto) => enMysql(`mysql --default-character-set=utf8mb4 -uroot -N ${BASE}`, texto);
const salir = (motivo) => { console.error(motivo); process.exit(1); };

if (!NORMAL) {
// 1. La copia de la base. Con --limpiar se vuelve a hacer
if (!enMysql('mysqladmin -uroot ping').bien) salir('MySQL no responde. Abre Docker Desktop y ejecuta: docker compose up -d');
if (process.argv.includes('--limpiar') || enMysql(`mysql -uroot -N -e "SHOW TABLES FROM ${BASE} LIKE 'paquete'"`).texto !== 'paquete') {
  console.log('Copiando la base local en amason_simulacion (medio minuto)...');
  const copia = enMysql(`
    I=$(mysql -N -uroot -e "SELECT default_collation_name FROM information_schema.schemata WHERE schema_name='$MYSQL_DATABASE'") &&
    mysql -uroot -e "DROP DATABASE IF EXISTS ${BASE}; CREATE DATABASE ${BASE} CHARACTER SET utf8mb4 COLLATE $I; GRANT ALL ON ${BASE}.* TO '$MYSQL_USER'@'%'" &&
    mysqldump --default-character-set=utf8mb4 --single-transaction --routines --triggers -uroot "$MYSQL_DATABASE" | sed 's/DEFINER=[^ ]* / /g' | mysql --default-character-set=utf8mb4 -uroot ${BASE}`);
  if (!copia.bien) salir('No se ha podido copiar la base: ' + copia.texto);
}

// 2. La API en el entorno Testing: no lee el .env ni los user-secrets, así que no puede llegar a otra base ni a Gmail
const [usuario, clave] = enMysql('printenv MYSQL_USER MYSQL_PASSWORD').texto.split(/\r?\n/);
const env = existsSync(join(raiz, '.env')) ? readFileSync(join(raiz, '.env'), 'utf8') : '';
const abrir = (orden, carpeta, mas = {}) => spawn(orden, { cwd: carpeta, shell: true, stdio: 'inherit', env: { ...process.env, ...mas } })
  .on('exit', (c) => salir(`Se ha parado: ${orden.split(' ')[0]} (${c})`));
abrir(`dotnet run --project backend/AmaSon.Api --no-launch-profile --artifacts-path "${join(tmpdir(), 'amason-simulacion-api')}" -- --urls http://127.0.0.1:5070 --environment Testing`, raiz, {
  ConnectionStrings__Amason: `Server=127.0.0.1;Port=3306;Database=${BASE};User ID=${usuario};Password='${clave.replaceAll("'", "''")}';AllowPublicKeyRetrieval=True`,
  Jwt__Clave: randomBytes(32).toString('hex'),
  Adjuntos__Carpeta: join(tmpdir(), 'amason-simulacion'),
  Correo__SmtpHost: '127.0.0.1', Correo__SmtpPuerto: '9', Correo__PasswordApp: 'sin-correo', Correo__RevisarImap: 'false', Correo__UrlWeb: 'http://localhost:4300',
  OpenRouteService__ApiKey: /^ORS_CLAVE=(.*)$/m.exec(env)?.[1].trim() ?? '',
  'Logging__LogLevel__Microsoft.AspNetCore.Hosting.Diagnostics': 'Information',
});

// 3. La web de los clientes, abierta a la red
abrir(`npx ng serve --host 0.0.0.0 --port 4300 --proxy-config "${join(aqui, 'proxy.json')}"`, join(raiz, 'frontend'));
}

// 4. La consola: sirve la página y pasa /api a la API. Solo escucha en este ordenador
http.createServer((q, r) => {
  const json = (codigo, datos) => { r.writeHead(codigo, { 'content-type': 'application/json; charset=utf-8' }); r.end(JSON.stringify(datos)); };
  const responder = (x) => json(x.bien ? 200 : 500, { resultado: x.texto || 'Hecho' });
  if (![`localhost:${PUERTO}`, `127.0.0.1:${PUERTO}`].includes(q.headers.host)) return json(403, {});
  if (q.url === '/') { r.writeHead(200, { 'content-type': 'text/html; charset=utf-8' }); return r.end(readFileSync(join(aqui, 'consola.html'))); }
  if (q.url === '/modo') return json(200, { normal: NORMAL });
  // Lo único que no es de la API: dos cambios de fecha, para no esperar a mañana. La cabecera impide que los pida otra página
  if (!NORMAL && q.method === 'POST' && q.headers['x-consola']) {
    const n = /^\/adelantar\/(AMS\d{9})$/.exec(q.url);
    if (n) return responder(sql(`UPDATE paquete SET fecha_recogida = CURDATE() WHERE numero_seguimiento = '${n[1]}' AND id_ruta IS NULL AND estado = 'en_preparacion';`));
    if (q.url === '/liberar') return responder(sql("UPDATE ruta SET fecha = CURDATE() - INTERVAL 1 DAY WHERE estado = 'finalizada' AND fecha = CURDATE();"));
  }
  if (!q.url.startsWith('/api/')) return json(404, {});
  const { host, origin, ...headers } = q.headers;
  const p = http.request({ host: '127.0.0.1', port: API, path: q.url, method: q.method, headers }, (a) => {
    r.writeHead(a.statusCode, a.headers['content-type'] ? { 'content-type': a.headers['content-type'] } : {});
    a.pipe(r);
  });
  p.on('error', () => json(502, { title: `La API no responde en el puerto ${API}.` }));
  q.pipe(p);
}).on('error', (e) => salir(`El puerto ${PUERTO} no está libre: ${e.message}`)).listen(PUERTO, '127.0.0.1');

// 5. Cuando responde todo, las direcciones
if (NORMAL) console.log('\n  Consola unida a la web normal: http://localhost:5072\n  Cambia los datos de verdad, los mismos que ve la web.\n  Para terminar, cierra esta ventana.\n');
else { const listo = setInterval(async () => {
  try { if (!(await fetch('http://localhost:4300/api/publico/contacto')).ok) return; } catch { return; }
  clearInterval(listo);
  console.log('\n  Consola para mover los envíos:  http://localhost:5071\n  Web de los clientes:            http://localhost:4300/enviar\n  Para terminar, cierra esta ventana.\n');
}, 2000); }
