# life-backend

API de ModulApp Life (.NET 10, Clean Architecture, EF Core + PostgreSQL).

## Estructura de capas

La solución es `life-backend.slnx` y contiene cinco proyectos de producción, más `Support` (biblioteca de pruebas) y los proyectos de `tests/`:

| Proyecto | Responsabilidad | Referencia a |
|---|---|---|
| `Domain` | Entidades y reglas de negocio | Ninguno |
| `Application` | Casos de uso e interfaces que implementan las capas externas | `Domain` |
| `Infrastructure` | Servicios externos (correo, archivos, integraciones) | `Application`, `Domain` |
| `Persistence` | Acceso a datos con EF Core y PostgreSQL | `Application`, `Domain` |
| `API` | Endpoints HTTP y punto de entrada | `Application`, `Infrastructure`, `Persistence` |

### Regla de dependencias

Las dependencias apuntan hacia adentro: `Domain` no referencia a ningún proyecto y no se permiten referencias distintas a las de la tabla.

### Convenciones de la solución

- Cada proyecto vive en su propia carpeta (`API/`, `Domain/`...); el archivo `.csproj`, el ensamblado y el namespace raíz llevan el prefijo `Life.` (`API/Life.API.csproj`, `Life.API`). Los comandos usan la carpeta (`--project API`).
- Los nombres de proyecto y de namespace llevan el prefijo `Life.` (`Life.API`, `Life.Application`, `Life.Domain`, `Life.Infrastructure`, `Life.Persistence`, `Life.Support`). En esta documentación las capas se nombran por su carpeta.
- El código de un módulo de negocio se organiza por funcionalidad dentro de cada capa (por ejemplo `Tasks/`), no por tipo técnico.
- Los secretos, cadenas de conexión y archivos de entorno no se versionan: se usan `user-secrets` o `appsettings.Development.local.json`.

## Inyección de dependencias

Cada capa expone un método de extensión que `API` invoca en `Program.cs`:

| Capa | Método | Qué registra |
|---|---|---|
| `Application` | `AddApplication()` | Casos de uso y validadores |
| `Infrastructure` | `AddInfrastructure()` | Servicios externos |
| `Persistence` | `AddPersistence(configuration)` | `DbContext` y repositorios |

Tiempos de vida:

- **Singleton**: una instancia para toda la aplicación (configuración, clientes HTTP compartidos).
- **Scoped**: una instancia por petición HTTP (casos de uso, `DbContext`, repositorios).
- **Transient**: una instancia nueva cada vez que se pide (servicios livianos y sin estado).

Las capas internas dependen de interfaces definidas en `Application`; las implementaciones se registran en `Infrastructure` y `Persistence`.

## Versiones requeridas

| Herramienta | Versión | Dónde se fija |
|---|---|---|
| SDK de .NET | 10.0.100 o superior de la banda 10.0.1xx (`latestFeature`) | `global.json` |
| Framework destino | `net10.0` | `<TargetFramework>` de cada `.csproj` |
| Paquetes NuGet | Una versión por paquete para toda la solución | `Directory.Packages.props` |
| `dotnet-ef` | Igual a la versión de EF Core | `.config/dotnet-tools.json` |

Las versiones de los paquetes NuGet se declaran solo en `Directory.Packages.props`; los `.csproj` referencian el paquete sin `Version`. Para agregar o actualizar un paquete se cambia únicamente ese archivo.

### Política de actualización

- Las versiones se actualizan en un ticket propio, nunca como parte de otro cambio.
- Los paquetes `Microsoft.*` de una misma línea (por ejemplo `10.0.x`) se actualizan juntos.
- Un cambio de versión mayor del SDK o del framework destino actualiza `global.json`, los `.csproj` y esta sección en el mismo cambio.
- Tras actualizar, `dotnet restore` y `dotnet build life-backend.slnx` deben terminar sin errores ni advertencias nuevas.

## Compilar y ejecutar

Desde `life-backend`:

```powershell
dotnet restore
dotnet build life-backend.slnx
dotnet run --project API
```

La API escucha en `http://localhost:5187` y, con el perfil `https`, también en `https://localhost:7183`. Para levantar la base de datos local antes de ejecutarla, ver "Docker para desarrollo local".

## Entornos y configuración

El backend tiene tres entornos, que se eligen con la variable `ASPNETCORE_ENVIRONMENT`. Cada uno lee `appsettings.json` y encima `appsettings.<Entorno>.json`:

| Entorno | `ASPNETCORE_ENVIRONMENT` | Archivo | Base de datos (`Database:Name`) | URL local |
|---|---|---|---|---|
| Desarrollo | `Development` | `appsettings.Development.json` | `ModulLifeDev` | `http://localhost:5187` |
| Pruebas | `Testing` | `appsettings.Testing.json` | `ModulLifeApiTest` | `http://localhost:5042` |
| Producción | `Production` | `appsettings.Production.json` | `ModulLifeProd` | La define el despliegue |

Cada entorno usa su propia base de datos: los datos de producción no se usan fuera de producción. Los archivos versionados solo llevan el nombre de la base; el servidor, el usuario y la contraseña no se versionan.

### Cambiar de entorno

Desde `life-backend`:

```powershell
# Desarrollo (por defecto con dotnet run)
dotnet run --project API

# Pruebas
dotnet run --project API --launch-profile testing

# Producción (sin perfil de lanzamiento; la variable la define el servidor)
$env:ASPNETCORE_ENVIRONMENT = "Production"
dotnet run --project API --no-launch-profile
```

Los ajustes propios de un entorno se agregan en su `appsettings.<Entorno>.json`, nunca en el código.

### Variables de entorno y secretos

La configuración se lee de las fuentes estándar de ASP.NET Core, de menor a mayor prioridad: `appsettings.json`, `appsettings.<Entorno>.json`, `user-secrets` (solo en desarrollo), `appsettings.Development.local.json` (solo en desarrollo) y variables de entorno. Los archivos versionados no llevan secretos ni cadenas de conexión.

| Clave | Qué es | Dónde se define |
|---|---|---|
| `ConnectionStrings:Default` | Cadena de conexión a la base de datos | `user-secrets` o `appsettings.Development.local.json` en desarrollo; variable `ConnectionStrings__Default` en el resto |
| `ConnectionStrings:Test` | Cadena del servidor para las pruebas de integración | `user-secrets` de `Support` o variable `ConnectionStrings__Test` |
| `Database:Name` | Nombre de la base de cada entorno | Se versiona en `appsettings.<Entorno>.json` |
| `Cors:AllowedOrigins` | Orígenes permitidos por CORS | Se versiona en `appsettings.<Entorno>.json`; en producción, variable `Cors__AllowedOrigins__0`, etc. |

Opción A, `user-secrets` (recomendada; el secreto queda fuera del repositorio). Desde `life-backend`:

```powershell
dotnet user-secrets set "ConnectionStrings:Default" "<cadena de conexión local>" --project API
dotnet user-secrets list --project API
```

Opción B, archivo local ignorado por Git. Desde `life-backend/API`:

```powershell
Copy-Item appsettings.Development.local.example.json appsettings.Development.local.json
```

Después se reemplaza el valor de `ConnectionStrings:Default` en `appsettings.Development.local.json`. La plantilla `appsettings.Development.local.example.json` sí se versiona y solo contiene un valor de ejemplo.

### Secretos de CI

En GitHub Actions los secretos se definen en el repositorio (Settings > Secrets and variables > Actions) y se pasan al proceso como variable de entorno; nunca se escriben en el flujo de trabajo. Secreto requerido: `DB_CONNECTION_STRING`, usado así:

```yaml
env:
  ConnectionStrings__Default: ${{ secrets.DB_CONNECTION_STRING }}
```

Los secretos de producción se gestionan fuera de este repositorio.

## Registro estructurado de eventos técnicos

El backend escribe sus eventos técnicos en la salida estándar (consola) con el formateador JSON de `Microsoft.Extensions.Logging`, sin paquetes adicionales: una línea JSON por evento, lista para que Docker o la plataforma de despliegue la recojan. No es la auditoría de negocio (ver "Auditoría de operaciones relevantes") ni incluye una plataforma de análisis de logs.

```json
{"Timestamp":"2026-12-04T19:38:40.149Z","EventId":0,"LogLevel":"Warning","Category":"Life.Application.Users.ChangePassword","Message":"The password change notice for user 3f2a... could not be sent.","State":{"UserId":"3f2a...","{OriginalFormat}":"The password change notice for user {UserId} could not be sent."},"Scopes":[{"CorrelationId":"demo-1","RequestMethod":"POST","RequestPath":"/api/v1/auth/change-password"}]}
```

| Propiedad | Qué contiene |
|---|---|
| `Timestamp` | Fecha y hora en UTC (`yyyy-MM-ddTHH:mm:ss.fffZ`) |
| `LogLevel` y `Category` | Nivel del evento y clase que lo emitió (`Life.<Capa>.<Funcionalidad>.<Clase>`) |
| `Message` y `State` | Mensaje y sus valores como propiedades (`UserId`, `WorkspaceId`…), para filtrar sin interpretar el texto |
| `Scopes` | Contexto de la petición: `CorrelationId` (cabecera `X-Correlation-Id` o el identificador de traza), `RequestMethod` y `RequestPath`. La ruta no incluye la cadena de consulta, que puede traer códigos o tokens. Lo agrega `RequestLogScopeMiddleware` al inicio del pipeline (ver "Identificadores de correlación") |

### Nivel y formato por entorno

Todo se define en la sección `Logging` de los `appsettings`, así que cambia sin tocar el código; las variables de entorno tienen prioridad (por ejemplo `Logging__LogLevel__Default=Debug` o `Logging__Console__FormatterName=simple` para un texto legible en una terminal).

| Entorno | Nivel | Dónde se define |
|---|---|---|
| Desarrollo | `Information`; `Debug` para las clases de `Life.*` | `appsettings.Development.json` |
| Pruebas | `Information` | `appsettings.Testing.json` |
| Producción | `Warning` | `appsettings.Production.json` |

`Microsoft.AspNetCore` y `Microsoft.EntityFrameworkCore` quedan en `Warning` en todos los entornos: así no se escribe el texto de las consultas SQL ni el detalle de cada petición. El formateador (`json`), la marca de tiempo UTC y los ámbitos se definen una sola vez en `appsettings.json`.

### Qué se registra en cada capa

| Capa | Se registra | Nivel habitual |
|---|---|---|
| `API` | Fallos de infraestructura de la petición (por ejemplo, un acceso denegado que no pudo auditarse) y el ciclo de las tareas periódicas | `Error`, `Information` |
| `Application` | Fallos que el caso de uso absorbe y que no cambian la respuesta (por ejemplo, un correo que no se pudo enviar) y decisiones de omisión | `Error`, `Warning`, `Information` |
| `Infrastructure` | Reintentos y fallos de servicios externos (correo, proveedor de suscripciones) | `Warning`, `Error` |
| `Persistence` | Solo los avisos y errores de EF Core | `Warning`, `Error` |
| `Domain` | Nada: no depende de ninguna librería de registro | — |

Reglas al escribir un log:

- Se usan plantillas con propiedades (`"... usuario {UserId} ..."`), nunca texto concatenado ni interpolado, para que cada valor quede como propiedad del evento.
- Se registran identificadores (`UserId`, `WorkspaceId`), nunca contraseñas, tokens, claves, códigos de verificación, contenido de correos ni datos personales sensibles. Una dirección de correo solo se registra enmascarada (`EmailAddressMask`).
- Las excepciones se pasan como primer argumento (`LogError(exception, ...)`) y no se copian a mano a un campo del mensaje.
- Cada evento tiene el nivel que le corresponde: `Error` para lo que falla y necesita atención, `Warning` para lo anómalo que se recupera, `Information` para el ciclo normal de procesos, `Debug` solo para el diagnóstico de desarrollo.

## Docker para desarrollo local

Todo lo de Docker vive en la carpeta `docker/` de la raíz de `modulapp-life`:

| Archivo | Para qué |
|---|---|
| `docker/docker-compose-local.yml` | Desarrollo: base de datos, migraciones, API y web por defecto; móvil, escritorio y pruebas con perfiles |
| `docker/docker-compose-prod.yml` | Producción: base de datos con sus copias de seguridad, API y web compilados |
| `docker/docker-compose-backup-local.yml` | Ensayo local de las copias, sin R2 |
| `docker/postgres/` | PostgreSQL con pgBackRest, scripts de las copias y sus pruebas |
| `docker/backend/Dockerfile` | Imagen de la API (etapas `build`, `test`, `verify` y `runtime`) |
| `docker/frontend/Dockerfile` | Imágenes del frontend (etapas `web-dev`, `mobile-dev`, `test`, `verify`, `desktop-gui` y `web`) |
| `docker/web/nginx.conf` | Servidor de la web de producción |
| `docker/.env.example` | Plantilla de variables (se copia a `docker/.env`, que no se versiona) |

Requisito: Docker Desktop (o Docker Engine con el plugin Compose).

### Servicios locales

| Servicio | Qué hace | Puerto |
|---|---|---|
| `postgres` | PostgreSQL 16 con la base `ModulLifeDev` (volumen `postgres-data`) | `5432` |
| `migrations` | Aplica las migraciones de EF Core a la base (`dotnet ef database update`) y termina; la `api` espera a que termine bien | — |
| `api` | La API en Desarrollo, con Swagger UI en `/swagger` | `5187` |
| `web` | La web con Vite | `5173` |
| `mobile` | El servidor de Expo para la app móvil; el QR sale en su log (en `docker/.env`, `HOST_IP` debe ser la IP de la PC en la red para abrirlo desde un celular) | `8081` |
| `desktop` | La ventana de Tauri en una pantalla virtual que se ve en el navegador (`http://localhost:6080/vnc.html?autoconnect=1&resize=scale`); la primera vez compila Rust (unos 10 minutos) y los volúmenes `desktop-target` y `cargo-registry` guardan lo compilado | `6080` |
| `tests-backend` | Pruebas unitarias del backend (`Life.Domain.Tests` y `Life.Application.Tests`) | — |
| `tests-frontend` | Comprueba el frontend: `typecheck` y `lint` de todos los workspaces y después las pruebas (`npm test`: móvil, web, escritorio y paquetes); termina en el primer paso que falle | — |

Sin indicar nada, `docker compose up` inicia solo `postgres`, `migrations`, `api` y `web`. Los demás servicios pertenecen a un perfil y solo se construyen e inician cuando se piden:

| Perfil | Servicios |
|---|---|
| `mobile` | `mobile` |
| `desktop` | `desktop` |
| `checks` | `tests-backend` y `tests-frontend` |
| `verify` | `verify-backend` y `verify-frontend` (ver "Verificar antes de subir cambios") |

Los servicios `migrations`, `tests-backend` y `tests-frontend` terminan al acabar; los demás quedan en ejecución. Las migraciones son las de `Persistence/Migrations`, generadas para PostgreSQL: `migrations` las aplica sobre la base vacía y la `api` arranca cuando termina bien. En producción las migraciones no se aplican automáticamente. Las pruebas de integración y de flujos críticos (`API.Tests`, `Infrastructure.Tests`, `Flows.Tests`) no se ejecutan aquí porque necesitan una base de pruebas propia (ver "Entorno de pruebas de integración").

### Variables

Desde la carpeta `docker`:

```powershell
Copy-Item .env.example .env
```

Se edita `.env`: `POSTGRES_PASSWORD` (contraseña del usuario `postgres`, que se fija al crear el volumen), `ACCESS_TOKEN_SIGNING_KEY` (32 caracteres o más) y, para abrir la app móvil desde un celular, `HOST_IP` con la IP de la PC. Sin las variables obligatorias, `docker compose` se detiene con un mensaje de error.

### Iniciar y detener

Desde la carpeta `docker`:

```powershell
docker compose -f docker-compose-local.yml up --build        # construye e inicia postgres, migrations, api y web
docker compose -f docker-compose-local.yml --profile mobile up --build   # además, la app móvil
docker compose -f docker-compose-local.yml --profile desktop up --build  # además, la app de escritorio
docker compose -f docker-compose-local.yml --profile checks up --build   # además, comprobaciones y pruebas
docker compose -f docker-compose-local.yml --profile mobile --profile desktop --profile checks up --build  # todo
docker compose -f docker-compose-local.yml ps -a             # estado de cada servicio (las pruebas terminan con "Exited (0)" si pasaron)
docker compose -f docker-compose-local.yml logs tests-backend tests-frontend
docker compose -f docker-compose-local.yml --profile mobile --profile desktop --profile checks down   # detiene y elimina los contenedores (conserva los datos)
docker compose -f docker-compose-local.yml down -v           # además borra el volumen con los datos
```

Para ejecutar un solo servicio con perfil basta nombrarlo, sin `--profile`, por ejemplo las pruebas del backend: `docker compose -f docker-compose-local.yml run --rm tests-backend`.

### Caché de las imágenes

Los Dockerfiles copian primero solo los manifiestos de dependencias (`.csproj`, `Directory.Packages.props`, `global.json` y `.config/dotnet-tools.json` en el backend; `package.json` de cada workspace y `package-lock.json` en el frontend) y restauran NuGet y npm en esa capa. Al reconstruir después de cambiar solo código fuente, las dependencias no se descargan de nuevo. Al agregar un proyecto `.csproj` o un workspace de npm, hay que agregar su línea `COPY` en el Dockerfile correspondiente. El servicio `desktop` copia el código fuente al final, para que un cambio de código no reinstale los paquetes del sistema ni Rust.

### Verificar antes de subir cambios

Los servicios `verify-backend` y `verify-frontend` (perfil `verify`) ejecutan en local los mismos pasos que la integración continua. No forman parte del arranque por defecto: solo se inician cuando se piden. Cada uno corre todos sus pasos aunque alguno falle, muestra al final `LISTO PARA SUBIR` (código de salida 0) o `NO SUBIR` con la lista de pasos que fallaron (código de salida distinto de cero), así que sirven también desde un hook previo al push. Los scripts son `docker/backend/verify.sh` y `docker/frontend/verify.sh`.

Desde la carpeta `docker`:

```powershell
docker compose -f docker-compose-local.yml --profile verify run --rm --build verify-backend    # solo el backend
docker compose -f docker-compose-local.yml --profile verify run --rm --build verify-frontend   # solo el frontend
./verify.ps1                                                                                  # ambos, con un veredicto conjunto
```

