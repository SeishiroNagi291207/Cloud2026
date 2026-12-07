using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudCode;
using UnityEngine;
using CloudCodeSdk = Unity.Services.CloudCode.CloudCodeService;

namespace Cloud2026.Services
{
    [Serializable]
    public sealed class ConfiguracionBonusBienvenidaDto
    {
        public string moneda = string.Empty;
        public int cantidad;
    }

    [Serializable]
    public sealed class VistaEventoDto
    {
        public bool activo;
        public string id = string.Empty;
        public string nombre = string.Empty;
        public decimal multiplicadorDano = 1m;
        public decimal descuentoTienda;
        public List<string> heroesEspeciales = new List<string>();
        public long segundosRestantes;
        public string horaServidorUtc = string.Empty;
        public bool nuevo;
        public ConfiguracionBonusBienvenidaDto bonusBienvenida = new ConfiguracionBonusBienvenidaDto(); // nested Remote Config DTO
    }

    [Serializable]
    public sealed class ResultadoBonusBienvenidaDto
    {
        public bool exito;
        public bool repetida;
        public bool nuevo;
        public string mensaje = string.Empty;
        public string moneda = string.Empty;
        public int cantidad;
        public int saldo;
    }

    public sealed class UGSEventoService : MonoBehaviour
    {
        public bool IsReady => AuthenticationService.Instance != null && AuthenticationService.Instance.IsSignedIn;

        public async Task<VistaEventoDto> VistaEventoAsync()
        {
            if (!IsReady) return null;
            try
            {
                return await CloudCodeSdk.Instance.CallModuleEndpointAsync<VistaEventoDto>(
                    "Tienda", "VistaEvento", new Dictionary<string, object>());
            }
            catch (CloudCodeException ex)
            {
                Debug.LogError($"[UGSEventoService] VistaEvento falló: {ex.Message}");
                return null;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[UGSEventoService] Error consultando el evento: {ex.Message}");
                return null;
            }
        }

        public async Task<ResultadoBonusBienvenidaDto> ReclamarBonusBienvenidaAsync()
        {
            if (!IsReady) return null;
            try
            {
                return await CloudCodeSdk.Instance.CallModuleEndpointAsync<ResultadoBonusBienvenidaDto>(
                    "Tienda", "ReclamarBonusBienvenida", new Dictionary<string, object>());
            }
            catch (CloudCodeException ex)
            {
                Debug.LogError($"[UGSEventoService] ReclamarBonusBienvenida falló: {ex.Message}");
                return null;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[UGSEventoService] Error reclamando bienvenida: {ex.Message}");
                return null;
            }
        }
    }
}
