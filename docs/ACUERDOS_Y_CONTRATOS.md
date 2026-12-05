# Acuerdos Técnicos, Estándares y Contratos de API

**Propósito:** Definir las reglas de borde compartidas entre la API y el App Cliente para que el equipo pueda trabajar en paralelo con total libertad sobre el *cómo* interno de cada repositorio, sin romper la integración.  
**Referencia funcional:** [ERS.md](./ERS.md)  
**Fecha límite de entrega:** 2026-12-18

---

## 1. Acuerdos de Flujo Git y Colaboración

Estos acuerdos aplican igual sea cual sea la distribución de tareas del equipo:

1. **Rama principal protegida:** nadie hace `git push` directo a `main`. Todo cambio entra por **Pull Request (PR)**.
2. **Nomenclatura de ramas:** `<tipo>/<id-issue>-<descripcion-corta>`
   - Ejemplos: `feat/API-02-auth-jwt`, `feat/FRONT-05-booking-flow`, `fix/API-08-overlap-timezone`.
3. **Conventional Commits:** `feat:`, `fix:`, `docs:`, `refactor:`, `test:`, `chore:`.
4. **PRs pequeños y revisables:** una issue = un PR enfocado. Todo PR requiere al menos **1 aprobación** de otro integrante del equipo antes del merge.
5. **Prohibido subir secretos:** archivos `.env`, `.env.local`, `appsettings.Development.json` con cadenas reales de MongoDB Atlas o claves JWT jamás se comitean. Cada repo mantiene su `.env.example` / `appsettings.Example.json` actualizado cuando se agregue una variable.

---

## 2. Estándares de Borde (Lo que no se negocia para poder integrar)

Cada desarrollador elige libremente la arquitectura interna, librerías y patrones dentro de su repo, **respetando estas interfaces comunes**:

### 2.1 Formato Único de Errores HTTP en la API
Todas las respuestas de error (`4xx` / `5xx`) deben devolver una estructura JSON consistente para que el frontend pueda mostrar mensajes de forma uniforme:

```json
{
  "code": "APPOINTMENT_OVERLAP",
  "message": "El profesional ya tiene un turno asignado en esa franja horaria.",
  "details": {}
}
```

| Código HTTP | Cuándo usarlo |
|---|---|
| `400 Bad Request` | Datos inválidos, formato incorrecto, turno en el pasado, fuera de franja horaria, falta `paymentMethod`, o ventana de cancelación vencida. |
| `401 Unauthorized` | Token faltante, expirado o credenciales incorrectas en login. |
| `403 Forbidden` | Usuario autenticado sin rol permitido, cuenta desactivada (`isActive: false`) o acceso a recurso de otro usuario. |
| `404 Not Found` | Entidad inexistente (`id` inválido o no encontrado). |
| `409 Conflict` | Conflicto de negocio: solapamiento de turno, email duplicado, categoría duplicada, categoría con servicios asociados, transición de estado inválida o intento de dejar el sistema sin `Admin` activo. |

### 2.2 Convenciones de Datos, Fechas y Moneda
- **IDs:** `string` hexadecimal de 24 caracteres (representación estándar de `ObjectId` en JSON).
- **Fechas (`date`):** formato ISO `"YYYY-MM-DD"` (ej. `"2026-12-10"`).
- **Horarios (`startTime`, `endTime`, `openTime`, `closeTime`):** formato 24h `"HH:mm"` con cero a la izquierda (ej. `"09:00"`, `"14:30"`).
- **Zona horaria:** las validaciones de "hoy", "ahora" y cancelación se calculan usando la zona horaria configurada en `business_settings.timezone` (`"America/Argentina/Buenos_Aires"` por defecto), nunca la hora del servidor en la nube.
- **Precios (`price`):** numérico decimal (`decimal` en .NET / `number` en JSON), mayor o igual a `0`.
- **Nomenclatura JSON:** `camelCase` consistente en todos los requests y responses (por ejemplo `durationMinutes`, `isActive`, `clientName`).

### 2.3 Variables de Entorno Mínimas Acordadas

**Backend (`trycatchers_api`):**
- `MONGODB_URI` — Cadena de conexión a MongoDB Atlas.
- `MONGODB_DATABASE` — Nombre de la base de datos.
- `JWT_SECRET` — Clave secreta para firmar JWT (mínimo 32 caracteres).
- `JWT_EXPIRATION_MINUTES` — Tiempo de vida del token.
- `SEED_ADMIN_EMAIL` / `SEED_ADMIN_PASSWORD` / `SEED_ADMIN_NAME` — Credenciales del primer `Admin` creado al iniciar si no existe ninguno.
- `CORS_ALLOWED_ORIGINS` — URL del frontend en Next.js (ej. `http://localhost:3000` y URL de deploy).

