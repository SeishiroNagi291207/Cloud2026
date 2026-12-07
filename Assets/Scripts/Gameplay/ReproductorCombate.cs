using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.Services.CloudCode;
using UnityEngine;
using CloudCodeSdk = Unity.Services.CloudCode.CloudCodeService;
using Cloud2026.Core;

namespace Cloud2026.Services
{
    [Serializable]
    public sealed class CombatienteDto
    {
        public string id = string.Empty;
        public int vida;
        public int ataque;
        public int defensa;
        public int velocidad;
    }

    [Serializable]
    public sealed class AccionBattleLogDto
    {
        public int turno;
        public string atacante = string.Empty;
        public string objetivo = string.Empty;
        public int dano;
        public int vidaRestante;
        public string estadoResultante = string.Empty;
        public List<int> vidasPropias = new List<int>();
        public List<int> vidasRivales = new List<int>();
    }

    [Serializable]
    public sealed class BotinCombateDto
    {
        public string id = string.Empty;
        public string tipo = string.Empty;
        public int cantidad;
        public int peso;
    }

    [Serializable]
    public sealed class RespuestaCombateDto
    {
        public bool exito;
        public bool repeticion;
        public bool mismoBattleLog;
        public string mensaje = string.Empty;
        public string idRival = string.Empty;
        public int semilla;
        public bool victoria;
        public int turnos;
        public int premioOro;
        public int saldoOro;
        public int experienciaGanada;
        public int nivelRival;
        public int puestoEnRanking;
        public string idOperacion = string.Empty;
        public BotinCombateDto botin;
        public List<CombatienteDto> equipoPropio = new List<CombatienteDto>();
        public List<CombatienteDto> equipoRival = new List<CombatienteDto>();
        public List<AccionBattleLogDto> battleLog = new List<AccionBattleLogDto>();
    }

    [Serializable]
    public sealed class ResultadoCompraCombateDto
    {
        public bool exito;
        public bool repetida;
        public string mensaje = string.Empty;
        public string itemEntregado = string.Empty;
        public string moneda = string.Empty;
        public int saldoRestante;
        public int precioCobrado;
    }

    /// <summary>
    /// Cliente para el módulo Tienda. Sólo envía la lista de héroes y el rival;
    /// la simulación, el resultado y las recompensas son autoritativos del servidor.
    /// </summary>
    public sealed class ReproductorCombate : MonoBehaviour
    {
        public const string ModuleName = "Tienda";
        public const string ResolverFunction = "ResolverCombate";
        public const string RepeatFunction = "RepetirCombate";

        [Header("Prueba de laboratorio")]
        [SerializeField] private List<string> equipo = new List<string> { "HEROE_GUERRERO" };
        [SerializeField] private string idRival = "bandidos";
        [SerializeField, Min(0.05f)] private float segundosPorAccion = 0.6f;
        [SerializeField] private bool mostrarPanel = true;

        public event Action<AccionBattleLogDto> AccionReproducida;
        public event Action<RespuestaCombateDto> CombateTerminado;

        public bool IsReady => GameBootstrap.Instance?.AuthService?.IsSignedIn == true;

        public IReadOnlyList<string> Equipo => equipo;
        public string Rival => idRival;

        private readonly List<string> _lineas = new List<string>();
        private RespuestaCombateDto _ultimoResultado;
        private AccionBattleLogDto _accionActual;
        private int _vidaPropiaActual;
        private int _vidaRivalActual;
        private int _vidaPropiaMax;
        private int _vidaRivalMax;
        private bool _llamadaEnCurso;
        private string _operacionPendiente = string.Empty;
        private string _ultimaOperacion = string.Empty;
        private List<string> _ultimoEquipo = new List<string>();
        private string _ultimoRival = string.Empty;
        private List<string> _equipoPendiente = new List<string>();
        private string _rivalPendiente = string.Empty;
        private readonly HashSet<string> _operacionesTelemetria = new HashSet<string>();

        public static string NuevaOperacion() => Guid.NewGuid().ToString("N");

