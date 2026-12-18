# TryCatchers API (.NET + EF Core + PostgreSQL + Identity)

Backend del sistema de reserva y gestión de turnos y servicios construido con ASP.NET Core 10, Entity Framework Core (`Npgsql`), ASP.NET Core Identity y autenticación JWT Bearer.

## Documentación del proyecto

- [Especificación de Requisitos (ERS)](./docs/ERS.md): lógica de negocio, roles, entidades y criterios de aceptación.
- [Acuerdos Técnicos y Contratos de API](./docs/ACUERDOS_Y_CONTRATOS.md): flujo Git, formato estándar de errores HTTP, endpoints acordados y Definition of Done.
- [Arquitectura y Decisiones](./docs/ARQUITECTURA_Y_DECISIONES.md): separación en capas, políticas RBAC y manejo global de excepciones.

## Arquitectura y estructura de proyectos

La solución divide las capas en proyectos separados para hacer cumplir la dirección de dependencias en compilación (`Domain` sin dependencias externas; `Application` solo conoce `Domain`; `Infrastructure` implementa los puertos de `Application`; `Api` actúa como *Composition Root*):

| Proyecto | Responsabilidad | Depende de |
|---|---|---|
| `src/TryCatchers.Domain` | Entidades, enumerados y constantes de dominio | — |
| `src/TryCatchers.Application` | Casos de uso, DTOs, interfaces/puertos y excepciones de aplicación | `Domain` |
| `src/TryCatchers.Infrastructure` | EF Core (`ApplicationDbContext`), Identity (`UserManager`/`RoleManager`), PostgreSQL, migraciones, *seeds* idempotentes y *health check* | `Application` |
| `src/TryCatchers.Api` | `Program.cs`, *middlewares*, formato de errores HTTP, OpenAPI y capa Web | `Application`, `Infrastructure` |
| `tests/TryCatchers.Api.Tests` | Pruebas unitarias y de integración (con SQLite in-memory para EF Core) | `Api` |

## Requisitos locales

- .NET SDK 10.0+
- Base de datos PostgreSQL (cloud en [Neon](https://neon.tech) o instancia local)
- Opcional para generar nuevas migraciones: `dotnet tool install --global dotnet-ef`

## Variables de entorno

Copiar `.env.example` a `.env` (o configurar variables equivalentes en entorno / User Secrets / plataforma cloud):

- `DATABASE_URL`: URI PostgreSQL (`postgresql://...`) o cadena Npgsql (`Host=...;Database=...;Username=...;Password=...;SSL Mode=Require`). También se acepta `ConnectionStrings__DefaultConnection`.
- `JWT_SECRET`: clave HMAC de al menos 32 bytes.
- `JWT_EXPIRATION_MINUTES`: duración del token en minutos (por defecto `480`).
- `SEED_ADMIN_EMAIL`, `SEED_ADMIN_PASSWORD`, `SEED_ADMIN_NAME`: credenciales del usuario `Admin` inicial sembrado de forma idempotente si no existe uno.
- `CORS_ALLOWED_ORIGINS`: orígenes permitidos separados por coma (por ejemplo, `http://localhost:3000,https://tu-front.vercel.app`).

## Arranque rápido

1. Restaurar y compilar:

```bash
dotnet restore
dotnet build TryCatchers.Api.slnx
```

2. (Opcional) Aplicar migraciones manualmente antes de iniciar (la API también aplica migraciones pendientes automáticamente al iniciar con PostgreSQL):

```bash
dotnet ef database update --project src/TryCatchers.Infrastructure --startup-project src/TryCatchers.Api
```

3. Ejecutar pruebas:

```bash
dotnet test TryCatchers.Api.slnx
```

4. Ejecutar la API:

```bash
dotnet run --project src/TryCatchers.Api
```

Por defecto, el perfil HTTP levanta en `http://localhost:5293` (health check en `GET /api/health` y OpenAPI/Swagger en entorno `Development`).

## Deploy con Docker

El repositorio incluye un `Dockerfile` multi-stage para `.NET 10` listo para plataformas como Railway o Render:

- Respeta automáticamente la variable `PORT` inyectada por la plataforma (escucha en `http://0.0.0.0:${PORT}`, por defecto `8080`).
- Procesa `ForwardedHeaders` (`X-Forwarded-For`, `X-Forwarded-Proto`) detrás de proxies TLS.
- Al iniciar en producción ejecuta `Database.MigrateAsync()`, crea los roles (`Admin`, `Operator`, `Client`), el `Admin` inicial y la configuración base del negocio.