| Servicio | Paso | Equivale en la integración continua a |
|---|---|---|
| `verify-backend` | Base de pruebas configurada (`ConnectionStrings__Test`) | Verificación del secreto `TEST_DB_PASSWORD` |
| | `dotnet format --verify-no-changes` | `backend.yml`, job `validate`, "Formato" |
| | `dotnet build -warnaserror` (compilación completa) | `backend.yml`, job `validate`, "Analizadores" |
| | `Domain.Tests` y `Application.Tests` | `backend.yml`, job `unit-tests` |
| | `Support.Tests`, `API.Tests` e `Infrastructure.Tests` | `backend.yml`, job `integration-tests` |
| | `Flows.Tests` | `backend.yml`, job `critical-flows-tests` |
| `verify-frontend` | `npm run typecheck` | `frontend.yml`, jobs `build` y `validate` |
| | `npm run lint` | `frontend.yml`, job `validate` |
| | `npm run format:check` | `frontend.yml`, job `validate` |
| | `npm test` (Jest) | `frontend.yml`, job `unit-tests` |

El backend usa el servidor `postgres` del compose con la contraseña de `POSTGRES_PASSWORD` (variable local de `docker/.env`, que no se versiona ni se incluye en la imagen). Cada proyecto de pruebas crea y elimina su base `ModulLife<Proyecto>Test`, así que la base de desarrollo `ModulLifeDev` no se toca. Una prueba omitida cuenta como fallo: sin base de pruebas el resultado no puede quedar en verde. El frontend no necesita base de datos ni servicios en ejecución.

`verify.ps1` construye ambas imágenes (las capas sin cambios se reutilizan), ejecuta las dos verificaciones aunque la primera falle y termina con código distinto de cero si alguna falla. Los servicios `tests-backend` y `tests-frontend` del perfil `checks` se conservan sin cambios. El análisis de cobertura y la publicación de resultados de la integración continua no forman parte de la verificación local.

### Producción

`docker-compose-prod.yml` levanta `postgres` (sin puerto publicado), `backup` (ver "Copias de seguridad"), `api` y `web` (nginx), con `restart: unless-stopped`. Además de las variables locales necesita `WEB_PUBLIC_URL` (origen permitido por CORS) y `API_PUBLIC_URL` (se incrusta en la web al compilarla); `EMAIL_PROVIDER`, `API_PORT` y `WEB_PORT` son opcionales. La app móvil y la de escritorio no se despliegan como contenedores: se distribuyen como aplicaciones.

```powershell
docker compose -f docker-compose-prod.yml up -d --build
```

### Copias de seguridad

En producción, `postgres` y `backup` usan la misma imagen (`docker/postgres/`, PostgreSQL 16 con pgBackRest). `postgres` archiva el WAL de forma continua y `backup` toma, verifica y depura las copias. El repositorio es un bucket privado de Cloudflare R2 y todo sale del servidor cifrado (AES-256). La restauración no forma parte de esta configuración.

| Qué | Cómo |
|---|---|
| Copia completa | Una al día desde `BACKUP_TIME` (UTC, `03:00` por defecto). Si el repositorio no tiene ninguna, se toma una al arrancar |
| WAL | Cada segmento se archiva al completarse; con poca actividad se fuerza cada `BACKUP_ARCHIVE_TIMEOUT_SECONDS` (300) |
| Verificación | Después de cada copia: `pgbackrest verify` del conjunto y revisión de los errores de suma de verificación de páginas |
| Retención | Las `BACKUP_RETENTION_DAILY` (7) diarias más recientes y, de las anteriores, la última de cada una de `BACKUP_RETENTION_WEEKLY` (4) semanas. Solo se depura después de una copia verificada |
| Punto en el tiempo | Disponible sobre el periodo de las copias diarias; de una semanal solo se puede recuperar su propio momento |
| Avisos | Fallo de la copia o su transferencia, de la verificación, de la retención, del archivado de WAL o de la configuración: Telegram y, si falla, correo. Los fallos continuos se repiten cada `BACKUP_ALERT_REPEAT_SECONDS` (3600) |
| Registro | Salida de `docker compose logs backup` y el archivo `/var/lib/life-backup/history.log` (volumen `backup-history`) |

Antes del primer despliegue:

1. Crear en R2 un bucket privado exclusivo para las copias y una credencial limitada a ese bucket. `BACKUP_R2_ENDPOINT` va sin `https://` (`<account-id>.r2.cloudflarestorage.com`).
2. Crear el bot de Telegram del equipo y obtener el identificador del chat.
3. Completar las variables `BACKUP_*` de `docker/.env.example` en el servidor. Ninguna se versiona.
4. Guardar `BACKUP_CIPHER_PASS` fuera del servidor y separada de las copias: sin ella no se pueden restaurar.

Las copias se conectan con el rol `life_backup`, sin contraseña (solo entra por el socket local) y sin permisos sobre las tablas; el proceso lee los archivos de la base en modo de solo lectura. Se crea solo al inicializar el volumen. En una base que ya existe se crea a mano, desde `docker/`:

```powershell
Get-Content postgres/create-backup-user.sql | docker compose -f docker-compose-prod.yml exec -T postgres psql -U postgres -d ModulLifeProd -v ON_ERROR_STOP=1
```

Las sumas de verificación de páginas también se activan solo al crear el volumen; en una base existente se habilitan con `pg_checksums` y la base detenida.

Si falta la configuración o el archivado falla, la base sigue funcionando y el WAL se acumula en su disco: el aviso se debe atender antes de que se llene.

#### Ensayar las copias en local

`docker-compose-backup-local.yml` cambia R2 por un volumen de Docker, con un proyecto aparte para no tocar los datos locales. No sirve para producción: las copias quedarían en el mismo servidor. Como parte del compose de producción, exige `WEB_PUBLIC_URL` y `API_PUBLIC_URL` en `docker/.env` aunque no se levanten `api` ni `web` (para el ensayo sirve cualquier URL local). Desde `docker/`:

```powershell
docker compose -p life-backup-test -f docker-compose-prod.yml -f docker-compose-backup-local.yml up -d --build postgres backup
```

```powershell
docker compose -p life-backup-test -f docker-compose-prod.yml -f docker-compose-backup-local.yml logs backup
```

```powershell
docker compose -p life-backup-test -f docker-compose-prod.yml -f docker-compose-backup-local.yml down -v
```

Las pruebas de la retención, el horario, la verificación y los avisos se ejecutan así:

```powershell
docker run --rm -v "${PWD}/postgres:/work:ro" postgres:16 bash /work/tests/backup-lib.test.sh
```

### Apuntar la API local a la base del contenedor

El servicio `api` ya recibe la cadena de conexión del contenedor. Para ejecutar la API fuera de Docker (`dotnet run --project API`) contra el contenedor, se guarda la cadena con `user-secrets`. Desde `life-backend`:

```powershell
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=ModulLifeDev;Username=postgres;Password=<contraseña de .env>" --project API
```

- `http://localhost:5187/swagger` abre Swagger UI (el documento está en `/openapi/v1.json`).
- `GET http://localhost:5187/house/database` (con el `accessToken` en la cabecera `Authorization: Bearer`) responde `200` con `{"database":"ModulLifeDev","status":"connected"}` cuando la API alcanza PostgreSQL, y `500` si no puede.

Esta configuración levanta los servicios y comprueba la conexión desde la API; el acceso de EF Core a PostgreSQL se describe en "Acceso a la base de datos"; las migraciones para PostgreSQL se configuran aparte.

### Ampliar los servicios

Cuando el proyecto necesite otro servicio (caché, cola de mensajes, correo de pruebas), se agrega un bloque bajo `services:` en el compose que corresponda, con imagen fija, puerto, volumen si guarda datos y sus variables en `docker/.env` y `docker/.env.example`. Después se agrega una fila a la tabla de servicios.

## Acceso a la base de datos

`Persistence` accede a PostgreSQL con EF Core (`Npgsql.EntityFrameworkCore.PostgreSQL`). `AddPersistence(configuration)` registra `LifeDbContext` con tiempo de vida Scoped y la cadena `ConnectionStrings:Default` del ambiente (ver "Variables de entorno y secretos"). La cadena nunca se versiona. Si falta, el error se produce al pedir el `DbContext` por primera vez, con un mensaje que indica dónde configurarla; la API no falla al arrancar. El modelo de datos de los módulos se agrega después en `Persistence`.

### Base común de persistencia

Toda entidad hereda de `BaseEntity` (`Domain/Common`) y `Persistence` le aplica sin configuración adicional la misma configuración (`ApplyBaseEntityConfiguration` en `LifeDbContext`):

| Campo | Comportamiento |
|---|---|
| `Id` (GUID) | Lo puede generar el cliente o el backend: si llega con valor se conserva; si llega vacío, EF genera uno secuencial. |
| `CreatedAt`, `UpdatedAt` | En UTC; los fija `LifeDbContext` al guardar (la creación no se modifica después). |
| `IsDeleted`, `DeletedAt` | Eliminación lógica: `Remove` marca el registro como eliminado en lugar de borrarlo y las consultas lo excluyen por defecto; se incluye con `IgnoreQueryFilters()`. |
| `RowVersion` | Versión de fila para control de concurrencia, expuesta a los clientes como una cadena opaca (`RowVersionToken`). Usa la columna de sistema `xmin` de PostgreSQL, que ya existe en cada tabla y cambia en cada modificación; no sirve para ordenar cambios. Para detectar un conflicto al sincronizar, el caso de uso compara la cadena que envió el cliente con la de la fila; si otra operación la modifica antes del guardado, `SaveChanges` lanza `DbUpdateConcurrencyException`. |
| `SyncVersion` | Versión de sincronización (`bigint`). La asigna la base de datos en cada alta o cambio con el trigger `TR_<Tabla>_SyncVersion`, desde la secuencia global `SyncVersionSequence` (migración `ReplaceRowVersionWithSyncVersion`). Antes de pedir el número, el trigger toma un candado consultivo compartido que conserva hasta el fin de la transacción, para que la sincronización solo entregue versiones ya confirmadas (migración `AddSyncVersionWriteGuard`; ver "Sincronización incremental e idempotente"). Una migración que cree una tabla con `BaseEntity` también crea su trigger, y una prueba lo comprueba. |

Todas las propiedades `DateTime` del modelo se guardan en UTC y se leen con `Kind = Utc` (`UtcDateTimeConverter`).

**Transacción por caso de uso.** `Application` define `IUnitOfWork`, registrado Scoped por `AddPersistence`. Cada caso de uso que modifica datos ejecuta su lógica con `ExecuteInTransactionAsync`: guarda los cambios y confirma al terminar, y ante cualquier excepción revierte todo. Respeta la política de reintentos del `DbContext`, por lo que la operación puede ejecutarse más de una vez y no debe tener efectos fuera de la base.

**Historial de versiones.** Una entidad con contenido de texto que conserva su historial declara `IHasVersionHistory` (`Domain/Common`), un marcador sin miembros. El periodo de retención se configura en `VersionHistory:RetentionDays` (90 por defecto, en `appsettings.json`) y se lee con `VersionHistoryOptions`; un valor no numérico o menor que 1 hace fallar `AddPersistence`. El almacenamiento y la consulta del historial no forman parte de esta base.

### Modelo de usuarios

`User` y `ExternalAccount` (`Domain/Users`) heredan de `BaseEntity`, así que tienen GUID, auditoría, eliminación lógica y versión de fila. Se guardan en las tablas `Users` y `ExternalAccounts`, configuradas en `Persistence/Configuration` y expuestas en `LifeDbContext` (`Users`, `ExternalAccounts`).

| Campo de `User` | Detalle |
|---|---|
| `Email` | Obligatorio, hasta 320 caracteres. Se compara sin distinguir mayúsculas (columna con collation `case_insensitive`, una collation ICU no determinista de PostgreSQL (`und-u-ks-level2`) que crea la migración, por lo que no depende de la base). Índice único filtrado `"IsDeleted" = false`: la base rechaza dos usuarios activos con el mismo correo; el de un usuario eliminado lógicamente se puede volver a registrar. |
| `PasswordHash` | Solo el hash de la contraseña; el modelo no tiene ningún campo con la contraseña en texto plano. Es opcional para las cuentas que solo ingresan con una cuenta externa. El registro y el inicio de sesión se describen en "Registro con correo y contraseña" e "Inicio de sesión con correo y contraseña". |
| `FailedLoginAttempts`, `LockedUntil` | Contraseñas incorrectas seguidas (0 por defecto) y fin del bloqueo temporal (vacío si no está bloqueado). |
| `EmailVerifiedAt` | Momento en que el usuario confirmó su correo; vacío mientras no lo confirme. |
| `Name` | Obligatorio, hasta 200 caracteres. |
| `Status` | `Pending` (valor inicial), `Active` o `Blocked`; se guarda como número. |
| `AvatarUrl`, `Locale`, `TimeZone` | Datos de perfil opcionales. |

`ExternalAccount` vincula un usuario con una cuenta de un proveedor externo: `UserId` (obligatorio, sin borrado en cascada), `Provider` (hasta 50) y `ProviderUserId` (hasta 256). El par proveedor + identificador es único entre las cuentas no eliminadas, por lo que la misma cuenta externa no se vincula a dos usuarios.

### Modelo de espacios de trabajo

`Workspace`, `WorkspaceMember` y `WorkspaceInvitation` (`Domain/Workspaces`) heredan de `BaseEntity` (GUID, auditoría, eliminación lógica y versión de fila). Se guardan en las tablas `Workspaces`, `WorkspaceMembers` y `WorkspaceInvitations`, configuradas en `Persistence/Configuration` y expuestas en `LifeDbContext`. La creación de espacios está en "Creación de espacios de trabajo"; la pertenencia y las invitaciones se describen en "Gestión de miembros del espacio" e "Invitaciones y asignación de miembros".

| Entidad | Campos y reglas |
|---|---|
| `Workspace` | `Name` (obligatorio, hasta 200), `Description` (opcional, hasta 1000), `Type` (`WorkspaceType`: `Personal`, `Household`, `Other`; `Personal` por defecto), `Status` (`WorkspaceStatus`: `Active`, `Archived`; `Active` por defecto) y `OwnerId`, obligatorio con clave foránea a `Users`. Como `OwnerId` no admite nulos, la base impide un espacio sin propietario. |
| `WorkspaceMember` | `WorkspaceId`, `UserId` y `Role` (`WorkspaceRole`: `Member`, `Admin`, `Owner`; `Member` por defecto). Índice único `(WorkspaceId, UserId)` filtrado `"IsDeleted" = false`: un usuario pertenece una sola vez a un mismo espacio, y quien salió (eliminación lógica) puede volver a unirse. Un segundo índice único sobre `WorkspaceId` filtrado `"IsDeleted" = false AND "Role" = 2` admite como máximo un miembro `Owner` por espacio. |
| `WorkspaceInvitation` | `WorkspaceId`, `Email` (hasta 320, sin distinguir mayúsculas), `Role`, `TokenHash` (solo el hash, hasta 64; único entre activos), `Status` (`InvitationStatus`: `Pending`, `Accepted`, `Revoked`, `Expired`, `Declined`) y `ExpiresAt`. |

Todas las claves foráneas son obligatorias, con borrado `Restrict` e índice, y cada columna `enum` tiene su `CHECK` (`CK_Workspaces_Type`, `CK_Workspaces_Status`, `CK_WorkspaceMembers_Role`, `CK_WorkspaceInvitations_Role`, `CK_WorkspaceInvitations_Status`), generado con `EnumCheckConstraint`. Que el propietario de un espacio figure también como miembro `Owner` lo garantiza la lógica de negocio, no la base. La migración es `AddWorkspacesTables`.

### Modelo de tareas

`TaskItem`, `TaskRecurrence` y `TaskLink` (`Domain/Tasks`) heredan de `BaseEntity` (GUID, auditoría, eliminación lógica, `xmin` y `SyncVersion`). Se guardan en las tablas `Tasks`, `TaskRecurrences` y `TaskLinks`, configuradas en `Persistence/Configuration` y expuestas en `LifeDbContext` (`Tasks`, `TaskRecurrences`, `TaskLinks`). La entidad se llama `TaskItem` para no chocar con `System.Threading.Tasks.Task`. Este modelo no incluye API ni lógica de negocio; la auditoría de edición y eliminación (`UpdatedById`, `DeletedById`) se describe en "Consultar, editar y eliminar tareas".

| Entidad | Campos y reglas |
|---|---|
| `TaskItem` | `Title` (obligatorio, hasta 300), `Description` (opcional, hasta 4000), `Status` (`TaskItemStatus`: `Todo`, `InProgress`, `Done`, `Cancelled`; `Todo` por defecto), `Priority` (`TaskItemPriority`: `Low`, `Medium`, `High`, `Urgent`; `Medium` por defecto), `PlannedAt` y `DueAt` (opcionales, en UTC), `WorkspaceId` y `AuthorId` (obligatorios, con clave foránea a `Workspaces` y a `Users`), `AssigneeId` (responsable, opcional, clave foránea a `Users`) y `ParentTaskId` (opcional, clave foránea a la misma tabla: una tarea con `ParentTaskId` es una subtarea). Una tarea sin espacio de trabajo la rechaza la base. |
| `TaskRecurrence` | `TaskId`, `Frequency` (`TaskRecurrenceFrequency`: `Daily`, `Weekly`, `Monthly`, `Yearly`), `Interval` (1 o más; cada cuántas unidades se repite) y `EndsAt` (opcional). Índice único `TaskId` filtrado `"IsDeleted" = false`: una tarea tiene como máximo una regla de recurrencia activa. |
| `TaskLink` | `TaskId`, `TargetType` (`TaskLinkTarget`: `Event`, `Module`, `Project`) y `TargetId`. Vincula la tarea con un evento, un módulo o un proyecto. `TargetId` no tiene clave foránea porque esas entidades aún no existen; la referencia la valida la lógica de negocio cuando se creen. Índice único `(TaskId, TargetType, TargetId)` filtrado `"IsDeleted" = false` y un índice `(TargetType, TargetId)` para buscar las tareas de un destino. |

Las claves foráneas tienen borrado `Restrict` e índice. Los índices de `Tasks` son `IX_Tasks_WorkspaceId_Status`, `IX_Tasks_WorkspaceId_DueAt` e `IX_Tasks_WorkspaceId_PlannedAt`. Cada columna `enum` tiene su `CHECK` (`CK_Tasks_Status`, `CK_Tasks_Priority`, `CK_TaskRecurrences_Frequency`, `CK_TaskLinks_TargetType`), y además `CK_TaskRecurrences_Interval` (`"Interval" >= 1`), `CK_Tasks_Dates` (el vencimiento no es anterior a la planificación) y `CK_Tasks_Parent` (una tarea no es su propia subtarea). Que el responsable sea miembro del espacio de trabajo de la tarea lo garantiza la lógica de negocio, no la base, igual que el propietario de un espacio en "Modelo de espacios de trabajo". La migración es `AddTasksTables`; además de las tablas crea el trigger `TR_<Tabla>_SyncVersion` de cada una, que EF no genera.

