# Especificación de Requisitos de Software (ERS) — Sistema de Gestión y Reserva de Turnos

**Versión:** 2.0
**Fecha:** 2026-12-05  
**Fecha límite de entrega:** 2026-12-18  
**Stack tecnológico:** Next.js (React) · .NET (Web API) · MongoDB (MongoDB Atlas)

---

## 1. Resumen Ejecutivo y Alcance del Producto

El sistema centraliza la reserva y gestión integral de turnos y servicios para pequeños comercios y profesionales independientes (barberías, peluquerías, salones de estética, consultorios, talleres). Reemplaza agendas dispersas por WhatsApp, llamadas o papel para evitar superposiciones, reducir huecos improductivos y dar trazabilidad real sobre la atención y facturación.

La solución se divide en **dos interfaces sobre una misma API**:
1. **Portal Público y de Clientes (`/`)**: exploración del catálogo de servicios y profesionales activos, consulta de horarios disponibles (anonimizados) y autogestión de reservas para clientes autenticados (`Client`).
2. **Plataforma Business (`/panel`)**: operación diaria en mostrador/recepción (`Operator`) y administración integral del negocio, agenda, catálogo, personal y recaudación (`Admin`).

### Matriz de Priorización (MVP vs. Extra vs. Fuera de Alcance)

| Nivel | Qué incluye | Criterio de entrega |
|---|---|---|
| **MVP (Obligatorio)** | Auth + RBAC (`Client`, `Operator`, `Admin`), configuración de franja del comercio y cancelación, CRUD/baja lógica de categorías, servicios y profesionales, consulta de disponibilidad anonimizada, reserva web y presencial con validación de solapamiento, cobro y cancelación, historial del cliente, agenda del operador, dashboard y reportes base del administrador. | Todo el MVP debe estar funcional, integrado y probado antes del **18 de diciembre**. |
| **Extra (Si sobra tiempo)** | Reprogramación/edición directa de turnos por `Admin`, cambio de contraseña desde perfil, reporte de recaudación por `PaymentMethod`, exportación de reportes a Excel/CSV. | Se desarrolla únicamente cuando el MVP completo esté cerrado y estable. |
| **Fuera de Alcance** | Notificaciones por WhatsApp/SMS (Meta/Twilio), cobro o seña online (pasarelas/webhooks), múltiples sucursales, sincronización con Google/Apple Calendar, envío de correos SMTP o recuperación de contraseña por email, soporte multi-tenant y turnos multi-servicio. | No entra en esta entrega. |

---

## 2. Actores, Roles y Matriz de Permisos (RBAC)

| Rol | Cómo accede al sistema | Alcance funcional principal |
|---|---|---|
| **Visitante** | Sin sesión | Consulta catálogo público de servicios activos, profesionales activos y horarios disponibles (sin datos de terceros). Puede registrarse como `Client` o iniciar sesión. |
| **`Client`** | Registro público inmediato (`IsActive = true` automático) | Reserva turnos futuros propios en el portal, consulta sus propios turnos (próximos e historial) y cancela sus turnos `Pending` dentro de la ventana configurada. |
| **`Operator`** | Cuenta creada manualmente por `Admin` desde el panel (`IsActive = true`) | Ve servicios y profesionales activos, consulta agenda diaria/semanal, agenda turnos de mostrador/teléfono (`Source = Staff`), marca `Pending` como `Completed` con medio de cobro, cancela cualquier `Pending` y ve los turnos que registró. **No ve recaudación global ni reportes.** |
| **`Admin`** | Primer usuario creado por *seed* inicial (y posteriores dados de alta por otro `Admin`) | Acceso total: configura horarios del local y anticipación de cancelación, gestiona usuarios (crear `Operator`/`Admin`, activar/desactivar, cambiar rol), gestiona categorías, servicios y profesionales, consulta y opera todos los turnos, visualiza dashboard y reportes de recaudación. |

### Matriz Rápida de Permisos por Recurso

