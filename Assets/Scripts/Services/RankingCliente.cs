using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudCode;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Models;
using UnityEngine;
using CloudCodeSdk = Unity.Services.CloudCode.CloudCodeService;

namespace Cloud2026.Services
{
    [Serializable]
    public sealed class PremioTemporadaDto
    {
        public string nombre = string.Empty;
        public string moneda = string.Empty;
        public int cantidad;
    }

    [Serializable]
    public sealed class VistaTemporadaDto
    {
        public bool clasificado;
        public int puesto;
        public int trofeos;
        public string nivel = string.Empty;
        public PremioTemporadaDto premio;
        public string cierreUtc = string.Empty;
        public long segundosRestantes;
        public string horaServidorUtc = string.Empty;
    }

    /// <summary>El cliente consulta las vistas; los puntajes se publican desde Cloud Code.</summary>
    public sealed class RankingCliente : MonoBehaviour
    {
        public const string IdTabla = "trofeos_dvsc";

        public async Task<List<LeaderboardEntry>> RefrescarTopAsync()
        {
            try
            {
                var page = await LeaderboardsService.Instance.GetScoresAsync(IdTabla,
                    new GetScoresOptions { Offset = 0, Limit = 10 });
                Debug.Log($"[S11] Top 10 de {IdTabla}: {page.Results.Count} entradas.");
                return page.Results;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[S11] No se pudo consultar el top: {ex.Message}");
                return new List<LeaderboardEntry>();
            }
        }

        public async Task<LeaderboardEntry> RefrescarPuestoPropioAsync()
        {
            try
            {
                var entry = await LeaderboardsService.Instance.GetPlayerScoreAsync(IdTabla);
                Debug.Log($"[S11] Puesto propio: {entry.Rank + 1}º · {entry.Score} trofeos.");
                return entry;
            }
            catch (Exception ex)
            {
                Debug.Log($"[S11] Sin clasificar todavía: {ex.Message}");
                return null;
            }
        }

        public async Task<List<LeaderboardEntry>> RefrescarVecinosAsync()
        {
            try
            {
                var range = await LeaderboardsService.Instance.GetPlayerRangeAsync(IdTabla,
                    new GetPlayerRangeOptions { RangeLimit = 5 });
                Debug.Log($"[S11] Vecinos inmediatos: {range.Results.Count} entradas.");
                return range.Results;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[S11] No se pudieron consultar los vecinos: {ex.Message}");
                return new List<LeaderboardEntry>();
            }
        }

        public async Task<VistaTemporadaDto> VistaTemporadaAsync()
        {
            try
            {
                var vista = await CloudCodeSdk.Instance.CallModuleEndpointAsync<VistaTemporadaDto>(
                    "Tienda", "VistaTemporada", new Dictionary<string, object>());
                Debug.Log(vista != null && vista.clasificado
                    ? $"[S11] Puesto {vista.puesto}º · {vista.nivel} · {vista.premio?.nombre} · cierre {vista.cierreUtc} · {vista.segundosRestantes}s"
                    : $"[S11] Sin clasificar · cierre {vista?.cierreUtc}");
                return vista;
            }
            catch (CloudCodeException ex)
            {
                Debug.LogError($"[S11] VistaTemporada falló: {ex.Message}");
                return null;
            }
        }

        public async Task IntentarEscrituraDirectaDePruebaAsync()
        {
            try
            {
                await LeaderboardsService.Instance.AddPlayerScoreAsync(IdTabla, 9999);
                Debug.LogError("[S11 TRAMPA] El cliente logró escribir 9999 trofeos; Access Control no lo rechazó.");
            }
            catch (Exception ex)
            {
                Debug.Log($"[S11 TRAMPA] Escritura cliente rechazada por Access Control: {ex.Message}");
            }
        }

        public async Task<string> AsignarNombreAnonimoUnaVezAsync(string nombreBase)
        {
            var key = "S11_nombre_asignado";
            if (PlayerPrefs.HasKey(key)) return AuthenticationService.Instance.PlayerName;
            var name = await AuthenticationService.Instance.UpdatePlayerNameAsync(nombreBase);
            PlayerPrefs.SetInt(key, 1);
            PlayerPrefs.Save();
            Debug.Log($"[S11] Nombre del perfil anónimo: {name}");
            return name;
        }
    }
}