### Modelo de eventos de agenda

`Event`, `EventRecurrence` y `EventTaskLink` (`Domain/Agenda`) heredan de `BaseEntity` (GUID, auditoría, eliminación lógica, `xmin` y `SyncVersion`). Se guardan en las tablas `Events`, `EventRecurrences` y `EventTaskLinks`, configuradas en `Persistence/Configuration` y expuestas en `LifeDbContext` (`Events`, `EventRecurrences`, `EventTaskLinks`). Este modelo no incluye API ni lógica de negocio.

| Entidad | Campos y reglas |
|---|---|
| `Event` | `Title` (obligatorio, hasta 300), `Description` (opcional, hasta 4000), `StartAt` y `EndAt` (obligatorios, en UTC), `IsAllDay` (día completo), `TimeZone` (obligatoria, hasta 100: el identificador IANA de la zona original, por ejemplo `America/Bogota`; `UTC` por defecto), `WorkspaceId` y `AuthorId` (obligatorios, con clave foránea a `Workspaces` y a `Users`), y `UpdatedById` y `DeletedById` (opcionales, clave foránea a `Users`, como en las tareas). Un evento sin espacio de trabajo, o cuyo fin es anterior al inicio, lo rechaza la base. Un evento puede terminar en el mismo instante en que empieza. |
| `EventRecurrence` | `EventId`, `Frequency` (`EventRecurrenceFrequency`: `Daily`, `Weekly`, `Monthly`, `Yearly`; `Daily` por defecto), `Interval` (1 o más) y `EndsAt` (opcional). Índice único `EventId` filtrado `"IsDeleted" = false`: un evento tiene como máximo una regla de recurrencia activa. |
| `EventTaskLink` | `EventId` y `TaskId`, con clave foránea a `Events` y a `Tasks`. Vincula un evento con las tareas relacionadas; un evento sin filas no tiene tareas vinculadas. Índice único `(EventId, TaskId)` filtrado `"IsDeleted" = false` y un índice por `TaskId`. Es independiente de `TaskLink` con destino `Event`, que no se modifica. |

Las fechas se guardan en UTC junto con la zona horaria original, para mostrarlas en la hora local del evento. Las claves foráneas tienen borrado `Restrict` e índice. Los índices de `Events` son `IX_Events_WorkspaceId_StartAt` e `IX_Events_WorkspaceId_EndAt`: una consulta por espacio y rango de fechas (`StartAt` menor que el fin del rango y `EndAt` mayor que su inicio) usa alguno de los dos. Las restricciones son `CK_Events_Dates` (`"EndAt" >= "StartAt"`), `CK_EventRecurrences_Frequency` (el `enum` tiene su `CHECK`) y `CK_EventRecurrences_Interval` (`"Interval" >= 1`). La migración es `AddEventsTables`; además de las tablas crea el trigger `TR_<Tabla>_SyncVersion` de cada una, que EF no genera.

### Creación de espacios de trabajo

`POST /api/v1/workspaces` (`WorkspacesController`) crea un espacio. Exige sesión (no lleva `[AllowAnonymous]`) y toma al creador del token con `ClaimsPrincipalExtensions.GetUserId()`, nunca del cuerpo.

| Petición | Respuesta |
|---|---|
| `{ "name", "type", "description" }`: `name` obligatorio (hasta 200), `type` es `Personal`, `Household` u `Other` (nombre o número) y `description` opcional (hasta 1000) | `201` con `{ id }`. `400` con el detalle por campo si el nombre falta o es muy largo, el tipo no existe o la descripción es muy larga. `401` sin sesión válida. `409` si el usuario ya tiene el máximo de espacios propios. |

- **Caso de uso**: `CreateWorkspace` (`Application/Workspaces`) guarda el espacio y su miembro `Owner` (el creador) con `IUnitOfWork.ExecuteInTransactionAsync`: o quedan los dos o ninguno. El nombre y la descripción se guardan sin espacios sobrantes; una descripción vacía se guarda como nulo.
- **Límite del plan**: cuenta los espacios propios no eliminados del usuario (`IWorkspaceRepository.CountOwnedAsync`) dentro de la misma transacción y rechaza con `409` al llegar a `Workspaces:Limits:MaxOwnedWorkspaces` (por defecto 5). Todavía no existe un modelo de planes, así que el valor es el mismo para todos los usuarios y se cambia por configuración (`appsettings` o variable `Workspaces__Limits__MaxOwnedWorkspaces`); un valor que no sea un entero positivo impide arrancar la API. Dos peticiones simultáneas del mismo usuario podrían superar el límite por una unidad: no hay bloqueo adicional.
- **Fuera de alcance**: gestión de miembros.
- **Pruebas**: `CreateWorkspaceTests` y `CreateWorkspaceRequestValidatorTests` (`Application.Tests`), `CreateWorkspaceTests` de la API con repositorio en memoria (sin base de datos) y `WorkspaceRepositoryTests` (`Infrastructure.Tests`, con base de pruebas).

### Consulta y edición de espacios de trabajo

`WorkspacesController` expone, además de la creación, la consulta, la edición y el archivado. Todas las rutas exigen sesión; las que llevan `{workspaceId}` usan las políticas de "Autenticación y autorización de endpoints", así que un espacio ajeno responde `404` y un rol insuficiente `403`.

| Ruta | Política | Respuesta |
|---|---|---|
| `GET /api/v1/workspaces` | Sesión | `200` con la lista de los espacios en los que el usuario es miembro (incluidos los archivados), ordenada por nombre. |
| `GET /api/v1/workspaces/{workspaceId}` | `WorkspaceMember` | `200` con el espacio. `404` si no es miembro. |
| `PUT /api/v1/workspaces/{workspaceId}` | `WorkspaceAdmin` | `200` con el espacio actualizado. `400` con el detalle por campo. `403` si es `Member`. `404` si no es miembro. `409` si la versión está desactualizada o el espacio está archivado. |
| `POST /api/v1/workspaces/{workspaceId}/archive` | `WorkspaceOwner` | `204`. `403` si es `Admin` o `Member`. `404` si no es miembro. |

- **Respuesta**: `WorkspaceSummaryResponse` (`id`, `name`, `description`, `type`, `status`, `role` —el del usuario— y `rowVersion`). Los enums viajan como texto y `rowVersion` es una cadena opaca: el cliente la devuelve sin interpretarla.
- **Edición**: el cuerpo es `{ "name", "description", "rowVersion" }`; solo cambian el nombre y la descripción (hasta 200 y 1000, sin espacios sobrantes; una descripción vacía se guarda como nulo). El tipo y el propietario no se editan.
- **Concurrencia**: `rowVersion` es la versión de fila que devolvió la última lectura. `UpdateWorkspace` la compara con la guardada y rechaza con `409` si no coincide; si otra operación modifica el espacio entre la lectura y el guardado, `UnitOfWork` traduce `DbUpdateConcurrencyException` a `ConcurrencyConflictException` (`Application/Common`) y el resultado también es `409`. El cliente debe recargar y reintentar con la nueva versión.
- **Archivado**: `ArchiveWorkspace` cambia `Status` a `Archived`; repetirlo responde `204` sin cambios. Un espacio archivado sigue en el listado y en el detalle, pero no se puede editar (`409`). Seguirá contando para el límite de espacios propios, y desarchivar no está soportado.
- **Casos de uso**: `ListWorkspaces`, `GetWorkspace`, `UpdateWorkspace` y `ArchiveWorkspace` (`Application/Workspaces`); `IWorkspaceRepository` agrega `FindAsync` (con seguimiento, para editar), `FindByMemberAsync` y `ListByMemberAsync` (proyecciones sin seguimiento que incluyen el rol del usuario).
- **Pruebas**: `UpdateWorkspaceTests`, `ArchiveWorkspaceTests` y `UpdateWorkspaceRequestValidatorTests` (`Application.Tests`); `WorkspaceQueryAndEditTests` de la API con repositorio en memoria (sin base de datos); `WorkspaceEndpointsTests` de la API contra PostgreSQL, que incluye la edición con una versión desactualizada (`409`) y con la de la última lectura (`200`); y `UnitOfWorkTests` (`Infrastructure.Tests`), que comprueba que un cambio concurrente de la fila se traduce a `ConcurrencyConflictException`.

### Gestión de miembros del espacio

`WorkspacesController` expone tres rutas más sobre `/api/v1/workspaces/{workspaceId}/members`. Las invitaciones se describen en la sección siguiente; la salida voluntaria y la transferencia de la propiedad no forman parte de esta funcionalidad.

| Ruta | Política | Respuestas |
|---|---|---|
| `GET …/members` | `WorkspaceMember` | `200` con la lista de miembros (`userId`, `name`, `avatarUrl`, `role`), ordenada por nombre. `404` si no es miembro. |
| `PUT …/members/{userId}` | `WorkspaceAdmin` | `204`. Cuerpo `{ "role": "Member" \| "Admin" }`. `400` si el rol es `Owner` o no existe. `403` si es `Member` o si el rol del solicitante no alcanza. `404` si no es miembro del espacio o el destino no lo es. `409` si el destino es el propietario o es el propio solicitante. |
| `DELETE …/members/{userId}` | `WorkspaceAdmin` | `204`. Mismas respuestas `403`, `404` y `409` que el cambio de rol. |

- **Reglas** (`MemberChangeRules`, `Application/Workspaces`): el propietario no se elimina ni se degrada (`409`); nadie modifica su propia pertenencia (`409`); el solicitante solo modifica a quien tiene un rol menor al suyo y solo asigna roles menores al suyo (`403`). En la práctica, el propietario gestiona a administradores y miembros, y un administrador solo a los miembros y sin ascenderlos a `Admin`. El rol `Owner` no se asigna por esta vía, y el índice único de propietario de la base lo respalda.
- **Eliminación**: `IWorkspaceMemberRepository.Remove` es una eliminación lógica, así que quien salió puede volver a unirse. Cambiar un rol por el que ya tiene responde `204` sin cambios ni auditoría.
- **Auditoría**: cada cambio queda registrado en la misma transacción con `MemberRoleChanged` o `MemberRemoved` y `AuditResourceType.WorkspaceMember` (el recurso es la fila de membresía). Los valores nuevos exigieron la migración `AddWorkspaceMemberAuditActions`, que amplía los `CHECK` de `AuditEvents`.
- **Casos de uso**: `ListWorkspaceMembers`, `ChangeMemberRole` y `RemoveWorkspaceMember`; `IWorkspaceMemberRepository` carga la membresía con seguimiento. El rol del solicitante se lee con `IWorkspaceMembershipReader.FindRoleAsync`.
- **Pruebas**: `ChangeMemberRoleTests`, `RemoveWorkspaceMemberTests`, `ChangeMemberRoleRequestValidatorTests` y `ListWorkspaceMembersTests` (`Application.Tests`) y `WorkspaceMembersTests` de la API con repositorios en memoria (sin base de datos).

### Invitaciones y asignación de miembros

`WorkspacesController` suma tres rutas sobre `/api/v1/workspaces/{workspaceId}/invitations` y `InvitationsController` expone la respuesta del invitado en `/api/v1/invitations`. La salida voluntaria y la transferencia de la propiedad no forman parte de esta funcionalidad; las pantallas quedan fuera del alcance.

| Ruta | Política | Respuestas |
|---|---|---|
| `POST …/invitations` | `WorkspaceAdmin` | `201` con la invitación (`id`, `email`, `role`, `status`, `expiresAt`, `createdAt`; nunca el token). Cuerpo `{ "email", "role": "Member" \| "Admin" }`. `400` si el correo no es válido o el rol es `Owner` o no existe. `403` si el rol pedido supera al del solicitante. `404` si no es miembro. `409` si el espacio está archivado o el correo ya es miembro. |
| `GET …/invitations` | `WorkspaceAdmin` | `200` con las invitaciones del espacio, de la más reciente a la más antigua, con el estado vigente (una pendiente vencida se informa `Expired`). |
| `DELETE …/invitations/{invitationId}` | `WorkspaceAdmin` | `204`. `403` si la invitación tiene un rol superior al del solicitante. `404` si no existe. `409` si ya no está pendiente (aceptada, rechazada, revocada o vencida). |
| `POST /api/v1/invitations/accept` | Sesión | `200` con `{ "outcome", "workspaceId" }`. Cuerpo `{ "token" }`. `400` sin token. `403` si el correo de la cuenta no coincide, no está verificado o la cuenta está bloqueada. `404` si el token no existe. `409` si venció, ya se usó, se rechazó, se revocó o el espacio está archivado. |
| `POST /api/v1/invitations/decline` | Sesión | `204`. Mismo cuerpo y mismos `400`, `403`, `404` y `409` que aceptar. |

- **Token**: `IVerificationTokenService.Create` genera un valor aleatorio de 32 bytes; solo se guarda su hash SHA-256 (`TokenHash`) y el valor en claro viaja únicamente en el enlace del correo (`?token=…`). Es de un solo uso: aceptar, rechazar o revocar cierra la invitación y la deja fuera de `CanBeAnswered`.
- **Vencimiento**: `WorkspaceInvitation.ExpiresAt` se fija al crear con `WorkspaceInvitations:TokenLifetimeDays` (7 por defecto). No hay un proceso en segundo plano: el vencimiento se evalúa al usarla (`CanBeAnswered`, `StatusAt`) y, cuando alguien la consulta o intenta responderla, `ExpireIfDue` guarda `Expired`.
- **Configuración**: `WorkspaceInvitations:TokenLifetimeDays` y `WorkspaceInvitations:AcceptUrl` (URL `http` o `https` absoluta a la que apunta el enlace; por defecto `http://localhost:8081/invitations/accept`). Un valor inválido detiene el arranque, igual que en la recuperación de acceso.
- **Reglas de creación** (`CreateWorkspaceInvitation`): solo `Admin` y `Owner` invitan (política de la ruta); el rol pedido no puede superar al del solicitante (un `Admin` puede invitar `Admin`) y `Owner` no es asignable. Si el correo ya es miembro responde `409`. Una invitación pendiente anterior para el mismo correo y espacio se revoca antes de emitir la nueva, así que reenviar invalida el enlace previo.
- **Reglas de aceptación** (`AcceptWorkspaceInvitation`, `InvitationAnswerRules`): el usuario de la sesión debe tener el mismo correo que la invitación (sin distinguir mayúsculas), con el correo verificado y sin estar bloqueado. En la misma transacción se crea el `WorkspaceMember` con el rol invitado y la invitación pasa a `Accepted`; si ya era miembro no se duplica la pertenencia. Rechazar (`DeclineWorkspaceInvitation`) aplica las mismas comprobaciones y deja `Declined`. Dos respuestas simultáneas con el mismo token terminan en `409` para la segunda por la concurrencia optimista.
- **Correo**: plantilla `EmailTemplate.WorkspaceInvitation` en `es` y `en`, con los valores `link`, `days`, `workspace` e `inviter` (el asunto no lleva datos del usuario). El idioma es el de la cuenta del invitado si existe, o el de `Accept-Language`. Si el envío falla, el error se registra con el id de la invitación y la creación responde `201` igual; el administrador puede reenviar creando otra.
- **Persistencia**: `IWorkspaceInvitationRepository` (`FindAsync`, `FindByHashAsync`, `ListPendingAsync`, `ListByWorkspaceAsync`, `Add`) con `WorkspaceInvitationRepository`; `IWorkspaceMemberRepository` suma `Add`. La migración `AddDeclinedInvitationStatus` agrega el estado `Declined` al `CHECK` `CK_WorkspaceInvitations_Status` (la tabla ya existía).
- **Auditoría**: no se registran eventos de invitaciones en esta funcionalidad (agregarlos exigiría ampliar los `CHECK` de `AuditEvents`).
- **Casos de uso**: `CreateWorkspaceInvitation`, `ListWorkspaceInvitations`, `RevokeWorkspaceInvitation`, `AcceptWorkspaceInvitation` y `DeclineWorkspaceInvitation` (`Application/Workspaces`).
- **Pruebas**: `WorkspaceInvitationTests` (`Domain.Tests`), `CreateWorkspaceInvitationTests`, `AcceptWorkspaceInvitationTests`, `DeclineWorkspaceInvitationTests`, `RevokeWorkspaceInvitationTests`, `ListWorkspaceInvitationsTests` e `InvitationRequestValidatorTests` (`Application.Tests`) y `WorkspaceInvitationEmailTests` (`Infrastructure.Tests`, sin base de datos).

### Crear tareas

`TasksController` expone `POST /api/v1/workspaces/{workspaceId}/tasks`, que usa la política `WorkspaceMember`: el espacio de trabajo activo es el de la ruta, igual que en la sincronización. Sin sesión responde `401` y un espacio al que el usuario no pertenece, `404` (no se revela su existencia).

- **Petición** (`CreateTaskRequest`): `title` (obligatorio, hasta 300 caracteres), `description` (opcional, hasta 4000), `priority` (`Low`, `Medium`, `High` o `Urgent`; por defecto `Medium`), `plannedAt` y `dueAt` (opcionales, en UTC). La asignación, la recurrencia y los vínculos quedan fuera de este endpoint.
- **Validación**: `CreateTaskRequestValidator` valida el título, los largos, la prioridad y que `dueAt` no sea anterior a `plannedAt`; el `ValidationFilter` responde `400` con el detalle por campo. Los límites de largo coinciden con los de `TaskItemConfiguration`.
- **Resultado**: `CreateTask` guarda la tarea con estado `Todo`, el espacio de la ruta y el usuario de la sesión como autor, dentro de una transacción, y el endpoint responde `201` con `{ "id": "..." }`. Un espacio archivado responde `409` y no guarda nada.
- **Auditoría**: la creación queda registrada con `AuthorId` y con `CreatedAt` y `UpdatedAt`, que `EntityAuditing` asigna al guardar; `SyncVersion` la asigna el trigger de la migración de tareas.
- **Casos de uso y repositorio**: `CreateTask` (`Application/Tasks`), `ITaskRepository` (contrato en `Application`) y `TaskRepository` (`Persistence`), registrados en `AddApplication` y `AddPersistence`.
- **Pruebas**: `CreateTaskTests` y `CreateTaskRequestValidatorTests` (`Application.Tests`) y `CreateTaskTests` de la API con repositorios en memoria (sin base de datos).

### Consultar, editar y eliminar tareas

`TasksController` completa el ciclo de tareas con cuatro rutas más, todas bajo `/api/v1/workspaces/{workspaceId}/tasks` y con la política `WorkspaceMember` (sin sesión `401`; espacio al que el usuario no pertenece `404`). Todas operan sobre el espacio de la ruta: una tarea de otro espacio, o ya eliminada, responde `404` igual que una inexistente.