**Frontend (`trycatchers_front`):**
- `NEXT_PUBLIC_API_URL` — URL base de la API (ej. `http://localhost:5000/api` o URL productiva).

### 2.4 Acuerdos Mínimos en MongoDB (Invariantes de Colección)
- Crear índices al iniciar o configurar la base (no esperar a producción):
  - `users`: `{ email: 1 }` (`unique: true`).
  - `service_categories`: `{ name: 1 }` (`unique: true`).
  - `services`: `{ categoryId: 1, isActive: 1 }`.
  - `professionals`: `{ isActive: 1 }`.
  - `appointments`: `{ "professional.id": 1, date: 1, status: 1 }`, `{ "client.userId": 1, date: -1 }`, `{ createdByUserId: 1, date: -1 }`, `{ date: 1, status: 1 }`.
- Usar **proyección** en disponibilidad (consultar solo `startTime` y `endTime`).
- Serializar creación de turnos por `(professionalId, date)` (transacción en Atlas o exclusión mutua) para evitar condiciones de carrera (`RN-02`).

---

## 3. Contratos Base de Endpoints de la API (`/api`)

> **Regla de oro:** Si durante el desarrollo surge un cambio en una ruta o campo JSON, se actualiza este documento primero y se avisa al equipo antes de mergear.

### 3.1 Autenticación (`/api/auth`)

| Método y Ruta | Acceso | Request Body | Response Esperado |
|---|---|---|---|
| `POST /api/auth/register` | Público | `{ name, email, phone, password }` | `201`: `{ token, user: { id, name, email, phone, role: "Client" } }` |
| `POST /api/auth/login` | Público | `{ email, password }` | `200`: `{ token, user: { id, name, email, phone, role } }` · `401`/`403` |
| `GET /api/auth/me` | Autenticado | — | `200`: `{ id, name, email, phone, role, isActive }` |

### 3.2 Configuración del Negocio (`/api/business-settings`)

| Método y Ruta | Acceso | Request Body | Response Esperado |
|---|---|---|---|
| `GET /api/business-settings` | Público | — | `200`: `{ businessName, timezone, minCancellationHours, schedule: [{ dayOfWeek, isOpen, shifts: [{ openTime, closeTime }] }] }` |
| `PUT /api/business-settings` | `Admin` | `{ businessName, timezone, minCancellationHours, schedule }` | `200`: configuración actualizada · `400` si `openTime >= closeTime` |

### 3.3 Categorías, Servicios y Profesionales

| Método y Ruta | Acceso | Detalles / Query / Body | Response Esperado |
|---|---|---|---|
| `GET /api/categories` | Público | — | `200`: `[{ id, name }]` |
| `POST /api/categories` | `Admin` | `{ name }` | `201`: `{ id, name }` · `409` duplicada |
| `PUT /api/categories/{id}` | `Admin` | `{ name }` | `200`: `{ id, name }` |
| `DELETE /api/categories/{id}` | `Admin` | — | `204` · `409` si tiene servicios asociados |
| `GET /api/services` | Público / `Admin` | Query: `?search=&categoryId=&includeInactive=false` *(solo `Admin` puede ver inactivos)* | `200`: `[{ id, categoryId, categoryName, name, description, durationMinutes, price, isActive }]` |
| `POST /api/services` | `Admin` | `{ categoryId, name, description, durationMinutes, price }` | `201`: servicio creado (`isActive: true`) |
| `PUT /api/services/{id}` | `Admin` | `{ categoryId, name, description, durationMinutes, price }` | `200`: servicio actualizado |
| `PATCH /api/services/{id}/status` | `Admin` | `{ isActive }` | `200`: `{ id, isActive }` |
| `GET /api/professionals` | Público / `Admin` | Query: `?includeInactive=false` *(solo `Admin` ve inactivos)* | `200`: `[{ id, name, specialty, phone, isActive }]` |
| `POST /api/professionals` | `Admin` | `{ name, specialty, phone }` | `201`: profesional creado (`isActive: true`) |
| `PUT /api/professionals/{id}` | `Admin` | `{ name, specialty, phone }` | `200`: profesional actualizado |
| `PATCH /api/professionals/{id}/status` | `Admin` | `{ isActive }` | `200`: `{ id, isActive }` |

