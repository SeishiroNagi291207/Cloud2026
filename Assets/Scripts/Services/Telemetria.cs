using System;
using System.Collections.Generic;
using Unity.Services.Analytics;
using UnityEngine.UnityConsent;
using UnityEngine;

namespace Cloud2026.Services
{
    public static class Eventos
    {
        public const string JuegoIniciado = "juego_iniciado";
        public const string TutorialCompletado = "tutorial_completado";
        public const string PrimerCombateIniciado = "primer_combate_iniciado";
        public const string CombateIniciado = "combate_iniciado";
        public const string CombateGanado = "combate_ganado";
        public const string CombatePerdido = "combate_perdido";
        public const string TiendaAbierta = "tienda_abierta";
        public const string PersonajeComprado = "personaje_comprado";
        public const string CompraFallidaSinFondos = "compra_fallida_sin_fondos";
        public const string NodoDesbloqueado = "nodo_desbloqueado";
        public const string BonusReclamado = "bonus_bienvenida_reclamado";
    }

    /// <summary>Telemetría opt-in. Nunca envía playerId, tokens ni datos de cuenta.</summary>
    public sealed class Telemetria : MonoBehaviour
    {
        private const string ConsentKey = "dvsc.analytics.consent.v1";
        private static Telemetria _instancia;
        private bool _recoleccionIniciada;
        private bool _primerCombateEmitido;

        public static Telemetria Instancia => _instancia;
        public bool ConsentimientoResuelto => PlayerPrefs.HasKey(ConsentKey);
        public bool ConsentimientoAceptado => PlayerPrefs.GetInt(ConsentKey, 0) == 1;
        public string PrivacyUrl => AnalyticsService.Instance?.PrivacyUrl ?? string.Empty;

        private void Awake()
        {
            if (_instancia != null && _instancia != this) { Destroy(this); return; }
            _instancia = this;
            DontDestroyOnLoad(gameObject);
        }

        public void PrepararSesion()
        {
            if (!ConsentimientoAceptado || _recoleccionIniciada) return;
            try
            {
                var estadoConsentimiento = EndUserConsent.GetConsentState();
                estadoConsentimiento.AnalyticsIntent = ConsentStatus.Granted;
                EndUserConsent.SetConsentState(estadoConsentimiento);
                _recoleccionIniciada = true;
                Debug.Log("[DVSC] Analytics iniciado tras consentimiento explícito.");
                Registrar(Eventos.JuegoIniciado);
            }
            catch (Exception ex) { Debug.LogError($"[DVSC] No se pudo iniciar Analytics: {ex.Message}"); }
        }

        public void AceptarConsentimiento()
        {
            PlayerPrefs.SetInt(ConsentKey, 1);
            PlayerPrefs.Save();
            PrepararSesion();
        }

        public void RechazarConsentimiento()
        {
            PlayerPrefs.SetInt(ConsentKey, 0);
            PlayerPrefs.Save();
            try
            {
                var estadoConsentimiento = EndUserConsent.GetConsentState();
                estadoConsentimiento.AnalyticsIntent = ConsentStatus.Denied;
                EndUserConsent.SetConsentState(estadoConsentimiento);
            }
            catch (Exception ex) { Debug.LogWarning($"[DVSC] Analytics no estaba iniciado: {ex.Message}"); }
        }

        public void Registrar(string evento, Dictionary<string, object> parametros = null)
        {
            if (!_recoleccionIniciada || !ConsentimientoAceptado) return;
            try
            {
                var customEvent = new CustomEvent(evento);
                if (parametros != null)
                    foreach (var item in parametros) customEvent.Add(item.Key, item.Value);
                AnalyticsService.Instance.RecordEvent(customEvent);
                Debug.Log($"[DVSC] evento registrado: {evento}{FormatoParametros(parametros)}");
            }
            catch (Exception ex) { Debug.LogError($"[DVSC] No se pudo registrar {evento}: {ex.Message}"); }
        }

        public void RegistrarPrimerCombate()
        {
            if (_primerCombateEmitido) return;
            _primerCombateEmitido = true;
            Registrar(Eventos.PrimerCombateIniciado);
        }

        public void RegistrarFinDeCombate(bool victoria, string heroe, int nivelRival, int turnos)
        {
            Registrar(victoria ? Eventos.CombateGanado : Eventos.CombatePerdido,
                new Dictionary<string, object> { { "heroe", heroe ?? "desconocido" }, { "nivel_rival", Math.Max(0, nivelRival) }, { "turnos", Math.Max(0, turnos) } });
        }

        public void RegistrarInicioCombate(int nivelRival)
        {
            RegistrarPrimerCombate();
            Registrar(Eventos.CombateIniciado,
                new Dictionary<string, object> { { "nivel_rival", Math.Max(0, nivelRival) } });
        }

        public void RegistrarTutorial(int segundos) => Registrar(Eventos.TutorialCompletado,
            new Dictionary<string, object> { { "segundos", Math.Max(0, segundos) } });

        public void Enviar()
        {
            if (!_recoleccionIniciada) return;
            try { AnalyticsService.Instance.Flush(); Debug.Log("[DVSC] Analytics.Flush solicitado."); }
            catch (Exception ex) { Debug.LogError($"[DVSC] Error al vaciar eventos: {ex.Message}"); }
        }

        private void OnGUI()
        {
            if (ConsentimientoResuelto || !gameObject.activeInHierarchy) return;
            var area = new Rect(Screen.width - 420, 20, 400, 170);
            GUI.Box(area, "Analíticas opcionales");
            GUI.Label(new Rect(area.x + 12, area.y + 26, 375, 50), "El juego puede enviar eventos de uso sin datos personales. Consulta la política de privacidad antes de aceptar.");
            if (GUI.Button(new Rect(area.x + 12, area.y + 82, 175, 30), "Ver política de privacidad"))
            {
                if (!string.IsNullOrWhiteSpace(PrivacyUrl)) Application.OpenURL(PrivacyUrl);
            }
            if (GUI.Button(new Rect(area.x + 12, area.y + 122, 175, 30), "Aceptar y continuar")) AceptarConsentimiento();
            if (GUI.Button(new Rect(area.x + 202, area.y + 122, 175, 30), "Rechazar")) RechazarConsentimiento();
        }

        private static string FormatoParametros(Dictionary<string, object> values)
        {
            if (values == null || values.Count == 0) return string.Empty;
            var partes = new List<string>();
            foreach (var item in values) partes.Add($" {item.Key}={item.Value}");
            return string.Concat(partes);
        }
    }
}