| Ruta | Casos de uso | Respuesta |
|---|---|---|
| `GET /` | `ListTasks` | `200` con `TaskPage` (`items`, `page`, `pageSize`, `totalCount`) |
| `GET /{taskId}` | `GetTask` | `200` con `TaskResponse`, o `404` |
| `PUT /{taskId}` | `UpdateTask` | `200` con la tarea actualizada, `400`, `404` o `409` |
| `DELETE /{taskId}` | `DeleteTask` | `204`, `404` o `409` |

- **Listado**: parámetros opcionales `status`, `priority`, `assigneeId`, `plannedFrom`, `plannedTo`, `dueFrom`, `dueTo` (rangos inclusivos, en UTC), `page` (1 por defecto) y `pageSize` (de 1 a 100, 50 por defecto). Se ordena por `CreatedAt` descendente. `ListTasksRequestValidator` responde `400` con el detalle por campo; `TaskFilter` aplica los filtros sobre la consulta de EF Core.
- **Edición** (`UpdateTaskRequest`): `title`, `description`, `priority`, `plannedAt`, `dueAt` y `rowVersion`, con las mismas reglas que la creación (`UpdateTaskRequestValidator`). Reemplaza esos campos; el estado, la asignación y la recurrencia no se cambian aquí.
- **Concurrencia**: `rowVersion` es el valor que devolvió la lectura (`TaskResponse.RowVersion`, la versión de fila `xmin` en base64, igual que en espacios de trabajo). Si no coincide con la actual, o la base detecta un cambio concurrente, responde `409` y no sobrescribe nada.
- **Eliminación**: lógica (`IsDeleted` y `DeletedAt` los fija `EntityAuditing`); la fila se conserva. Una tarea con subtareas no se elimina (`409`): se eliminan primero las subtareas.
- **Espacio archivado**: editar o eliminar responde `409`; consultar sigue permitido.
- **Auditoría**: `TaskItem.UpdatedById` y `DeletedById` (opcionales, clave foránea a `Users` con borrado `Restrict` e índice) guardan quién editó por última vez y quién eliminó; `UpdatedAt` y `DeletedAt` guardan cuándo. Se agregaron con la migración `AddAuditToTasks`. No hay una tabla de historial de cambios: el historial de versiones del contenido (`IHasVersionHistory`) sigue fuera de esta base.
- **Pruebas**: `UpdateTaskTests`, `DeleteTaskTests`, `GetAndListTasksTests`, `TaskFilterTests` y los validadores (`Application.Tests`), `TaskQueryAndEditTests` de la API con repositorios en memoria y, con base de pruebas, `TaskPersistenceTests` (`Infrastructure.Tests`).

### Crear eventos de agenda

`EventsController` expone `POST /api/v1/workspaces/{workspaceId}/events`, que usa la política `WorkspaceMember`: el espacio de trabajo activo es el de la ruta. Sin sesión responde `401`; un espacio al que el usuario no pertenece, `404` (no se revela su existencia), y un rol por debajo del que exija la política, `403` (que además queda en la auditoría como `AccessDenied`). Hoy cualquier miembro puede crear eventos; si más adelante se exige otro rol, basta con cambiar la política del endpoint.

- **Petición** (`CreateEventRequest`): `title` (obligatorio, hasta 300 caracteres), `description` (opcional, hasta 4000), `startAt` y `endAt` (obligatorios) y `timeZone` (opcional: identificador IANA, por ejemplo `America/Bogota`; `UTC` si no se envía). La recurrencia, los eventos de día completo y los vínculos con tareas quedan fuera de este endpoint: el evento se guarda con `IsAllDay` en `false` y sin recurrencia.
- **Validación**: `CreateEventRequestValidator` valida el título, los largos, que existan las dos fechas, que `endAt` no sea anterior a `startAt` (pueden ser iguales) y que `timeZone` sea una zona que reconozca el sistema (`TimeZoneInfo.TryFindSystemTimeZoneById`); el `ValidationFilter` responde `400` con el detalle por campo. Los límites de largo coinciden con los de `EventConfiguration`. Una fecha sin zona se toma como UTC, igual que en las tareas (`TaskDates.ToUtc`).
- **Resultado**: `CreateEvent` guarda el evento con el espacio de la ruta y el usuario de la sesión como autor, dentro de una transacción, y el endpoint responde `201` con `{ "id": "..." }`. Un espacio archivado responde `409` y no guarda nada.
- **Auditoría**: la creación queda registrada con `AuditAction.EventCreated` y `AuditResourceType.Event`, en la misma transacción que el evento. Los valores nuevos exigieron la migración `AddEventCreatedAuditAction`, que actualiza los `CHECK` `CK_AuditEvents_Action` y `CK_AuditEvents_ResourceType`.
- **Casos de uso y repositorio**: `CreateEvent` (`Application/Agenda`), `IEventRepository` (contrato en `Application`) y `EventRepository` (`Persistence`), registrados en `AddApplication` y `AddPersistence`.
- **Pruebas**: `CreateEventTests` y `CreateEventRequestValidatorTests` (`Application.Tests`) y `CreateEventTests` de la API con repositorios en memoria (sin base de datos).

### Sincronización incremental e idempotente

`SyncController` expone `POST /api/v1/workspaces/{workspaceId}/sync`, que usa la política `WorkspaceMember` (sin sesión `401`; espacio ajeno `404`). En una sola llamada el cliente envía un lote de operaciones y recibe los cambios del servidor posteriores a su último punto de sincronización. La resolución de conflictos no forma parte de este endpoint.

Cuerpo de la petición (`SyncRequest`):

| Campo | Descripción |
|---|---|
| `cursor` | Punto de sincronización devuelto por la respuesta anterior. Vacío o ausente: desde el principio. Un valor inválido responde `400`. |
| `pageSize` | Cambios por página, de 1 a 200 (100 por defecto). |
| `operations` | Hasta 100 operaciones. Cada una lleva `operationId` (GUID generado por el cliente), `entityType`, `entityId` (GUID del registro), `kind` (`Create`, `Update` o `Delete`) y `payload` (objeto, obligatorio salvo en `Delete`). |

Respuesta (`SyncResponse`): `results` (una confirmación por operación, en el mismo orden: `operationId`, `status` `Applied` o `Rejected` y `errorCode`), `changes` (`entityType`, `entityId`, `isDeleted`, `rowVersion` y `data`, nulo en las eliminaciones), `nextCursor` y `hasMore`. Mientras `hasMore` sea `true` el cliente repite la llamada con `nextCursor`.

- **Punto de sincronización**: es el `SyncVersion` de la fila (no `xmin`), que la base de datos toma de una secuencia global en cada cambio y que `SyncCursor` serializa en base64 (8 bytes). Cada llamada devuelve las filas con una versión mayor que el cursor y no mayor que el horizonte seguro (ver el punto siguiente), ordenadas por versión. Las eliminaciones lógicas se incluyen con `isDeleted: true` porque la consulta usa `IgnoreQueryFilters()`.
- **Orden seguro**: el número de la secuencia se asigna al escribir, no al confirmar, así que una transacción lenta puede confirmar después de otra con un número mayor y quedar por debajo del cursor del cliente. Para que ningún cambio se pierda, el trigger `SetSyncVersion` toma el candado consultivo compartido `pg_advisory_xact_lock_shared(7000214)` antes de pedir la versión y lo conserva hasta confirmar o revertir (migración `AddSyncVersionWriteGuard`). `SyncHorizonReader` (`Persistence/Sync`) pide el mismo candado en modo exclusivo, lee el último número de `SyncVersionSequence` y lo suelta: el candado solo se concede cuando ya no queda ninguna transacción con una versión sin confirmar, así que todo lo que sea menor o igual a ese número está confirmado o revertido. `SynchronizeChanges` lee el horizonte después de aplicar las operaciones del lote y se lo pasa a cada manejador (`ListChangesAsync(contexto, after, until, límite)`); lo que está por encima espera a la siguiente sincronización. Los escritores no se bloquean entre sí, pero una lectura de sincronización espera a las transacciones de escritura en curso y las escrituras nuevas esperan a esa lectura: las transacciones de escritura deben ser cortas. El usuario de aplicación necesita `SELECT` sobre `SyncVersionSequence` (ya lo cubre el script de privilegios mínimos).
- **Idempotencia**: cada operación procesada se guarda en `SyncOperationLogs` (entidad `SyncOperationLog`) con su resultado; un índice único sobre `(WorkspaceId, UserId, OperationId)` impide procesarla dos veces. Reenviar una operación devuelve el resultado original sin reejecutarla, también dentro del mismo lote y ante dos peticiones simultáneas (la segunda recibe el resultado guardado). Una operación rechazada también queda registrada: para reintentarla corregida se usa un `operationId` nuevo.
- **Unicidad de registros**: la clave primaria `Id` de `BaseEntity` impide identificadores de registro repetidos; la base rechaza la inserción duplicada.
- **Aislamiento**: el espacio sale de la ruta y `SyncContext` lo pasa a cada manejador, que solo puede leer y escribir en ese espacio. La política exige ser miembro.
- **Tipos de registro**: cada tipo se sincroniza con un `ISyncEntityHandler` (`Application/Sync`) registrado en `AddPersistence`; `SynchronizeChanges` reparte las operaciones por `entityType` y combina los cambios de todos los manejadores en orden de versión. Un tipo sin manejador responde `Rejected` con `unsupported_entity_type`. Hoy solo existe `workspace` (`WorkspaceSyncHandler`), de solo lectura: devuelve los cambios del espacio y rechaza las operaciones con `read_only`. Los módulos nuevos registran su manejador siguiendo ese contrato.
- **Conflictos de versión**: si un manejador provoca un `ConcurrencyConflictException`, la operación responde `Rejected` con `version_conflict` y no se registra.
- **Migración**: `AddSyncOperationLogs` crea la tabla con claves foráneas `Restrict` y `CHECK` en `Kind` y `Status`.
- **Pruebas**: `SynchronizeChangesTests`, `SyncRequestValidatorTests` y `SyncCursorTests` (`Application.Tests`); `SyncPersistenceTests` y `SyncHorizonReaderTests` (`Infrastructure.Tests`, con la base de pruebas; la segunda abre dos transacciones en paralelo para comprobar que el horizonte espera a la que confirma tarde) y `SyncFlowTests` (`Flows.Tests`).

### Registro con correo y contraseña

`AuthController` expone el registro y la confirmación del correo. Los casos de uso son `RegisterUser` y `VerifyEmail` (`Application/Users`); `AddInfrastructure(configuration)` registra el hash, el generador de tokens y el envío de correo, y `AddPersistence` el `IUserRepository`.

| Endpoint | Resultado |
|---|---|
| `POST /api/v1/auth/register` con `{ "email", "password" }` | `201` con `{ id, email }` y envía el correo de verificación. `409` si el correo ya está registrado (sin distinguir mayúsculas, sin datos adicionales). `400` con el detalle por campo si el correo o la contraseña no son válidos. `429` al superar el límite de intentos. |
| `POST /api/v1/auth/verify-email` con `{ "email", "code" }` | `204` y el usuario pasa a `Active` con `EmailVerifiedAt`. `400` si el código es incorrecto, ya se usó, venció, agotó los intentos o el correo no existe (mismo mensaje para todos los casos). `429` al superar el límite. |
| `POST /api/v1/auth/resend-verification-code` con `{ "email" }` | `202` siempre que el correo tenga formato válido, exista, esté verificado o no (mismo código y mismo cuerpo, sin revelar si la cuenta existe). Solo a un usuario con el correo sin verificar y no `Blocked` se le guarda un código nuevo y se le envía el correo. `400` si el correo está vacío o mal formado. `429` al superar el límite. |

- **Política de contraseña** (`RegisterUserRequestValidator`): de 10 a 128 caracteres, con al menos una mayúscula, una minúscula y un número. La contraseña nunca se guarda ni se devuelve: se almacena solo el hash PBKDF2-SHA256 con sal aleatoria y 600 000 iteraciones (`Pbkdf2PasswordHasher`, formato `PBKDF2-SHA256$<iteraciones>$<sal>$<hash>`).
- **Código de verificación**: código numérico de 6 dígitos generado con un generador criptográfico, de un solo uso. En `EmailVerificationTokens` solo se guarda su hash SHA-256 (`TokenHash`), con `ExpiresAt`, `UsedAt` y `FailedAttempts`. Como un código de 6 dígitos tiene pocas combinaciones, el código vence a los 15 minutos y se invalida tras 5 intentos fallidos (`EmailVerificationToken.MaxFailedAttempts`); el hash no protege el código si se filtra la base, lo protegen la vigencia corta y el tope de intentos. El usuario queda `Pending` hasta confirmar; un usuario `Blocked` conserva su estado y solo registra `EmailVerifiedAt`.
- **Correo**: se envía después de confirmar la transacción. Si el envío falla, tras los reintentos (ver "Correo transaccional") se registra el error (sin el correo ni el código en el mensaje) y el registro igual responde `201`; si el código vence, agota los intentos o no llega, se pide otro con `resend-verification-code`.
- **Cuentas con Google o Apple**: `User.LinkExternalAccount` agrega la cuenta externa y, si el correo no estaba verificado, lo confirma (`EmailVerifiedAt`) y activa al usuario, porque el proveedor ya lo verificó. Los endpoints de inicio de sesión con esos proveedores se implementan en sus propios tickets.
- **Idioma del correo**: el registro lee el encabezado `Accept-Language` (`HttpRequestExtensions.GetPreferredLocale`, el idioma de mayor calidad, hasta 35 caracteres), lo guarda en `Users.Locale` y envía el correo en ese idioma.
- **Límite de frecuencia**: política `Registration` de ASP.NET Core, ventana fija por IP, que aplican los dos endpoints. Detrás de un proxy hay que configurar los encabezados reenviados para que la IP sea la del cliente.

| Configuración | Detalle |
|---|---|
| `EmailVerification:TokenLifetimeMinutes` | Vigencia del código; 15 minutos por defecto. |
| `Email:Provider` | `Smtp` (por defecto, y el valor en Desarrollo) o `Log`. `Log` no entrega nada: solo registra el envío con la dirección enmascarada, sin código ni contenido, y se usa en Pruebas; no se usa en Desarrollo ni en Producción. |
| `Email:Smtp:Host`, `Port` (587), `EnableSsl` (`true`), `UserName`, `Password`, `FromAddress`, `FromName` (opcional) | Servidor SMTP y remitente. En Desarrollo `Host`, `Port` y `EnableSsl` ya apuntan a Gmail en `appsettings.Development.json`. `UserName`, `Password` y `FromAddress` van en `user-secrets` o variables de entorno (`Email__Smtp__Password`), nunca en archivos versionados. |
| `Email:Retry:MaxAttempts` / `InitialDelayMilliseconds` | Intentos totales de envío y espera inicial; 3 intentos y 500 ms por defecto. La espera se duplica en cada reintento. |
| `RateLimiting:Registration:PermitLimit` / `WindowSeconds` | Intentos permitidos por IP y duración de la ventana; 5 por 600 segundos por defecto (1000 en Pruebas). |

#### Correo en Desarrollo

En Desarrollo el correo sale por la cuenta de Gmail general de la empresa. Cada desarrollador guarda las credenciales en sus propios `user-secrets` (una sola vez). La contraseña de aplicación de Gmail la entrega el equipo por un medio seguro (gestor de contraseñas), no por el repositorio ni por el chat. Desde `life-backend`:

```powershell
dotnet user-secrets set "Email:Smtp:UserName" "<correo Gmail de la empresa>" --project API
dotnet user-secrets set "Email:Smtp:Password" "<contraseña de aplicación de Gmail>" --project API
dotnet user-secrets set "Email:Smtp:FromAddress" "<correo Gmail de la empresa>" --project API
```

Gmail exige una contraseña de aplicación (con la verificación en dos pasos activada en la cuenta), no la contraseña normal. Sin esos valores el registro responde `201` igual, pero el envío falla y el error queda en la consola de la API (`The verification email for user ... could not be sent`). Para no enviar correos reales basta con `dotnet user-secrets set "Email:Provider" "Log" --project API`: la consola solo muestra que hubo un envío (`Email to p***@dominio was not delivered ...`); el código no se escribe en ningún registro.

#### Correo transaccional

El envío de correo es común a todos los casos de uso (verificación, recuperación de acceso e invitaciones):

| Pieza | Capa | Función |
|---|---|---|
| `IEmailSender`, `EmailMessage`, `EmailTemplate`, `EmailValueKeys` | `Application/Email` | Contrato: el caso de uso indica destinatario, plantilla, valores e idioma; no conoce el proveedor. |
| `EmailTemplateRenderer` | `Infrastructure/Email` | Resuelve asunto y devuelve un `RenderedEmail` con el cuerpo en HTML y en texto plano, por plantilla e idioma (`es` y `en`; cualquier otro idioma o ninguno usa `es`). Ambos cuerpos salen de la misma definición de la plantilla, así que dicen lo mismo. Reemplaza los marcadores `{code}`, `{link}`, `{minutes}`, `{days}`, `{workspace}` y `{inviter}` en una sola pasada (un valor que parezca un marcador no se vuelve a reemplazar). En el HTML los valores se escapan (`& < > " '`); el texto plano los lleva tal cual. Una plantilla nueva se agrega a su catálogo y a `EmailTemplate`. |
| `RetryingEmailSender` | `Infrastructure/Email` | Implementa `IEmailSender`: renderiza, envía y reintenta con espera creciente. Un error de configuración (`InvalidOperationException`) o una cancelación no se reintentan. Tras el último intento relanza el error. |
| `IEmailTransport`: `SmtpEmailTransport`, `LoggingEmailTransport` | `Infrastructure/Email` | Entrega según `Email:Provider`. `SmtpEmailTransport` arma un solo mensaje `multipart/alternative` (texto plano más la vista HTML), de modo que los clientes que no muestran HTML reciben el mismo mensaje en texto. Un proveedor nuevo implementa `IEmailTransport` y se agrega en `AddInfrastructure`. |

**Diseño del HTML.** Estructura común: encabezado con el nombre de la marca (`ModulApp Life`), mensaje, acción y pie. La verificación muestra el código resaltado; la recuperación muestra un botón (un enlace con estilo) y, debajo, el mismo enlace como texto para copiarlo; el aviso de cambio de contraseña no lleva acción. Todos los estilos van en línea, con tablas para el diseño; no hay JavaScript, fuentes externas ni imágenes. El botón solo se dibuja si el enlace es `http` o `https`; cualquier otro esquema (por ejemplo `javascript:`) queda solo como texto escapado. Los colores y el nombre de la marca son constantes de `EmailTemplateRenderer`.

