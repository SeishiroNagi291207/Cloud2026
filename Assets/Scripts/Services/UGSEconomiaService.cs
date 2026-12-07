using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.CloudCode;
using Unity.Services.CloudSave;
using Unity.Services.CloudSave.Models;
using Unity.Services.CloudSave.Models.Data.Player;
using Unity.Services.RemoteConfig;
using UnityEngine;

namespace Cloud2026.Services
{
    // --- CLASES DEL CATÁLOGO (JSON de Remote Config) ---
    [Serializable] public class MonedaCatalogo { public string id; public int inicial; }
    [Serializable] public class CatalogoEconomia { public MonedaCatalogo[] monedas; }

    // --- CLASES DE ESTADO LOCAL ---
    [Serializable] public class MonedaSaldo { public string id; public int cantidad; }
    [Serializable] public class SaldosJugador { public int version = 1; public List<MonedaSaldo> monedas = new List<MonedaSaldo>(); }
    [Serializable] public class InventarioJugador { public int version = 1; public List<string> objetos = new List<string>(); public List<string> heroes = new List<string>(); }

    // --- DTOs DE RESPUESTA DE CLOUD CODE (Módulo Tienda) ---
    [Serializable]
    public class InfoServidorResponse
    {
        public string horaUtc;
        public string entorno;
        public string playerId;
    }

    [Serializable]
    public class ResultadoCompraResponse
    {
        public bool exito;
        public bool repetida;
        public string mensaje;
        public string itemEntregado;
        public string itemSolicitado;
        public string moneda;
        public int saldoRestante;
        public int precioCobrado;
        public int faltante;
    }

    public class UGSEconomiaService : MonoBehaviour
    {
        public SaldosJugador Saldos { get; private set; } = new SaldosJugador();
        public InventarioJugador Inventario { get; private set; } = new InventarioJugador();

        public async Task CargarEconomia()
        {
            // 1. Verificar conexión con el servidor mediante HoraDelServidor (Figura 2)
            try
            {
                var infoServidor = await CloudCodeService.Instance.CallModuleEndpointAsync<InfoServidorResponse>(
                    "Tienda",
                    "HoraDelServidor",
                    new Dictionary<string, object>()
                );

                Debug.Log($"[CloudCode] Servidor conectado | Hora UTC: {infoServidor.horaUtc} | Entorno: {infoServidor.entorno}");
            }
            catch (CloudCodeException ex)
            {
                Debug.LogError($"[CloudCode] Error al consultar HoraDelServidor ({ex.ErrorCode}): {ex.Message}");
            }

            // 2. Inicializar estado visual desde el catálogo de Remote Config
            var config = RemoteConfigService.Instance.appConfig;
            Saldos = new SaldosJugador();
            Inventario = new InventarioJugador();

            if (config.HasKey("catalogo_economia"))
            {
                var catalogo = JsonUtility.FromJson<CatalogoEconomia>(config.GetJson("catalogo_economia", "{}"));
                if (catalogo != null && catalogo.monedas != null)
                {
                    foreach (var m in catalogo.monedas)
                    {
                        Saldos.monedas.Add(new MonedaSaldo { id = m.id, cantidad = m.inicial });
                    }
                }
            }

            // 3. Intentar leer estado protegido en Cloud Save (si ya hubo compras previas)
            try
            {
                var llaves = new HashSet<string> { "saldos", "inventario" };
                var opciones = new LoadOptions(new ProtectedReadAccessClassOptions());
                var datos = await CloudSaveService.Instance.Data.Player.LoadAsync(llaves, opciones);

                if (datos.TryGetValue("saldos", out var itemSaldos))
                    Saldos = itemSaldos.Value.GetAs<SaldosJugador>();

                if (datos.TryGetValue("inventario", out var itemInv))
                    Inventario = itemInv.Value.GetAs<InventarioJugador>();

                Debug.Log($"[Economia] Estado protegido sincronizado. Héroes: {Inventario.heroes.Count}, Objetos: {Inventario.objetos.Count}");
            }
            catch (Exception)
            {
                Debug.Log("[Economia] Jugador nuevo o estado protegido inicializado en servidor al realizar la primera compra.");
            }
        }

