using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using Unity.Services.Authentication;
using Unity.Services.CloudCode;
using Unity.Services.CloudSave;
using Unity.Services.CloudSave.Models.Data.Player;
using Unity.Services.Core;
using UnityEngine;

namespace Cloud2026.Services
{
    [Serializable] public sealed class DefensaPublicaDto
    {
        public string nombre = "";
        public int nivelCuenta;
        public int trofeos;
        public List<string> equipo = new List<string>();
        public string actualizadaUtc = "";
    }

    [Serializable] public sealed class RivalEncontradoDto
    {
        public string playerId = "";
        public int nivel;
    }

    [Serializable] public sealed class BusquedaRivalDto
    {
        public bool hubo;
        public int nivelSolicitante;
        public int franjaFinal;
        public int nivelMinimo;
        public int nivelMaximo;
        public List<RivalEncontradoDto> candidatos = new List<RivalEncontradoDto>();
        public int consultas;
        public int lecturasConsumidas;
        public string mensaje = "";
    }

    /// <summary>Publica y consulta perfiles públicos; el servidor conserva autoridad sobre el combate.</summary>
    public sealed class RivalesCliente : MonoBehaviour
    {
        private static readonly ConcurrentDictionary<string, string> PlayerIds = new ConcurrentDictionary<string, string>();
        [SerializeField] private ReproductorCombate reproductor;
        [SerializeField] private bool ejecutarCircuitoAlIniciar;
        private bool _ocupado;

        private void Start()
        {
            if (reproductor == null) reproductor = FindFirstObjectByType<ReproductorCombate>();
            if (ejecutarCircuitoAlIniciar) _ = EjecutarCircuitoCompletoAsync();
        }

        private void OnGUI()
        {
            if (GUI.Button(new Rect(12, 395, 300, 34), _ocupado ? "Circuito Lab 09 en ejecución…" : "Ejecutar circuito Lab 09 (A-D)"))
                _ = EjecutarCircuitoCompletoAsync();
        }

        public async Task PublicarDefensaAsync(string nombre, int nivel, int trofeos, IEnumerable<string> equipo)
        {
            var defensa = new DefensaPublicaDto
            {
                nombre = nombre,
                nivelCuenta = nivel,
                trofeos = trofeos,
                equipo = equipo == null ? new List<string>() : equipo.ToList(),
                actualizadaUtc = DateTime.UtcNow.ToString("O")
            };
            await CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, object>
            {
                { "defensa", defensa },
                { "nivel", nivel }
            }, new Unity.Services.CloudSave.Models.Data.Player.SaveOptions(new PublicWriteAccessClassOptions()));
            Debug.Log($"[RivalesCliente] Defensa/nivel publicados en Public. PlayerId={AuthenticationService.Instance.PlayerId}, nivel={nivel}, equipo=[{string.Join(",", defensa.equipo)}].");
        }

        public async Task<DefensaPublicaDto> LeerDefensaDeAsync(string playerId)
        {
            var item = await CloudSaveService.Instance.Data.Player.LoadAsync(
                new HashSet<string> { "defensa" }, new LoadOptions(new PublicReadAccessClassOptions(playerId)));
            if (!item.TryGetValue("defensa", out var datos)) return null;
            var defensa = datos.Value.GetAs<DefensaPublicaDto>();
            Debug.Log($"[RivalesCliente] Defensa pública leída. Solicitante={AuthenticationService.Instance.PlayerId}, propietario={playerId}.");
            return defensa;
        }

        public async Task<BusquedaRivalDto> BuscarRivalAsync()
        {
            var resultado = await CloudCodeService.Instance.CallModuleEndpointAsync<BusquedaRivalDto>(
                "Tienda", "BuscarRival", new Dictionary<string, object>());
            Debug.Log($"[RivalesCliente] BuscarRival: nivel={resultado.nivelSolicitante}, franja=±{resultado.franjaFinal}, " +
                      $"candidatos={resultado.candidatos.Count}, Consultas={resultado.consultas}, " +
                      $"LecturasConsumidas={resultado.lecturasConsumidas}, Hubo={resultado.hubo}. {resultado.mensaje}");
            return resultado;
        }

        public async Task<RespuestaCombateDto> BuscarYCombatirAsync()
        {
            var resultado = await BuscarRivalAsync();
            if (!resultado.hubo || resultado.candidatos.Count == 0) return null;
            var rival = resultado.candidatos[0];
            Debug.Log($"[RivalesCliente] Cadena BuscarRival → ResolverCombate contra {rival.playerId}.");
            return await reproductor.PelearAsync(reproductor.Equipo, rival.playerId);
        }