El fallo de envío no revierte la operación de negocio: el caso de uso captura el error y sigue (ver `RegisterUser`). Los registros solo llevan la plantilla, la dirección enmascarada (`p***@dominio`), el número de intento y el tipo de excepción, nunca el contenido ni el código. `Infrastructure.Tests/Email` prueba el renderizado (HTML y texto, idiomas, escape, enlaces no web) y el armado del mensaje SMTP. Para comprobar el envío real basta registrar un usuario con `Email:Provider` en `Smtp` y revisar la bandeja, con `Accept-Language: en` para recibirlo en inglés.

`tests/API.Tests/Registration` prueba los endpoints sin base de datos, con un repositorio en memoria; `Infrastructure.Tests` prueba `UserRepository` contra la base de pruebas.

### Inicio de sesión con correo y contraseña

`AuthController` expone `POST /api/v1/auth/login`. El caso de uso es `LoginUser` (`Application/Users`): busca al usuario por correo (sin distinguir mayúsculas), verifica la contraseña, aplica el bloqueo, audita el intento y emite la sesión. `AddInfrastructure(configuration)` registra la verificación del hash, el emisor del token y las opciones; `AddPersistence`, el repositorio.

| Endpoint | Resultado |
|---|---|
| `POST /api/v1/auth/login` con `{ "email", "password" }` | `200` con `{ accessToken, tokenType: "Bearer", expiresAt }`. `401` con el mismo mensaje si el correo no existe, la contraseña es incorrecta, la cuenta está bloqueada temporalmente o el usuario no está `Active`. `400` con el detalle por campo si falta el correo o la contraseña o el correo no tiene formato válido. `429` al superar el límite de intentos por IP. |

- **Mensaje genérico y tiempo constante**: todas las causas de rechazo devuelven `401` con el mismo cuerpo, así que la respuesta no revela si el correo existe, si la cuenta está bloqueada o si falta verificar el correo. `Pbkdf2PasswordHasher.Verify` compara con `CryptographicOperations.FixedTimeEquals` y, si no hay hash (correo inexistente o cuenta sin contraseña) o está malformado, calcula igual un PBKDF2 contra un hash fijo para que el tiempo de respuesta no delate la diferencia.
- **Quién puede entrar**: solo los usuarios `Active` (correo verificado). Un usuario `Pending` o `Blocked` recibe `401` aunque la contraseña sea correcta.
- **Bloqueo temporal**: cada contraseña incorrecta de un usuario existente suma a `Users.FailedLoginAttempts`. Al llegar al máximo, `Users.LockedUntil` queda en el momento actual más la duración del bloqueo y, mientras dure, se rechaza el inicio de sesión aunque la contraseña sea correcta, sin sumar intentos ni extender el bloqueo. Al vencer, el conteo empieza de nuevo. Un inicio de sesión correcto lo reinicia. Un bloqueo es por cuenta y no afecta a otras. La respuesta `429` con el tiempo restante, la espera creciente y el registro de los bloqueos son del límite de intentos fallidos de la funcionalidad siguiente y no están en este cambio.
- **Auditoría**: cada intento, exitoso o fallido, guarda una fila en `LoginAttempts` con el usuario (vacío si el correo no existe), el correo indicado, la IP de origen, el resultado (`LoginOutcome`: `Succeeded`, `InvalidCredentials`, `AccountLocked`, `AccountInactive`) y el momento en UTC. Nunca se guarda la contraseña. Se escribe en la misma transacción que el contador, por lo que el intento fallido no se pierde.
- **Sesión**: un token de acceso JWT firmado con HMAC-SHA256 (`JwtAccessTokenIssuer`) con `sub`, `email`, `jti`, `iss`, `aud`, `iat` y `exp`. El login también devuelve un token de renovación (ver "Gestión de sesiones y tokens"). La revocación manual de sesiones queda fuera.
- **Límite de frecuencia**: política `Login` de ASP.NET Core, ventana fija por IP, que se suma al bloqueo por cuenta. Detrás de un proxy hay que configurar los encabezados reenviados para que la IP sea la del cliente.

| Configuración | Detalle |
|---|---|
| `Authentication:AccessToken:SigningKey` | **Obligatoria**, de al menos 32 bytes. Es un secreto: va en `user-secrets` o en variable de entorno (`Authentication__AccessToken__SigningKey`), nunca en un archivo versionado. Sin ella la API no inicia. En Pruebas hay un valor falso en `appsettings.Testing.json`. |
| `Authentication:AccessToken:LifetimeMinutes` | Vigencia del token de acceso; 15 por defecto. |
| `Authentication:AccessToken:Issuer` / `Audience` | Emisor y audiencia del token; `life-api` y `life-app` por defecto. |
| `Authentication:Login:MaxFailedAttempts` | Contraseñas incorrectas seguidas que bloquean la cuenta; 5 por defecto. |
| `Authentication:Login:LockoutMinutes` | Duración del bloqueo; 15 por defecto. |
| `RateLimiting:Login:PermitLimit` / `WindowSeconds` | Intentos permitidos por IP y duración de la ventana; 5 por 600 segundos por defecto (1000 en Pruebas). |

Para desarrollo local, desde `life-backend`:

```powershell
dotnet user-secrets set "Authentication:AccessToken:SigningKey" "<valor aleatorio de al menos 32 caracteres>" --project API
```

`tests/API.Tests/Login` prueba el endpoint sin base de datos, con un repositorio en memoria; `Infrastructure.Tests` prueba el hash, el emisor del token y `UserRepository`.

### Gestión de sesiones y tokens

Cada sesión es un par: un token de acceso JWT de corta duración y un token de renovación opaco.

- **Validación**: `AddAccessTokenAuthentication` (`API/Extensions`) registra JwtBearer con la misma clave, emisor y audiencia con que se emite, algoritmo HS256 y sin tolerancia de reloj. `UseAuthentication` va antes de `UseAuthorization`. Un token expirado, alterado o ausente en un endpoint protegido devuelve `401`. Qué endpoints son protegidos lo define la sección "Autenticación y autorización de endpoints".
- **Renovación**: `POST /api/v1/auth/refresh` con `{ "refreshToken" }` devuelve `200` con la misma forma que el login (`accessToken`, `tokenType`, `expiresAt`, `refreshToken`, `refreshTokenExpiresAt`). No exige un token de acceso vigente, así que funciona tras un periodo sin conexión mientras el token de renovación no haya vencido. `401` si es desconocido, vencido, revocado o el usuario no está `Active`; `400` si falta; `429` por el límite de frecuencia de la política `Login`.
- **Rotación**: cada renovación marca el token usado (`UsedAt`) y emite uno nuevo con vigencia completa, de la misma familia (`FamilyId`) y dispositivo (`DeviceId`). El login acepta un `deviceId` opcional (máx. 100 caracteres); si no llega, el servidor genera uno.
- **Reutilización**: presentar un token ya rotado devuelve `401` y revoca (`RevokedAt`) todos los tokens de su familia, de modo que el token nuevo del atacante o del dueño legítimo deja de servir y hay que iniciar sesión de nuevo.
- **Almacenamiento**: la tabla `RefreshTokens` guarda solo el hash SHA-256 (`TokenHash`, único entre activos); el valor en claro solo viaja en la respuesta.
- **Entrega por cookie (clientes web)**: si la petición de `login` o `refresh` lleva la cabecera `X-Token-Delivery: cookie`, el token de renovación viaja en la cookie `life_refresh` (`HttpOnly`, `Secure`, `Path=/api/v1/auth`, vencimiento igual al del token) y el cuerpo devuelve `refreshToken` vacío, para que ningún script de la página lo lea. `SameSite` es `Strict` por defecto y se cambia con `Authentication:RefreshToken:CookieSameSite` (`Lax` o `None` si la web y la API no son del mismo sitio). El cliente web envía las peticiones con credenciales y la política CORS las permite (`AllowCredentials`, con orígenes explícitos en `Cors:AllowedOrigins`). `refresh` lee el token del cuerpo o, si no viene, de la cookie; ante un `401` elimina la cookie.
- **Cierre de sesión**: `POST /api/v1/auth/logout` (cuerpo `{ "refreshToken" }` opcional o cookie) revoca toda la cadena del token, elimina la cookie y responde siempre `204`; con un token desconocido o sin token no hace nada más.

| Configuración | Detalle |
|---|---|
| `Authentication:RefreshToken:LifetimeDays` | Vigencia del token de renovación; 60 por defecto, para cubrir el uso sin conexión. |
| `Authentication:AccessToken:*` | Vigencia (`LifetimeMinutes`), emisor, audiencia y `SigningKey` (secreto, nunca versionado), ya descritos arriba. |

`tests/API.Tests/Login/RefreshTests` y `tests/API.Tests/Security/AccessTokenValidationTests` prueban los endpoints sin base de datos; `Application.Tests/Users/RefreshSessionTests`, la rotación y la reutilización; `Application.Tests/Users/EndSessionTests`, el cierre de sesión; `Infrastructure.Tests/Persistence/RefreshTokenRepositoryTests`, el repositorio contra la base de pruebas. La migración es `AddRefreshTokens`.

### Recuperación de acceso

Un usuario que olvidó su contraseña la restablece con un enlace temporal enviado a su correo. Solo aplica sin sesión activa; el cambio de contraseña con sesión iniciada se describe en "Cambio de contraseña".

| Endpoint | Resultado |
|---|---|
| `POST /api/v1/auth/forgot-password` con `{ "email" }` | `202` siempre que el correo tenga formato válido, exista o no la cuenta (mismo código y mismo cuerpo). `400` si el correo está vacío o mal formado. `429` al superar el límite. |
| `POST /api/v1/auth/reset-password` con `{ "token", "newPassword" }` | `204` y la contraseña queda cambiada. `400` si el token es desconocido, ya se usó o venció (mismo mensaje en los tres casos) o si la contraseña incumple la política del registro. `429` al superar el límite. |

- **Token**: aleatorio de 32 bytes (criptográfico), de un solo uso. En `PasswordResetTokens` solo se guarda su hash SHA-256 (`TokenHash`, único entre activos) con `ExpiresAt` y `UsedAt`; el valor en claro solo viaja en el enlace del correo. Vence a los 15 minutos por defecto. Una solicitud nueva invalida los tokens pendientes del mismo usuario.
- **Enlace**: `PasswordRecovery:ResetUrl` + `?token=<token>`. La vista que lo recibe (frontend) llama a `reset-password`.
- **Solo con el correo verificado**: la recuperación exige `EmailVerifiedAt`. Una cuenta con el correo sin verificar no recibe el enlace ni puede usar uno ya emitido; primero debe verificar el correo (ver "Registro").
- **Sin enumeración de cuentas**: `forgot-password` responde igual para un correo registrado, uno inexistente, uno sin verificar o un usuario `Blocked` (a estos tres últimos no se les envía nada), y un fallo del envío se registra en el log pero no cambia la respuesta.
- **Al restablecer**: se guarda el hash de la nueva contraseña, se consume el token, se revocan (`RevokedAt`) todos los tokens de renovación activos del usuario (todas sus sesiones) y se reinician el bloqueo temporal y los intentos fallidos. Restablecer ya no confirma el correo. Un usuario `Blocked` no puede restablecer.
- **Correo**: plantilla `PasswordReset` (`es` y `en`, idioma del usuario o `Accept-Language`) con `{link}` y `{minutes}`.

| Configuración | Detalle |
|---|---|
| `PasswordRecovery:TokenLifetimeMinutes` | Vigencia del token; 15 minutos por defecto. |
| `PasswordRecovery:ResetUrl` | URL absoluta http o https de la vista de restablecimiento; `http://localhost:8081/reset-password` por defecto. Configurarla en cada entorno. |
| `RateLimiting:PasswordRecovery:PermitLimit` / `WindowSeconds` | Solicitudes permitidas por IP y duración de la ventana, compartidas por ambos endpoints; 5 por 600 segundos por defecto (1000 en Pruebas). |

`Domain.Tests/Users/PasswordResetTokenTests` y `UserResetPasswordTests`, `Application.Tests/Users/RequestPasswordResetTests`, `ResetPasswordTests` y los validadores, y `API.Tests/Registration/PasswordRecoveryTests` prueban el flujo sin base de datos. La migración es `AddPasswordResetTokens`.

### Cambio de contraseña

Un usuario con sesión iniciada cambia su contraseña confirmando la actual. La recuperación sin sesión es la sección anterior.

| Endpoint | Resultado |
|---|---|
| `POST /api/v1/auth/change-password` con `{ "currentPassword", "newPassword" }` y `Authorization: Bearer <accessToken>` | `204` y la contraseña queda cambiada. `400` si la contraseña actual es incorrecta, si la nueva es igual a la actual o si incumple la política del registro. `401` sin token válido, o si el usuario ya no está `Active`. `429` al superar el límite. |

- **Sesión actual**: el token de acceso lleva el claim `sid` con el identificador de la familia de la sesión (`FamilyId` del token de renovación); `JwtAccessTokenIssuer` lo emite en el login y en cada renovación. Un token emitido antes de este cambio no lo trae: en ese caso se revocan todas las sesiones, la actual incluida, y hay que iniciar sesión de nuevo.
- **Al cambiar**: se guarda el hash de la nueva contraseña, se revocan (`RevokedAt`) los tokens de renovación activos de las demás sesiones (la actual se conserva) y se envía el aviso por correo. Los tokens de acceso ya emitidos de las otras sesiones siguen valiendo hasta su vencimiento (`Authentication:AccessToken:LifetimeMinutes`), como en el restablecimiento.
- **Sin registros sensibles**: las contraseñas nunca se escriben en logs ni en auditoría (`EntityAuditing` solo fija fechas y la eliminación lógica). Un fallo de validación devuelve los mensajes, no los valores.
- **Intentos fallidos**: una contraseña actual incorrecta no suma al bloqueo temporal del inicio de sesión (así un token robado no puede bloquear al dueño), pero sí al límite de frecuencia, que se aplica por usuario (o por IP si no hay usuario) con la política `PasswordChange`. Por eso `UseRateLimiter` va después de `UseAuthentication`.
- **Correo**: plantilla `PasswordChanged` (`es` y `en`, idioma del usuario o `Accept-Language`), sin enlace. Un fallo del envío se registra en el log pero no cambia la respuesta.

| Configuración | Detalle |
|---|---|
| `RateLimiting:PasswordChange:PermitLimit` / `WindowSeconds` | Solicitudes permitidas por usuario y duración de la ventana; 5 por 600 segundos por defecto (1000 en Pruebas). |

`Domain.Tests/Users/UserChangePasswordTests`, `Application.Tests/Users/ChangePasswordTests` y `ChangePasswordRequestValidatorTests`, `Infrastructure.Tests/Security/JwtAccessTokenIssuerTests`, `API.Tests/Registration/PasswordChangeTests` y `API.Tests/Security/AccessTokenValidationTests` prueban el flujo sin base de datos. No requiere migración.

### Conciliación periódica de suscripciones

El caso de uso `Application/Subscriptions/ReconcileSubscriptions` compara el estado local de cada suscripción con el del proveedor (pagos externo, Apple o Google), que es la fuente de verdad del estado de pago. `API/Subscriptions/SubscriptionReconciliationWorker` (un `BackgroundService`) lo ejecuta al arrancar y luego cada `IntervalMinutes`.

- **Corrección**: si el estado o el vencimiento difieren, se aplica el del proveedor y se registra la entrada (`ReconciliationEntry`) en la misma transacción. Si ya coinciden no se escribe nada, por lo que ejecutarlo dos veces seguidas da el mismo resultado.
- **Discrepancias sin solución**: si el proveedor no reconoce la suscripción, no se modifica nada y se emite una alerta por `IReconciliationAlerts` (por defecto, un log de error). Un fallo al consultar al proveedor o un conflicto de concurrencia se difiere a la siguiente ejecución y no genera alerta.
- **Concurrencia**: `IReconciliationLock` evita ejecuciones simultáneas; la implementación por defecto (`InProcessReconciliationLock`) cubre un solo proceso.
- **Contratos pendientes de implementar**: `ISubscriptionProviderClient` (uno por proveedor) e `ISubscriptionReconciliationStore` dependen del modelo de suscripciones y de las integraciones con cada proveedor, y se implementan en sus propios tickets. Hasta entonces la tarea queda deshabilitada.

| Configuración | Detalle |
|---|---|
| `Subscriptions:Reconciliation:Enabled` | Activa la tarea; `false` por defecto. Con `true` se exige que estén registrados el almacén y los clientes de proveedor. |
| `Subscriptions:Reconciliation:IntervalMinutes` | Minutos entre ejecuciones; 60 por defecto. |
| `Subscriptions:Reconciliation:BatchSize` | Suscripciones leídas por lote; 100 por defecto. |

`Application.Tests/Subscriptions/ReconcileSubscriptionsTests` prueba la corrección, la idempotencia, las alertas, los fallos del proveedor, los lotes y el bloqueo; `Infrastructure.Tests/Subscriptions/InProcessReconciliationLockTests`, el bloqueo en proceso.

### Traducciones desde ModulApp Translation

Cuando el backend genera un texto (mensaje de error, correo, notificación) puede pedirlo a ModulApp Translation en el idioma del usuario. `Application/Translation/ITranslator` es el contrato; `Infrastructure/Translation` lo implementa (`CachedTranslator` sobre `HttpTranslationSource`) y `AddInfrastructure` lo registra como Singleton. `Application` solo conoce la interfaz.

```csharp
var text = await translator.TranslateAsync(
    "email.welcome",
    user.Locale,
    new Dictionary<string, string> { ["name"] = user.Name },
    cancellationToken);
```

- **Consulta**: `GET {BaseUrl}/api/v1/applications/{ApplicationId}/translations/{language}` con la clave en la cabecera `X-Api-Key`, la misma que usa el frontend. Un idioma se pide completo y se guarda en memoria.
- **Parámetros**: cada `{nombre}` del texto se reemplaza por su valor; un marcador sin valor queda tal cual.
- **Respaldo, sin error**: se prueba el idioma pedido (en minúsculas), su idioma base (`en-US` → `en`) y el idioma por defecto; si ninguno tiene la clave, se devuelve la propia clave. Un servicio caído, lento (más de `TimeoutSeconds`), con una respuesta inválida o que rechaza la clave tampoco lanza excepción.
- **Caché**: en memoria, por idioma, `CacheMinutes` de vigencia. Si el servicio falla, se reintenta a los 30 segundos y, si ya había textos de ese idioma, se siguen usando.
- **Indisponibilidad**: `ResilientTranslationSource` envuelve a `HttpTranslationSource`. Una consulta fallida se repite hasta `RetryCount` veces con una espera que se duplica (1 s, 2 s, 4 s). Tras `CircuitFailureThreshold` fallos seguidos el circuito se abre y durante `CircuitBreakSeconds` no se llama al servicio (se usan la caché o la clave); pasado ese tiempo se prueba una consulta y, si responde, el circuito se cierra. Cada reintento y la apertura o el cierre del circuito quedan en el registro (nivel `Warning` o `Information`), junto con el estado o el tipo de excepción de cada fallo. Sin dependencias nuevas. Se guardan como máximo 64 idiomas, porque el idioma viene del usuario.
- **Seguridad**: la clave de API no se versiona ni se escribe en logs ni en errores (solo se registra el código de estado y el tipo de excepción).
- **Sin configurar**: sin `Translation:BaseUrl` no se llama a ningún servicio y `ITranslator` devuelve la clave.