        public async Task<RespuestaCombateDto> PelearAsync(IReadOnlyList<string> equipoIds, string rivalId)
        {
            var progresion = FindFirstObjectByType<ProgresionCliente>();
            if (progresion != null) await progresion.RefrescarAsync("ANTES");
            var equipoActual = equipoIds.ToList();
            if (string.IsNullOrEmpty(_operacionPendiente))
            {
                _operacionPendiente = NuevaOperacion();
                _equipoPendiente = equipoActual;
                _rivalPendiente = rivalId;
            }
            else if (!_equipoPendiente.SequenceEqual(equipoActual) || !string.Equals(_rivalPendiente, rivalId, StringComparison.Ordinal))
            {
                Debug.LogWarning("[ReproductorCombate] Había una operación pendiente; conserva equipo y rival al reintentarla.");
                return null;
            }
            var args = new Dictionary<string, object>
            {
                { "equipo", equipoActual },
                { "idRival", rivalId },
                { "idOperacion", _operacionPendiente }
            };
            if (_operacionesTelemetria.Add(_operacionPendiente))
                Telemetria.Instancia?.RegistrarInicioCombate(NivelRivalLocal(rivalId));
            var resultado = await LlamarAsync(ResolverFunction, args);
            if (resultado != null && resultado.exito)
            {
                if (!resultado.repeticion)
                    Telemetria.Instancia?.RegistrarFinDeCombate(resultado.victoria,
                        equipoActual.FirstOrDefault() ?? "desconocido", resultado.nivelRival, resultado.turnos);
                _ultimoResultado = resultado;
                _ultimaOperacion = _operacionPendiente;
                _ultimoEquipo = equipoActual;
                _ultimoRival = rivalId;
                _operacionPendiente = string.Empty;
                await ReproducirAsync(resultado);
                if (progresion != null) await progresion.RefrescarAsync("DESPUÉS");
            }
            return resultado;
        }

        private static int NivelRivalLocal(string rivalId) => rivalId?.ToLowerInvariant() switch
        {
            "bandidos" => 1,
            "cazadores" => 3,
            "guardia_real" => 5,
            _ => 1
        };

        public async Task<RespuestaCombateDto> RepetirCombateAsync()
        {
            if (string.IsNullOrEmpty(_ultimaOperacion))
            {
                Debug.LogWarning("[ReproductorCombate] No hay idOperacion confirmado para reintentar.");
                return null;
            }
            var resultado = await LlamarAsync(ResolverFunction, new Dictionary<string, object>
            {
                { "equipo", _ultimoEquipo },
                { "idRival", _ultimoRival },
                { "idOperacion", _ultimaOperacion }
            });
            if (resultado != null && resultado.exito)
            {
                var mismoLogLocal = _ultimoResultado != null &&
                    MismoBattleLog(_ultimoResultado.battleLog, resultado.battleLog);
                Debug.Log($"[ReproductorCombate] Reintento idOperacion={_ultimaOperacion}: Repeticion={resultado.repeticion}, " +
                          $"MismoBattleLog servidor={resultado.mismoBattleLog}, cliente={mismoLogLocal}, " +
                          $"semilla={resultado.semilla}");
                await ReproducirAsync(resultado);
            }
            else if (resultado != null)
            {
                LogRespuesta("RepetirCombate", resultado);
            }
            return resultado;
        }

        public async Task<ResultadoCompraCombateDto> ComprarGuerreroAsync()
        {
            if (!PuedeLlamar()) return null;
            var args = new Dictionary<string, object>
            {
                { "idCompra", "COMPRA_GUERRERO" },
                { "idOperacion", Guid.NewGuid().ToString("N") }
            };
            try
            {
                var compra = await CloudCodeSdk.Instance.CallModuleEndpointAsync<ResultadoCompraCombateDto>(
                    ModuleName, "ComprarHeroe", args);
                var mensaje = compra?.mensaje ?? "Sin respuesta del servidor.";
                Debug.Log($"[ReproductorCombate] ComprarHeroe COMPRA_GUERRERO: Exito={compra?.exito}, " +
                          $"Repetida={compra?.repetida}, Saldo={compra?.saldoRestante}, respuesta=\"{mensaje}\"");
                return compra;
            }
            catch (Exception ex)
            {
                LogError("ComprarHeroe", ex);
                return null;
            }
        }

