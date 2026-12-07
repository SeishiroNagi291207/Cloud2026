using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Cloud2026.Services;
using UnityEngine;

namespace Cloud2026.Gameplay
{
    /// <summary>Actualiza la vista del evento sin reiniciar el juego y calcula el contador con tiempo del servidor.</summary>
    public sealed class EventoLiveOps : MonoBehaviour
    {
        [SerializeField] private UGSEventoService servicio;
        [SerializeField, Min(1)] private int segundosEntreConsultas = 15;

        public event Action<VistaEventoDto> EventoCambio;
        public VistaEventoDto Campana { get; private set; }
        private float _consultaRealtime;
        private Coroutine _bucle;

        private void Awake()
        {
            if (servicio == null) servicio = FindFirstObjectByType<UGSEventoService>();
        }

        private void OnEnable() => Iniciar();
        private void OnDisable()
        {
            if (_bucle != null) StopCoroutine(_bucle);
            _bucle = null;
        }

        public void Iniciar()
        {
            if (_bucle == null && isActiveAndEnabled) _bucle = StartCoroutine(ConsultarPeriodicamente());
        }

        private IEnumerator ConsultarPeriodicamente()
        {
            while (true)
            {
                var consulta = ActualizarAsync();
                while (!consulta.IsCompleted) yield return null;
                yield return new WaitForSeconds(segundosEntreConsultas);
            }
        }

        public async Task<VistaEventoDto> ActualizarAsync()
        {
            if (servicio == null) return null;
            var nueva = await servicio.VistaEventoAsync();
            if (nueva == null) return null;
            var cambioDeEstado = Campana == null || Campana.activo != nueva.activo;
            Campana = nueva;
            _consultaRealtime = Time.realtimeSinceStartup;
            if (cambioDeEstado) EventoCambio?.Invoke(Campana);
            Debug.Log(Campana.activo
                ? $"[S12] Evento activo: {Campana.nombre} · daño ×{Campana.multiplicadorDano} · quedan {Contador()}"
                : $"[S12] Evento apagado · nuevo={Campana.nuevo}");
            return Campana;
        }

        public int PrecioMostrado(string idHeroe, int precioBase)
        {
            if (Campana == null || !Campana.activo || Campana.heroesEspeciales == null ||
                !Campana.heroesEspeciales.Contains(idHeroe, StringComparer.OrdinalIgnoreCase)) return precioBase;
            return Mathf.FloorToInt(precioBase * (1f - (float)Campana.descuentoTienda));
        }

        public string Contador()
        {
            if (Campana == null || !Campana.activo) return "apagado";
            var restante = Math.Max(0, Campana.segundosRestantes - (long)(Time.realtimeSinceStartup - _consultaRealtime));
            var t = TimeSpan.FromSeconds(restante);
            return $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
        }

        public async Task<ResultadoBonusBienvenidaDto> ReclamarBonusBienvenidaAsync()
        {
            var resultado = servicio == null ? null : await servicio.ReclamarBonusBienvenidaAsync();
            if (resultado != null)
            {
                Debug.Log($"[S12] Reclamar bonus: éxito={resultado.exito}, repetida={resultado.repetida}, nuevo={resultado.nuevo}, {resultado.mensaje}");
                if (resultado.exito && !resultado.repetida)
                    Telemetria.Instancia?.Registrar(Eventos.BonusReclamado, new Dictionary<string, object>
                    {
                        { "moneda", resultado.moneda ?? "" }, { "cantidad", resultado.cantidad }
                    });
            }
            return resultado;
        }
    }
}