| Capacidad | Visitante | `Client` | `Operator` | `Admin` |
|---|---|---|---|---|
| Ver servicios y profesionales activos | Sí | Sí | Sí | Sí |
| Consultar disponibilidad (slots libres anonimizados) | Sí | Sí | Sí | Sí |
| Reservar turno para sí mismo (`Web`) | No (redirige a login) | Sí | No (usa flujo Staff) | No (usa flujo Staff) |
| Agendar turno para cliente presencial (`Staff`) | No | No | Sí | Sí |
| Ver agenda completa por profesional | No | No | Sí | Sí |
| Ver solo turnos propios / registrados por sí mismo | No | Sí (propios) | Sí (registrados por él) | Ve todos |
| Marcar turno como `Completed` + `PaymentMethod` | No | No | Sí | Sí |
| Cancelar turno `Pending` | No | Solo propios + ventana mínima | Sí (cualquier `Pending`) | Sí (cualquier `Pending`) |
| Gestionar categorías, servicios y profesionales | No | No | No | Sí |
| Configurar `BusinessSettings` (horarios / cancelación) | No | No | No | Sí |
| Gestionar usuarios (alta `Operator`, activar/desactivar, rol) | No | No | No | Sí |
| Ver dashboard y reportes de recaudación | No | No | No | Sí |

---

## 3. Modelo de Datos en MongoDB

A diferencia de un modelo relacional con claves foráneas y joins, el diseño aprovecha documentos autocontenidos y snapshots históricos embebidos en los turnos para garantizar consistencia ante cambios de tarifas o nombres en el catálogo.

### 3.1 Colecciones

#### 1. `business_settings` *(Documento único / singleton)*
Configuración operativa global del comercio.
- `id` (`ObjectId`)
- `businessName` (`string`)
- `timezone` (`string`, ej. `"America/Argentina/Buenos_Aires"` — evita desfases UTC en la nube)
- `minCancellationHours` (`int`, `>= 0`, default `0`; horas mínimas previas al turno para que un `Client` pueda cancelar)
- `schedule` (`array` embebido de 7 elementos, `dayOfWeek` `0..6`):
  - `dayOfWeek` (`int`: 0 Domingo .. 6 Sábado)
  - `isOpen` (`bool`)
  - `shifts` (`array` de `{ openTime: "HH:mm", closeTime: "HH:mm" }`; soporta horario corrido y cortado)

#### 2. `users`
Cuentas de acceso al sistema.
- `id` (`ObjectId`)
- `name` (`string`)
- `email` (`string`, único normalizado en minúsculas)
- `phone` (`string`, obligatorio para `Client`, opcional para `Operator`/`Admin`)
- `passwordHash` (`string`)
- `role` (`enum`: `Admin` | `Operator` | `Client`)
- `isActive` (`bool`)
- `createdAt` (`DateTime` UTC)

**Índices:** `{ email: 1 }` (`unique: true`).

#### 3. `service_categories`
Agrupación del catálogo de servicios.
- `id` (`ObjectId`)
- `name` (`string`, único)

**Índices:** `{ name: 1 }` (`unique: true`).

#### 4. `services`
Servicios ofrecidos por el comercio.
- `id` (`ObjectId`)
- `categoryId` (`ObjectId`, referencia a `service_categories`)
- `name` (`string`)
- `description` (`string`)
- `durationMinutes` (`int`, `> 0`)
- `price` (`decimal`, `>= 0`)
- `isActive` (`bool`)

**Índices:** `{ categoryId: 1, isActive: 1 }`.

#### 5. `professionals`
Especialistas sobre quienes se agenda la disponibilidad.
- `id` (`ObjectId`)
- `name` (`string`)
- `specialty` (`string`)
- `phone` (`string`)
- `isActive` (`bool`)

**Índices:** `{ isActive: 1 }`.

#### 6. `appointments` *(Agregado principal)*
Registro de cada turno. Embebe los datos de servicio, profesional y cliente al momento de la reserva como foto histórica inmutable.
- `id` (`ObjectId`)
- `date` (`string` `"YYYY-MM-DD"` o `DateOnly` en zona horaria del comercio)
- `startTime` (`string` `"HH:mm"` o minutos desde `00:00`)
- `endTime` (`string` `"HH:mm"`, calculado exclusivamente por el backend)
- `service` *(embebido inmutable)*: `{ id: ObjectId, name: string, durationMinutes: int, price: decimal }`
- `professional` *(embebido)*: `{ id: ObjectId, name: string }`
- `client` *(embebido)*: `{ userId: ObjectId | null, name: string, phone: string }`
- `source` (`enum`: `Web` | `Staff`)
- `createdByUserId` (`ObjectId`, referencia a `users`)
- `status` (`enum`: `Pending` | `Completed` | `Cancelled`)
- `paymentMethod` (`enum | null`: `Efectivo` | `Transferencia` | `TarjetaDebito` | `TarjetaCredito` | `MercadoPago`)
- `completedByUserId` (`ObjectId | null`)
- `cancelledByUserId` (`ObjectId | null`)
- `createdAt` (`DateTime` UTC)
- `updatedAt` (`DateTime` UTC)