        /// <summary>Ejecuta en orden los escenarios de los pasos 7, 8 y 9.</summary>
        public async Task EjecutarFlujoLaboratorioAsync()
        {
            _lineas.Clear();
            var bootstrap = GameObject.Find("GameBootstrap");
            var economia = bootstrap == null ? null : bootstrap.GetComponent<UGSEconomiaService>();
            var poseeGuerrero = economia != null &&
                economia.Inventario.heroes.Contains("HEROE_GUERRERO", StringComparer.OrdinalIgnoreCase);

            if (!poseeGuerrero)
            {
                Debug.Log("[ReproductorCombate] PASO 7: héroe elegido todavía no está en Protected; se espera rechazo.");
                var sinPosesion = await LlamarAsync(ResolverFunction, Args(new[] { "HEROE_GUERRERO" }, "bandidos"));
                if (sinPosesion != null) LogRespuesta("héroe sin posesión", sinPosesion);

                Debug.Log("[ReproductorCombate] PASO 7: compra de HEROE_GUERRERO.");
                var compra = await ComprarGuerreroAsync();
                if (compra == null || !compra.exito)
                {
                    Debug.LogWarning("[ReproductorCombate] No se continúa con las peleas porque la compra no fue confirmada.");
                    return;
                }
                if (economia != null)
                    await economia.CargarEconomia();
            }
            else
            {
                Debug.Log("[ReproductorCombate] PASO 7: HEROE_GUERRERO ya está en Protected; compra previa confirmada, no se vuelve a cobrar.");
                Debug.Log("[ReproductorCombate] PASO 7: se comprueba el rechazo del equipo vacío.");
                var equipoVacio = await LlamarAsync(ResolverFunction, Args(Array.Empty<string>(), "bandidos"));
                if (equipoVacio != null) LogRespuesta("equipo vacío", equipoVacio);
            }

            Debug.Log("[ReproductorCombate] PASO 7: victoria de prueba contra bandidos.");
            var victoria = await PelearAsync(new[] { "HEROE_GUERRERO" }, "bandidos");
            if (victoria == null || !victoria.exito) return;

            Debug.Log("[ReproductorCombate] PASO 7: repetición del combate anterior.");
            var repeticion = await RepetirCombateAsync();
            if (repeticion != null && (!repeticion.repeticion || !repeticion.mismoBattleLog ||
                !MismoBattleLog(victoria.battleLog, repeticion.battleLog)))
                Debug.LogError("[ReproductorCombate] FALLÓ la comprobación de idempotencia determinista.");

            Debug.Log("[ReproductorCombate] PASO 8: se reprodujeron las acciones del battle log en el cliente.");
            Debug.Log("[ReproductorCombate] PASO 9: combate contra guardia_real, enviado sin campos de resultado.");
            var derrota = await PelearAsync(new[] { "HEROE_GUERRERO" }, "guardia_real");
            if (derrota != null) LogRespuesta("guardia_real", derrota);

            await EjecutarPruebasManipulacionAsync();

            var progresion = FindFirstObjectByType<ProgresionCliente>();
            if (progresion != null)
            {
                Debug.Log("[S10] Nodo sin prerrequisitos (esperado rechazo): TALENTO_ATAQUE_2.");
                await progresion.DesbloquearNodoAsync("TALENTO_ATAQUE_2");
                Debug.Log("[S10] Nodo raíz ATAQUE_1 y reintento idempotente.");
                await progresion.DesbloquearNodoAsync("TALENTO_ATAQUE_1");
                await progresion.DesbloquearNodoAsync("TALENTO_ATAQUE_1");
                Debug.Log("[S10] Nodo MAESTRIA sin prerrequisitos (esperado rechazo).");
                await progresion.DesbloquearNodoAsync("MAESTRIA");
                await progresion.DesbloquearNodoAsync("NODO_INEXISTENTE");
            }
        }