| Configuración | Detalle |
|---|---|
| `Translation:BaseUrl` | URL absoluta http o https de ModulApp Translation. Vacía deshabilita la integración. |
| `Translation:ApplicationId` | Identificador de la aplicación consumidora. Obligatorio con `BaseUrl`. |
| `Translation:ApiKey` | Clave de API de la aplicación. Obligatoria con `BaseUrl`; solo en `user-secrets`, `appsettings.Development.local.json` o variable de entorno `Translation__ApiKey`. |
| `Translation:DefaultLanguage` | Idioma de respaldo; `es` por defecto. |
| `Translation:CacheMinutes` | Vigencia de la caché; 10 por defecto. |
| `Translation:TimeoutSeconds` | Espera máxima por consulta; 5 por defecto. |
| `Translation:RetryCount` | Reintentos tras un fallo; 3 por defecto. |
| `Translation:RetryDelaySeconds` | Espera antes del primer reintento, que se duplica en cada uno; 1 por defecto. |
| `Translation:CircuitFailureThreshold` | Fallos seguidos que abren el circuito; 5 por defecto. |
| `Translation:CircuitBreakSeconds` | Tiempo que el circuito permanece abierto; 60 por defecto. |

En Docker, `docker/.env` define `TRANSLATION_SERVER_URL`, `TRANSLATION_SERVER_APPLICATION_ID` y `TRANSLATION_SERVER_API_KEY` (ver "Docker para desarrollo local"); desde el contenedor un servicio de la PC se alcanza con `http://host.docker.internal:<puerto>`.

`Infrastructure.Tests/Translation` prueba el respaldo, los parámetros, la caché y su expiración, los reintentos, el circuito de corte y su cierre, la lectura HTTP (cabecera, errores y respuesta inválida) y el registro y la validación de la configuración sin base de datos.

### Auditoría de operaciones relevantes

Cada operación relevante deja un evento de auditoría con quién la hizo, qué hizo, sobre qué recurso, en qué espacio de trabajo, con qué resultado, cuándo y con qué identificador de correlación. Es una tabla propia, `AuditEvents`, distinta de las columnas de fecha de `BaseEntity` y de `LoginAttempts` (que sigue guardando el correo y la IP de cada intento de acceso).

- **Modelo** (`Domain/Audit`): `AuditEvent` (`Id`, `OccurredAt` en UTC, `ActorUserId` opcional, `Action`, `ResourceType`, `ResourceId`, `WorkspaceId` opcional, `Outcome`, `CorrelationId`). No hereda de `BaseEntity`: no tiene eliminación lógica, versión de fila ni `SyncVersion`, y todas sus propiedades son `init`. Las claves foráneas a `Users` y `Workspaces` son opcionales con borrado `Restrict`; `Action`, `ResourceType` y `Outcome` tienen `CHECK` y hay índices por `(WorkspaceId, OccurredAt)`, `ActorUserId` y `(Action, OccurredAt)`. Se creó con la migración `AddAuditEvents`.
- **Operaciones registradas** (`AuditAction`):

| Acción | Dónde se registra | Resultado |
|---|---|---|
| `UserRegistered` | `RegisterUser` | `Succeeded` |
| `LoginSucceeded` / `LoginFailed` | `LoginUser` (sin actor si el correo no existe) | `Succeeded` / `Failed` |
| `SessionEnded` | `EndSession` | `Succeeded` |
| `PasswordChanged` / `PasswordChangeRejected` | `ChangePassword` (contraseña actual incorrecta) | `Succeeded` / `Failed` |
| `PasswordReset` | `ResetPassword` | `Succeeded` |
| `AccessDenied` | `ProblemAuthorizationResultHandler`, en cada `403` sobre una ruta con `{workspaceId}` | `Denied` |
| `WorkspaceArchived` | `ArchiveWorkspace` | `Succeeded` |
| `TaskDeleted` | `DeleteTask` | `Succeeded` |
| `EventCreated` | `CreateEvent` | `Succeeded` |
| `MemberRoleChanged` | `ChangeMemberRole` | `Succeeded` |
| `MemberRemoved` | `RemoveWorkspaceMember` | `Succeeded` |
| `SubscriptionReconciled` | `ReconcileSubscriptions`, solo si corrige (sin actor: lo hace el sistema) | `Succeeded` |

- **Mecanismo reutilizable**: un caso de uso inyecta `IAuditLog` (`Application/Audit`) y llama `Record(new AuditEntry(...))` dentro de `IUnitOfWork.ExecuteInTransactionAsync`; el evento se guarda en la misma transacción que la operación, así que si esta se revierte el evento no queda, y los rechazos (`LoginFailed`, `PasswordChangeRejected`) se guardan aunque la operación devuelva un error. `Persistence/Audit/AuditLog` completa la fecha y el `CorrelationId`. Para registrar una operación nueva se agrega un valor a `AuditAction` (y a `AuditResourceType` si hace falta), una migración que actualice los `CHECK` y la llamada a `Record`.
- **Correlación**: `ICorrelationIdAccessor` entrega el identificador de la solicitud; ver "Identificadores de correlación".
- **Sin datos sensibles**: el evento no guarda contraseñas, tokens, correos ni contenido de tareas; solo identificadores, la acción, el resultado y la fecha.
- **Solo escritura**: no existe ningún endpoint que cree, modifique ni elimine eventos. En el servidor, `EntityAuditing.Apply` lanza `InvalidOperationException` si el `DbContext` intenta guardar un `AuditEvent` modificado o eliminado, y la migración crea el trigger `audit_events_write_only` en PostgreSQL, que rechaza cualquier `UPDATE` o `DELETE` sobre la tabla aunque venga de SQL directo.
- **Consulta**: `GET /api/v1/workspaces/{workspaceId}/audit-events` (`AuditEventsController`, política `WorkspaceAdmin`: `401` sin sesión, `404` si no es miembro, `403` si es `Member`). Filtros opcionales por `action`, `outcome`, `actorUserId`, `from` y `to`, con `page` y `pageSize` (50 por defecto, 100 como máximo; fuera de rango responde `400`), ordenados del más reciente al más antiguo. Solo devuelve los eventos de ese espacio: los que no pertenecen a ninguno (registro, inicio y cierre de sesión, cambios de contraseña, suscripciones) no tienen un endpoint de consulta, porque hoy no existe un rol de plataforma; se consultan directamente en la base.
- **Pruebas**: `Application.Tests` (un caso por operación registrada y `ListAuditEventsRequestValidatorTests`), `API.Tests/Audit/AuditEventsEndpointTests` (autorización, `403` auditado, `405` y `404` sin ruta de escritura), `API.Tests/Database/AuditEventConfigurationTests` (modelo y rechazo de cambios) y `HttpCorrelationIdAccessorTests`. El trigger y la consulta real contra PostgreSQL se comprueban con los comandos de "Verificar la auditoría con Docker".

#### Verificar la auditoría con Docker

Desde `docker`, con `docker/.env` configurado. El primer comando aplica las migraciones en el contenedor `life-postgres`, que es una base local de pruebas:

```powershell
docker compose -f docker-compose-local.yml up -d postgres
docker compose -f docker-compose-local.yml run --rm migrations
docker exec -it life-postgres psql -U postgres -d ModulLifeDev -c "\d \"AuditEvents\""
docker exec -it life-postgres psql -U postgres -d ModulLifeDev -c "SELECT tgname FROM pg_trigger WHERE tgrelid = '\"AuditEvents\"'::regclass AND NOT tgisinternal;"
```

Debe listar la tabla con sus índices y `CHECK`, y el trigger `audit_events_write_only`. Para comprobar que es de solo escritura:

```powershell
docker exec -it life-postgres psql -U postgres -d ModulLifeDev -c "INSERT INTO \"AuditEvents\" (\"Id\", \"OccurredAt\", \"Action\", \"ResourceType\", \"Outcome\") VALUES (gen_random_uuid(), now(), 1, 0, 0);"
docker exec -it life-postgres psql -U postgres -d ModulLifeDev -c "UPDATE \"AuditEvents\" SET \"Outcome\" = 1;"
docker exec -it life-postgres psql -U postgres -d ModulLifeDev -c "DELETE FROM \"AuditEvents\";"
```

El `INSERT` responde `INSERT 0 1`; el `UPDATE` y el `DELETE` fallan con `Audit events are write-only and cannot be modified or deleted.` El evento de prueba se puede quitar con `TRUNCATE "AuditEvents";`, que el trigger por fila no bloquea.
### Identificadores de correlación

Cada solicitud tiene un identificador que une sus logs, sus eventos de auditoría y su respuesta, para rastrear una operación completa entre el frontend y el backend. No hay trazado distribuido entre servicios externos.

- **Origen**: `API/Auditing/HttpCorrelationIdAccessor` usa la cabecera `X-Correlation-Id` si trae 1 a 64 caracteres entre letras, dígitos, `-`, `_`, `.` y `:`. Si falta o no cumple el formato o la longitud, la reemplaza por el `TraceId` de la actividad actual o, sin él, por el `TraceIdentifier` de la solicitud. Se resuelve una sola vez por solicitud (se guarda en `HttpContext.Items`), así que todo lo que lo lee obtiene el mismo valor. El cliente HTTP del frontend (`@life/api-client`) ya envía un UUID por petición.
- **Respuesta**: `CorrelationIdMiddleware`, el primero del pipeline, escribe el identificador en la cabecera `X-Correlation-Id` de toda respuesta (también `401`, `403`, `404`, `429` y `500`). CORS la expone con `WithExposedHeaders`, para que la web pueda leerla.
- **Errores**: los `ProblemDetails` llevan la propiedad `correlationId` (además del `traceId` de ASP.NET). Fuera de Desarrollo, `UseExceptionHandler` convierte una excepción no controlada en un `500` `ProblemDetails` sin detalles internos; en Desarrollo se mantiene la página de excepciones.
- **Logs**: `RequestLogScopeMiddleware` agrega `CorrelationId` al ámbito de cada evento (ver "Registro estructurado de eventos técnicos").
- **Auditoría**: `AuditEvent.CorrelationId` guarda el mismo valor.
- **Sin datos personales**: el valor lo genera el cliente o el servidor y el formato aceptado rechaza espacios y `@`; nunca se arma con datos del usuario.
- **Pruebas**: `API.Tests/Security/CorrelationIdEndpointTests` (cabecera con identificador válido, inválido, largo o ausente; `400`, `401`, `404` y `500`) y `HttpCorrelationIdAccessorTests`.

#### Verificar la correlación con Docker

Desde `docker`, con `docker/.env` configurado. Levanta la base y la API, y envía peticiones con un identificador propio y con uno inválido (`/api/v1/workspaces` responde `401` sin sesión):

```powershell
docker compose -f docker-compose-local.yml up -d --build api
docker compose -f docker-compose-local.yml ps
curl.exe -i -H "X-Correlation-Id: demo-001" http://localhost:5187/api/v1/workspaces
curl.exe -i -H "X-Correlation-Id: id con espacios" http://localhost:5187/api/v1/workspaces
curl.exe -i -X OPTIONS -H "Origin: http://localhost:5173" -H "Access-Control-Request-Method: GET" http://localhost:5187/api/v1/workspaces
```

La primera respuesta (`401`) debe traer `X-Correlation-Id: demo-001` y `"correlationId":"demo-001"` en el cuerpo; la segunda, un identificador generado distinto del enviado; la tercera, `Access-Control-Allow-Origin`. Para ver el identificador en los logs y en la auditoría:

```powershell
docker logs life-api --tail 50
docker exec -it life-postgres psql -U postgres -d ModulLifeDev -c "SELECT \"Action\", \"Outcome\", \"CorrelationId\" FROM \"AuditEvents\" ORDER BY \"OccurredAt\" DESC LIMIT 5;"
```

### Restricciones de integridad

La base impide los estados inconsistentes sin depender del código. Toda entidad nueva sigue esta convención:

| Aspecto | Convención |
|---|---|
| Claves foráneas | Una por relación, `IsRequired()` salvo que la relación sea opcional por negocio. Nombre `FK_<Tabla>_<Principal>_<Columna>`, el que genera EF. |
| Borrado | Restringido (`Restrict`) por defecto: la base rechaza borrar un registro con dependientes. `ApplyIntegrityConventions` (en `LifeDbContext`) cambia a `Restrict` toda relación que no declare su comportamiento, en lugar de la cascada que EF asigna a las claves obligatorias. La cascada solo se admite declarándola con `OnDelete(DeleteBehavior.Cascade)` y justificándola en el cambio. |
| Índices | Toda clave foránea tiene un índice sobre sus columnas (EF lo crea, `IX_<Tabla>_<Columna>`), y las columnas de búsqueda frecuente declaran el suyo con `HasIndex`. Una prueba de `API.Tests` falla si una clave foránea queda sin índice. |
| Unicidad | Índice único con `HasFilter("\"IsDeleted\" = false")`: la unicidad solo rige entre los registros activos, para que uno eliminado lógicamente no bloquee su reutilización. |
| Nulabilidad | Las columnas son obligatorias salvo que el dato sea opcional por negocio; los textos declaran siempre `HasMaxLength`. |
| Valores enumerados | Una columna `enum` lleva una restricción `CHECK` (`CK_<Tabla>_<Columna>`) con sus valores válidos. |

En `Users`, `CK_Users_Status` limita `Status` a los valores de `UserStatus`; la base rechaza cualquier otro. El borrado restringido protege el borrado físico: la eliminación lógica (`Remove` de EF) no la bloquea la base, y su política se define aparte. Las restricciones de los módulos funcionales se agregan con cada módulo siguiendo esta misma convención.

### Resiliencia ante fallos transitorios

El `DbContext` usa `EnableRetryOnFailure`: ante un error transitorio de conexión (los que Npgsql reconoce como transitorios: red caída, servidor reiniciándose o sin conexiones libres) reintenta hasta **6 veces**, con una espera máxima de **30 segundos** entre intentos (`DependencyInjection.MaxRetryCount` y `MaxRetryDelay` en `Persistence`). Un error que no es transitorio (credenciales inválidas, base inexistente) falla de inmediato sin reintentar. Para cambiar la política se modifican esas dos constantes.

### Usuario de aplicación de privilegios mínimos

En cada ambiente la API se conecta con un usuario propio, no con `postgres` ni con una cuenta administradora. Ese rol puede iniciar sesión y solo lee y escribe datos (`SELECT`, `INSERT`, `UPDATE` y `DELETE` sobre las tablas del esquema `public`, y uso de sus secuencias); no es superusuario y no puede crear bases, roles ni objetos, así que no cambia el esquema. El script `Persistence/Scripts/create-application-user.sql` lo crea (es un script de `psql`) y deja esos permisos también para las tablas que creen las migraciones. Lo ejecuta una persona con una cuenta administradora, una vez por ambiente y con la base ya creada; la API nunca lo ejecuta. Recibe tres variables: `app_user`, `app_password` y `database`. Solo en tu base local, contra el contenedor `postgres` (desde `life-backend`):

```powershell
Get-Content Persistence/Scripts/create-application-user.sql | docker exec -i life-postgres psql -U postgres -d postgres -v app_user=life_app -v app_password="<contraseña>" -v database=ModulLifeDev
```

Si tienes `psql` instalado, el mismo script se ejecuta con `psql -h localhost -U postgres -d postgres -f Persistence/Scripts/create-application-user.sql -v app_user=life_app -v app_password="<contraseña>" -v database=ModulLifeDev`. Después se usa ese rol en la cadena de conexión (`Username=life_app;Password=<contraseña>`), guardada con `user-secrets`. La contraseña no se escribe en el repositorio. Como las migraciones cambian el esquema, se aplican con otra cuenta con permisos de esquema (en local, la del contenedor).

## Migraciones de la base de datos

Todo cambio de esquema se hace con una migración de EF Core, nunca modificando la base a mano. Las migraciones viven en `Persistence/Migrations` y el historial se generó íntegramente para PostgreSQL: una sola migración inicial, `InitialCreate`, crea el esquema base que hoy define el modelo (`Users`, `ExternalAccounts`, `EmailVerificationTokens`, `PasswordResetTokens`, `LoginAttempts`, `RefreshTokens`, `Workspaces`, `WorkspaceMembers`, `WorkspaceInvitations` y `SyncOperationLogs`, con sus relaciones, índices únicos filtrados y restricciones `CHECK`). Las migraciones usan los tipos de PostgreSQL (`uuid`, `timestamp with time zone`, `boolean`, `bytea`, `character varying`) y los nombres entre comillas dobles; ninguna contiene tipos de otro motor (`nvarchar`, `rowversion`, `uniqueidentifier`, `datetime2`), y una prueba lo comprueba. En SQL de las configuraciones (`HasFilter`, `HasCheckConstraint`) las columnas se escriben entre comillas dobles y los booleanos como `false`/`true`. `ReplaceRowVersionWithSyncVersion` quita la columna `RowVersion` (la concurrencia pasa a `xmin`) y agrega `SyncVersion` con su secuencia, función y triggers. Los modelos de cada módulo se agregan después con sus propias migraciones. Aplicarlas en producción queda fuera de esta configuración.

### Convención de nombres

El nombre lo define quien genera la migración y describe el cambio en inglés, en PascalCase y empezando por un verbo (`AddTasksTable`, `AddDueDateToTasks`, `RenameListsColumn`). EF antepone la marca de tiempo (`yyyyMMddHHmmss_`), que fija el orden. El nombre no lleva el número de ticket.

### Herramienta

`dotnet-ef` se fija en `.config/dotnet-tools.json`, así que todos usan la misma versión. Una sola vez, desde `life-backend`:

```powershell
dotnet tool restore
```

Los comandos usan `Persistence` como proyecto de migraciones y `API` como proyecto de inicio, y leen la cadena `ConnectionStrings:Default` del ambiente. Como arrancan la API, también necesitan `Authentication:AccessToken:SigningKey` (ver "Inicio de sesión con correo y contraseña"); sin ella fallan con "must be at least 32 bytes long". Generar una migración no se conecta a la base.