**Índices obligatorios:**
- `{ "professional.id": 1, date: 1, status: 1 }` *(consulta de disponibilidad y validación de solapamientos)*
- `{ "client.userId": 1, date: -1 }` *(historial del cliente)*
- `{ createdByUserId: 1, date: -1 }` *(turnos registrados por un operador)*
- `{ date: 1, status: 1 }` *(agenda global y reportes por período)*

### 3.2 Enumerados

| Enum | Valores |
|---|---|
| `Role` | `Admin`, `Operator`, `Client` |
| `AppointmentSource` | `Web`, `Staff` |
| `AppointmentStatus` | `Pending`, `Completed`, `Cancelled` |
| `PaymentMethod` | `Efectivo`, `Transferencia`, `TarjetaDebito`, `TarjetaCredito`, `MercadoPago` |

### 3.3 Máquina de Estados de `Appointment`

```text
  [Creación] ──► Pending ──(Operator/Admin + PaymentMethod)──► Completed (Terminal)
                    │
                    └──(Client dentro de ventana / Operator / Admin)──► Cancelled (Terminal)
```

---

## 4. Reglas de Negocio por Severidad

### 4.1 Severidad Crítica — Invariantes en Backend (`400` / `403` / `409`)
Nunca se confía únicamente en validaciones de frontend; la API en `.NET` debe hacer cumplir estas reglas siempre:

- **RN-01 — Validación de solapamiento (regla crítica):** No pueden existir dos turnos con estado `Pending` o `Completed` asignados al mismo profesional en la misma fecha cuyos intervalos `[StartTime, EndTime)` se superpongan. Fórmula: `InicioNuevo < FinExistente && FinNuevo > InicioExistente`. Si existe colisión, rechazar con `409 Conflict`.
- **RN-02 — Control de concurrencia en reserva:** La validación de disponibilidad y la inserción del turno deben serializarse por `(professionalId, date)` (transacción en MongoDB Atlas o exclusión mutua en servidor) para impedir dobles reservas simultáneas (*race conditions*).
- **RN-03 — Franja horaria general del comercio:** Todo turno debe encajar completo dentro de una franja abierta (`shift`) del día correspondiente en `business_settings` (`StartTime >= shift.openTime` y `EndTime <= shift.closeTime`). Si el día está cerrado (`isOpen == false`), se rechaza.
- **RN-04 — Prohibición de turnos en el pasado:** Ningún rol puede crear turnos cuyo inicio (`date + startTime`, evaluado en la zona horaria del comercio) sea menor al momento actual.
- **RN-05 — Cálculo y precio en servidor:** El backend calcula `EndTime = StartTime + service.durationMinutes` y congela `service.price`, `service.name` y `service.durationMinutes` desde la base de datos. Cualquier precio o fin enviado por el cliente se ignora.
- **RN-06 — Transiciones de estado y cobro:**
  - Todo turno nace en estado `Pending` con `paymentMethod = null`.
  - Solo `Operator` o `Admin` pueden marcar un turno `Pending` como `Completed`, exigiendo un `PaymentMethod` válido y obligatorio.
  - `Completed` y `Cancelled` son estados terminales: no pueden volver a `Pending`, modificarse ni volverse a cobrar.
- **RN-07 — Cómputo de recaudación:** Solo los turnos en estado `Completed` suman en el dashboard y en los reportes de ingresos. Los `Pending` y `Cancelled` no contabilizan facturación.
- **RN-08 — Cancelación por rol:**
  - `Client` solo puede cancelar turnos propios en estado `Pending` si `turnoStartDateTime - ahora >= minCancellationHours` y antes de la hora de inicio.
  - `Operator` y `Admin` pueden cancelar cualquier turno `Pending` (incluso si ya pasó su hora de inicio, para registrar inasistencia / liberar estado).