        /// <summary>Intenta escribir en el Public de otro jugador; el endpoint debe responder HTTP 403.</summary>
        public async Task ProbarEscrituraAjenaAsync(string playerIdAjeno)
        {
            var url = $"https://cloud-save.services.api.unity.com/v1/data/projects/{Application.cloudProjectId}/players/{playerIdAjeno}/public/items";
            var body = "{\"key\":\"defensa\",\"value\":{\"equipo\":[]}}";
            using (var request = new HttpRequestMessage(HttpMethod.Post, url))
            {
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
                    "Bearer", AuthenticationService.Instance.AccessToken);
                request.Content = new StringContent(body, Encoding.UTF8, "application/json");
                using (var client = new HttpClient())
                using (var response = await client.SendAsync(request))
                {
                    var detail = await response.Content.ReadAsStringAsync();
                    Debug.Log($"[RivalesCliente] Escritura Public ajena: HTTP {(int)response.StatusCode} {response.ReasonPhrase}; respuesta={detail}");
                }
            }
        }

        public async Task EjecutarCircuitoCompletoAsync()
        {
            if (_ocupado) return;
            _ocupado = true;
            try
            {
                await UnityServices.InitializeAsync();
                await PerfilAsync("A", async () =>
                {
                    await AsegurarGuerreroAsync();
                    await PublicarDefensaAsync("Perfil A", 20, 10, new[] { "HEROE_GUERRERO" });
                });
                var playerA = await PerfilIdAsync("A");
                await PerfilAsync("B", async () =>
                {
                    await AsegurarGuerreroAsync();
                    await PublicarDefensaAsync("Perfil B", 22, 12, new[] { "HEROE_GUERRERO" });
                });
                var playerB = await PerfilIdAsync("B");
                await PerfilAsync("C", async () =>
                {
                    await AsegurarGuerreroAsync();
                    await PublicarDefensaAsync("Perfil C", 21, 8, new[] { "HEROE_GUERRERO" });
                });
                await PerfilAsync("D", async () => await PublicarDefensaAsync("Perfil D", 50, 0, Array.Empty<string>()));

                await PerfilAsync("A", async () =>
                {
                    await LeerDefensaDeAsync(playerB);
                    await ProbarEscrituraAjenaAsync(playerB);
                    var busqueda = await BuscarRivalAsync();
                    RespuestaCombateDto pvp = null;
                    for (var intento = 1; intento <= 5 && (pvp == null || !pvp.victoria); intento++)
                    {
                        if (!busqueda.hubo) break;
                        Debug.Log($"[RivalesCliente] PvP A contra B, intento {intento}.");
                        pvp = await reproductor.PelearAsync(reproductor.Equipo, playerB);
                    }
                    if (pvp == null || !pvp.exito || !pvp.victoria || pvp.premioOro != 200)
                        Debug.LogError($"[RivalesCliente] No se confirmó victoria PvP +200 ORO: exito={pvp?.exito}, victoria={pvp?.victoria}, premio={pvp?.premioOro}.");
                    else
                        Debug.Log($"[RivalesCliente] VERIFICADO PvP: victoria de A sobre B, PremioOro={pvp.premioOro}, saldoORO={pvp.saldoOro}.");
                    await reproductor.PelearAsync(reproductor.Equipo, playerA);
                    await reproductor.PelearAsync(reproductor.Equipo, await PerfilIdAsync("D"));
                });

                await PerfilAsync("D", async () =>
                {
                    var noHay = await BuscarRivalAsync();
                    Debug.Log($"[RivalesCliente] Nivel 50 sin vecinos: Hubo={noHay.hubo}, franja=±{noHay.franjaFinal}.");
                    await PublicarDefensaAsync("Perfil D inválido", 50, 0, new[] { "HEROE_COLOSO" });
                });
                var playerD = await PerfilIdAsync("D");
                await PerfilAsync("A", async () => await reproductor.PelearAsync(reproductor.Equipo, playerD));
                Debug.Log($"[RivalesCliente] Circuito completado. PlayerIds A={playerA}, B={playerB}, C publicado, D={playerD}.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[RivalesCliente] Circuito detenido: {ex.GetType().Name}: {ex.Message}");
            }
            finally { _ocupado = false; }
        }

        private async Task AsegurarGuerreroAsync()
        {
            var bootstrap = GameObject.Find("GameBootstrap");
            var economia = bootstrap == null ? null : bootstrap.GetComponent<UGSEconomiaService>();
            if (economia == null) throw new InvalidOperationException("Falta UGSEconomiaService en GameBootstrap.");
            await economia.CargarEconomia();
            if (economia.Inventario.heroes.Contains("HEROE_GUERRERO", StringComparer.OrdinalIgnoreCase)) return;
            var comprado = await economia.RealizarCompra("COMPRA_GUERRERO");
            if (!comprado) throw new InvalidOperationException("No se pudo obtener HEROE_GUERRERO para publicar la defensa.");
            await economia.CargarEconomia();
        }

        private static async Task PerfilAsync(string nombre, Func<Task> accion)
        {
            if (AuthenticationService.Instance.IsSignedIn) AuthenticationService.Instance.SignOut();
            AuthenticationService.Instance.SwitchProfile("Lab09-" + nombre);
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
            PlayerIds[nombre] = AuthenticationService.Instance.PlayerId;
            Debug.Log($"[RivalesCliente] Perfil anónimo {nombre}: PlayerId={AuthenticationService.Instance.PlayerId}");
            await accion();
        }

        private static async Task<string> PerfilIdAsync(string nombre)
        {
            if (PlayerIds.TryGetValue(nombre, out var id)) return id;
            await PerfilAsync(nombre, () => Task.CompletedTask);
            return AuthenticationService.Instance.PlayerId;
        }
    }
}