### Generar y revisar una migración

```powershell
dotnet ef migrations add <Nombre> --project Persistence --startup-project API --output-dir Migrations
```

Antes de aplicarla se revisa lo que generó: los archivos `<marca>_<Nombre>.cs` y `.Designer.cs` y el `LifeDbContextModelSnapshot.cs`, y el SQL que ejecutará:

```powershell
dotnet ef migrations script --idempotent --project Persistence --startup-project API
```

Una migración ya compartida (subida a una rama) no se edita: el cambio se corrige con una migración nueva. Solo una migración que nadie más tiene se puede deshacer con `dotnet ef migrations remove --project Persistence --startup-project API`. Los archivos de `Persistence/Migrations` los genera la herramienta y no se reformatean a mano (`.editorconfig` los marca como código generado).

### Aplicar migraciones

Solo en tu base local de pruebas, con la cuenta con permisos de esquema (no con el usuario de aplicación):

```powershell
dotnet ef database update --project Persistence --startup-project API
```

Sobre una base vacía o inexistente, aplica todas las migraciones en orden y termina sin errores. Para ver cuáles están aplicadas:

```powershell
dotnet ef migrations list --project Persistence --startup-project API
```

Las pruebas de `MigrationsTests` (en `API.Tests`) comprueban que la migración inicial existe, que el modelo coincide con el snapshot (si falla, falta generar una migración) y que el SQL de todas las migraciones no contiene tipos de SQL Server. Las de `MigrationsTests` en `Infrastructure.Tests` aplican todas las migraciones sobre una base vacía de pruebas.

### Verificar las migraciones con Docker

Desde `docker`, con `docker/.env` configurado (ver "Variables"):

```powershell
docker compose -f docker-compose-local.yml up -d postgres
docker compose -f docker-compose-local.yml run --rm migrations
docker exec -it life-postgres psql -U postgres -d ModulLifeDev -c "\dt"
docker exec -it life-postgres psql -U postgres -d ModulLifeDev -c "SELECT \"MigrationId\" FROM \"__EFMigrationsHistory\";"
```

`migrations` debe terminar con `Done.`, `\dt` lista las tablas del esquema y el historial muestra una sola fila, `..._InitialCreate`. `docker compose ... down -v` borra el volumen y deja la base vacía para repetir la prueba.

## Estructura de la API

La estructura común de la API vive en el proyecto `API`:

- `Extensions/ApiServiceCollectionExtensions.cs` registra controladores, versionado, OpenAPI y CORS.
- `Extensions/ApiApplicationBuilderExtensions.cs` define el pipeline de middleware; el orden de las llamadas es el orden de ejecución (Swagger en Desarrollo, HTTPS, CORS, autorización, controladores). Los nuevos middleware se agregan ahí, no en `Program.cs`.
- `Controllers/` contiene los controladores y `Filters/` los filtros globales.

### Convención de rutas y versionado

- La ruta base es `api/v{version}/[controller]`; la versión va en el segmento de URL (`/api/v1/house`). Sin versión en la URL la API responde `404`.
- Todo controlador hereda de `ApiControllerBase`, que ya declara `[ApiController]`, la versión `1.0` y la ruta.
- Los controladores no contienen lógica de negocio: reciben la petición y delegan en `Application`.
- Una versión nueva se declara con `[ApiVersion("2.0")]` en los controladores que la soporten.

### CORS

Solo se permiten los orígenes de `Cors:AllowedOrigins`, definidos por ambiente en `appsettings.<Entorno>.json`:

| Ambiente | Orígenes |
|---|---|
| Desarrollo | `http://localhost:5173` (web con Vite), `http://localhost:8081` (Expo web), `http://tauri.localhost` y `tauri://localhost` (escritorio) |
| Pruebas | Ninguno |
| Producción | Ninguno hasta que se configuren (por variable de entorno `Cors__AllowedOrigins__0`, etc.) |

Un origen no configurado no recibe la cabecera `Access-Control-Allow-Origin` y el navegador bloquea la respuesta. La política expone la cabecera `X-Correlation-Id` (`Access-Control-Expose-Headers`) para que el frontend pueda leerla.

### Validación de entradas y contratos (DTOs)

- Los endpoints reciben y devuelven DTOs (por ejemplo `HouseStatusResponse`), nunca entidades de `Domain`. Los DTOs de petición y respuesta viven en `Application`, en la carpeta de su funcionalidad (`Application/<Feature>/`).
- Cada DTO de petición tiene su validador: una clase que hereda de `AbstractValidator<TRequest>` (FluentValidation) en `Application`. `AddApplication` registra automáticamente todos los validadores del ensamblado.
- `API/Filters/ValidationFilter.cs` es un filtro global: valida cada argumento de la acción que tenga validador registrado. Un endpoint nuevo solo necesita su DTO y su validador; el controlador no llama a la validación.
- Si hay errores responde `400` con `application/problem+json` y los campos con sus mensajes:

```json
{
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "Name": ["'Name' must not be empty."],
    "Quantity": ["'Quantity' must be between 1 and 100. You entered 0."]
  }
}
```

- Un cuerpo JSON con un tipo incorrecto también responde `400`, pero con el mensaje genérico `El valor no es válido.`, para no exponer tipos, rutas ni posiciones internas (`ValidationProblemFactory`).
- No se validan aquí las reglas de negocio de módulos específicos.
- `tests/API.Tests/Validation` prueba el patrón con un controlador y un validador que solo existen en el servidor de pruebas.

### Autenticación y autorización de endpoints

Todo endpoint es privado por defecto: `AddApiAuthorization` (`API/Authorization`) define una política de respaldo (`FallbackPolicy`) que exige un usuario autenticado, de modo que un controlador o endpoint nuevo queda protegido sin declarar nada. La autorización se valida siempre en el servidor.

- **Endpoints públicos**: solo responden sin sesión los marcados con `[AllowAnonymous]`, uno por acción (no por controlador): `GET /api/v1/house` y, en `AuthController`, `register`, `login`, `refresh`, `logout`, `verify-email`, `forgot-password` y `reset-password`. En Desarrollo, `/openapi/v1.json` también es público; Swagger UI es solo la página. `GET /house/database` (solo Desarrollo) exige un token de acceso. Hacer público un endpoint nuevo exige declararlo y agregarlo a la lista de `ProtectedByDefaultTests`, que falla si la lista real cambia.
- **Respuestas estandarizadas**: `ProblemAuthorizationResultHandler` responde `application/problem+json` con `401` (sin sesión válida, con la cabecera `WWW-Authenticate`), `403` (identidad válida sin permisos suficientes) y `404` (recurso ajeno, para no revelar su existencia).
- **Políticas reutilizables** (`AuthorizationPolicies`), que se aplican con `[Authorize(Policy = ...)]`:

| Política | Qué exige | Si no se cumple |
|---|---|---|
| `OwnUser` | Que el `{userId}` de la ruta sea el usuario autenticado (perfil, preferencias, sesiones). | `404` |
| `WorkspaceMember` | Que el usuario sea miembro del `{workspaceId}` de la ruta. | `404` si no es miembro |
| `WorkspaceAdmin` | Rol `Admin` o superior en el espacio. | `404` si no es miembro; `403` si su rol es menor |
| `WorkspaceOwner` | Rol `Owner` en el espacio. | `404` si no es miembro; `403` si su rol es menor |

  La pertenencia y el rol se consultan con `IWorkspaceMembershipReader` (`Application/Workspaces`, implementado en `Persistence`). Las reglas de permisos de cada módulo y la gestión de roles quedan fuera: estas políticas solo comparan el rol mínimo.
- **Identidad**: `ClaimsPrincipalExtensions.GetUserId()` devuelve el id del usuario autenticado desde el token (`sub`); los casos de uso y controladores no deben tomarlo del cuerpo ni de la ruta.
- **Datos de otros miembros**: `WorkspaceMemberSummary` (`UserId`, `Name`, `AvatarUrl`, `Role`) define lo visible de otros miembros del espacio; `IWorkspaceMembershipReader.ListMembersAsync` proyecta solo esos campos (nunca el correo).
- **Campos sensibles**: ninguna respuesta incluye hashes, contraseñas ni secretos; `ResponseContractsTests` lo comprueba sobre todos los DTO `*Response` y `*Summary` de `Application`. Los tokens solo viajan en la respuesta de sesión (`LoginResponse`).
- **Pruebas**: `tests/API.Tests/Security/ProtectedByDefaultTests` y `AuthorizationPolicyTests`, con `TestPoliciesController` e `InMemoryWorkspaceMembershipReader` (sin base de datos). Las rutas de prueba anónimas que antes se llamaban sin sesión ahora usan `CreateApiClient(userId)`.

### Swagger y `API.http`

En Desarrollo, `http://localhost:5187/swagger` abre Swagger UI y el documento OpenAPI está en `/openapi/v1.json`. El documento declara el esquema `Bearer` (HTTP, JWT) y marca con un candado los endpoints que exigen autenticación (`API/OpenApi`: `BearerSecurityDocumentTransformer` y `AuthorizationOperationTransformer`); los públicos (`[AllowAnonymous]`) salen sin candado. Para probar un endpoint protegido: iniciar sesión con `POST /api/v1/auth/login`, pulsar **Authorize**, pegar el `accessToken` (sin el prefijo `Bearer`) y ejecutar la petición; Swagger UI envía `Authorization: Bearer <token>`. El token solo se guarda en la página abierta: no cambia las reglas de acceso del servidor ni se versiona. `OpenApiSecurityTests` comprueba el esquema y que los públicos no queden marcados. `API/API.http` trae peticiones de ejemplo para la ruta base versionada y para comprobar CORS.

## Pruebas unitarias

Las pruebas unitarias viven en `life-backend/tests/`, separadas del código de producción, con un proyecto xUnit por capa probada. No acceden a base de datos ni a red. Las pruebas de `Infrastructure`, `Persistence` y las de integración no van aquí (las de integración de la API están en `tests/API.Tests`, ver más abajo).

| Proyecto (en `tests/`) | Qué prueba | Referencia a |
|---|---|---|
| `Domain.Tests` | Las reglas de `Domain` | `Domain` |
| `Application.Tests` | Los casos de uso y validaciones de `Application`; usa NSubstitute para simular dependencias | `Application` |

Las aserciones son las de xUnit (`Assert`). Cada proyecto de pruebas respeta la regla de dependencias: solo referencia la capa que prueba. Las dependencias y la configuración de pruebas del backend son propias: no se comparten con las del frontend. Las versiones están centralizadas en `Directory.Packages.props`.

Desde `life-backend`:

```powershell
dotnet test tests/Domain.Tests/Life.Domain.Tests.csproj
dotnet test tests/Application.Tests/Life.Application.Tests.csproj
```

### Convención

- Las carpetas y archivos de cada proyecto replican la estructura de la capa que prueban (`Application/Tasks/CreateTask.cs` se prueba en `tests/Application.Tests/Tasks/CreateTaskTests.cs`).
- Una clase por clase probada, con el sufijo `Tests`, en el namespace `Life.<Proyecto>.<Carpeta>` (por ejemplo `Life.Application.Tests.Tasks`).
- Nombre del método: `Metodo_Escenario_ResultadoEsperado` con las tres partes en inglés, por ejemplo `Create_WithEmptyTitle_ThrowsException`.
- Cada caso de uso o regla lleva como mínimo una prueba del caso exitoso, una de cada rechazo y una por cada valor límite.
- Cada prueba tiene tres partes separadas por una línea en blanco: preparación, qué se prueba y la prueba (las aserciones).

```csharp
[Fact]
public void AddApplication_WithValidCollection_ReturnsSameCollection()
{
    var services = new ServiceCollection();

    var result = services.AddApplication();

    Assert.Same(services, result);
}
```

### Entorno de pruebas de integración

Las pruebas de integración y de flujos críticos usan una base PostgreSQL aislada por proyecto de pruebas, que se crea y se elimina en cada ejecución. El nombre es `ModulLife<Proyecto>Test`: `ModulLifeApiTest` para `API.Tests`, `ModulLifeFlowsTest` para `Flows.Tests` y `ModulLifeSupportTest` para `Support.Tests`. Preparar o limpiar una base no afecta a las demás.

Nunca se usa la base de desarrollo ni la de producción: `TestDatabaseOptions` rechaza cualquier nombre de base que no termine en `Test` (incluidos `ModulLifeDev`, `ModulLifeProd` y la base de administración `postgres`) y siempre reemplaza la base indicada en la cadena de conexión.

| Proyecto | Qué contiene |
|---|---|
| `Support` | Biblioteca reutilizable desde cualquier proyecto de pruebas: ciclo de vida de la base (`TestDatabase`), fixture de xUnit (`TestDatabaseFixture`), esquema provisional (`Schema.sql`), datos semilla (`SeedData`) y constructores (`TestUserBuilder`, `TestWorkspaceBuilder`) |
| `tests/Support.Tool` | Comando `prepare` / `clean` para preparar o limpiar el entorno a mano |
| `tests/Support.Tests` | Pruebas del propio entorno; las que necesitan la base se omiten si no hay cadena de conexión |
| `tests/API.Tests` | Pruebas de integración de la API |
| `tests/Infrastructure.Tests` | Pruebas de integración de `Persistence` e `Infrastructure` contra PostgreSQL (ver "Pruebas de integración de Persistence e Infrastructure") |
| `tests/Flows.Tests` | Pruebas de flujos críticos de extremo a extremo (ver "Pruebas de flujos críticos") |

Los datos semilla y constructores viven en `life-backend/Support` y son solo del backend: el frontend mantiene su propia configuración y dependencias de pruebas y no los comparte. Los usuarios (`Users`) y espacios de trabajo (`Workspaces`) de `Support` son tipos provisionales de pruebas. Cuando existan las entidades y las migraciones, `Schema.sql` y los constructores se reemplazan por ellas.

#### Configurar la cadena de conexión

Se apunta al servidor PostgreSQL de `docker/docker-compose-local.yml` (la base de `Database=` se ignora). El usuario debe poder crear y eliminar bases. Desde `life-backend`:

```powershell
dotnet user-secrets set "ConnectionStrings:Test" "Host=localhost;Port=5432;Username=postgres;Password=<POSTGRES_PASSWORD de docker/.env>" --project Support
```

También se acepta la variable de entorno `ConnectionStrings__Test`. La cadena no se versiona. El nombre de la base no se configura: sale del proyecto de pruebas que la usa.

#### Preparar y limpiar con un único comando

```powershell
docker compose -f ../docker/docker-compose-local.yml up -d postgres
dotnet run --project tests/Support.Tool -- prepare Api
dotnet run --project tests/Support.Tool -- clean Api
```

El último argumento es el proyecto de pruebas (`Api` o `Support`) y define la base: `Api` usa `ModulLifeApiTest`. `prepare` crea la base si no existe, recrea el esquema y carga los datos semilla, así que siempre parte del mismo estado. `clean` elimina esa base completa y no deja datos residuales ni afecta a las bases de otros proyectos.

Datos semilla cargados por `prepare`:

| Cuenta | Correo | Rol en la semilla |
|---|---|---|
| Test owner | `owner@life.test` | Propietario de "Main test workspace" |
| Test member | `member@life.test` | Usuario adicional |

Todavía no hay autenticación, por lo que las cuentas no llevan contraseña; se agrega cuando exista ese modelo.

#### Usar el entorno desde otro proyecto de pruebas

Se referencia `Support` y se usa el fixture, que prepara la base antes de las pruebas de la clase y la elimina al terminar. Cada proyecto de pruebas declara su fixture con el nombre del proyecto, que define su base (`ModulLife<Proyecto>Test`):

```csharp
public sealed class DatabaseFixture : TestDatabaseFixture
{
    public DatabaseFixture() : base("MyProject")
    {
    }
}

public class MyIntegrationTests : IClassFixture<DatabaseFixture>
{
    private readonly DatabaseFixture _database;

    public MyIntegrationTests(DatabaseFixture database) => _database = database;
}
```

Para datos adicionales se usan los constructores, por ejemplo `new TestUserBuilder().WithEmail("other@life.test").Build()`, y `TestDatabase.InsertAsync` para guardarlos. Las pruebas que dependen de la base se marcan con `[RequiresTestDatabaseFact]` para omitirlas cuando no hay cadena configurada.

#### Pruebas de integración de la API

`tests/API.Tests` levanta la aplicación completa en memoria (`WebApplicationFactory<Program>`, entorno `Testing`) y la prueba por HTTP contra la base `ModulLifeApiTest`. Referencia `API` y `Support`, y se ejecuta por separado de las unitarias:

```powershell
dotnet test tests/API.Tests/Life.API.Tests.csproj
```

Las pruebas de cada endpoint contra la base PostgreSQL están en `tests/API.Tests/Integration`:

- `DatabaseApiFactory` (colección `DatabaseApi`) levanta la aplicación real, con su autenticación JWT y sus repositorios, sobre `ModulLifeApiTest`. Al empezar crea la base vacía y le aplica las migraciones, y al terminar la elimina. Lo único simulado es el envío de correo (`CapturingEmailSender`), que también entrega los códigos y enlaces.
- `TestAccount.SignUpAsync(api)` registra, verifica e inicia sesión con una cuenta nueva y devuelve su cliente autenticado. `TestWorkspaces` crea y consulta espacios y agrega miembros con un rol.
- Cada prueba crea sus propias cuentas y datos, así que no depende del orden. Las clases de la colección se ejecutan en serie.
- Un endpoint nuevo agrega aquí al menos un caso exitoso, con su efecto sobre los datos, y uno de rechazo; si exige sesión, se agrega a `ProtectedEndpointsTests`.
- Sin `ConnectionStrings:Test` las pruebas con base se omiten; los 401 de `ProtectedEndpointsTests` corren igual.

El resto de las carpetas usa `ApiFactory` (colección `Api`), que no toca la base: reemplaza los repositorios por versiones en memoria cuando la prueba los necesita, y `ApiFactory.CreateApiClient(userId)` autentica con la cabecera `X-Test-User`; sin argumento, el cliente es anónimo.

#### Pruebas de integración de Persistence e Infrastructure

`tests/Infrastructure.Tests` prueba `Persistence` e `Infrastructure` contra PostgreSQL real, para detectar errores de mapeo, restricciones y esquema que no aparecen con pruebas en memoria. Está separado de las pruebas unitarias, referencia `Infrastructure`, `Persistence` y `Support` (no referencia `API`) y se ejecuta con un solo comando:

```powershell
dotnet test tests/Infrastructure.Tests/Life.Infrastructure.Tests.csproj
```