- **RN-09 — Seguridad de cuentas y RBAC:**
  - El registro público crea exclusivamente `Role = Client` y `IsActive = true`.
  - Solo `Admin` puede crear usuarios `Operator` o `Admin`, activar/desactivar cuentas y modificar roles.
  - Un `Admin` no puede desactivarse a sí mismo ni cambiar su rol a `Operator`/`Client` si es el único `Admin` activo del sistema.
  - `Operator` tiene prohibido acceder a endpoints de recaudación global, reportes económicos o gestión de usuarios/catálogo/configuración.

### 4.2 Severidad Alta — Integridad de Catálogo y Sesiones
- **RN-10 — Baja lógica de servicios y profesionales:** `Service` y `Professional` nunca se eliminan físicamente; se desactivan (`isActive = false`). No se pueden crear nuevos turnos sobre servicios o profesionales inactivos, pero los turnos `Pending` ya existentes permanecen visibles en la agenda del personal para su atención o cancelación explícita.
- **RN-11 — Integridad referencial de categorías:** Una `ServiceCategory` no puede eliminarse si tiene servicios asociados (activos o inactivos).
- **RN-12 — Bloqueo inmediato de usuarios inactivos:** Un usuario con `isActive = false` no puede iniciar sesión y sus solicitudes autenticadas posteriores deben ser rechazadas (`401`/`403`).

### 4.3 Severidad Media — Privacidad y Operación
- **RN-13 — Disponibilidad anonimizada:** El cálculo de horarios libres se ejecuta en el backend sobre proyección mínima (`startTime`, `endTime`). La respuesta pública expone únicamente bloques disponibles; nunca devuelve turnos ni `clientName`/`clientPhone` de terceros.
- **RN-14 — Inicio flexible de horarios:** Un turno puede iniciar en cualquier minuto válido dentro de la franja abierta (por ejemplo, `09:20` tras un servicio de 20 minutos), o en incrementos de 5 minutos definidos en UI, evitando huecos muertos entre servicios de distinta duración (20, 30, 45, 60 min).
- **RN-15 — Carga en mostrador (`Staff`):** Cuando un `Operator` o `Admin` agenda para un cliente presencial o telefónico sin cuenta web, `client.userId` se guarda como `null` y son obligatorios `client.name` y `client.phone`.

---

## 5. Historias de Usuario y Criterios de Aceptación (MVP)

### Módulo 1 — Autenticación y Acceso (`Visitante` / `Sesión`)

- **HU-AUTH-01 — Registro de cliente en portal público**  
  *Como visitante, quiero registrarme con mi nombre, email, teléfono y contraseña para reservar turnos en el portal.*  
  - **CA-01:** *Dado* un formulario de registro válido con email no existente, *cuando* se envía la solicitud, *entonces* se crea el usuario con `role = Client`, `isActive = true` y contraseña hasheada, ignorando cualquier rol enviado en el payload.
  - **CA-02:** *Dado* un email ya registrado, *cuando* el visitante intenta registrarse, *entonces* el backend responde `409 Conflict` con un mensaje claro de correo en uso.

- **HU-AUTH-02 — Inicio de sesión y redirección por rol**  
  *Como usuario registrado (`Client`, `Operator` o `Admin`), quiero iniciar sesión con email y contraseña para acceder a las vistas que corresponden a mi rol.*  
  - **CA-01:** *Dado* credenciales válidas de un usuario con `isActive = true`, *cuando* inicia sesión, *entonces* recibe un token JWT con su rol e ID; `Client` es dirigido al portal y `Operator`/`Admin` al panel de gestión.
  - **CA-02:** *Dado* un usuario válido cuya cuenta tiene `isActive = false`, *cuando* intenta iniciar sesión, *entonces* el acceso es denegado (`403`) con el aviso de cuenta desactivada.
  - **CA-03:** *Dado* credenciales incorrectas, *cuando* intenta iniciar sesión, *entonces* responde `401` con mensaje genérico sin revelar si el email existe.