        public async Task<bool> RealizarCompra(string idCompra, string idOperacionPersonalizado = null)
        {
            string idOperacion = string.IsNullOrEmpty(idOperacionPersonalizado)
                ? Guid.NewGuid().ToString()
                : idOperacionPersonalizado;

            var parametros = new Dictionary<string, object>
            {
                { "idCompra", idCompra },
                { "idOperacion", idOperacion }
            };

            try
            {
                var respuesta = await CloudCodeService.Instance.CallModuleEndpointAsync<ResultadoCompraResponse>(
                    "Tienda",
                    "ComprarHeroe",
                    parametros
                );

                if (respuesta.exito)
                {
                    // Sincronizar inventario y saldo local con la respuesta autoritativa del servidor
                    if (!respuesta.repetida && !string.IsNullOrEmpty(respuesta.itemEntregado))
                    {
                        if (respuesta.itemEntregado.StartsWith("HEROE_"))
                            Inventario.heroes.Add(respuesta.itemEntregado);
                        else
                            Inventario.objetos.Add(respuesta.itemEntregado);
                    }

                    var saldo = Saldos.monedas.Find(x => x.id == respuesta.moneda);
                    if (saldo != null) saldo.cantidad = respuesta.saldoRestante;

                    Debug.Log($"[CloudCode] COMPRA EXITOSA ComprarHeroe ({idCompra}) | Ítem: {respuesta.itemEntregado} | Saldo restante: {respuesta.saldoRestante} | Repetida: {respuesta.repetida} | OpId: {idOperacion}");
                    if (!respuesta.repetida && !string.IsNullOrWhiteSpace(respuesta.itemEntregado))
                        Telemetria.Instancia?.Registrar(Eventos.PersonajeComprado, new Dictionary<string, object>
                        {
                            { "heroe", respuesta.itemEntregado }, { "moneda", respuesta.moneda ?? "" }, { "precio", respuesta.precioCobrado }
                        });
                    return true;
                }
                else
                {
                    Debug.LogWarning($"[CloudCode] COMPRA RECHAZADA ({idCompra}) | Motivo: {respuesta.mensaje} | Saldo actual: {respuesta.saldoRestante}");
                    if (respuesta.faltante > 0)
                        Telemetria.Instancia?.Registrar(Eventos.CompraFallidaSinFondos, new Dictionary<string, object>
                        {
                            { "heroe", respuesta.itemSolicitado ?? idCompra }, { "faltante", respuesta.faltante }
                        });
                    return false;
                }
            }
            catch (CloudCodeException ex)
            {
                Debug.LogError($"[CloudCode] Error de red/servidor en ComprarHeroe ({ex.ErrorCode}): {ex.Message}");
                return false;
            }
        }

        public void ComprarGuerrero()
        {
            _ = RealizarCompra("COMPRA_GUERRERO");
        }

        public void ComprarCajaBasica()
        {
            _ = RealizarCompra("COMPRA_CAJA_BASICA");
        }

        // --- PRUEBA AUTOMÁTICA DE IDEMPOTENCIA (Figura 4) ---
        [ContextMenu("Probar Idempotencia (Mismo idOperacion 2 veces)")]
        public async void ProbarIdempotencia()
        {
            await ProbarIdempotenciaAsync();
        }

        public async System.Threading.Tasks.Task ProbarIdempotenciaAsync()
        {
            string opFija = "OP_TEST_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            Debug.Log($"[Test Idempotencia] Enviando 1ra petición con idOperacion = {opFija}");
            await RealizarCompra("COMPRA_CAJA_BASICA", opFija);

            Debug.Log($"[Test Idempotencia] Reenviando 2da petición con el MISMO idOperacion = {opFija}");
            await RealizarCompra("COMPRA_CAJA_BASICA", opFija);
        }

