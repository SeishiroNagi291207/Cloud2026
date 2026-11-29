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
        public bool ok;
        public bool repetida;
        public string motivo;
        public string itemEntregado;
        public int saldoRestante;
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

                Debug.Log($"[CloudCode] Servidor conectado | Hora UTC: {infoServidor.horaUtc} | Entorno: {infoServidor.entorno} | PlayerId: {infoServidor.playerId}");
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

                if (respuesta.ok)
                {
                    // Sincronizar inventario y saldo local con la respuesta autoritativa del servidor
                    if (!respuesta.repetida && !string.IsNullOrEmpty(respuesta.itemEntregado))
                    {
                        if (respuesta.itemEntregado.StartsWith("HEROE_"))
                            Inventario.heroes.Add(respuesta.itemEntregado);
                        else
                            Inventario.objetos.Add(respuesta.itemEntregado);
                    }

                    if (Saldos.monedas.Count > 0)
                        Saldos.monedas[0].cantidad = respuesta.saldoRestante;

                    Debug.Log($"[CloudCode] COMPRA EXITOSA ({idCompra}) | Ítem: {respuesta.itemEntregado} | Saldo restante: {respuesta.saldoRestante} | Repetida: {respuesta.repetida} | OpId: {idOperacion}");
                    return true;
                }
                else
                {
                    Debug.LogWarning($"[CloudCode] COMPRA RECHAZADA ({idCompra}) | Motivo: {respuesta.motivo} | Saldo actual: {respuesta.saldoRestante}");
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
            string opFija = "OP_TEST_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            Debug.Log($"[Test Idempotencia] Enviando 1ra petición con idOperacion = {opFija}");
            await RealizarCompra("COMPRA_CAJA_BASICA", opFija);

            Debug.Log($"[Test Idempotencia] Reenviando 2da petición con el MISMO idOperacion = {opFija}");
            await RealizarCompra("COMPRA_CAJA_BASICA", opFija);
        }
    }
}