- **HU-AUTH-03 — Persistencia de sesión, rutas protegidas y cierre de sesión**  
  *Como usuario logueado, quiero mantener mi sesión activa, que las rutas privadas bloqueen accesos sin permiso y poder cerrar sesión.*  
  - **CA-01:** *Dado* un visitante no autenticado que intenta abrir `/panel` o `/mis-turnos`, *cuando* navega a la ruta, *entonces* Next.js lo redirige al login.
  - **CA-02:** *Dado* un `Client` autenticado que intenta acceder a `/panel`, *cuando* navega o llama a endpoints de staff/admin, *entonces* recibe bloqueo de acceso (`403`).
  - **CA-03:** *Dado* un usuario autenticado que cierra sesión, *cuando* confirma la acción, *entonces* se limpia su sesión/token en el cliente y vuelve a estado visitante.

### Módulo 2 — Portal Público y Autogestión de Clientes (`Client`)

- **HU-CLI-01 — Exploración pública de servicios y profesionales**  
  *Como visitante o cliente, quiero ver los servicios activos (buscables por nombre y filtrables por categoría) con su duración y precio, y los profesionales activos disponibles.*  
  - **CA-01:** *Dado* que existen servicios/profesionales activos e inactivos, *cuando* consulta el catálogo público, *entonces* solo se muestran los que tienen `isActive = true`.
  - **CA-02:** *Dado* un filtro por categoría o búsqueda por texto, *cuando* el usuario filtra, *entonces* la lista muestra únicamente coincidencias activas con nombre, categoría, duración y precio.

- **HU-CLI-02 — Consulta de horarios disponibles**  
  *Como visitante o cliente, quiero seleccionar un servicio, un profesional y una fecha para ver los horarios de inicio disponibles.*  
  - **CA-01:** *Dado* un profesional activo, un servicio activo de duración `D` minutos y una fecha abierta en `business_settings`, *cuando* consulta disponibilidad, *entonces* el backend devuelve solo los horarios `HH:mm` dentro de la franja abierta donde `[H, H+D)` es futuro y no se superpone con ningún turno `Pending` o `Completed`.
  - **CA-02:** *Dado* un día marcado como cerrado (`isOpen = false`), *cuando* se consulta esa fecha, *entonces* devuelve una lista vacía sin error.
  - **CA-03:** *Dado* cualquier usuario consultando disponibilidad, *cuando* analiza la respuesta HTTP, *entonces* no contiene nombres, teléfonos ni detalles de otros clientes.

- **HU-CLI-03 — Reserva de turno por cliente**  
  *Como `Client` autenticado, quiero confirmar una reserva indicando servicio, profesional, fecha y hora de inicio para asegurar mi atención.*  
  - **CA-01:** *Dado* un servicio activo, profesional activo y horario futuro válido sin solapamiento, *cuando* el `Client` confirma la reserva, *entonces* se guarda con `status = Pending`, `source = Web`, `client.userId = currentUser.id`, `client.name/phone` del usuario, `endTime` calculado y `service` embebido con el precio vigente (`201 Created`).
  - **CA-02:** *Dado* que el horario elegido acaba de ser tomado por otro usuario o está fuera de franja/en el pasado, *cuando* intenta confirmar, *entonces* el backend rechaza la reserva (`409` o `400`) sin crear duplicados.

- **HU-CLI-04 — Mis turnos y cancelación por cliente**  
  *Como `Client`, quiero ver mis turnos próximos e históricos y cancelar un turno `Pending` respetando la anticipación del negocio.*  
  - **CA-01:** *Dado* un `Client` autenticado, *cuando* entra a "Mis turnos", *entonces* ve exclusivamente los turnos donde `client.userId` coincide con su cuenta.
  - **CA-02:** *Dado* un turno propio en estado `Pending` cuyo inicio supera la anticipación mínima (`minCancellationHours`), *cuando* lo cancela, *entonces* pasa a `Cancelled` y ese intervalo vuelve a aparecer disponible inmediatamente.
  - **CA-03:** *Dado* un turno propio `Pending` dentro de la ventana bloqueada (menor a `minCancellationHours`), ya iniciado, `Completed` o `Cancelled`, *cuando* el `Client` intenta cancelarlo, *entonces* la API rechaza la operación (`400`/`409`) informando el motivo.

### Módulo 3 — Operación Diaria de Agenda (`Operator` y `Admin`)

