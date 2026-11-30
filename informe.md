
## PARTE 1: ##
# Riesgos reales encontrados en el proyecto a la fecha de 27/11/2026
- Post, Put y Delete en personajes
- Post, Put y Delete en cartas
- Post Eventos
Cualquiera sin token puede borrar un personaje, y con el cascade tambien puede borrar su historial de batallas

Hasta el momento lo unico con authorize es POST/eventos/{id}/simular y GET/autorizacon/evento-actual

Ya corregido la seguridad, solo el administrador esta autorizao a hacer correr esas rutas.

El segundo riesgo a solucionar es limite de intentos al modificar eventos, el código de autorización de un evento también se verifica en `PUT /eventos/{id}`. Como el nombre del evento es público, esa ruta permitía probar códigos con el límite general de la API (60 por minuto), mucho más permisivo que el de `/autorizacion/evento` (5 por minuto). Quien acertara el código podía además cambiar el código y los participantes del evento.
Se agregó `[EnableRateLimiting(AuthSetup.RateLimitPolicy)]` a la acción `Update`. Ahora esa ruta permite 5 intentos por minuto por IP. A partir del sexto devuelve 429 sin evaluar el código.

```text
14:12:06.785 WRN cid=32c6a1e3 ip=127.0.0.1 fp=2b9073812fea Modificación rechazada del evento 1: código de autorización incorrecto
14:12:06.817 INF cid=32c6a1e3 ip=127.0.0.1 fp=2b9073812fea PUT /eventos/1 respondió 403 en 1681 ms (evento anónimo)
14:12:06.821 WRN cid=32c6a1e3 ip=127.0.0.1 fp=2b9073812fea Acceso denegado (403) a PUT /eventos/1 (evento anónimo)
14:12:07.964 WRN cid=1d23955a ip=127.0.0.1 fp=2b9073812fea Modificación rechazada del evento 1: código de autorización incorrecto
14:12:07.968 INF cid=1d23955a ip=127.0.0.1 fp=2b9073812fea PUT /eventos/1 respondió 403 en 188 ms (evento anónimo)
14:12:07.973 WRN cid=1d23955a ip=127.0.0.1 fp=2b9073812fea Acceso denegado (403) a PUT /eventos/1 (evento anónimo)
14:12:08.931 WRN cid=209e6e86 ip=127.0.0.1 fp=2b9073812fea Modificación rechazada del evento 1: código de autorización incorrecto
14:12:08.933 INF cid=209e6e86 ip=127.0.0.1 fp=2b9073812fea PUT /eventos/1 respondió 403 en 120 ms (evento anónimo)
14:12:08.935 WRN cid=209e6e86 ip=127.0.0.1 fp=2b9073812fea Acceso denegado (403) a PUT /eventos/1 (evento anónimo)
14:12:09.552 WRN cid=6564097a ip=127.0.0.1 fp=2b9073812fea Modificación rechazada del evento 1: código de autorización incorrecto
14:12:09.555 INF cid=6564097a ip=127.0.0.1 fp=2b9073812fea PUT /eventos/1 respondió 403 en 82 ms (evento anónimo)
14:12:09.557 WRN cid=6564097a ip=127.0.0.1 fp=2b9073812fea Acceso denegado (403) a PUT /eventos/1 (evento anónimo)
14:12:10.181 WRN cid=b600d5fe ip=127.0.0.1 fp=2b9073812fea Modificación rechazada del evento 1: código de autorización incorrecto
14:12:10.183 INF cid=b600d5fe ip=127.0.0.1 fp=2b9073812fea PUT /eventos/1 respondió 403 en 83 ms (evento anónimo)
14:12:10.186 WRN cid=b600d5fe ip=127.0.0.1 fp=2b9073812fea Acceso denegado (403) a PUT /eventos/1 (evento anónimo)
14:12:10.684 INF cid=bd4e2ca2 ip=127.0.0.1 fp=2b9073812fea PUT /eventos/1 respondió 429 en 0 ms (evento anónimo) 
```

6 peticiones seguidas con un código incorrecto dieron 403 las primeras cinco y 429 la sexta. Cada 403 queda en el log como Warning con la ruta pedida.

**Limitación:** el límite es por IP, así que no impide un ataque distribuido. Por eso el código debe seguir teniendo mínimo 8 caracteres.
## PARTE 2: ##
# Autenticación y autorización #
## Pruebas de autorización

Ruta : POST /cartas
Sin token: 401               
Usuario común : 403 
Administrador : 201

- **Sin token (401):** la autenticación rechaza la petición antes de llegar al controlador.
- **Usuario común (403):** el token de un evento es válido, pero no tiene el rol de administrador que exige `POST /cartas`. El middleware lo registra como Warning:

```text
12:38:37.985 WRN cid=bda26eb4 ip=127.0.0.1 fp=2b9073812fea Acceso denegado (403) a POST /cartas (evento 6)
12:36:52.423 INF cid=b0fafc25 ip=127.0.0.1 fp=2b9073812fea POST /eventos respondió 201 en 284 ms (evento administrador)
  
```

  El `WRN` indica el recurso pedido (`POST /cartas`) y quién lo intentó (el token del evento 6).
- **Administrador (201):** con el token de `/autorizacion/admin` la carta se crea.



## PARTE 3: ##
## Logs y errores #

## Manejo global de errores

Se provocó un error a propósito con `GET /diagnostico/error`. El cliente recibe un `ProblemDetails` sin la pila de llamadas:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.6.1",
  "title": "Ocurrió un error interno",
  "status": 500,
  "correlationId": "7d9b33c2",
  "traceId": "00-50ea49874b0008f2942820d06f4e7afc-d36c861715d231c8-00"
}
```

El log guarda el detalle completo con el mismo identificador:

```text
13:08:19.914 ERR cid=7d9b33c2 ip=127.0.0.1 fp=2b9073812fea Excepción no controlada en GET /diagnostico/error
System.InvalidOperationException: Error de prueba provocado a propósito.
   at ProyectoGalactico.Controllers.DiagnosticsController.ForceError() in C:\Users\Leyla\ProyectoGalacticoASPI\Controllers\DiagnosticsController.cs:line 17
   at lambda_method33(Closure, Object, Object[])
(...)
13:08:19.943 INF cid=7d9b33c2 ip=127.0.0.1 fp=2b9073812fea GET /diagnostico/error respondió 500 en 36 ms (evento 6)
```

- **`status` y `title`:** 500 con un mensaje genérico, sin detalles internos.
- **`correlationId`:** coincide con el `cid` del log (`7d9b33c2`). Quien reciba el error puede dar ese código y se encuentra el detalle en el log.
- **`traceId`:** identificador de trazabilidad que agrega ASP.NET por su cuenta. Es distinto del `cid`, que genera el middleware del proyecto.
- **Pila de llamadas:** solo aparece en el log, nunca en la respuesta.
- **`ERR` e `INF` con el mismo `cid`:** la primera línea la escribe `GlobalExceptionHandler` con la excepción completa; la segunda es el resumen del middleware, escrito al terminar.


## Fragmento de log

```text
12:18:14.060 INF cid=7d1b9eb2 ip=::1 fp=0ad6a98ea917 POST /autorizacion/admin respondió 200 en 203 ms (evento anónimo)
12:18:34.218 INF cid=aa8316ca ip=::1 fp=0ad6a98ea917 POST /cartas respondió 401 en 15 ms (evento anónimo)
12:18:48.961 INF cid=d95835d2 ip=127.0.0.1 fp=2b9073812fea Carta 26 creada para el personaje 5
12:18:48.989 INF cid=d95835d2 ip=127.0.0.1 fp=2b9073812fea POST /cartas respondió 201 en 1564 ms (evento administrador)
12:19:46.628 INF cid=fc8e1b5f ip=::1 fp=0ad6a98ea917 GET /eventos respondió 200 en 191 ms (evento anónimo)
```

### Qué muestra cada dato
      
`12:18:48.961`  Hora del registro, con milisegundos.  

`INF`   Nivel del log: información normal. Un 403 aparece además como `WRN`. 

`cid`  Identificador de correlación de 8 caracteres, distinto en cada petición.  También viaja en la cabecera `X-Correlation-Id` de la respuesta.

`ip`   Dirección del cliente. `::1` y `127.0.0.1` son localhost en IPv6 e IPv4.

`fp`    Huella del cliente: 12 caracteres del SHA-256 de la IP y el User-Agent. El mismo cliente da siempre la misma huella.

`Mensaje`  Método y ruta, código de estado, milisegundos y quién autorizó la petición.


### Petición completa: `POST /cartas` (cid d95835d2)

Las líneas 3 y 4 comparten el mismo `cid`, así que son una sola petición. La línea 3 es el log del servicio ("Carta 26 creada para el personaje 5"), escrito mientras se guardaba. La línea 4 es el resumen del middleware, escrito al terminar: 201 (creada) en 1564 ms, y `(evento administrador)` porque el token traía el rol de administrador.

### Las demás líneas

- **Línea 1:** el login de administrador responde 200 en 203 ms. Todavía no hay token, por eso dice "evento anónimo".
- **Línea 2:** `POST /cartas` sin token responde 401 en 15 ms. Es muy rápido porque la autenticación rechaza la petición antes de llegar al controlador, y por eso no hay línea del servicio.
- **Línea 5:** `GET /eventos` es una ruta pública y responde 200 sin token.
- **Huellas distintas:** `fp=0ad6a98ea917` (`::1`) y `fp=2b9073812fea` (`127.0.0.1`) corresponden a dos clientes diferentes, el navegador (Swagger) y Thunder Client. La huella cambia porque cambian la IP y el User-Agent.

## Lo no logrado
No logre subirlo al render