### 3.4 Disponibilidad y Turnos (`/api/availability`, `/api/appointments`)

| Método y Ruta | Acceso | Query / Request Body | Response Esperado |
|---|---|---|---|
| `GET /api/availability` | Público | Query obligatoria: `?professionalId=&serviceId=&date=YYYY-MM-DD` | `200`: `{ date, professionalId, serviceId, durationMinutes, availableSlots: ["09:00", "09:20", ...] }` *(sin datos de clientes)* |
| `POST /api/appointments` | `Client` | `{ professionalId, serviceId, date, startTime }` | `201`: turno creado (`source: "Web"`, `status: "Pending"`) · `400`/`409` |
| `POST /api/appointments/staff` | `Operator`, `Admin` | `{ professionalId, serviceId, date, startTime, clientName, clientPhone }` | `201`: turno creado (`source: "Staff"`, `status: "Pending"`) · `400`/`409` |
| `GET /api/appointments/my` | `Client` | Query opcional: `?status=` | `200`: listado de turnos del cliente autenticado |
| `GET /api/appointments/registered-by-me` | `Operator`, `Admin` | Query opcional: `?date=&status=` | `200`: turnos con `createdByUserId == currentUser.id` |
| `GET /api/appointments` | `Operator`, `Admin` | Query: `?from=&to=&professionalId=&serviceId=&status=&paymentMethod=&source=` *(filtros `paymentMethod`/`source` orientados a `Admin`)* | `200`: lista de turnos ordenados por fecha y hora |
| `GET /api/appointments/{id}` | `Client` (propio), `Operator`, `Admin` | — | `200`: detalle completo del turno · `403` si otro `Client` |
| `PATCH /api/appointments/{id}/complete` | `Operator`, `Admin` | `{ paymentMethod }` | `200`: turno actualizado a `Completed` · `400`/`409` |
| `PATCH /api/appointments/{id}/cancel` | `Client` (propio), `Operator`, `Admin` | — | `200`: turno actualizado a `Cancelled` · `400`/`409` |

### 3.5 Gestión de Usuarios (`Admin` — `/api/users`)

| Método y Ruta | Acceso | Query / Request Body | Response Esperado |
|---|---|---|---|
| `GET /api/users` | `Admin` | Query opcional: `?role=&isActive=` | `200`: listado sin `passwordHash` |
| `POST /api/users` | `Admin` | `{ name, email, phone, password, role }` (`role` en `Operator` \| `Admin`) | `201`: usuario creado (`isActive: true`) |
| `PATCH /api/users/{id}/status` | `Admin` | `{ isActive }` | `200`: `{ id, isActive }` · `409` si intenta desactivar el último `Admin` |
| `PATCH /api/users/{id}/role` | `Admin` | `{ role }` | `200`: `{ id, role }` · `409` si quita el último `Admin` |

### 3.6 Dashboard y Reportes (`Admin` exclusivo)

| Método y Ruta | Acceso | Query | Response Esperado |
|---|---|---|---|
| `GET /api/dashboard` | `Admin` | — | `200`: `{ todayAppointmentsCount, currentMonthRevenue, activeProfessionalsCount }` |
| `GET /api/reports/summary` | `Admin` | `?from=YYYY-MM-DD&to=YYYY-MM-DD` | `200`: `{ totalRevenue, completedAppointmentsCount, byProfessional: [{ professionalId, professionalName, completedCount, totalCount, revenue }], topServices: [{ serviceId, serviceName, completedCount, revenue }] }` |

---

## 4. Definition of Done (DoD) — Criterio Mínimo para Aprobar un PR

Una tarea se considera **Terminada** únicamente cuando cumple todo lo siguiente:

- Cumple todos los Criterios de Aceptación definidos en su issue y las reglas aplicables en [ERS.md](./ERS.md).
- Compila/ejecuta sin errores ni advertencias críticas locales (`dotnet build` / `npm run build` o `lint`).
- Respeta el contrato de API acordado y el formato estándar de errores.
- No deja credenciales hardcodeadas ni archivos temporales/sensibles sin `.gitignore`.
- Backend: las reglas críticas cuentan con validación del lado servidor (y pruebas unitarias o de integración en lógica clave como solapamiento, cálculo de disponibilidad y permisos).
- Frontend: contempla estados de carga (`loading`), vacío (`empty state`) y error visible al usuario, sin bloquear rutas privadas únicamente en UI si hay fallo de API.
- Fue revisado y aprobado en PR por al menos un compañero.