- **HU-OP-01 — Agenda diaria y semanal por profesional**  
  *Como `Operator`, quiero visualizar la agenda diaria y semanal filtrada por profesional para ver qué horarios están ocupados y quién viene.*  
  - **CA-01:** *Dado* un rango diario o semanal y un filtro opcional por profesional, *cuando* consulta la agenda, *entonces* visualiza los turnos ordenados por horario con cliente, teléfono, servicio, profesional y estado.

- **HU-OP-02 — Agendar turno presencial o telefónico (`Staff`)**  
  *Como `Operator`, quiero agendar un turno indicando fecha, hora de inicio, profesional, servicio, nombre y teléfono del cliente.*  
  - **CA-01:** *Dado* datos válidos dentro de la franja abierta, horario futuro y sin solapamiento, *cuando* registra el turno, *entonces* se crea con `status = Pending`, `source = Staff`, `createdByUserId = currentUser.id`, `client.userId = null` y snapshot de servicio/profesional (`201`).
  - **CA-02:** *Dado* un horario superpuesto con otro turno `Pending` o `Completed` del mismo profesional, *cuando* intenta crear el turno, *entonces* el sistema rechaza la operación con `409 Conflict`.

- **HU-OP-03 — Completar turno y registrar cobro**  
  *Como `Operator`, quiero marcar un turno `Pending` como `Completed` indicando el medio de cobro para dejar registrada la atención.*  
  - **CA-01:** *Dado* un turno en estado `Pending` y un `PaymentMethod` válido, *cuando* confirma el cobro, *entonces* el estado cambia a `Completed`, se persiste `paymentMethod` y `completedByUserId`.
  - **CA-02:** *Dado* un intento de completar un turno sin `PaymentMethod` o sobre un turno que ya es `Completed`/`Cancelled`, *cuando* envía la petición, *entonces* el backend responde `400`/`409`.

- **HU-OP-04 — Cancelación operativa y turnos registrados**  
  *Como `Operator`, quiero cancelar cualquier turno `Pending` y ver el listado de turnos que yo registré.*  
  - **CA-01:** *Dado* cualquier turno `Pending`, *cuando* un `Operator` lo cancela, *entonces* cambia a `Cancelled`, queda trazado `cancelledByUserId` y libera el intervalo horario.
  - **CA-02:** *Dado* la vista "Mis turnos registrados" del operador, *cuando* accede, *entonces* ve los turnos donde `createdByUserId == currentUser.id`, sin visualizar totales acumulados ni reportes de facturación del negocio.

### Módulo 4 — Administración del Negocio (`Admin`)

- **HU-ADM-01 — Configuración de horarios y cancelación del comercio**  
  *Como `Admin`, quiero configurar los días abiertos, franjas horarias y horas mínimas de cancelación para gobernar la disponibilidad general.*  
  - **CA-01:** *Dado* una configuración donde cada franja tiene `openTime < closeTime` y `minCancellationHours >= 0`, *cuando* guarda, *entonces* actualiza el documento único `business_settings` y aplica inmediatamente a nuevas consultas/reservas (sin alterar turnos ya existentes).

- **HU-ADM-02 — Gestión de usuarios (alta de `Operator`, activación y roles)**  
  *Como `Admin`, quiero listar los usuarios, dar de alta nuevos `Operator`, activar/desactivar cuentas y cambiar roles.*  
  - **CA-01:** *Dado* un formulario de alta de usuario por `Admin` con nombre, email único, contraseña y rol (`Operator` o `Admin`), *cuando* lo crea, *entonces* el usuario nace activo (`isActive = true`) con la contraseña hasheada listo para operar.
  - **CA-02:** *Dado* un `Admin` que intenta desactivarse a sí mismo o cambiar su propio rol cuando es el único `Admin` activo, *cuando* envía el cambio, *entonces* la API rechaza la operación (`400`/`409`).

- **HU-ADM-03 — Gestión de categorías y servicios**  
  *Como `Admin`, quiero crear, editar y eliminar categorías, y crear, editar o desactivar servicios.*  
  - **CA-01:** *Dado* una categoría sin servicios asociados, *cuando* la elimina, *entonces* se borra; si tiene al menos un servicio (activo o inactivo), *entonces* se rechaza (`409`).
  - **CA-02:** *Dado* un servicio existente cuyo precio o duración se edita o que se desactiva (`isActive = false`), *cuando* se guarda el cambio, *entonces* los turnos ya creados mantienen su snapshot original intacto y no se permiten nuevas reservas si quedó inactivo.