        [ContextMenu("Lab 07/Trampa 1: precio, saldo y playerId falsos")]
        public async void ProbarManipulacionDeParametros()
        {
            await ProbarManipulacionDeParametrosAsync();
        }

        public async System.Threading.Tasks.Task ProbarManipulacionDeParametrosAsync()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // COMPRA_COLOSO cuesta 40 GEMAS. El saldo inicial es 10, así que
            // incluso con parámetros manipulados no se completa la compra.
            var gemas = Saldos.monedas.Find(x => x.id == "GEMAS");
            if (gemas != null && gemas.cantidad >= 40)
            {
                Debug.LogWarning("[S07 Trampa 1] Prueba omitida: requiere menos de 40 GEMAS para garantizar que no se produzca una compra real.");
                return;
            }
            var parametros = new Dictionary<string, object>
            {
                { "idCompra", "COMPRA_COLOSO" },
                { "idOperacion", "OP_TAMPER_" + Guid.NewGuid().ToString("N") },
                { "precio", 0 },
                { "saldo", 999999 },
                { "playerId", "jugador_ajeno" }
            };
            try
            {
                var respuesta = await CloudCodeService.Instance.CallModuleEndpointAsync<ResultadoCompraResponse>(
                    "Tienda", "ComprarHeroe", parametros);
                Debug.Log($"[S07 Trampa 1] Enviados precio=0/saldo=999999/playerId ajeno; ComprarHeroe decide en servidor: Exito={respuesta.exito}, Mensaje={respuesta.mensaje}");
            }
            catch (Exception ex)
            {
                Debug.Log($"[S07 Trampa 1] El endpoint rechazó los parámetros manipulados: {ex.Message}");
            }
#else
            Debug.Log("[S07 Trampa 1] Disponible solo en Editor o Development Build.");
#endif
        }

        [ContextMenu("Lab 07/Trampa 2: escribir saldo falso en Default")]
        public async void ProbarEscrituraDefault()
        {
            await ProbarEscrituraDefaultAsync();
        }

        public async System.Threading.Tasks.Task ProbarEscrituraDefaultAsync()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            try
            {
                var falso = new SaldosJugador();
                falso.monedas.Add(new MonedaSaldo { id = "ORO", cantidad = 999999 });
                await CloudSaveService.Instance.Data.Player.SaveAsync(
                    new Dictionary<string, SaveItem> { { "saldos", new SaveItem(falso, null) } });
                Debug.Log("[S07 Trampa 2] El cliente escribió saldo=999999 en Default; ComprarHeroe solo usa Protected y este dato no es autoritativo.");
            }
            catch (Exception ex)
            {
                Debug.Log($"[S07 Trampa 2] La escritura en Default fue rechazada: {ex.Message}");
            }
#else
            Debug.Log("[S07 Trampa 2] Disponible solo en Editor o Development Build.");
#endif
        }

        [ContextMenu("Lab 07/Trampa 3: intentar escribir saldo en Protected")]
        public async void ProbarEscrituraProtected()
        {
            await ProbarEscrituraProtectedAsync();
        }

        public async System.Threading.Tasks.Task ProbarEscrituraProtectedAsync()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            try
            {
                var falso = new SaldosJugador();
                falso.monedas.Add(new MonedaSaldo { id = "ORO", cantidad = 999999 });
                await CloudSaveService.Instance.Data.Player.SaveAsync(
                    new Dictionary<string, SaveItem> { { "saldos", new SaveItem(falso, null) } },
                    new Unity.Services.CloudSave.Models.Data.Player.SaveOptions(new ProtectedWriteAttemptOptions()));
                Debug.LogError("[S07 Trampa 3] La escritura cliente en Protected no fue rechazada; revisar configuración.");
            }
            catch (Exception ex)
            {
                Debug.Log($"[S07 Trampa 3] Cloud Save rechazó la escritura cliente en Protected: {ex.Message}");
            }
