# Arquitectura y decisiones de diseño

Este documento resume las decisiones técnicas que fuimos tomando en el backend de TryCatchers. La idea es que sirva como referencia rápida para entender dónde va cada archivo, por qué armamos las cosas de esta manera y qué conviene cuidar antes de sumar un módulo nuevo.

Para las reglas funcionales del negocio sigue vigente [ERS.md](./ERS.md), y para los contratos HTTP con el frontend, [ACUERDOS_Y_CONTRATOS.md](./ACUERDOS_Y_CONTRATOS.md).

## Dónde va cada cosa cuando tomamos una tarea

| Lo que necesitamos agregar | Ubicación | Criterio principal |
|---|---|---|
| Entidades y constantes del dominio | `src/TryCatchers.Domain` | Clases simples de C#, sin atributos de MongoDB ni referencias a ASP.NET Core. |
| DTOs, interfaces y servicios de negocio | `src/TryCatchers.Application` | Solo conoce la capa de dominio. Si falla una regla de negocio, lanza una excepción de aplicación. |
| Acceso a MongoDB, carga de entorno y servicios externos | `src/TryCatchers.Infrastructure` | Implementa las interfaces definidas en Application y traduce los errores propios del driver. |
| Controladores, configuración HTTP y arranque | `src/TryCatchers.Api` | Recibe la petición, llama al servicio correspondiente y devuelve la respuesta. No habla directo con la base. |
| Pruebas unitarias y de integración | `tests/TryCatchers.Api.Tests` | Las reglas de negocio se prueban en memoria, sin depender de que Atlas esté accesible. |

---

## 1. Separación en cuatro proyectos

Elegimos dividir la solución en cuatro proyectos (Domain, Application, Infrastructure y Api) para que el propio compilador cuide los límites entre capas:

```text
TryCatchers.Domain          (sin dependencias externas)
       ▲
TryCatchers.Application     (solo referencia a Domain)
       ▲
TryCatchers.Infrastructure  (referencia a Application y al driver de MongoDB)
       ▲
TryCatchers.Api             (referencia a Application e Infrastructure)
```

En la práctica esto nos resuelve dos cosas concretas. Primero, evita que por apuro terminemos haciendo consultas a MongoDB dentro de un controlador o mezclando lógica de negocio con detalles de HTTP. Segundo, nos deja probar los servicios en memoria con implementaciones falsas de los repositorios.

Para mantener limpio el proyecto de dominio, las entidades usan identificadores como texto común y no llevan atributos de serialización de BSON. La traducción entre `BsonDocument` y nuestras clases ocurre entera dentro de los repositorios en Infrastructure. De forma parecida, `ApiException` y sus subclases (`BadRequestException`, `NotFoundException`, `ConflictException`, etc.) viven en Application usando códigos numéricos simples (400, 404, 409) para no arrastrar dependencias web hacia adentro.

---

## 2. Manejo uniforme de errores y validaciones

El contrato con el frontend exige que cualquier error salga siempre como `{ code, message, details }`. Para no andar armando ese JSON a mano en cada endpoint, conviene seguir tres pautas:

Cuando falla una regla de negocio en un servicio de Application, simplemente lanzamos la excepción correspondiente (`ConflictException`, `ForbiddenException`, `NotFoundException`, etc.) con un código legible y un mensaje claro. No hace falta capturarla en el controlador ni devolver `BadRequest(...)` manualmente.

Para validar los datos que llegan en un request, usamos Data Annotations en los DTOs de entrada. Si algún campo necesita validarse después de limpiarle espacios con `.Trim()`, o si hay una validación cruzada entre propiedades, el DTO puede implementar `IValidatableObject` para que el propio framework lo rechace antes de entrar al método del controlador.

Detrás de escena, `GlobalExceptionMiddleware` atrapa todas esas excepciones, oculta los detalles internos si estamos en producción y formatea también las respuestas vacías como 401, 403, 404, 405 o 415. Además, en `ErrorHandlingRegistration` activamos `SuppressMapClientErrors = true` en `ApiBehaviorOptions` para evitar que los controladores devuelvan un formato `ProblemDetails` distinto cuando llega un `Content-Type` inválido.

---

## 3. Autenticación, contraseñas y permisos por rol

Al guardar usuarios en la base hay una regla importante heredada del seed inicial: `AdminSeederHostedService` crea el primer administrador usando el `PasswordHasher` de ASP.NET Core Identity. Por eso en el módulo de autenticación implementamos `IdentityPasswordHasherService` con esa misma librería en lugar de mezclar BCrypt u otro algoritmo. Cualquier funcionalidad futura que cree o valide contraseñas debería inyectar `IPasswordHasherService`.

Para proteger nuevos endpoints no hace falta escribir cadenas de roles a mano; conviene usar las políticas ya registradas en `AuthorizationPolicies`:

- `AuthorizationPolicies.AdminOnly` para operaciones exclusivas de administrador.
- `AuthorizationPolicies.StaffOnly` para rutas compartidas entre operadores y administradores.
- `AuthorizationPolicies.ClientOnly` para acciones propias de clientes registrados.
- `[Authorize]` a secas cuando alcanza con que el usuario haya iniciado sesión.

En `AuthRegistration` desactivamos el remapeo automático de claims (`MapInboundClaims = false`) para conservar los nombres estándar del token (`sub` y `role`). Dentro de un controlador, el identificador del usuario autenticado se obtiene con:

```csharp
var userId = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
```

Otro detalle importante es que un JWT sigue siendo válido hasta que vence, incluso si desactivamos a un usuario o le cambiamos el rol en la base. Para cubrir eso, el evento `OnTokenValidated` consulta `IUserRepository` en cada petición autenticada: si la cuenta pasó a estar inactiva corta la llamada devolviendo 403 (`ACCOUNT_DISABLED`), y si cambió de rol actualiza el claim antes de evaluar permisos.

Por último, en el registro público nunca exponemos propiedades de rol ni estado activo en el DTO de entrada, y en el inicio de sesión validamos primero la contraseña (incluyendo una verificación ficticia cuando el correo no existe para emparejar tiempos de respuesta) antes de comprobar si la cuenta está habilitada.

---

## 4. MongoDB Atlas y ambientes de trabajo

Tanto `IMongoClient` como `IMongoDatabase` se registran como `Singleton` para reutilizar el pool de conexiones hacia Atlas. En `Program.cs` el registro respeta el orden `AddMongoDb()`, `AddMongoIndexes()` y `AddSeeding()` para asegurar que los índices únicos (como el correo en la colección de usuarios) ya existan antes de que corran los seeds al iniciar.

Para que podamos trabajar en paralelo sin pisarnos los datos de prueba, cada integrante configura en su archivo `.env` local su propia base en `MONGODB_DATABASE` (siguiendo la convención `trycatchers_dev_<nombre>`, dejando `trycatchers_prod` reservada para despliegue). No hace falta crear la base vacía en Atlas antes de empezar: en cuanto levantamos la API por primera vez, los servicios de inicio crean las colecciones, índices y datos base automáticamente. Cada usuario de desarrollo en Atlas debe tener permisos de lectura y escritura acotados únicamente a su base.

---

## Antes de abrir un PR

Antes de subir una rama a revisión conviene repasar que los archivos nuevos respeten el proyecto que les toca, que los errores sigan saliendo con el formato acordado sin inventar respuestas sueltas en el controlador, que las rutas protegidas usen las políticas definidas (y validen pertenencia del recurso cuando un cliente opera sobre sus propios datos), que `dotnet build` compile sin advertencias junto a las pruebas unitarias en memoria, y que no se haya colado ninguna variable o credencial del `.env`.
