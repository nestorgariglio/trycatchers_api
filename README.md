# TryCatchers API (.NET + MongoDB)

Backend del sistema de reserva y gestión de turnos y servicios.

## Acceso de evaluación

Para revisar el panel de administración en producción:

- Panel: https://trycatchers-front.vercel.app/panel
- Correo: `admin@trycatchers.com`
- Contraseña: `Admin123!`

## Documentación del proyecto

- [Especificación de Requisitos (ERS)](./docs/ERS.md): lógica de negocio, roles, modelo de datos en MongoDB y criterios de aceptación.
- [Acuerdos Técnicos y Contratos de API](./docs/ACUERDOS_Y_CONTRATOS.md): flujo Git, formato estándar de errores HTTP, endpoints acordados y Definition of Done.

## Arquitectura y estructura de proyectos

La solución divide las capas en proyectos separados para hacer cumplir la dirección de dependencias en compilación (`Domain` sin dependencias externas; `Application` solo conoce `Domain`; `Infrastructure` implementa los puertos de `Application`; `Api` actúa como *Composition Root*):

| Proyecto | Responsabilidad | Depende de |
|---|---|---|
| `src/TryCatchers.Domain` | Entidades, enumerados y constantes de dominio | — |
| `src/TryCatchers.Application` | Casos de uso, DTOs, interfaces/puertos y excepciones de aplicación | `Domain` |
| `src/TryCatchers.Infrastructure` | MongoDB, índices, *seeds* idempotentes, *health checks* y carga de `.env` | `Application` |
| `src/TryCatchers.Api` | `Program.cs`, *middlewares*, formato de errores HTTP, OpenAPI y capa Web | `Application`, `Infrastructure` |
| `tests/TryCatchers.Api.Tests` | Pruebas unitarias y de integración | `Api` |

## Requisitos locales

- .NET SDK 10.0+
- Acceso a un cluster de MongoDB Atlas (o instancia MongoDB compatible con Replica Set)

## Arranque rápido

1. Copiar `.env.example` a `.env` (o configurar las variables equivalentes en entorno/User Secrets) con los datos reales de conexión, JWT y seed inicial.
2. Restaurar y compilar:

```bash
dotnet restore
dotnet build
```

3. Ejecutar la API:

```bash
dotnet run --project src/TryCatchers.Api
```

Por defecto, el perfil HTTP levanta en `http://localhost:5293` (health check inicial en `GET /api/health`).