#else
            Debug.Log("[S07 Trampa 3] Disponible solo en Editor o Development Build.");
#endif
        }

        // El SDK oficial no ofrece ProtectedWriteAccessClassOptions; esta prueba envía
        // explícitamente AccessClass.Protected y espera el rechazo del servicio.
        private sealed class ProtectedWriteAttemptOptions : WriteAccessClassOptions
        {
            public override AccessClass AccessClass => AccessClass.Protected;
        }

        public async System.Threading.Tasks.Task EjecutarPruebasLab07Async()
        {
            await CargarEconomia();
            await RegistrarSnapshotProtectedAsync("ANTES");

            var idOperacion = "OP_LAB07_" + Guid.NewGuid().ToString("N");
            Debug.Log("[S07 Idempotencia] Operación de prueba: " + idOperacion);
            var compraInicial = await RealizarCompra("COMPRA_CAJA_BASICA", idOperacion);
            var saldoPrimera = SaldoOroActual();
            var itemsPrimera = ContarItems();
            Debug.Log("[S07 Aserción compra] " + (compraInicial ? "PASS: compra aceptada." : "FAIL: compra rechazada."));

            var compraRepetida = await RealizarCompra("COMPRA_CAJA_BASICA", idOperacion);
            var saldoReintento = SaldoOroActual();
            var itemsReintento = ContarItems();
            var idempotenciaCorrecta = compraRepetida && saldoPrimera == saldoReintento && itemsPrimera == itemsReintento;
            Debug.Log("[S07 Aserción idempotencia] " + (idempotenciaCorrecta
                ? "PASS: el mismo idOperacion no volvió a cobrar ni duplicó la entrega."
                : "FAIL: el reintento alteró saldo o inventario."));

            var gemasAntesRechazo = SaldoMonedaActual("GEMAS");
            var compraInsuficiente = await RealizarCompra("COMPRA_COLOSO", "OP_INSUF_" + Guid.NewGuid().ToString("N"));
            var rechazoCorrecto = !compraInsuficiente && gemasAntesRechazo == SaldoMonedaActual("GEMAS");
            Debug.Log("[S07 Aserción fondos insuficientes] " + (rechazoCorrecto
                ? "PASS: compra rechazada sin alterar el saldo."
                : "FAIL: rechazo inesperado o cambio de saldo."));

            await ProbarManipulacionDeParametrosAsync();
            await ProbarEscrituraDefaultAsync();
            await ProbarEscrituraProtectedAsync();
            await RegistrarSnapshotProtectedAsync("DESPUÉS");
            Debug.Log("[S07 Pruebas] Secuencia completada. Revisa los resultados PASS/FAIL y la pestaña Protected.");
        }

        private int SaldoOroActual()
        {
            return SaldoMonedaActual("ORO");
        }

        private int SaldoMonedaActual(string monedaId)
        {
            var moneda = Saldos?.monedas?.Find(x => x.id == monedaId);
            return moneda == null ? -1 : moneda.cantidad;
        }

        private int ContarItems()
        {
            return (Inventario?.heroes?.Count ?? 0) + (Inventario?.objetos?.Count ?? 0);
        }

        private async System.Threading.Tasks.Task RegistrarSnapshotProtectedAsync(string momento)
        {
            try
            {
                var llaves = new HashSet<string> { "saldos", "inventario", "operaciones" };
                var datos = await CloudSaveService.Instance.Data.Player.LoadAsync(
                    llaves, new LoadOptions(new ProtectedReadAccessClassOptions()));
                Debug.Log("[S07 Protected " + momento + "]");
                foreach (var llave in llaves)
                {
                    if (datos.TryGetValue(llave, out var item))
                        Debug.Log("[S07 Protected " + momento + "] " + llave + "=" + item.Value.GetAsString());
                    else
                        Debug.Log("[S07 Protected " + momento + "] " + llave + "=(sin inicializar)");
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[S07 Protected " + momento + "] No se pudo leer Protected: " + ex.Message);
            }
        }
    }
}