        public async Task EjecutarPruebasManipulacionAsync()
        {
            Debug.Log("[ReproductorCombate] Manipulación 1: enviar dano=9999, victoria=true y una semilla anterior.");
            var extras = Args(new[] { "HEROE_GUERRERO" }, "guardia_real");
            extras["idOperacion"] = NuevaOperacion();
            extras["dano"] = 9999;
            extras["victoria"] = true;
            extras["semilla"] = _ultimoResultado != null ? _ultimoResultado.semilla : 856593371;
            var uno = await LlamarAsync(ResolverFunction, extras);
            if (uno != null) LogRespuesta("manipulación dano/victoria/semilla", uno);

            Debug.Log("[ReproductorCombate] Manipulación 2: HEROE_COLOSO no poseído.");
            var dos = await LlamarAsync(ResolverFunction, Args(new[] { "HEROE_COLOSO" }, "bandidos"));
            if (dos != null) LogRespuesta("manipulación héroe ajeno", dos);

            Debug.Log("[ReproductorCombate] Manipulación 3: HEROE_GUERRERO duplicado.");
            var tres = await LlamarAsync(ResolverFunction,
                Args(new[] { "HEROE_GUERRERO", "HEROE_GUERRERO" }, "bandidos"));
            if (tres != null) LogRespuesta("manipulación héroe duplicado", tres);

            Debug.Log("[ReproductorCombate] Manipulación 4: equipo de cuatro héroes.");
            var cuatro = await LlamarAsync(ResolverFunction,
                Args(new[] { "HEROE_GUERRERO", "HEROE_ARQUERA", "HEROE_MAGO", "HEROE_SANADORA" }, "bandidos"));
            if (cuatro != null) LogRespuesta("manipulación cuatro héroes", cuatro);

            Debug.Log("[ReproductorCombate] Manipulación 5: rival inexistente.");
            var cinco = await LlamarAsync(ResolverFunction, Args(new[] { "HEROE_GUERRERO" }, "rival_inexistente"));
            if (cinco != null) LogRespuesta("manipulación rival inexistente", cinco);
        }

        public static bool MismoBattleLog(IReadOnlyList<AccionBattleLogDto> a, IReadOnlyList<AccionBattleLogDto> b)
        {
            if (a == null || b == null || a.Count != b.Count) return false;
            for (var i = 0; i < a.Count; i++)
            {
                var x = a[i];
                var y = b[i];
                if (x.turno != y.turno || x.atacante != y.atacante || x.objetivo != y.objetivo ||
                    x.dano != y.dano || x.vidaRestante != y.vidaRestante ||
                    !x.vidasPropias.SequenceEqual(y.vidasPropias) ||
                    !x.vidasRivales.SequenceEqual(y.vidasRivales))
                    return false;
            }
            return true;
        }

        private async Task<RespuestaCombateDto> LlamarAsync(string endpoint, Dictionary<string, object> args)
        {
            if (!PuedeLlamar()) return null;
            _llamadaEnCurso = true;
            try
            {
                Debug.Log($"[ReproductorCombate] Llamando a {ModuleName}.{endpoint}.");
                var resultado = await CloudCodeSdk.Instance.CallModuleEndpointAsync<RespuestaCombateDto>(
                    ModuleName, endpoint, args);
                if (resultado == null)
                {
                    Debug.LogError($"[ReproductorCombate] {endpoint}: respuesta nula.");
                    return null;
                }
                if (!resultado.exito) LogRespuesta(endpoint, resultado);
                else Debug.Log($"[ReproductorCombate] {endpoint}: {resultado.mensaje} " +
                               $"Victoria={resultado.victoria}, Semilla={resultado.semilla}, " +
                               $"Acciones={resultado.battleLog.Count}, Premio={resultado.premioOro}, SaldoORO={resultado.saldoOro}.");
                return resultado;
            }
            catch (Exception ex)
            {
                LogError(endpoint, ex);
                return null;
            }
            finally
            {
                _llamadaEnCurso = false;
            }
        }

        private bool PuedeLlamar()
        {
            if (IsReady) return true;
            Debug.LogError("[ReproductorCombate] No hay sesión de jugador de UGS activa.");
            return false;
        }

        private async Task ReproducirAsync(RespuestaCombateDto resultado)
        {
            var fin = new TaskCompletionSource<bool>();
            StartCoroutine(ReproducirRutina(resultado, fin));
            await fin.Task;
        }

