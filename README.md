# TryCatchers API (.NET + MongoDB)

Backend del sistema de reserva y gestión de turnos y servicios.

## Documentación del proyecto

- [Especificación de Requisitos (ERS)](./docs/ERS.md): lógica de negocio, roles, modelo de datos en MongoDB y criterios de aceptación.
- [Acuerdos Técnicos y Contratos de API](./docs/ACUERDOS_Y_CONTRATOS.md): flujo Git, formato estándar de errores HTTP, endpoints acordados y Definition of Done.

## Requisitos locales

- .NET SDK 10.0+
- Acceso a un cluster de MongoDB Atlas (o instancia MongoDB compatible con Replica Set)

## Arranque rápido

1. Copiar `.env.example` a `.env` (o configurar las variables equivalentes en entorno/User Secrets) con los datos reales de conexión, JWT y seed inicial.
   En entorno `Development` la API carga automáticamente el `.env` de la raíz del repo como configuración de **menor precedencia**: las variables de entorno reales y los `appsettings*.json` siempre ganan.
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
