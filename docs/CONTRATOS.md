# Contratos de la capa Application (los escribe y aprueba el estudiante)

La regla del curso dice que las interfaces de `src/Cantones.Application/Interfaces` las escribe el estudiante a mano.
La IA propone; el estudiante revisa, escribe la firma y la aprueba. Esta es la lista para revisar en la defensa.

| Archivo | Interfaz | Para qué sirve | Estado |
|---|---|---|---|
| IRepositorios.cs | IRepositorioProductos, IRepositorioMesas, IRepositorioPedidos, IRepositorioFacturas, IRepositorioUsuarios | Patrón Repository: leer y guardar cada agregado | Aprobado (Fase 1) |
| IRepositorios.cs | IUnidadDeTrabajo | Unit of Work: guardar todo junto o nada | Aprobado (Fase 1) |
| IServicios.cs | IServicioHash | Hash de contraseñas y PIN (PasswordHasher) | Aprobado (Fase 1) |
| IServicios.cs | IReloj | Hora de Nicaragua (las pruebas usan un reloj fijo) | Aprobado (Fase 1) |
| IServicios.cs | IEstrategiaPago, IFabricaEstrategiasPago | Strategy + Factory de pagos | Aprobado (Fase 1) |
| IServicios.cs | IFabricaDocumentos | Factory de factura, comanda y **hoja de entrega** | **Revisar: se agregó `CrearHojaEntrega`** |
| IContratosFase1.cs | IDatos | Consultas LINQ genéricas (EF Core o memoria) | **Revisar: se agregó `Quitar<T>`** (borrar gastos, productos, clientes) |
| IContratosFase1.cs | IEventos | Avisos en tiempo real (SSE) | Aprobado |
| IContratosFase1.cs | IServicioRespaldos, IDiagnosticoSistema | Respaldos verificados y diagnóstico | Aprobado |
| IContratosFase1.cs | IImportadorHistorial | **Nuevo:** traer facturas, clientes, morosos y gastos del sistema anterior | **Revisar y escribir a mano** |
| IContratosFase1.cs | IServicioEquipo | **Nuevo:** impresoras de Windows, IP de la red y carpeta de Google Drive | **Revisar y escribir a mano** |

Se quitaron (ya no se usan): `IProteccionDatos` y `IServicioCorreo` (el correo y su contraseña cifrada salieron de Ajustes).

## Cómo aprobar un contrato
1. Leer la firma y el comentario `///`.
2. Escribirla de nuevo a mano en el archivo (o confirmar que está igual a la de esta tabla).
3. Compilar y correr `dotnet test`.
4. Cambiar el estado de esta tabla a "Aprobado" y hacer commit.