- **HU-ADM-04 — Gestión y carga de profesionales**  
  *Como `Admin`, quiero crear, editar y desactivar profesionales, y visualizar la cantidad de turnos por profesional.*  
  - **CA-01:** *Dado* un profesional desactivado (`isActive = false`), *cuando* ocurre el cambio, *entonces* deja de aparecer en selectores de nuevas reservas, pero sus turnos `Pending` existentes siguen visibles en la agenda para gestión del staff.

- **HU-ADM-05 — Control de turnos, Dashboard y Reportes**  
  *Como `Admin`, quiero filtrar todos los turnos del negocio, ver un dashboard resumen y consultar reportes de facturación y demanda.*  
  - **CA-01:** *Dado* filtros combinados (rango de fechas, profesional, servicio, estado, medio de cobro y origen `Web`/`Staff`), *cuando* consulta el listado, *entonces* ve todos los turnos que cumplen el criterio y su detalle completo.
  - **CA-02:** *Dado* el dashboard, *cuando* accede el `Admin`, *entonces* muestra: cantidad de turnos del día, recaudación del mes en curso (solo `Completed`) y cantidad de profesionales activos.
  - **CA-03:** *Dado* un período seleccionado (día, semana, mes o rango personalizado), *cuando* consulta reportes, *entonces* obtiene: (a) recaudación total y cantidad de turnos `Completed`, (b) recaudación y cantidad agrupada por profesional y (c) ranking de servicios más solicitados (contabilizando `Completed`).

---

## 6. Historias `(extra)` — Condicionadas al Tiempo Disponible

- **HU-EXT-01:** *(Admin)* Editar fecha/hora/profesional de un turno `Pending` (revalidando franja horaria, futuro y solapamiento).
- **HU-EXT-02:** *(Usuario logueado)* Cambiar su propia contraseña ingresando la actual y la nueva.
- **HU-EXT-03:** *(Admin)* Reporte de recaudación desglosada por `PaymentMethod`.
- **HU-EXT-04:** *(Admin)* Exportación de reportes a Excel/CSV.

---

## 7. Requisitos No Funcionales y Decisiones Técnicas

1. **Seguridad y Autenticación:** contraseñas hasheadas con algoritmo robusto (`BCrypt` o `PasswordHasher` de .NET); tokens JWT firmados con expiración definida; autorización por atributo/política en `.NET` y guarda de rutas en `Next.js`.
2. **Validación y Contrato de Errores:** DTOs validados en backend (FluentValidation / DataAnnotations) con respuestas HTTP consistentes (`400` validación, `401` no autenticado, `403` sin permiso, `404` inexistente, `409` conflicto de negocio/solapamiento/duplicado).
3. **Consistencia Temporal:** toda lógica de "hoy", "ahora" y apertura de franja horaria debe evaluarse contra la zona horaria configurada en `business_settings` (`America/Argentina/Buenos_Aires` por defecto), nunca contra la hora local arbitraria del contenedor en la nube.
4. **Inicialización Idempotente (*Seed*):** al iniciar la API en `.NET`, si no existe ningún `Admin`, se crea uno inicial a partir de variables de entorno/configuración; si no existe `business_settings`, se crea uno con horario por defecto editable luego desde el panel.
5. **Documentación de API:** Swagger / OpenAPI habilitado en desarrollo para que el equipo de Frontend integre contra contratos explícitos sin suposiciones.

---

## 8. Puntos Abiertos / Supuestos Documentados para Validar en Revisión

- **Atención de turnos `Pending` cuyo horario ya pasó:** el `Client` pierde la posibilidad de cancelarlo, mientras que `Operator`/`Admin` pueden cerrarlo como `Completed` (si asistió y abonó) o `Cancelled` (inasistencia).
- **Alcance de la disponibilidad pública:** se asume que cualquier `Visitante` puede ver servicios, profesionales y horarios libres antes de loguearse, solicitándole login/registro únicamente al confirmar la reserva.
- **Seed inicial de credenciales:** en producción/deploy se recomienda cambiar la contraseña del `Admin` inicial o inyectarla mediante variables de entorno seguras en el hosting de la API.
