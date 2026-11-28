# Hotel y taller

Prototipo académico en ASP.NET Core MVC, C# y PostgreSQL. Incluye los casos **Generar reserva de habitación** y **Generar requerimiento de materiales**.

## Ejecutar en local

1. Instala el SDK de .NET 10 y PostgreSQL. Crea una base vacía llamada `hotel_taller`. El usuario de conexión debe tener permisos para crear tablas en esa base.
2. Abre una terminal PowerShell en la carpeta que contiene `HotelTaller.csproj` y ejecuta lo siguiente, con el usuario y contraseña de tu PostgreSQL:

   ```powershell
   $env:ConnectionStrings__Casos = 'Host=localhost;Port=5432;Database=hotel_taller;Username=postgres;Password=TU_CLAVE'
   dotnet run --urls http://localhost:5175
   ```

3. Abre [el prototipo local](http://localhost:5175). La aplicación crea las tablas y carga datos ficticios en el primer inicio. Las cuentas de demo comparten la clave `Demo2026!`. Puedes cambiarla con `Demo__Password`.

| Cuenta | Opción del menú |
| --- | --- |
| `recepcion` | Generar reserva |
| `operario` | Generar requerimiento |

## Probar los casos

- **Reserva.** Busca a «Lucia» o el código 1. Selecciona dos fechas, consulta disponibilidad y agrega una o más habitaciones con su huésped. Prueba quitar una fila y registra la reserva. Consulta las mismas fechas para comprobar el estado **Reservado**. Para fechas contiguas se admite reutilizar la habitación el día de salida. Un nombre inexistente abre el registro de cliente.
- **Requerimiento.** Consulta los materiales, indica cantidad y pulsa **Agregar** en las filas deseadas. **Eliminar** quita una fila y **Limpiar** vacía el borrador. Al generar, la confirmación muestra el número asignado y se guarda el operador de la sesión.

## Implementación

- `Controllers/` contiene los controladores MVC y los endpoints que usan las vistas Razor de `Views/`.
- `Data/` ejecuta SQL parametrizado mediante Npgsql. `Sql/schema.sql` define entidades, claves, detalles y datos de demostración.
- La tarifa se multiplica por las noches y se suma al subtotal. El IGV de demostración es configurable en `Hotel:TasaIgv` (0.18 por defecto) y se redondea a dos decimales.
- Las operaciones de grabación son transaccionales. La reserva bloquea las habitaciones seleccionadas y verifica nuevamente la disponibilidad por fechas antes de grabar. PostgreSQL genera los números y la clave de solicitud evita grabaciones duplicadas al reintentar un mismo envío.
- La autenticación por cookie y las cuentas de demostración están pensadas para una ejecución académica local.
