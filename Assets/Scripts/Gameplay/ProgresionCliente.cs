using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.CloudCode;
using Unity.Services.CloudSave;
using Unity.Services.CloudSave.Models.Data.Player;
using UnityEngine;
using CloudCodeSdk = Unity.Services.CloudCode.CloudCodeService;

namespace Cloud2026.Services
{
    [Serializable]
    public sealed class PerfilProgresionDto
    {
        public int nivelCuenta = 1;
        public int experiencia;
        public List<string> desbloqueos = new List<string>();
    }

    [Serializable]
    public sealed class HeroeProgresoDto
    {
        public string id = string.Empty;
        public int nivel = 1;
        public int experiencia;
    }

    [Serializable]
    public sealed class InventarioProgresionDto
    {
        public List<HeroeProgresoDto> heroesProgreso = new List<HeroeProgresoDto>();
    }

    [Serializable]
    public sealed class ResultadoDesbloqueoNodoDto
    {
        public bool exito;
        public bool repetida;
        public string mensaje = string.Empty;
        public int saldo;
    }

    /// <summary>Lee progreso Protected y solo solicita al servidor desbloquear un nodo por ID.</summary>
    public sealed class ProgresionCliente : MonoBehaviour
    {
        public async Task RefrescarAsync(string momento)
        {
            try
            {
                var keys = new HashSet<string> { "perfil", "inventario", "progreso" };
                var data = await CloudSaveService.Instance.Data.Player.LoadAsync(
                    keys, new LoadOptions(new ProtectedReadAccessClassOptions()));
                var perfil = data.TryGetValue("perfil", out var p)
                    ? JsonUtility.FromJson<PerfilProgresionDto>(p.Value.GetAsString())
                    : new PerfilProgresionDto();
                var inventario = data.TryGetValue("inventario", out var i)
                    ? JsonUtility.FromJson<InventarioProgresionDto>(i.Value.GetAsString())
                    : new InventarioProgresionDto();
                Debug.Log($"[S10 {momento}] cuenta nivel {perfil.nivelCuenta} ({perfil.experiencia} xp) · " +
                    string.Join(", ", inventario.heroesProgreso.ConvertAll(h => $"{h.id} n{h.nivel} {h.experiencia}xp")));
            }
            catch (Exception ex)
            {
                Debug.LogError($"[S10 {momento}] No se pudo leer Protected: {ex.Message}");
            }
        }

        public async Task<ResultadoDesbloqueoNodoDto> DesbloquearNodoAsync(string idNodo)
        {
            if (string.IsNullOrWhiteSpace(idNodo)) throw new ArgumentException("Envía solo el ID del nodo.", nameof(idNodo));
            try
            {
                var result = await CloudCodeSdk.Instance.CallModuleEndpointAsync<ResultadoDesbloqueoNodoDto>(
                    "Tienda", "DesbloquearNodo", new Dictionary<string, object> { { "idNodo", idNodo } });
                Debug.Log($"[S10] DesbloquearNodo({idNodo}): éxito={result?.exito}, repetida={result?.repetida}, {result?.mensaje}");
                if (result != null && result.exito && !result.repetida)
                    Telemetria.Instancia?.Registrar(Eventos.NodoDesbloqueado,
                        new Dictionary<string, object> { { "nodo", idNodo } });
                return result;
            }
            catch (CloudCodeException ex)
            {
                Debug.LogError($"[S10] Cloud Code rechazó DesbloquearNodo: {ex.Message}");
                return null;
            }
        }
    }
}