- Usa la cadena `ConnectionStrings:Test` (ver "Configurar la cadena de conexión"), que no se versiona. Sin ella, las pruebas con base se omiten.
- Cada ejecución parte de una base vacía: `TestDatabase.PrepareEmptyAsync` elimina y crea la base sin el esquema provisional ni datos semilla. La base se elimina al terminar.
- `MigrationsTests` usa su propia base (`ModulLifeInfrastructureMigrationsTest`) y comprueba que todas las migraciones se aplican en orden sobre una base vacía, que no quedan migraciones pendientes ni cambios del modelo sin migrar, y que se crean las tablas de usuarios y de espacios de trabajo.
- El resto de las pruebas comparten una base (`ModulLifeInfrastructureTest`, colección `MigratedDatabase`) con las migraciones ya aplicadas y se ejecutan en serie. Cada prueba crea sus propios datos con correos y cuentas únicos, así no depende del orden.
- `UserPersistenceTests`, `ExternalAccountPersistenceTests` y `UnitOfWorkTests` cubren lectura, escritura, eliminación lógica, versión de fila y reversión de la transacción, y las restricciones de usuarios y cuentas externas: correo único entre usuarios activos sin distinguir mayúsculas, estado permitido, longitud máxima, cuenta externa única por proveedor y clave foránea de la cuenta externa. `WorkspacePersistenceTests` cubre las de espacios de trabajo, miembros e invitaciones: propietario, usuario y espacio obligatorios, pertenencia única por usuario y espacio (y su reingreso tras eliminarla), propietario único, token de invitación único, valores enumerados y borrado restringido.
- Los repositorios y lectores de `Persistence` se prueban contra la base en `UserRepositoryTests`, `PasswordResetRepositoryTests`, `RefreshTokenRepositoryTests`, `WorkspaceRepositoryTests`, `WorkspaceMembershipReaderTests` y `SyncPersistenceTests`, que además verifican el token único y las claves foráneas de los tokens, los valores permitidos de los intentos de inicio de sesión y las restricciones del registro de operaciones de sincronización. Un repositorio o una restricción nueva se prueba en `tests/Infrastructure.Tests/Persistence` con las mismas fixtures.

#### Pruebas de flujos críticos

`tests/Flows.Tests` prueba de extremo a extremo los flujos que la aplicación no puede romper: levanta la API completa en memoria (`WebApplicationFactory<Program>`, entorno `Testing`) con la autenticación, la persistencia y las migraciones reales sobre PostgreSQL, y la recorre solo por HTTP, igual que un cliente. Está separado de las pruebas unitarias y de integración, referencia `API` y `Support`, y se ejecuta por separado:

```powershell
dotnet test tests/Flows.Tests/Life.Flows.Tests.csproj
```

- Usa la cadena `ConnectionStrings:Test` (ver "Configurar la cadena de conexión") y su propia base, `ModulLifeFlowsTest`, que se crea vacía, se migra al empezar y se elimina al terminar. Sin la cadena, las pruebas con base se omiten.
- Cada escenario es independiente: registra sus propios usuarios con un correo único (`FlowUser.SignUpAsync`) y crea sus propios espacios de trabajo, así que puede ejecutarse solo (`--filter "FullyQualifiedName~PermissionsFlowTests"`). No usa datos reales.
- El único doble de prueba es el envío del correo de verificación (`CapturingEmailSender`), que guarda el código para que el flujo pueda verificar la cuenta.
- Cuando un paso falla, `FlowStep.ExpectAsync` lanza `FlowStepFailedException` con el paso, el estado esperado, el recibido y el cuerpo de la respuesta (hasta 500 caracteres), por ejemplo: `Flow step 'create workspace' failed: expected 201 Created but received 400 BadRequest. Response: {...}`.
- Flujos cubiertos hoy: registro, verificación del correo e inicio de sesión (`AuthenticationFlowTests`) y crear, consultar, listar y editar un espacio de trabajo (`WorkspaceFlowTests`).
- Permisos (`PermissionsFlowTests`): sin sesión se responde 401; un miembro no puede editar (403) y un administrador no puede archivar (403); un miembro sí consulta.
- Aislamiento (`IsolationFlowTests`): un usuario ajeno recibe 404 al consultar, editar o archivar un espacio de trabajo que no es suyo y no lo ve en su listado.
- Los flujos de capturar y procesar una entrada, y de crear una tarea y un evento, se agregan en `Flows/` cuando existan sus endpoints, con `FlowUser` y `WorkspaceFlow`. Las pruebas de la aplicación web y las de móvil y escritorio no forman parte de este proyecto.

## Integración continua

El flujo `.github/workflows/backend.yml` tiene dos jobs en GitHub Actions: `Compilar backend` (restaura y compila `life-backend.slnx`) y `Validar código del backend` (ejecuta, en pasos separados, `dotnet format --verify-no-changes` y una compilación con las advertencias como errores, para que los analizadores y las reglas de estilo del `.editorconfig` bloqueen el pull request). Las reglas son las versionadas en el repositorio: `.editorconfig` y `Directory.Build.props` (`EnforceCodeStyleInBuild` y `AnalysisLevel`). Se ejecutan en los pull requests hacia `review` y `main`, y en los push a `review`, `main` y `release/**`, cuando cambia algo en `life-backend`. La versión del SDK sale de `global.json` y los paquetes de NuGet se guardan en caché según `Directory.Packages.props` y los `.csproj`. La compilación y la validación no necesitan secretos.

El mismo flujo tiene tres jobs de pruebas, independientes entre sí, para ver en el pull request qué tipo de prueba falló: `Pruebas unitarias del backend` (`Domain.Tests` y `Application.Tests`), `Pruebas de integración del backend` (`Support.Tests`, `API.Tests` e `Infrastructure.Tests`) y `Pruebas de flujos críticos` (`Flows.Tests`). Cada proyecto de pruebas es un paso aparte y todos corren aunque uno falle. Los dos últimos levantan un servicio de PostgreSQL (`postgres:16`) y cada ejecución parte de un servidor nuevo: los proyectos crean y eliminan sus propias bases `ModulLife<Proyecto>Test`, sin depender de ejecuciones anteriores. El resultado de cada job se ve como un check del pull request y su resumen (proyecto, total, pasaron, fallaron y omitidas) en la pestaña del job; los archivos `.trx` quedan como artefactos. Los tres jobs miden la cobertura con `coverlet.collector` (`--collect "XPlat Code Coverage"`) y publican un reporte Cobertura (`coverage.cobertura.xml`) por proyecto de pruebas en los artefactos `cobertura-unitarias-backend`, `cobertura-integracion-backend` y `cobertura-flujos-criticos`, aunque alguna prueba falle; no se exige un porcentaje mínimo.

Secreto requerido para las pruebas de integración y de flujos críticos: `TEST_DB_PASSWORD`, la contraseña del usuario `postgres` del PostgreSQL efímero del job (sin `;`, porque separa los campos de la cadena de conexión). Se define en Settings > Secrets and variables > Actions y el flujo la usa para el servicio y para `ConnectionStrings__Test`; nunca se escribe en el repositorio. Si falta, el job falla con un error explícito, porque sin la cadena esas pruebas se omitirían y el job pasaría sin probar nada. GitHub no entrega secretos a los pull requests de forks, así que esos jobs solo funcionan con ramas del propio repositorio.

Para que un error de compilación o de validación bloquee el pull request, en GitHub (Settings > Branches > regla de protección de `review` y `main`) se activa "Require status checks to pass before merging" y se marcan los checks `Compilar backend`, `Validar código del backend`, `Pruebas unitarias del backend`, `Pruebas de integración del backend` y `Pruebas de flujos críticos`. Con eso una prueba fallida bloquea la integración.

Para reproducir los mismos pasos en local, desde `life-backend`:

```powershell
dotnet restore life-backend.slnx
dotnet build life-backend.slnx --configuration Release
dotnet format life-backend.slnx --verify-no-changes
dotnet build life-backend.slnx --configuration Release -warnaserror
```

## Control de versiones

El `.gitignore` excluye `bin/`, `obj/`, los archivos de entorno, los secretos y los archivos de IDE (`.idea/`, `.vs/`, `.vscode/`). Tras compilar, `git status` no debe mostrar archivos de `bin/` ni `obj/`.

## Reglas y estándares de desarrollo

Referencia para desarrollar, mantener y modificar el backend (.NET 10, C#, PostgreSQL y Entity Framework Core). Las reglas generales (puntos 1 a 5 y 7 a 9) son las mismas que las del README del frontend; las específicas de cada tecnología están en el punto 6.

### 1. Regla del desarrollador

Esta regla tiene prioridad sobre las demás al implementar o modificar algo: reutilizar antes que crear, extender antes que duplicar y modificar solo lo necesario.

- Antes de implementar, se inspecciona el código para identificar clases, interfaces, servicios, métodos, validadores y patrones reutilizables, y se usan de preferencia. No se crea una implementación nueva si ya existe una que cubra la necesidad; si hay que ampliarla, se modifica o se extiende la existente.
- Se implementa únicamente lo necesario para el objetivo. No se hacen refactorizaciones, mejoras ni cambios de comportamiento, de contratos o de procesos fuera del alcance. Una mejora que lo exceda se indica en el informe final, sin implementarla.
- Se revisan las referencias de lo modificado para detectar efectos secundarios y se comprueba que no cambie nada fuera del alcance.
- Las pruebas son obligatorias: todo cambio de lógica en `Domain` o `Application` incluye su prueba en el proyecto de su capa, con la estructura de tres partes de "Pruebas unitarias", y `dotnet test` debe pasar antes de pedir revisión.
- No se altera la funcionalidad existente por motivos de estilo.
- No se cambian contratos de la API, estructuras de datos ni reglas de negocio si el objetivo no lo requiere.
- No se eliminan pruebas existentes.
- No se modifican las migraciones de EF Core ni otros archivos históricos por motivos de normalización (están marcadas como código generado en `.editorconfig`).
- No se reorganizan la arquitectura ni las carpetas sin necesidad, y no se agregan funcionalidades ajenas al objetivo.
- Si una corrección exige tocar funcionalidad o arquitectura fuera del alcance, se documenta el problema en lugar de cambiarlo.

### 2. Formato y estilo

- El código se formatea con las configuraciones versionadas: `.editorconfig`, `Directory.Build.props` (`EnforceCodeStyleInBuild` y `AnalysisLevel`), los analizadores de Roslyn y `dotnet format`.
- `.editorconfig` define: indentación de 4 espacios en C# y 2 en JSON, XML y YAML, ancho de línea objetivo de 110 caracteres, finales de línea CRLF, UTF-8, `using` fuera del namespace con `System` primero, namespaces con alcance de archivo y llaves siempre. Visual Studio, Rider y VS Code lo leen sin configuración adicional.
- El formato no depende de carpetas de IDE: `.idea/`, `.vs/` y `.vscode/` no se versionan y están en el `.gitignore`.
- El `.gitattributes` de la raíz del repositorio fuerza CRLF en `life-backend` para que `dotnet format` dé el mismo resultado en Windows y en el CI de Linux. `dotnet format` no parte las líneas largas: el límite de 110 se respeta a mano y el IDE lo muestra con la regla `max_line_length`.
- No se introducen configuraciones nuevas ni se modifican las existentes sin una justificación técnica, y ninguna regla nueva contradice las actuales.
- Las mismas convenciones se aplican a todos los archivos equivalentes: una clase, una prueba o un `.csproj` nuevo se formatea igual que los existentes.

Desde `life-backend`:

```powershell
dotnet format life-backend.slnx                        # aplicar el formato
dotnet format life-backend.slnx --verify-no-changes    # comprobar sin modificar archivos
```

### 3. Idioma del código y nomenclatura

- Todo el código se escribe en inglés: nombres de archivos, carpetas, namespaces, clases, interfaces, métodos, propiedades, variables, constantes, rutas, campos de JSON, nombres de las pruebas (`Metodo_Escenario_Resultado` con las tres partes en inglés) y mensajes de excepción. La documentación (README) y los textos que ve el usuario final siguen en español; no se traducen ni el contenido de negocio que debe seguir en español.
- Convenciones oficiales de C#, definidas en `.editorconfig`: `PascalCase` para tipos, interfaces (con prefijo `I`), métodos, propiedades y constantes; `camelCase` para variables locales y parámetros; `_camelCase` para campos privados.
- Un identificador existente en español se corrige solo cuando el cambio lo toca o lo requiere, y en el mismo cambio se actualizan todas sus referencias.
- Los términos son los mismos que en el frontend (por ejemplo `Workspace`, `Task`), para que un concepto tenga un único nombre en todo el proyecto.
- El esquema provisional de `Support` (`Users`, `Workspaces`) también está en inglés; cuando existan las entidades y migraciones reales, las reemplazan.

### 4. Comentarios y limpieza

- No se agregan comentarios salvo que sean necesarios: solo cuando explican un porqué que el código no deja claro por sí mismo. No se comenta lo que el código ya expresa y no se deja código comentado.
- En los archivos que se crean o modifican se eliminan los comentarios innecesarios, redundantes u obsoletos. Se conservan las directivas para el compilador y los analizadores (`#pragma`, `[SuppressMessage]` justificado, `#nullable`), la documentación XML (`///`) de los contratos y de la API pública o la que genera documentación, y la documentación externa y técnica existente.
- Se eliminan los `using`, variables, métodos y código muerto sin uso (el IDE los marca con IDE0005 y similares), y las duplicaciones innecesarias. No se agregan abstracciones ni patrones que no aporten valor.
- Los archivos y carpetas se organizan por funcionalidad dentro de cada capa, sin dependencias circulares.

### 5. Tipado y seguridad de tipos

- `Nullable` habilitado en todos los proyectos: los parámetros, propiedades y retornos reflejan si admiten `null`.
- No se usa `dynamic` ni `object` si existe el tipo concreto o la interfaz; se evitan las conversiones inseguras (`(T)x`) a favor de `is`, `as` con comprobación o genéricos.
- Los datos se representan con tipos concretos (DTOs, `record`, entidades); `var` solo cuando el tipo es evidente en la misma línea.
- Los servicios, dependencias, propiedades, parámetros y respuestas están correctamente tipados.

### 6. Reglas específicas del backend

- Se respeta Clean Architecture y la "Regla de dependencias": `API`, `Application`, `Domain`, `Infrastructure` y `Persistence` mantienen sus responsabilidades, cada responsabilidad vive en una sola capa y no se agregan referencias distintas a las de la tabla de capas.
- Los controladores no llevan lógica de negocio: reciben el DTO, invocan el caso de uso de `Application` y devuelven el resultado. La entrada y la salida de la API usan DTOs (ver "Validación de entradas y contratos"); las entidades de `Domain` no se exponen.
- Todo se resuelve con inyección de dependencias, con contratos definidos en `Application` e implementados en `Infrastructure` y `Persistence`. Los servicios se piden por constructor con su interfaz o tipo concreto. Si hay que resolver uno manualmente, se prefiere `GetRequiredService<T>()` a `GetService(Type)`, y `object` o `dynamic` no se usan para guardarlo. La resolución por `Type` en tiempo de ejecución solo se acepta cuando el tipo no se conoce en compilación, como en el `ValidationFilter`, que busca el validador de cada argumento.
- No se crean mecanismos alternativos de resolución cuando ya existe uno (los métodos `AddApplication`, `AddInfrastructure` y `AddPersistence`). Los contratos se respetan tal como los define la arquitectura, y se aprovechan el autocompletado, la navegación y el análisis estático del IDE, que dependen de los tipos explícitos.
- Las operaciones de E/S son asíncronas (`async`/`await`, métodos `Async`) y propagan el `CancellationToken` a las operaciones que lo aceptan (EF Core, `HttpClient`, etc.); no se bloquea con `.Result` ni `.Wait()`.
- En EF Core se evitan las consultas duplicadas y los problemas N+1: se cargan los datos relacionados con `Include` o proyecciones (`Select`) y no se consulta dentro de un bucle; las consultas de solo lectura usan `AsNoTracking()`.
- Las excepciones y los errores de entrada se gestionan con los mecanismos centralizados (hoy el `ValidationFilter` y `ValidationProblemFactory`); no se atrapan excepciones en cada controlador para devolver respuestas ad hoc, y no se exponen detalles internos al cliente.
- No se duplican servicios, utilidades, validaciones, consultas ni lógica de negocio, ni se crean sistemas independientes para lo que ya está centralizado. No se introducen patrones innecesarios (repositorios genéricos, mediadores, etc.) si el proyecto no los usa.

### 7. Seguridad y dependencias

- No se versionan credenciales, tokens, secretos ni cadenas de conexión; se usan `user-secrets`, `appsettings.Development.local.json` o variables de entorno (ver "Variables de entorno y secretos").
- No se registra información sensible en los logs ni en las respuestas de error.
- Se validan los datos de entrada con FluentValidation y se respetan los mecanismos de autenticación, autorización y protección existentes (usuario de aplicación de privilegios mínimos, CORS, `ValidationFilter`).
- No se agregan paquetes innecesarios: se reutilizan los de `Directory.Packages.props`, y las versiones se actualizan según la "Política de actualización", nunca por motivos estéticos.
- La configuración de entorno solo cambia con una justificación técnica.

### 8. Validación final

Cuando se modifica código, antes de pedir revisión se ejecuta, desde `life-backend`:

```powershell
dotnet format life-backend.slnx --verify-no-changes
dotnet build life-backend.slnx --configuration Release -warnaserror
dotnet test tests/Domain.Tests/Life.Domain.Tests.csproj
dotnet test tests/Application.Tests/Life.Application.Tests.csproj
```

- Las pruebas de integración y de flujos críticos (`tests/API.Tests`, `tests/Infrastructure.Tests` y `tests/Flows.Tests`) usan la base de pruebas y se ejecutan solo en el entorno local (ver "Entorno de pruebas de integración").
- El formato, la compilación y los analizadores no reportan errores, ni `using` o referencias sin uso.
- Las pruebas existentes y las de lo modificado pasan.
- No cambiaron contratos ni comportamientos funcionales, y se revisaron los efectos secundarios en las funcionalidades relacionadas.
- Los errores que introdujo el cambio se corrigen; los problemas que ya existían y no se pueden corregir sin ampliar el alcance se identifican y se reportan.
- No se afirma que una validación fue exitosa si no se ejecutó.

### 9. Informe de resultados

Al terminar un cambio de código, el resumen incluye: (1) archivos creados, modificados y eliminados; (2) reglas de formato y estilo aplicadas; (3) identificadores corregidos al inglés; (4) comentarios eliminados y anotaciones técnicas conservadas; (5) limpieza realizada; (6) problemas de tipado detectados y corregidos; (7) resultado de la compilación; (8) resultado de las pruebas; (9) problemas preexistentes o pendientes; (10) posibles mejoras fuera del alcance.
