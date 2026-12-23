// Simulación de envíos (README, sección "Practicar sin tocar los datos"). Una copia local de la base, su API, su web y la aplicación de logística.
// Nunca usa la base del .env: solo el MySQL de docker, en la base amason_simulacion.
import { spawn, spawnSync } from 'node:child_process';
import { existsSync, readFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { randomBytes } from 'node:crypto';

const aqui = dirname(fileURLToPath(import.meta.url));
const raiz = dirname(aqui);
const BASE = 'amason_simulacion';

const enMysql = (orden) => {
  const r = spawnSync('docker', ['exec', 'amason-mysql', 'sh', '-c', `export MYSQL_PWD="$MYSQL_ROOT_PASSWORD"; ${orden}`], { encoding: 'utf8' });
  return { bien: r.status === 0, texto: (r.stdout || r.stderr || r.error?.message || '').trim() };
};
const salir = (motivo) => { console.error(motivo); process.exit(1); };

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

// 3. La web de los clientes y la aplicación de logística, abiertas a la red
const proxy = join(aqui, 'proxy.json');
abrir(`npx ng serve --host 0.0.0.0 --port 4300 --proxy-config "${proxy}"`, join(raiz, 'frontend'));
abrir(`npx ng serve logistica --host 0.0.0.0 --port 4301 --proxy-config "${proxy}"`, join(raiz, 'frontend'));

// 4. Cuando responde todo, las direcciones
const listo = setInterval(async () => {
  try { if (!(await fetch('http://localhost:4300/api/publico/contacto')).ok || !(await fetch('http://localhost:4301/')).ok) return; } catch { return; }
  clearInterval(listo);
  console.log('\n  Logística:            http://localhost:4301   (por ejemplo, con elena)\n  Web de los clientes:  http://localhost:4300/enviar\n  Para terminar, cierra esta ventana.\n');
}, 2000);