        private IEnumerator ReproducirRutina(RespuestaCombateDto resultado, TaskCompletionSource<bool> fin)
        {
            _vidaPropiaMax = resultado.equipoPropio.Count == 0 ? 1 : resultado.equipoPropio.Sum(h => h.vida);
            _vidaRivalMax = resultado.equipoRival.Count == 0 ? 1 : resultado.equipoRival.Sum(h => h.vida);
            _vidaPropiaActual = _vidaPropiaMax;
            _vidaRivalActual = _vidaRivalMax;
            _accionActual = null;

            foreach (var accion in resultado.battleLog)
            {
                _accionActual = accion;
                if (accion.vidasPropias.Count > 0) _vidaPropiaActual = accion.vidasPropias.Sum();
                if (accion.vidasRivales.Count > 0) _vidaRivalActual = accion.vidasRivales.Sum();
                _lineas.Add($"T{accion.turno}: {accion.atacante} → {accion.objetivo}, {accion.dano} daño, {accion.estadoResultante}");
                if (_lineas.Count > 8) _lineas.RemoveAt(0);
                Debug.Log($"[ReproductorCombate] BattleLog T{accion.turno}: {accion.atacante} → {accion.objetivo}; " +
                          $"daño={accion.dano}; vidaRestante={accion.vidaRestante}; {accion.estadoResultante}");
                AccionReproducida?.Invoke(accion);
                yield return new WaitForSeconds(segundosPorAccion);
            }

            CombateTerminado?.Invoke(resultado);
            Debug.Log($"[ReproductorCombate] Reproducción visual terminada. Victoria={resultado.victoria}, " +
                      $"acciones={resultado.battleLog.Count}, Repeticion={resultado.repeticion}.");
            fin.TrySetResult(true);
        }

        private void OnGUI()
        {
            if (!mostrarPanel) return;
            var area = new Rect(10, 10, 390, 370);
            GUI.Box(area, "Reproductor de combate, servidor Tienda");
            GUILayout.BeginArea(new Rect(20, 38, 370, 330));
            GUILayout.Label(IsReady ? "Sesión autenticada" : "Sin sesión");
            GUILayout.Label($"Equipo: {string.Join(", ", equipo)}   Rival: {idRival}");
            if (_vidaPropiaMax > 0)
            {
                GUILayout.Label($"Equipo propio  {_vidaPropiaActual}/{_vidaPropiaMax}");
                DibujarBarra(_vidaPropiaActual, _vidaPropiaMax, new Color(0.15f, 0.75f, 0.25f));
                GUILayout.Label($"Rival  {_vidaRivalActual}/{_vidaRivalMax}");
                DibujarBarra(_vidaRivalActual, _vidaRivalMax, new Color(0.85f, 0.2f, 0.2f));
            }
            GUILayout.BeginHorizontal();
            GUI.enabled = !_llamadaEnCurso;
            if (GUILayout.Button("Comprar Guerrero")) _ = ComprarGuerreroAsync();
            if (GUILayout.Button("Pelear")) _ = PelearAsync(equipo, idRival);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Repetir")) _ = RepetirCombateAsync();
            if (GUILayout.Button("Flujo Lab 08")) _ = EjecutarFlujoLaboratorioAsync();
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Pruebas de manipulación")) _ = EjecutarPruebasManipulacionAsync();
            GUI.enabled = true;
            GUILayout.Space(3);
            if (_accionActual != null)
                GUILayout.Label($"Última acción: T{_accionActual.turno} {_accionActual.atacante} → " +
                                $"{_accionActual.objetivo}, daño {_accionActual.dano}, {_accionActual.estadoResultante}");
            foreach (var linea in _lineas) GUILayout.Label(linea);
            GUILayout.EndArea();
        }

        private static void DibujarBarra(int actual, int maximo, Color color)
        {
            var rect = GUILayoutUtility.GetRect(350, 16);
            var colorAnterior = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = color;
            var proporcion = maximo <= 0 ? 0 : Mathf.Clamp01((float)actual / maximo);
            GUI.DrawTexture(new Rect(rect.x + 1, rect.y + 1, (rect.width - 2) * proporcion, rect.height - 2),
                Texture2D.whiteTexture);
            GUI.color = colorAnterior;
        }

        private static Dictionary<string, object> Args(IEnumerable<string> team, string rival) =>
            new Dictionary<string, object>
            {
                { "equipo", team.ToList() }, { "idRival", rival }, { "idOperacion", NuevaOperacion() }
            };

        private static void LogRespuesta(string etiqueta, RespuestaCombateDto resultado) =>
            Debug.Log($"[ReproductorCombate] {etiqueta}: Exito={resultado.exito}, " +
                      $"respuesta literal=\"{resultado.mensaje}\", Victoria={resultado.victoria}, " +
                      $"Semilla={resultado.semilla}, PremioOro={resultado.premioOro}.");

        private static void LogError(string endpoint, Exception ex) =>
            Debug.LogError($"[ReproductorCombate] {endpoint} falló: {ex.GetType().Name}: {ex.Message}");
    }
}
