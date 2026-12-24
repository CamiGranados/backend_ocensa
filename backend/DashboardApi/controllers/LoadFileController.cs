using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using DashboardApi.Services;
using DashboardApi.DTOs;
using DashboardApi.Data;
using DashboardApi.Models;
using System.Globalization;

namespace DashboardApi.Controllers
{
    // Carga de los Excel de seguimiento. Solo Admin y Operador (403 para Solo lectura).
    //   POST procesar   → "Datos nuevos": inserta lo que trae el archivo.
    //   POST actualizar → "Actualización de datos": corrige días que ya están en la BD. La de un
    //                     Operador queda como solicitud hasta que un Admin la apruebe.
    //   solicitudes/{id} (GET, GET archivo, GET cambios, POST aprobar, POST rechazar) → solo Admin.
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = RoleNames.GestionDatos)]
    public class LoadFileController : ControllerBase
    {
        // Misma cultura que usa el validador (coma decimal colombiana).
        private static readonly CultureInfo CulturaDatos = CultureInfo.GetCultureInfo("es-CO");

        private readonly FileReaderService _fileReaderService;
        private readonly FileValidatorService _validadorService;
        private readonly AppDbContext _db;

        public LoadFileController(
            FileReaderService fileReaderService,
            FileValidatorService validadorService,
            AppDbContext db)
        {
            _fileReaderService = fileReaderService;
            _validadorService = validadorService;
            _db = db;
        }

        [HttpPost("procesar")]
        public async Task<IActionResult> Procesar(List<IFormFile> archivos)
        {
            if (archivos == null || archivos.Count == 0)
            {
                return BadRequest(new { mensaje = "No se recibió ningún archivo." });
            }

            try
            {
                var (errores, filasCombinadas) = LeerYValidar(archivos);
                if (errores.Any())
                {
                    return ErroresDeValidacion(errores);
                }

                // ═══════════════════════════════════════════════════════
                // Guardado estructurado en la base de datos
                // ═══════════════════════════════════════════════════════

                // 1. Encabezado de la carga
                var upload = new Upload
                {
                    LoteId = Guid.NewGuid(),
                    FileName = string.Join(", ", archivos.Select(a => a.FileName)),
                    UploadedAt = DateTime.UtcNow,
                };
                _db.Uploads.Add(upload);
                await _db.SaveChangesAsync();   // para obtener upload.Id

                // 2. Caches para reutilizar compañías y tanques (evita duplicados)
                var companias = await _db.Companies.ToDictionaryAsync(c => c.Name, c => c.Id);
                var tanques = await _db.Tanks.ToDictionaryAsync(t => t.Name, t => t.Id);

                // Escenarios de meta: filas fijas, se crean una sola vez y se reutilizan.
                var escenarios = await _db.TargetScenarios.ToDictionaryAsync(s => s.Name, s => s.Id);
                async Task<int> ObtenerEscenarioId(string nombre)
                {
                    if (!escenarios.TryGetValue(nombre, out var id))
                    {
                        var nuevo = new TargetScenario { Name = nombre };
                        _db.TargetScenarios.Add(nuevo);
                        await _db.SaveChangesAsync();
                        id = nuevo.Id;
                        escenarios[nombre] = id;
                    }
                    return id;
                }
                var escContractualId = await ObtenerEscenarioId("Contractual");
                var escLineaBaseId = await ObtenerEscenarioId("Línea base");
                var escActualId = await ObtenerEscenarioId("Actual");

                // Regla "sin filas repetidas": huella SHA-256 de la fila completa ya normalizada.
                // Se valida SOLO dentro de esta carga (no contra lo que ya está en la BD).
                var huellasVistas = new HashSet<string>();

                // Filas (fecha + valores de meta) por (empresa, tanque, escenario), en orden de llegada.
                // Después del bucle se recorren en orden de fecha y se corta un TankTargetPeriod
                // cada vez que el juego de valores cambia.
                var metasPorClave = new Dictionary<(long Empresa, long Tanque, int Escenario), List<(DateOnly Fecha, MetaValores Valores)>>();

                // Perfil físico por tanque (capacidad nominal, tipo de fluido): es un dato del
                // activo, no del periodo. Gana el último valor no nulo visto en el archivo.
                var perfilTanque = new Dictionary<long, (decimal? Capacidad, string? FluidType)>();

                var years = new HashSet<int>();
                var filasDuplicadas = 0;
                var filasInsertadas = 0;

                // Conteo por archivo, para avisarle al front qué archivo traía filas repetidas.
                var conteoPorArchivo = new Dictionary<string, ConteoArchivo>();
                ConteoArchivo ConteoDe(Dictionary<string, string> f)
                {
                    var nombre = f.GetValueOrDefault("archivoOrigen") ?? "(desconocido)";
                    if (!conteoPorArchivo.TryGetValue(nombre, out var c))
                        conteoPorArchivo[nombre] = c = new ConteoArchivo();
                    return c;
                }

                // 3. Recorrer filas y armar en memoria:
                //      - una TankDailyOperation por (empresa, tanque, fecha)  → datos operativos del día
                //      - una Measurement por (operación, punto de muestreo)   → valores microbiológicos
                //      - una PhysicalChemistry por cada fila con datos fisicoquímicos
                //    Se guarda en tres pasadas al final (operations → measurements → physicalChemistries)
                //    para resolver cada clave foránea ya generada.
                _db.ChangeTracker.AutoDetectChangesEnabled = false;

                var operations = new Dictionary<(long Company, long Tank, DateTime Date), TankDailyOperation>();

                // Datos crudos de cada fila de medición; el OperationId se resuelve tras guardar las operaciones.
                var rowMeasurements = new List<(
                    (long Company, long Tank, DateTime Date) OperationKey,
                    string SamplingPoint,
                    Measurement Measurement,
                    PhysicalChemistry? PhysicalChemistry)>();

                foreach (var fila in filasCombinadas)
                {
                    var conteo = ConteoDe(fila);

                    // Descartar filas completas repetidas dentro de esta carga.
                    var huellaKey = RowFingerprint.Key(RowFingerprint.Compute(fila));
                    if (!huellasVistas.Add(huellaKey))
                    {
                        conteo.Repetidas++;
                        filasDuplicadas++;
                        continue;
                    }
                    conteo.Nuevas++;

                    var (nombreCompania, tankCode, fecha, validDate) = LeerClaveDia(fila);
                    if (validDate)
                    {
                        years.Add(fecha.Year);
                    }

                    // Reutilizar o crear Company
                    if (!companias.TryGetValue(nombreCompania, out var companyId))
                    {
                        var nueva = new Company { Name = nombreCompania };
                        _db.Companies.Add(nueva);
                        await _db.SaveChangesAsync();      // para obtener su Id
                        companyId = nueva.Id;
                        companias[nombreCompania] = companyId;
                    }

                    // Reutilizar o crear Tank ("Tanque" es obligatorio, ya validado antes de llegar aquí)
                    if (!tanques.TryGetValue(tankCode, out var tankId))
                    {
                        var nuevoTanque = new Tank { Name = tankCode };
                        _db.Tanks.Add(nuevoTanque);
                        await _db.SaveChangesAsync();      // para obtener su Id
                        tankId = nuevoTanque.Id;
                        tanques[tankCode] = tankId;
                    }

                    decimal? Dec(string columna) => LeerDecimal(fila, columna);
                    string Str(string columna) => LeerTexto(fila, columna);

                    // ── Operación diaria (una por empresa + tanque + fecha) ───────
                    var operationKey = (companyId, tankId, fecha);
                    var operacionFila = LeerOperacion(fila);
                    if (!operations.TryGetValue(operationKey, out var operation))
                    {
                        operacionFila.CompanyId = companyId;
                        operacionFila.TankId = tankId;
                        operacionFila.Date = fecha;
                        operations[operationKey] = operacionFila;
                    }
                    else
                    {
                        // Otra fila de la misma fecha: completar solo los campos que aún estén vacíos.
                        CompletarVacios(operation, operacionFila);
                    }

                    // ── Valores microbiológicos por punto de muestreo + fisicoquímicos ──
                    var measurement = LeerMedicion(fila);
                    var physicalChemistry = LeerFisicoquimico(fila);
                    var hasPhysicalChemistryData = TieneDatos(physicalChemistry);

                    if (TieneDatos(measurement) || hasPhysicalChemistryData)
                    {
                        rowMeasurements.Add((operationKey, measurement.Sampling_Point, measurement,
                            hasPhysicalChemistryData ? physicalChemistry : null));
                    }
                    filasInsertadas++;

                    // ── Acumular valores de meta / perfil de esta fila ────────────
                    // Las columnas de meta se repiten en cada fila del tanque; aquí solo
                    // se guardan para, tras el bucle, detectar los tramos de valores iguales.
                    if (validDate)
                    {
                        var periodo = DateOnly.FromDateTime(fecha);
                        var (aguaContractualMin, aguaContractualMax) = ParsearRangoAgua(Str("Agua Estimada Contractual (bls)"));
                        var capacidad = Dec("Capacidad Nominal (KBbls)");
                        var fluidoRaw = Str("Tipo de Fluido").Trim();
                        var fluido = string.IsNullOrWhiteSpace(fluidoRaw) ? null : fluidoRaw;

                        if (capacidad is not null || fluido is not null)
                        {
                            perfilTanque.TryGetValue(tankId, out var actualPerfil);
                            perfilTanque[tankId] = (capacidad ?? actualPerfil.Capacidad, fluido ?? actualPerfil.FluidType);
                        }

                        // Redondea a 4 decimales (misma escala que decimal(18,4) en BD). Sin esto,
                        // ruido de precisión al parsear el Excel (p. ej. 170.09659999999998 vs
                        // 170.0966) hace que dos filas con el mismo valor visible se comparen como
                        // distintas y se corte un TankTargetPeriod donde no hubo ningún cambio real.
                        static decimal? Redondear(decimal? valor) =>
                            valor.HasValue ? Math.Round(valor.Value, 4, MidpointRounding.AwayFromZero) : null;

                        void AcumularMeta(int scenarioId, decimal? aguaMin, decimal? aguaMax,
                            decimal? periodicidad, decimal? dosis, decimal? galones)
                        {
                            // Escenario sin ningún dato de meta en esta fila → no aporta al periodo.
                            if (aguaMin is null && aguaMax is null && periodicidad is null && dosis is null && galones is null)
                                return;

                            var clave = (companyId, tankId, scenarioId);
                            if (!metasPorClave.TryGetValue(clave, out var lista))
                                metasPorClave[clave] = lista = new List<(DateOnly, MetaValores)>();

                            lista.Add((periodo, new MetaValores(
                                Redondear(aguaMin), Redondear(aguaMax),
                                periodicidad.HasValue ? (int)Math.Round(periodicidad.Value) : null,
                                Redondear(dosis), Redondear(galones))));
                        }

                        AcumularMeta(escContractualId, aguaContractualMin, aguaContractualMax,
                            Dec("Periodicidad contractual (Baches/mes)"), Dec("Dosis Oferta Económica (ppm)"), Dec("Galones Estimados Mensuales"));

                        var aguaLineaBase = Dec("Agua Estimada Línea Base (bls)");
                        AcumularMeta(escLineaBaseId, aguaLineaBase, aguaLineaBase,
                            Dec("Periodicidad Línea Base"), Dec("Dosis Línea Base"), Dec("Galones Estimados Línea Base"));

                        var aguaActual = Dec("Agua Estimada Actual");
                        AcumularMeta(escActualId, aguaActual, aguaActual,
                            null, Dec("Dosis Actual"), Dec("Galones actuales"));
                    }

                }

                // ── Guardar operaciones → obtener Id ──────────────────────────
                if (operations.Count > 0)
                {
                    _db.TankDailyOperations.AddRange(operations.Values);
                    await _db.SaveChangesAsync();
                    _db.ChangeTracker.Clear();
                }

                // ── Resolver OperationId y deduplicar por (operación, punto de muestreo) ──
                var measurementsByKey = new Dictionary<(long OperationId, string SamplingPoint), Measurement>();
                var pendingPhysicalChemistries = new List<(Measurement Measurement, PhysicalChemistry PhysicalChemistry)>();

                foreach (var (operationKey, samplingPoint, measurement, physicalChemistry) in rowMeasurements)
                {
                    var operationId = operations[operationKey].Id;
                    var key = (operationId, samplingPoint);

                    if (!measurementsByKey.TryGetValue(key, out var existing))
                    {
                        measurement.OperationId = operationId;
                        measurementsByKey[key] = existing = measurement;
                    }
                    else
                    {
                        // Ya hay una medición para este punto de muestreo: completar los huecos (gana la primera fila).
                        CompletarVacios(existing, measurement);
                    }

                    if (physicalChemistry is not null)
                        pendingPhysicalChemistries.Add((existing, physicalChemistry));
                }

                // ── Guardar mediciones → obtener Id ──────────────────────────
                if (measurementsByKey.Count > 0)
                {
                    _db.Measurements.AddRange(measurementsByKey.Values);
                    await _db.SaveChangesAsync();
                }

                // ── Guardar fisicoquímicos con el MeasurementId ya generado ──
                if (pendingPhysicalChemistries.Count > 0)
                {
                    foreach (var (measurement, physicalChemistry) in pendingPhysicalChemistries)
                        physicalChemistry.MeasurementId = measurement.Id;
                    _db.PhysicalChemistries.AddRange(pendingPhysicalChemistries.Select(p => p.PhysicalChemistry));
                    await _db.SaveChangesAsync();
                }

                _db.ChangeTracker.Clear();
                _db.ChangeTracker.AutoDetectChangesEnabled = true;

                // ── Actualizar perfil físico del tanque (capacidad nominal, tipo de fluido) ──
                if (perfilTanque.Count > 0)
                {
                    var tanksAActualizar = await _db.Tanks
                        .Where(t => perfilTanque.Keys.Contains(t.Id))
                        .ToListAsync();
                    foreach (var tank in tanksAActualizar)
                    {
                        var (capacidad, fluido) = perfilTanque[tank.Id];
                        if (capacidad is not null) tank.NominalCapacity_bbl = capacidad;
                        if (fluido is not null) tank.FluidType = fluido;
                    }
                    await _db.SaveChangesAsync();
                }

                if (filasInsertadas > 0)
                {
                    // ── Rango de años del archivo ──────────────────────────────
                    // Lo consume GET api/tanks/years para el filtro de años del dashboard.
                    upload.DateRanges = System.Text.Json.JsonSerializer.Serialize(years.OrderBy(a => a).ToList());
                    _db.Uploads.Update(upload);
                    await _db.SaveChangesAsync();
                }
                else
                {
                    // Ninguna fila nueva (todo repetido): no dejar un Upload huérfano.
                    _db.Uploads.Remove(upload);
                    await _db.SaveChangesAsync();
                }

                // ── Armar los periodos de meta (TankTargetPeriod) ──────────────
                var periodosCreados = await GuardarPeriodosAsync(metasPorClave);

                var advertencias = conteoPorArchivo
                    .Where(kv => kv.Value.Repetidas > 0)
                    .Select(kv => new
                    {
                        archivo = kv.Key,
                        filasRepetidas = kv.Value.Repetidas,
                        filasCargadas = kv.Value.Nuevas,
                        mensaje = kv.Value.Nuevas == 0
                            ? $"Todas las filas de \"{kv.Key}\" ya venían repetidas; no se cargó ninguna."
                            : $"Se encontraron {kv.Value.Repetidas} fila(s) repetida(s) en \"{kv.Key}\" y se ignoraron. Se cargaron {kv.Value.Nuevas}."
                    })
                    .ToList();

                var mensajeGeneral = filasDuplicadas == 0
                    ? "OK"
                    : filasInsertadas == 0
                        ? "No se cargó ninguna fila: todas venían repetidas."
                        : $"Carga completada. Se ignoraron {filasDuplicadas} fila(s) repetida(s).";

                return Ok(new
                {
                    exito = true,
                    mensaje = mensajeGeneral,
                    loteId = filasInsertadas > 0 ? upload.LoteId : (Guid?)null,
                    uploadId = filasInsertadas > 0 ? upload.Id : (int?)null,
                    totalFilas = filasCombinadas.Count,
                    filasInsertadas,
                    filasDuplicadas,
                    periodosCreados,
                    advertencias
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { mensaje = "Error al procesar los archivos.", detalle = ex.Message });
            }
        }

        // POST api/LoadFile/actualizar  ("Actualización de datos" en el front)
        // Corrige días que ya están en la BD con UN Excel de la misma plantilla (misma validación
        // que "procesar"):
        //   - Cada fila se ubica por Origen + Tanque + Fecha_Análisis (el día) y, dentro del día,
        //     por Facilidad (punto de muestreo).
        //   - Las celdas con valor reemplazan lo guardado; las vacías no borran nada.
        //   - Si algún día del archivo no existe en la BD no se guarda nada: 422 con la lista de
        //     días (esos se cargan por "procesar").
        //   - En un día que sí existe, un punto de muestreo o un fisicoquímico que falte se agrega.
        //   - Metas (TankTargetPeriods) y perfil del tanque (capacidad, fluido) no se tocan.
        // Admin: se aplica en el acto (200), en una sola transacción.
        // Operador: NO se aplica. Se valida igual, el Excel queda guardado como solicitud
        // (DataChangeRequests), cada Admin activo recibe una notificación y se responde 202. Los
        // cambios se aplican cuando un Admin la aprueba (POST solicitudes/{id}/aprobar).
        [HttpPost("actualizar")]
        public async Task<IActionResult> Actualizar(List<IFormFile> archivos, CancellationToken cancellationToken)
        {
            if (archivos == null || archivos.Count == 0)
            {
                return BadRequest(new { mensaje = "No se recibió ningún archivo." });
            }
            if (archivos.Count > 1)
            {
                return BadRequest(new { mensaje = "Solo se permite un archivo por actualización." });
            }

            try
            {
                var preparada = await PrepararActualizacionAsync(archivos, cancellationToken);
                if (preparada.Error is not null)
                {
                    return preparada.Error;
                }

                if (User.IsInRole(RoleNames.Admin))
                {
                    await _db.SaveChangesAsync(cancellationToken);
                    return Ok(ResultadoActualizacion(preparada));
                }

                // Operador: los cambios preparados se descartan; solo se guarda la solicitud.
                _db.ChangeTracker.Clear();
                if (preparada.SinCambios)
                {
                    return Ok(ResultadoActualizacion(preparada));
                }

                var solicitudId = await CrearSolicitudAsync(archivos[0], preparada, cancellationToken);
                return Accepted(new
                {
                    exito = true,
                    pendienteAprobacion = true,
                    solicitudId,
                    mensaje = $"Solicitud enviada: el archivo modificaría {preparada.Modificados} registro(s) y agregaría {preparada.Agregados}. " +
                              "Los cambios se aplicarán cuando un administrador la apruebe; te avisaremos en la campana.",
                    totalFilas = preparada.TotalFilas,
                    diasRevisados = preparada.DiasRevisados,
                    registrosModificados = preparada.Modificados,
                    registrosAgregados = preparada.Agregados,
                    filasDuplicadas = preparada.FilasDuplicadas,
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { mensaje = "Error al actualizar los datos.", detalle = ex.Message });
            }
        }

        // ═══════════════════════════════════════════════════════
        // Solicitudes de actualización (las envía un Operador; las resuelve un Admin)
        // ═══════════════════════════════════════════════════════

        // GET api/LoadFile/solicitudes/5  (solo Admin)
        [HttpGet("solicitudes/{id:long}")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<ActionResult<SolicitudCambioDto>> GetSolicitud(long id, CancellationToken cancellationToken)
        {
            var solicitud = await _db.DataChangeRequests
                .AsNoTracking()
                .Where(r => r.Id == id)
                .Select(r => new SolicitudCambioDto
                {
                    Id = r.Id,
                    FileName = r.FileName,
                    Summary = r.Summary,
                    Status = r.Status,
                    RequestedAt = r.RequestedAt,
                    RequestedByName = r.RequestedBy.FirstName + " " + r.RequestedBy.LastName,
                    RequestedByEmail = r.RequestedBy.Email,
                    ReviewedAt = r.ReviewedAt,
                    ReviewedByName = r.ReviewedBy == null ? null : r.ReviewedBy.FirstName + " " + r.ReviewedBy.LastName,
                    ReviewComment = r.ReviewComment,
                })
                .FirstOrDefaultAsync(cancellationToken);

            return solicitud is null ? SolicitudNoEncontrada() : Ok(solicitud);
        }

        // GET api/LoadFile/solicitudes/5/archivo  (solo Admin): el Excel tal como lo envió el
        // Operador, para la vista previa de carga-datos.
        [HttpGet("solicitudes/{id:long}/archivo")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> GetArchivoSolicitud(long id, CancellationToken cancellationToken)
        {
            var archivo = await _db.DataChangeRequests
                .AsNoTracking()
                .Where(r => r.Id == id)
                .Select(r => new { r.FileName, r.FileContent })
                .FirstOrDefaultAsync(cancellationToken);

            return archivo is null
                ? SolicitudNoEncontrada()
                : File(archivo.FileContent, TipoXlsx, archivo.FileName);
        }

        // GET api/LoadFile/solicitudes/5/cambios  (solo Admin)
        // "Antes → después": qué cambiaría HOY el archivo de la solicitud, celda por celda (solo las
        // que cambian). Usa la misma preparación que aprobar, sobre los datos actuales, y no guarda
        // nada. 422 si el archivo ya no se puede aplicar (el mismo error que daría al aprobar).
        [HttpGet("solicitudes/{id:long}/cambios")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> GetCambiosSolicitud(long id, CancellationToken cancellationToken)
        {
            var solicitud = await _db.DataChangeRequests
                .AsNoTracking()
                .Where(r => r.Id == id)
                .Select(r => new { r.FileName, r.FileContent })
                .FirstOrDefaultAsync(cancellationToken);
            if (solicitud is null)
            {
                return SolicitudNoEncontrada();
            }

            try
            {
                var archivo = ArchivoGuardado(solicitud.FileName, solicitud.FileContent);
                var preparada = await PrepararActualizacionAsync([archivo], cancellationToken);
                if (preparada.Error is not null)
                {
                    return preparada.Error;
                }

                var cambios = await ListarCambiosAsync(cancellationToken);
                _db.ChangeTracker.Clear();   // solo se consultó: nada de esto se guarda

                return Ok(new CambiosSolicitudDto
                {
                    Total = cambios.Count,
                    Cambios = cambios.Take(MaxCambiosListados).ToList(),
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { mensaje = "Error al calcular los cambios de la solicitud.", detalle = ex.Message });
            }
        }

        // POST api/LoadFile/solicitudes/5/aprobar  (solo Admin)
        // Aplica el Excel con las mismas reglas de "actualizar", sobre los datos como estén ahora.
        // Datos, estado de la solicitud y notificaciones se guardan juntos: si algo falla no queda
        // nada a medias. Si el archivo ya no se puede aplicar (p. ej. 422) la solicitud sigue
        // pendiente y el Admin puede rechazarla. 409 si ya estaba resuelta.
        [HttpPost("solicitudes/{id:long}/aprobar")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> AprobarSolicitud(long id, CancellationToken cancellationToken)
        {
            var solicitud = await _db.DataChangeRequests.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
            if (solicitud is null)
            {
                return SolicitudNoEncontrada();
            }
            if (solicitud.Status != DataChangeRequestStatus.Pending)
            {
                return SolicitudYaResuelta(solicitud.Status);
            }

            try
            {
                var archivo = ArchivoGuardado(solicitud.FileName, solicitud.FileContent);
                var preparada = await PrepararActualizacionAsync([archivo], cancellationToken);
                if (preparada.Error is not null)
                {
                    return preparada.Error;
                }

                await ResolverSolicitudAsync(solicitud, DataChangeRequestStatus.Approved,
                    MensajeActualizacion(preparada), cancellationToken);
                await _db.SaveChangesAsync(cancellationToken);
                return Ok(ResultadoActualizacion(preparada));
            }
            catch (DbUpdateConcurrencyException)
            {
                return SolicitudYaResuelta(null);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { mensaje = "Error al aplicar la solicitud.", detalle = ex.Message });
            }
        }

        // POST api/LoadFile/solicitudes/5/rechazar  { "motivo": "..." }  (solo Admin)
        // No toca los datos. 409 si ya estaba resuelta.
        [HttpPost("solicitudes/{id:long}/rechazar")]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<IActionResult> RechazarSolicitud(
            long id,
            [FromBody] RechazoSolicitudDto request,
            CancellationToken cancellationToken)
        {
            var solicitud = await _db.DataChangeRequests.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
            if (solicitud is null)
            {
                return SolicitudNoEncontrada();
            }
            if (solicitud.Status != DataChangeRequestStatus.Pending)
            {
                return SolicitudYaResuelta(solicitud.Status);
            }

            var motivo = string.IsNullOrWhiteSpace(request.Motivo) ? null : request.Motivo.Trim();
            await ResolverSolicitudAsync(solicitud, DataChangeRequestStatus.Rejected, motivo, cancellationToken);
            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return SolicitudYaResuelta(null);
            }

            return Ok(new { exito = true, mensaje = "Solicitud rechazada. No se aplicó ningún cambio." });
        }

        // Lee, valida y aplica el archivo de actualización sobre las entidades de la BD SIN
        // guardar: los cambios quedan en el ChangeTracker. Quien llama decide si los guarda
        // (SaveChanges) o los descarta (ChangeTracker.Clear). Error != null → responder eso.
        private async Task<ActualizacionPreparada> PrepararActualizacionAsync(
            List<IFormFile> archivos, CancellationToken cancellationToken)
        {
            var (errores, filas) = LeerYValidar(archivos);
            if (errores.Any())
            {
                return new ActualizacionPreparada(ErroresDeValidacion(errores));
            }

            // 1. Agrupar el archivo por día y punto de muestreo con las mismas reglas de la
            //    carga: filas idénticas se ignoran; la primera fila gana y las siguientes
            //    completan lo que siga vacío.
            var dias = new Dictionary<(string Compania, string Tanque, DateTime Fecha), DiaArchivo>();
            var huellasVistas = new HashSet<string>();
            var filasDuplicadas = 0;

            foreach (var fila in filas)
            {
                if (!huellasVistas.Add(RowFingerprint.Key(RowFingerprint.Compute(fila))))
                {
                    filasDuplicadas++;
                    continue;
                }

                var (compania, tanque, fecha, _) = LeerClaveDia(fila);
                var operacion = LeerOperacion(fila);
                if (!dias.TryGetValue((compania, tanque, fecha), out var dia))
                {
                    dias[(compania, tanque, fecha)] = dia =
                        new DiaArchivo(fila.GetValueOrDefault("archivoOrigen") ?? "(desconocido)", operacion);
                }
                else
                {
                    CompletarVacios(dia.Operacion, operacion);
                }

                var medicion = LeerMedicion(fila);
                var fisicoquimico = LeerFisicoquimico(fila);
                var tieneFisicoquimico = TieneDatos(fisicoquimico);
                if (!TieneDatos(medicion) && !tieneFisicoquimico) continue;

                if (!dia.Puntos.TryGetValue(medicion.Sampling_Point, out var punto))
                    dia.Puntos[medicion.Sampling_Point] = punto = new PuntoArchivo(medicion);
                else
                    CompletarVacios(punto.Medicion, medicion);

                if (tieneFisicoquimico) punto.Fisicoquimicos.Add(fisicoquimico);
            }

            if (dias.Count == 0)
            {
                return new ActualizacionPreparada(UnprocessableEntity(new ProcesarArchivosResultadoDto
                {
                    Exito = false,
                    Mensaje = "El archivo no trae filas para actualizar.",
                }));
            }

            // 2. Traer de la BD los días del archivo con sus mediciones y fisicoquímicos.
            var companias = await _db.Companies.AsNoTracking().ToDictionaryAsync(c => c.Name, c => c.Id, cancellationToken);
            var tanques = await _db.Tanks.AsNoTracking().ToDictionaryAsync(t => t.Name, t => t.Id, cancellationToken);

            var tankIds = dias.Keys
                .Where(k => tanques.ContainsKey(k.Tanque))
                .Select(k => tanques[k.Tanque])
                .Distinct()
                .ToList();
            var desde = dias.Keys.Min(k => k.Fecha);
            var hasta = dias.Keys.Max(k => k.Fecha);

            var operacionesBd = (await _db.TankDailyOperations
                    .Include(o => o.Measurements)
                    .Where(o => tankIds.Contains(o.TankId) && o.Date >= desde && o.Date <= hasta)
                    .ToListAsync(cancellationToken))
                .ToDictionary(o => (o.CompanyId, o.TankId, o.Date));

            // Mismo filtro que las operaciones; en orden de carga para emparejarlos por posición.
            var fisicoquimicosBd = (await _db.PhysicalChemistries
                    .Where(p => tankIds.Contains(p.Measurement!.Operation!.TankId)
                                && p.Measurement.Operation.Date >= desde
                                && p.Measurement.Operation.Date <= hasta)
                    .OrderBy(p => p.Id)
                    .ToListAsync(cancellationToken))
                .ToLookup(p => p.MeasurementId);

            TankDailyOperation? Buscar((string Compania, string Tanque, DateTime Fecha) clave) =>
                companias.TryGetValue(clave.Compania, out var companyId)
                && tanques.TryGetValue(clave.Tanque, out var tankId)
                && operacionesBd.TryGetValue((companyId, tankId, clave.Fecha), out var encontrada)
                    ? encontrada
                    : null;

            var faltantes = dias.Where(d => Buscar(d.Key) is null).ToList();
            if (faltantes.Any())
            {
                return new ActualizacionPreparada(UnprocessableEntity(new ProcesarArchivosResultadoDto
                {
                    Exito = false,
                    Mensaje = $"{faltantes.Count} día(s) del archivo no existen en la base de datos y no se actualizó nada. " +
                              "Cárguelos como datos nuevos o revise Origen, Tanque y Fecha_Análisis.",
                    Errores = faltantes.Select(d => new ErrorArchivoDto
                    {
                        Archivo = d.Value.Archivo,
                        Columna = "Fecha_Análisis",
                        Motivo = "No hay datos cargados para este origen, tanque y fecha.",
                        ValorEncontrado = $"{d.Key.Compania} / {d.Key.Tanque} / {d.Key.Fecha.ToString("dd/MM/yyyy", CulturaDatos)}",
                    }).ToList(),
                }));
            }

            // 3. Aplicar el archivo sobre lo guardado.
            foreach (var (clave, dia) in dias)
            {
                var operacion = Buscar(clave)!;
                AplicarValores(operacion, dia.Operacion);

                foreach (var punto in dia.Puntos.Values)
                {
                    // Sin distinguir mayúsculas, igual que el índice único de la BD.
                    var medicion = operacion.Measurements.FirstOrDefault(m =>
                        string.Equals(m.Sampling_Point, punto.Medicion.Sampling_Point, StringComparison.OrdinalIgnoreCase));
                    if (medicion is null)
                    {
                        // Punto de muestreo que no se había cargado para este día.
                        medicion = punto.Medicion;
                        operacion.Measurements.Add(medicion);
                    }
                    else
                    {
                        AplicarValores(medicion, punto.Medicion);
                    }

                    // Un mismo punto y día puede tener varios fisicoquímicos (varias filas en el
                    // Excel): el k-ésimo del archivo corrige el k-ésimo guardado; los que
                    // sobren se agregan.
                    var actuales = fisicoquimicosBd[medicion.Id].ToList();
                    for (var i = 0; i < punto.Fisicoquimicos.Count; i++)
                    {
                        if (i < actuales.Count)
                        {
                            AplicarValores(actuales[i], punto.Fisicoquimicos[i]);
                        }
                        else
                        {
                            punto.Fisicoquimicos[i].Measurement = medicion;
                            _db.PhysicalChemistries.Add(punto.Fisicoquimicos[i]);
                        }
                    }
                }
            }

            // 4. Contar lo que cambiaría. EF solo marca como modificado el registro en el que algo
            //    cambió.
            _db.ChangeTracker.DetectChanges();
            var cambios = _db.ChangeTracker.Entries().ToList();
            return new ActualizacionPreparada(
                Error: null,
                TotalFilas: filas.Count,
                DiasRevisados: dias.Count,
                Modificados: cambios.Count(e => e.State == EntityState.Modified),
                Agregados: cambios.Count(e => e.State == EntityState.Added),
                FilasDuplicadas: filasDuplicadas);
        }

        private static string MensajeActualizacion(ActualizacionPreparada preparada) => preparada.SinCambios
            ? "El archivo no trae cambios: los datos ya coincidían con la base de datos."
            : $"Actualización completada: {preparada.Modificados} registro(s) modificado(s) y {preparada.Agregados} agregado(s).";

        private static object ResultadoActualizacion(ActualizacionPreparada preparada) => new
        {
            exito = true,
            mensaje = MensajeActualizacion(preparada),
            totalFilas = preparada.TotalFilas,
            diasRevisados = preparada.DiasRevisados,
            registrosModificados = preparada.Modificados,
            registrosAgregados = preparada.Agregados,
            filasDuplicadas = preparada.FilasDuplicadas,
        };

        // Guarda el Excel como solicitud pendiente y le avisa a cada Admin activo.
        private async Task<long> CrearSolicitudAsync(
            IFormFile archivo, ActualizacionPreparada preparada, CancellationToken cancellationToken)
        {
            var solicitanteId = User.GetUserId()
                ?? throw new InvalidOperationException("La sesión no trae el id del usuario.");
            var solicitante = await _db.Users
                .AsNoTracking()
                .Where(u => u.Id == solicitanteId)
                .Select(u => u.FirstName + " " + u.LastName)
                .FirstAsync(cancellationToken);

            using var contenido = new MemoryStream();
            await archivo.CopyToAsync(contenido, cancellationToken);

            var ahora = DateTime.UtcNow;
            var nombreArchivo = Recortar(Path.GetFileName(archivo.FileName), 260);
            var solicitud = new DataChangeRequest
            {
                RequestedByUserId = solicitanteId,
                RequestedAt = ahora,
                FileName = nombreArchivo,
                FileContent = contenido.ToArray(),
                Summary = $"{preparada.Modificados} registro(s) a modificar y {preparada.Agregados} a agregar.",
            };
            _db.DataChangeRequests.Add(solicitud);

            var mensaje = Recortar($"{solicitante} solicitó actualizar datos con el archivo \"{nombreArchivo}\".", 500);
            var adminIds = await _db.Users
                .AsNoTracking()
                .Where(u => u.IsActive && u.Role.Name == RoleNames.Admin)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);
            foreach (var adminId in adminIds)
            {
                _db.Notifications.Add(new Notification
                {
                    UserId = adminId,
                    Message = mensaje,
                    CreatedAt = ahora,
                    DataChangeRequest = solicitud,
                });
            }

            await _db.SaveChangesAsync(cancellationToken);
            return solicitud.Id;
        }

        // Marca la solicitud como aprobada o rechazada por el Admin de la sesión. Sus notificaciones
        // quedan leídas para todos los Admin (ya no hay nada que revisar) y el Operador que la envió
        // recibe una nueva con el resultado. No guarda.
        // comentario: al aprobar, el resultado de aplicar el archivo; al rechazar, el motivo.
        private async Task ResolverSolicitudAsync(
            DataChangeRequest solicitud, string estado, string? comentario, CancellationToken cancellationToken)
        {
            var ahora = DateTime.UtcNow;
            var revisorId = User.GetUserId();
            solicitud.Status = estado;
            solicitud.ReviewedByUserId = revisorId;
            solicitud.ReviewedAt = ahora;
            solicitud.ReviewComment = comentario is null ? null : Recortar(comentario, 500);

            // Antes de agregar la del Operador: esta consulta solo ve lo que ya está en la BD.
            var sinLeer = await _db.Notifications
                .Where(n => n.DataChangeRequestId == solicitud.Id && n.ReadAt == null)
                .ToListAsync(cancellationToken);
            foreach (var notificacion in sinLeer)
            {
                notificacion.ReadAt = ahora;
            }

            var revisor = await _db.Users
                .AsNoTracking()
                .Where(u => u.Id == revisorId)
                .Select(u => u.FirstName + " " + u.LastName)
                .FirstOrDefaultAsync(cancellationToken) ?? "Un administrador";
            var aviso = estado == DataChangeRequestStatus.Approved
                ? $"{revisor} aprobó tu actualización de datos (\"{solicitud.FileName}\"). {comentario}"
                : $"{revisor} rechazó tu actualización de datos (\"{solicitud.FileName}\"). " +
                  (comentario is null ? "No se aplicó ningún cambio." : $"Motivo: {comentario}");
            _db.Notifications.Add(new Notification
            {
                UserId = solicitud.RequestedByUserId,
                Message = Recortar(aviso, 500),
                CreatedAt = ahora,
                DataChangeRequestId = solicitud.Id,
            });
        }

        // Excel guardado en una solicitud, como si llegara en la petición (para LeerYValidar).
        private static FormFile ArchivoGuardado(string nombre, byte[] contenido)
        {
            var stream = new MemoryStream(contenido, writable: false);
            return new FormFile(stream, 0, stream.Length, "archivos", nombre);
        }

        // Lo que dejó PrepararActualizacionAsync en el ChangeTracker, celda por celda: en lo
        // modificado, cada campo que cambió (antes → después); en lo agregado (punto de muestreo o
        // fisicoquímico nuevo), cada campo con valor.
        private async Task<List<CambioDto>> ListarCambiosAsync(CancellationToken cancellationToken)
        {
            var companias = await _db.Companies.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
            var tanques = await _db.Tanks.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);

            var cambios = new List<(CambioDto Cambio, DateTime Fecha, int Orden)>();
            foreach (var entrada in _db.ChangeTracker.Entries())
            {
                if (entrada.State is not (EntityState.Modified or EntityState.Added)) continue;

                var (operacion, punto) = entrada.Entity switch
                {
                    TankDailyOperation o => (o, string.Empty),
                    Measurement m => (m.Operation, m.Sampling_Point),
                    PhysicalChemistry p => (p.Measurement?.Operation, p.Measurement?.Sampling_Point ?? string.Empty),
                    _ => (null, string.Empty),
                };
                if (operacion is null) continue;

                var agregado = entrada.State == EntityState.Added;
                foreach (var propiedad in entrada.Properties)
                {
                    if (!ColumnasPorCampo.TryGetValue((entrada.Metadata.ClrType, propiedad.Metadata.Name), out var columna)) continue;
                    if (!agregado && !propiedad.IsModified) continue;

                    var despues = TextoCelda(propiedad.CurrentValue);
                    if (agregado && despues is null) continue;

                    cambios.Add((new CambioDto
                    {
                        Origen = companias.GetValueOrDefault(operacion.CompanyId, string.Empty),
                        Tanque = tanques.GetValueOrDefault(operacion.TankId, string.Empty),
                        Fecha = operacion.Date.ToString("dd/MM/yyyy", CulturaDatos),
                        Punto = punto,
                        Campo = columna.Nombre,
                        Antes = agregado ? null : TextoCelda(propiedad.OriginalValue),
                        Despues = despues,
                        Agregado = agregado,
                    }, operacion.Date, columna.Orden));
                }
            }

            return cambios
                .OrderBy(c => c.Cambio.Tanque)
                .ThenBy(c => c.Fecha)
                .ThenBy(c => c.Cambio.Origen)
                .ThenBy(c => c.Cambio.Punto)
                .ThenBy(c => c.Orden)
                .Select(c => c.Cambio)
                .ToList();
        }

        // Valor de una celda como lo muestra el Excel en Colombia: "1.250,5", "12/03/2026".
        private static string? TextoCelda(object? valor) => valor switch
        {
            null => null,
            string texto => string.IsNullOrWhiteSpace(texto) ? null : texto,
            decimal numero => numero.ToString("#,##0.####", CulturaDatos),
            DateTime fecha => fecha.ToString("dd/MM/yyyy", CulturaDatos),
            _ => Convert.ToString(valor, CulturaDatos),
        };

        private const int MaxCambiosListados = 5000;

        // Campo de la BD → columna del Excel, en el orden de la plantilla, para el "antes → después".
        // Debe coincidir con LeerOperacion / LeerMedicion / LeerFisicoquimico. "Facilidad" no está:
        // va en la columna Punto.
        private static readonly Dictionary<(Type Tipo, string Campo), (string Nombre, int Orden)> ColumnasPorCampo =
            new (Type Tipo, string Campo, string Nombre)[]
            {
                (typeof(TankDailyOperation), nameof(TankDailyOperation.Station), "Estacion"),
                (typeof(TankDailyOperation), nameof(TankDailyOperation.Injection_date), "Fecha_Inyección"),
                (typeof(TankDailyOperation), nameof(TankDailyOperation.Last_Biocida_Injection), "Última inyección Biocida (ppm)"),
                (typeof(TankDailyOperation), nameof(TankDailyOperation.Scheduled_Dose), "Dosis Programada (ppm)"),
                (typeof(TankDailyOperation), nameof(TankDailyOperation.Actual_Injected_Dose), "Dosis Real Inyectada (ppm)"),
                (typeof(TankDailyOperation), nameof(TankDailyOperation.Programmed_volume), "Volumen Programado (Gls)"),
                (typeof(TankDailyOperation), nameof(TankDailyOperation.Real_Volume), "Volumen Real Inyectado (Gls)"),
                (typeof(TankDailyOperation), nameof(TankDailyOperation.GSV_bls), "GSV (bls)"),
                (typeof(TankDailyOperation), nameof(TankDailyOperation.API), "API a 60°"),
                (typeof(TankDailyOperation), nameof(TankDailyOperation.Estimated_FWV), "FWV Estimado (bls)"),
                (typeof(TankDailyOperation), nameof(TankDailyOperation.Reported_FWV), "FWV Reportado (bls)"),
                (typeof(TankDailyOperation), nameof(TankDailyOperation.Calculated_FWV), "FWV Calculado (bls)"),
                (typeof(TankDailyOperation), nameof(TankDailyOperation.Increased_FWV), "FWV Incrementada"),
                (typeof(Measurement), nameof(Measurement.Standard_Sampling_Type), "Tipo_Muestreo"),
                (typeof(Measurement), nameof(Measurement.BSR_planct), "BSR (bact/ml)"),
                (typeof(Measurement), nameof(Measurement.BPA_planct), "BPA (bact/ml)"),
                (typeof(Measurement), nameof(Measurement.BHT_planct), "BHT (bact/ml)"),
                (typeof(Measurement), nameof(Measurement.BAnT_planct), "BAnT (bact/ml)"),
                (typeof(Measurement), nameof(Measurement.Biocida_percent), "Residual Biocida (%)"),
                (typeof(Measurement), nameof(Measurement.THPS_percent), "Residual THPS (%)"),
                (typeof(Measurement), nameof(Measurement.Residual_THPS), "Residual THPS (ppm)"),
                (typeof(PhysicalChemistry), nameof(PhysicalChemistry.Temperature_C), "Temperatura (°C)"),
                (typeof(PhysicalChemistry), nameof(PhysicalChemistry.H2S_mgL), "Sulfuros (mg/L)"),
                (typeof(PhysicalChemistry), nameof(PhysicalChemistry.pH), "pH"),
                (typeof(PhysicalChemistry), nameof(PhysicalChemistry.Conductivity_uScm), "Conductividad (µS/cm)"),
                (typeof(PhysicalChemistry), nameof(PhysicalChemistry.Alkalinity_mgL), "Alcalinidad (CaCO3)"),
                (typeof(PhysicalChemistry), nameof(PhysicalChemistry.calcium_mgL), "Calcio Total (mg/L)"),
                (typeof(PhysicalChemistry), nameof(PhysicalChemistry.BSW_percent), "BSW (%)"),
                (typeof(PhysicalChemistry), nameof(PhysicalChemistry.General_Corrosion_Rate_ppm), "Vel_Corrosión_Generalizada"),
                (typeof(PhysicalChemistry), nameof(PhysicalChemistry.Maximum_Sting_Speed_ppm), "Vel_Picadura_Máxima"),
                (typeof(PhysicalChemistry), nameof(PhysicalChemistry.electrochemical_corrosion_rate), "Vel_Corrosión_Electroquímica"),
            }
            .Select((c, orden) => (c.Tipo, c.Campo, c.Nombre, orden))
            .ToDictionary(c => (c.Tipo, c.Campo), c => (c.Nombre, c.orden));

        private const string TipoXlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        private ObjectResult SolicitudNoEncontrada() =>
            Problem(statusCode: StatusCodes.Status404NotFound, title: "Solicitud no encontrada.");

        // estado null = la resolvió otro Admin mientras esta petición la aplicaba.
        private ObjectResult SolicitudYaResuelta(string? estado) =>
            Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: estado is null
                    ? "Otro administrador acaba de resolver esta solicitud."
                    : $"La solicitud ya fue {estado.ToLowerInvariant()}.");

        private static string Recortar(string texto, int maximo) =>
            texto.Length <= maximo ? texto : texto[..maximo];

        // Lee y valida todos los Excel. Si algún archivo trae errores no se guarda nada (el
        // llamador responde 422 con la lista completa). Cada fila válida queda marcada con su
        // archivo en "archivoOrigen".
        private (List<ErrorArchivoDto> Errores, List<Dictionary<string, string>> Filas) LeerYValidar(List<IFormFile> archivos)
        {
            var errores = new List<ErrorArchivoDto>();
            var filasCombinadas = new List<Dictionary<string, string>>();

            foreach (var archivo in archivos)
            {
                if (archivo.Length == 0)
                {
                    errores.Add(new ErrorArchivoDto { Archivo = archivo.FileName, Motivo = "El archivo está vacío." });
                    continue;
                }

                var extension = Path.GetExtension(archivo.FileName).ToLowerInvariant();
                if (extension != ".xlsx")
                {
                    errores.Add(new ErrorArchivoDto { Archivo = archivo.FileName, Motivo = "El archivo debe ser un Excel (.xlsx)." });
                    continue;
                }

                List<string> encabezados;
                List<Dictionary<string, string>> filas;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    using var stream = archivo.OpenReadStream();
                    (encabezados, filas) = _fileReaderService.LeerExcel(stream);
                    Console.WriteLine($"LeerExcel: {sw.ElapsedMilliseconds} ms");
                }
                catch (Exception ex)
                {
                    errores.Add(new ErrorArchivoDto { Archivo = archivo.FileName, Motivo = $"No se pudo leer el archivo: {ex.Message}" });
                    continue;
                }
                sw.Restart();
                var resultado = _validadorService.Validar(encabezados, filas);
                Console.WriteLine($"Validar: {sw.ElapsedMilliseconds} ms");

                if (resultado.ColumnasFaltantes.Any())
                {
                    foreach (var columna in resultado.ColumnasFaltantes)
                    {
                        errores.Add(new ErrorArchivoDto { Archivo = archivo.FileName, Columna = columna, Motivo = "Columna obligatoria faltante." });
                    }
                    continue;
                }

                if (!resultado.Valido)
                {
                    foreach (var error in resultado.Errores)
                    {
                        errores.Add(new ErrorArchivoDto
                        {
                            Archivo = archivo.FileName,
                            Fila = error.Fila,
                            Columna = error.Columna,
                            Motivo = error.Motivo,
                            ValorEncontrado = error.ValorEncontrado,
                        });
                    }
                    continue;
                }

                foreach (var fila in resultado.FilasValidas)
                {
                    fila["archivoOrigen"] = archivo.FileName;
                    filasCombinadas.Add(fila);
                }
            }

            return (errores, filasCombinadas);
        }

        private UnprocessableEntityObjectResult ErroresDeValidacion(List<ErrorArchivoDto> errores) =>
            UnprocessableEntity(new ProcesarArchivosResultadoDto
            {
                Exito = false,
                Mensaje = $"Se encontraron {errores.Count} error(es) de validación. Corrija los archivos e inténtelo de nuevo.",
                Errores = errores,
            });

        // ═══════════════════════════════════════════════════════
        // Lectura de una fila ya validada. La comparten "procesar" y "actualizar": el mapeo
        // columna del Excel → campo de la BD vive solo aquí.
        // ═══════════════════════════════════════════════════════

        private static decimal? LeerDecimal(Dictionary<string, string> fila, string columna) =>
            decimal.TryParse(fila.GetValueOrDefault(columna), NumberStyles.Any, CulturaDatos, out var numero) ? numero : null;

        private static DateTime? LeerFecha(Dictionary<string, string> fila, string columna) =>
            DateTime.TryParse(fila.GetValueOrDefault(columna), CulturaDatos, DateTimeStyles.None, out var valor) ? valor : null;

        private static string LeerTexto(Dictionary<string, string> fila, string columna) =>
            fila.GetValueOrDefault(columna) ?? string.Empty;

        // Clave natural del día: Origen (empresa) + Tanque + Fecha_Análisis.
        private static (string Compania, string Tanque, DateTime Fecha, bool FechaValida) LeerClaveDia(Dictionary<string, string> fila)
        {
            var origen = fila.GetValueOrDefault("Origen");
            var compania = string.IsNullOrWhiteSpace(origen) ? "Sin origen" : origen.Trim();
            var tanque = fila.GetValueOrDefault("Tanque") ?? string.Empty;
            var fechaValida = DateTime.TryParse(fila.GetValueOrDefault("Fecha_Análisis"), CulturaDatos, DateTimeStyles.None, out var fecha);
            return (compania, tanque, fecha, fechaValida);
        }

        // Datos operativos del día, sin CompanyId/TankId/Date (los pone quien la usa).
        private static TankDailyOperation LeerOperacion(Dictionary<string, string> fila) => new()
        {
            Station = LeerTexto(fila, "Estacion").Trim(),
            Injection_date = LeerFecha(fila, "Fecha_Inyección"),
            Last_Biocida_Injection = LeerDecimal(fila, "Última inyección Biocida (ppm)"),
            Scheduled_Dose = LeerDecimal(fila, "Dosis Programada (ppm)"),
            Actual_Injected_Dose = LeerDecimal(fila, "Dosis Real Inyectada (ppm)"),
            Programmed_volume = LeerDecimal(fila, "Volumen Programado (Gls)"),
            Real_Volume = LeerDecimal(fila, "Volumen Real Inyectado (Gls)"),
            GSV_bls = LeerDecimal(fila, "GSV (bls)"),
            API = LeerDecimal(fila, "API a 60°"),
            Estimated_FWV = LeerDecimal(fila, "FWV Estimado (bls)"),
            Reported_FWV = LeerDecimal(fila, "FWV Reportado (bls)"),
            Calculated_FWV = LeerDecimal(fila, "FWV Calculado (bls)"),
            Increased_FWV = LeerDecimal(fila, "FWV Incrementada"),
        };

        // Valores microbiológicos de un punto de muestreo, sin OperationId.
        private static Measurement LeerMedicion(Dictionary<string, string> fila) => new()
        {
            Sampling_Point = LeerTexto(fila, "Facilidad").Trim(),
            Standard_Sampling_Type = LeerTexto(fila, "Tipo_Muestreo"),
            BSR_planct = LeerDecimal(fila, "BSR (bact/ml)"),
            BPA_planct = LeerDecimal(fila, "BPA (bact/ml)"),
            BHT_planct = LeerDecimal(fila, "BHT (bact/ml)"),
            BAnT_planct = LeerDecimal(fila, "BAnT (bact/ml)"),
            Biocida_percent = LeerDecimal(fila, "Residual Biocida (%)"),
            THPS_percent = LeerDecimal(fila, "Residual THPS (%)"),
            Residual_THPS = LeerDecimal(fila, "Residual THPS (ppm)"),
        };

        // Fisicoquímico de la fila, sin MeasurementId.
        private static PhysicalChemistry LeerFisicoquimico(Dictionary<string, string> fila) => new()
        {
            Temperature_C = LeerDecimal(fila, "Temperatura (°C)"),
            H2S_mgL = LeerDecimal(fila, "Sulfuros (mg/L)"),
            pH = LeerDecimal(fila, "pH"),
            Conductivity_uScm = LeerDecimal(fila, "Conductividad (µS/cm)"),
            Alkalinity_mgL = LeerDecimal(fila, "Alcalinidad (CaCO3)"),
            calcium_mgL = LeerDecimal(fila, "Calcio Total (mg/L)"),
            BSW_percent = LeerDecimal(fila, "BSW (%)"),
            General_Corrosion_Rate_ppm = LeerDecimal(fila, "Vel_Corrosión_Generalizada"),
            Maximum_Sting_Speed_ppm = LeerDecimal(fila, "Vel_Picadura_Máxima"),
            electrochemical_corrosion_rate = LeerDecimal(fila, "Vel_Corrosión_Electroquímica"),
        };

        private static bool TieneDatos(Measurement m) =>
            m.Sampling_Point.Length > 0 || m.Standard_Sampling_Type.Length > 0 ||
            m.BSR_planct != null || m.BPA_planct != null || m.BHT_planct != null || m.BAnT_planct != null ||
            m.Biocida_percent != null || m.THPS_percent != null || m.Residual_THPS != null;

        private static bool TieneDatos(PhysicalChemistry p) =>
            p.Temperature_C != null || p.H2S_mgL != null || p.pH != null ||
            p.Conductivity_uScm != null || p.Alkalinity_mgL != null || p.calcium_mgL != null ||
            p.BSW_percent != null || p.General_Corrosion_Rate_ppm != null || p.Maximum_Sting_Speed_ppm != null ||
            p.electrochemical_corrosion_rate != null;

        // Otra fila del mismo día / punto: completa solo lo que siga vacío (gana la primera fila).
        private static void CompletarVacios(TankDailyOperation destino, TankDailyOperation origen)
        {
            if (string.IsNullOrEmpty(destino.Station)) destino.Station = origen.Station;
            destino.Injection_date ??= origen.Injection_date;
            destino.Last_Biocida_Injection ??= origen.Last_Biocida_Injection;
            destino.Scheduled_Dose ??= origen.Scheduled_Dose;
            destino.Actual_Injected_Dose ??= origen.Actual_Injected_Dose;
            destino.Programmed_volume ??= origen.Programmed_volume;
            destino.Real_Volume ??= origen.Real_Volume;
            destino.GSV_bls ??= origen.GSV_bls;
            destino.API ??= origen.API;
            destino.Estimated_FWV ??= origen.Estimated_FWV;
            destino.Reported_FWV ??= origen.Reported_FWV;
            destino.Calculated_FWV ??= origen.Calculated_FWV;
            destino.Increased_FWV ??= origen.Increased_FWV;
        }

        private static void CompletarVacios(Measurement destino, Measurement origen)
        {
            destino.BSR_planct ??= origen.BSR_planct;
            destino.BPA_planct ??= origen.BPA_planct;
            destino.BHT_planct ??= origen.BHT_planct;
            destino.BAnT_planct ??= origen.BAnT_planct;
            destino.Biocida_percent ??= origen.Biocida_percent;
            destino.THPS_percent ??= origen.THPS_percent;
            destino.Residual_THPS ??= origen.Residual_THPS;
            if (string.IsNullOrEmpty(destino.Standard_Sampling_Type))
                destino.Standard_Sampling_Type = origen.Standard_Sampling_Type;
        }

        // Actualización: cada valor del archivo reemplaza el guardado; una celda vacía no borra nada.
        private static void AplicarValores(TankDailyOperation destino, TankDailyOperation origen)
        {
            if (!string.IsNullOrEmpty(origen.Station)) destino.Station = origen.Station;
            destino.Injection_date = origen.Injection_date ?? destino.Injection_date;
            destino.Last_Biocida_Injection = A4Decimales(origen.Last_Biocida_Injection) ?? destino.Last_Biocida_Injection;
            destino.Scheduled_Dose = A4Decimales(origen.Scheduled_Dose) ?? destino.Scheduled_Dose;
            destino.Actual_Injected_Dose = A4Decimales(origen.Actual_Injected_Dose) ?? destino.Actual_Injected_Dose;
            destino.Programmed_volume = A4Decimales(origen.Programmed_volume) ?? destino.Programmed_volume;
            destino.Real_Volume = A4Decimales(origen.Real_Volume) ?? destino.Real_Volume;
            destino.GSV_bls = A4Decimales(origen.GSV_bls) ?? destino.GSV_bls;
            destino.API = A4Decimales(origen.API) ?? destino.API;
            destino.Estimated_FWV = A4Decimales(origen.Estimated_FWV) ?? destino.Estimated_FWV;
            destino.Reported_FWV = A4Decimales(origen.Reported_FWV) ?? destino.Reported_FWV;
            destino.Calculated_FWV = A4Decimales(origen.Calculated_FWV) ?? destino.Calculated_FWV;
            destino.Increased_FWV = A4Decimales(origen.Increased_FWV) ?? destino.Increased_FWV;
        }

        private static void AplicarValores(Measurement destino, Measurement origen)
        {
            if (!string.IsNullOrEmpty(origen.Standard_Sampling_Type)) destino.Standard_Sampling_Type = origen.Standard_Sampling_Type;
            destino.BSR_planct = A4Decimales(origen.BSR_planct) ?? destino.BSR_planct;
            destino.BPA_planct = A4Decimales(origen.BPA_planct) ?? destino.BPA_planct;
            destino.BHT_planct = A4Decimales(origen.BHT_planct) ?? destino.BHT_planct;
            destino.BAnT_planct = A4Decimales(origen.BAnT_planct) ?? destino.BAnT_planct;
            destino.Biocida_percent = A4Decimales(origen.Biocida_percent) ?? destino.Biocida_percent;
            destino.THPS_percent = A4Decimales(origen.THPS_percent) ?? destino.THPS_percent;
            destino.Residual_THPS = A4Decimales(origen.Residual_THPS) ?? destino.Residual_THPS;
        }

        private static void AplicarValores(PhysicalChemistry destino, PhysicalChemistry origen)
        {
            destino.Temperature_C = A4Decimales(origen.Temperature_C) ?? destino.Temperature_C;
            destino.H2S_mgL = A4Decimales(origen.H2S_mgL) ?? destino.H2S_mgL;
            destino.pH = A4Decimales(origen.pH) ?? destino.pH;
            destino.Conductivity_uScm = A4Decimales(origen.Conductivity_uScm) ?? destino.Conductivity_uScm;
            destino.Alkalinity_mgL = A4Decimales(origen.Alkalinity_mgL) ?? destino.Alkalinity_mgL;
            destino.calcium_mgL = A4Decimales(origen.calcium_mgL) ?? destino.calcium_mgL;
            destino.BSW_percent = A4Decimales(origen.BSW_percent) ?? destino.BSW_percent;
            destino.General_Corrosion_Rate_ppm = A4Decimales(origen.General_Corrosion_Rate_ppm) ?? destino.General_Corrosion_Rate_ppm;
            destino.Maximum_Sting_Speed_ppm = A4Decimales(origen.Maximum_Sting_Speed_ppm) ?? destino.Maximum_Sting_Speed_ppm;
            destino.electrochemical_corrosion_rate = A4Decimales(origen.electrochemical_corrosion_rate) ?? destino.electrochemical_corrosion_rate;
        }

        // Escala de decimal(18,4) en la BD. Sin redondear, el ruido de precisión del Excel
        // (170.09659999999998 vs 170.0966) contaría como un cambio que no existe.
        private static decimal? A4Decimales(decimal? valor) =>
            valor.HasValue ? Math.Round(valor.Value, 4, MidpointRounding.AwayFromZero) : null;

        // Resultado de PrepararActualizacionAsync: los cambios quedan en el ChangeTracker sin guardar.
        private sealed record ActualizacionPreparada(
            IActionResult? Error,
            int TotalFilas = 0,
            int DiasRevisados = 0,
            int Modificados = 0,
            int Agregados = 0,
            int FilasDuplicadas = 0)
        {
            public bool SinCambios => Modificados + Agregados == 0;
        }

        // Lo que trae el archivo de actualización para un día (Origen + Tanque + Fecha_Análisis).
        private sealed class DiaArchivo(string archivo, TankDailyOperation operacion)
        {
            public string Archivo { get; } = archivo;
            public TankDailyOperation Operacion { get; } = operacion;
            public Dictionary<string, PuntoArchivo> Puntos { get; } = new(StringComparer.OrdinalIgnoreCase);
        }

        // Medición de un punto de muestreo y sus fisicoquímicos, en orden de fila.
        private sealed class PuntoArchivo(Measurement medicion)
        {
            public Measurement Medicion { get; } = medicion;
            public List<PhysicalChemistry> Fisicoquimicos { get; } = new();
        }

        // Juego de valores de meta de un tanque para un escenario en una fecha.
        // La igualdad de record (con nulls) es lo que decide si un tramo continúa o se corta.
        private sealed record MetaValores(
            decimal? WaterMin, decimal? WaterMax, int? Periodicity,
            decimal? Dose, decimal? Gallons);

        // Conteo de filas por archivo de origen, para armar los avisos de repetidos.
        private sealed class ConteoArchivo
        {
            public int Nuevas;     // se insertaron
            public int Repetidas;  // fila idéntica ya vista en esta misma carga
        }

        // Recorre cada (empresa, tanque, escenario) en orden de fecha y corta un TankTargetPeriod
        // cada vez que el juego de valores cambia. El último tramo queda abierto (ValidTo = null).
        // NO recalcula el histórico: en una re-carga se omite el tramo cuya clave ya existe
        // (para no chocar con el índice único). Para periodos limpios, recargar sobre BD vacía.
        private async Task<int> GuardarPeriodosAsync(
            Dictionary<(long Empresa, long Tanque, int Escenario), List<(DateOnly Fecha, MetaValores Valores)>> metasPorClave)
        {
            if (metasPorClave.Count == 0) return 0;

            var companyIds = metasPorClave.Keys.Select(k => k.Empresa).Distinct().ToList();
            var tankIds = metasPorClave.Keys.Select(k => k.Tanque).Distinct().ToList();

            var clavesExistentes = (await _db.TankTargetPeriods
                    .Where(p => companyIds.Contains(p.CompanyId) && tankIds.Contains(p.TankId))
                    .Select(p => new { p.CompanyId, p.TankId, p.ScenarioId, p.ValidFrom })
                    .ToListAsync())
                .Select(p => (p.CompanyId, p.TankId, p.ScenarioId, p.ValidFrom))
                .ToHashSet();

            var nuevos = new List<TankTargetPeriod>();

            foreach (var (clave, muestras) in metasPorClave)
            {
                // Una fecha con varias filas: la última gana.
                var ordenadas = muestras
                    .GroupBy(m => m.Fecha)
                    .Select(g => (Fecha: g.Key, Valores: g.Last().Valores))
                    .OrderBy(x => x.Fecha)
                    .ToList();

                MetaValores? actual = null;
                DateOnly desde = default;
                DateOnly ultimaFecha = default; // última fecha con dato real del tramo vigente ("actual")

                void Cerrar(DateOnly? hasta)
                {
                    var k = (clave.Empresa, clave.Tanque, clave.Escenario, desde);
                    if (!clavesExistentes.Add(k)) return;   // ya existe (o ya se agregó en este mismo recorrido)
                    nuevos.Add(new TankTargetPeriod
                    {
                        CompanyId = clave.Empresa,
                        TankId = clave.Tanque,
                        ScenarioId = clave.Escenario,
                        ValidFrom = desde,
                        ValidTo = hasta,
                        EstimatedWaterMin_bbl = actual!.WaterMin,
                        EstimatedWaterMax_bbl = actual.WaterMax,
                        Periodicity_BatchesPerMonth = actual.Periodicity,
                        Dose_ppm = actual.Dose,
                        EstimatedGallons_Month = actual.Gallons,
                    });
                }

                foreach (var (fecha, valores) in ordenadas)
                {
                    if (actual is null)
                    {
                        actual = valores;
                        desde = fecha;
                    }
                    else if (!valores.Equals(actual))
                    {
                        // Cambio el mismo día que empezó el tramo: se reemplaza el valor
                        // en vez de crear un tramo de ancho cero.
                        if (fecha <= desde)
                        {
                            actual = valores;
                        }
                        else
                        {
                            // ValidTo = última fecha con dato del valor saliente, no la fecha
                            // del primer dato del valor entrante. Si no hay filas entre ambas
                            // fechas, queda un hueco a propósito: no hay información para
                            // ese rango, no se debe estirar el valor anterior.
                            Cerrar(ultimaFecha);
                            actual = valores;
                            desde = fecha;
                        }
                    }
                    ultimaFecha = fecha;
                }
                if (actual is not null) Cerrar(null);
            }

            if (nuevos.Count > 0)
            {
                _db.TankTargetPeriods.AddRange(nuevos);
                await _db.SaveChangesAsync();
            }
            return nuevos.Count;
        }

        // "Agua estimada contractual" llega como rango: "1.000 – 2.500", a veces
        // "1000 - 2500" o "1.000 a 2.500". Devuelve (min, max) en número; un solo
        // valor devuelve (n, n). Sin dato → (null, null).
        private static readonly char[] SeparadoresRango = { '–', '—', '-', '~' };
        private static readonly string[] SeparadorRangoTexto = { " a " };

        private static (decimal? Min, decimal? Max) ParsearRangoAgua(string? valor)
        {
            if (string.IsNullOrWhiteSpace(valor)) return (null, null);

            var partes = valor
                .Split(SeparadoresRango, StringSplitOptions.RemoveEmptyEntries)
                .SelectMany(p => p.Split(SeparadorRangoTexto, StringSplitOptions.RemoveEmptyEntries))
                .Select(p => p.Trim())
                .Where(p => p.Length > 0)
                .ToList();

            if (partes.Count == 0) return (null, null);

            static decimal? Parsear(string s) =>
                decimal.TryParse(s, NumberStyles.Any, CulturaDatos, out var numero) ? numero : null;

            if (partes.Count == 1)
            {
                var unico = Parsear(partes[0]);
                return (unico, unico);
            }

            var a = Parsear(partes[0]);
            var b = Parsear(partes[^1]);
            if (a is null) return (b, b);
            if (b is null) return (a, a);
            return (Math.Min(a.Value, b.Value), Math.Max(a.Value, b.Value));
        }
    }
}
