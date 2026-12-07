using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Cloud2026.Core;
using Cloud2026.Services;

namespace Cloud2026.UI
{
    /// <summary>Integra la pantalla de economía S06 en el Perfil existente.</summary>
    public sealed class EconomiaS06Panel : MonoBehaviour
    {
        private UGSEconomiaS06Service _service;
        private UGSAuthService _auth;
        private UGSRemoteConfigService _remoteConfig;
        private TextMeshProUGUI _stateText;
        private TextMeshProUGUI _statusText;
        private Transform _controls;
        private bool _created;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AttachToMainFlow()
        {
            var bootstrap = FindFirstObjectByType<GameBootstrap>();
            if (bootstrap == null) return;

            var service = bootstrap.GetComponent<UGSEconomiaS06Service>();
            if (service == null) service = bootstrap.gameObject.AddComponent<UGSEconomiaS06Service>();

            var profiles = FindObjectsByType<PlayerProfilePanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (profiles.Length == 0) return;

            var panel = profiles[0].GetComponent<EconomiaS06Panel>();
            if (panel == null) panel = profiles[0].gameObject.AddComponent<EconomiaS06Panel>();
            panel._service = service;
        }

        private void OnEnable()
        {
            Telemetria.Instancia?.Registrar(Eventos.TiendaAbierta,
                new System.Collections.Generic.Dictionary<string, object> { { "origen", "panel_economia" } });
            ResolveServices();
            if (_service != null)
            {
                _service.OnSaldosActualizados += RenderState;
                _service.OnInventarioActualizado += RenderState;
                _service.OnMensaje += ShowStatus;
            }

            if (_auth != null) _auth.OnSignedIn += HandleSignedIn;
            if (_service != null && _service.IsLoaded) RenderState();
        }

        private void Start()
        {
            CreateUiOnce();
            if (_auth != null && _auth.IsSignedIn) _ = LoadFromCloud();
            else ShowStatus("Inicia sesión y abre esta pantalla para cargar Remote Config y Cloud Save.");
        }

        private void OnDisable()
        {
            if (_service != null)
            {
                _service.OnSaldosActualizados -= RenderState;
                _service.OnInventarioActualizado -= RenderState;
                _service.OnMensaje -= ShowStatus;
            }
            if (_auth != null) _auth.OnSignedIn -= HandleSignedIn;
        }

        private void ResolveServices()
        {
            if (_service == null && GameBootstrap.Instance != null)
                _service = GameBootstrap.Instance.GetComponent<UGSEconomiaS06Service>();
            _auth = GameBootstrap.Instance != null
                ? GameBootstrap.Instance.GetComponent<UGSAuthService>()
                : FindFirstObjectByType<UGSAuthService>();
            _remoteConfig = FindFirstObjectByType<UGSRemoteConfigService>();
        }

        private async void HandleSignedIn(string _)
        {
            await LoadFromCloud();
        }

        private async System.Threading.Tasks.Task LoadFromCloud()
        {
            if (_remoteConfig != null) await _remoteConfig.InicializarYDescargar();
            if (_service != null) await _service.CargarEconomia();
        }

        private void CreateUiOnce()
        {
            if (_created) return;
            _created = true;
            ResolveServices();

            var profileText = GetComponentInChildren<TextMeshProUGUI>(true);
            var font = profileText != null ? profileText.font : TMP_Settings.defaultFontAsset;
            // Unity 6 ya no expone estos sprites integrados con esas rutas antiguas.
            // Los botones usan Image con color sólido, así que no necesitan sprites.
            var resources = new TMP_DefaultControls.Resources();

            var oldPurchaseButtons = GetComponentsInChildren<Button>(true)
                .Where(button => button.name == "ComprarGuerrero" || button.name == "ComprarCajaBasica")
                .ToArray();
            foreach (var button in oldPurchaseButtons) button.gameObject.SetActive(false);

            var header = AddText("S06EconomyHeader", "ECONOMÍA · CLOUD SAVE", font, 23, Color.white);
            var headerLayout = header.gameObject.AddComponent<LayoutElement>();
            headerLayout.preferredHeight = 42;
            PlaceAfterProfileText(header.transform);

            _stateText = AddText("S06EconomyState", "Saldos: —\nInventario vacío", font, 17, new Color(0.78f, 0.84f, 0.92f));
            var stateLayout = _stateText.gameObject.AddComponent<LayoutElement>();
            stateLayout.preferredHeight = 110;
            PlaceAfter(header.transform, _stateText.transform);

            _statusText = AddText("S06EconomyStatus", "", font, 16, new Color(0.4f, 0.9f, 0.6f));
            var statusLayout = _statusText.gameObject.AddComponent<LayoutElement>();
            statusLayout.preferredHeight = 46;
            PlaceAfter(_stateText.transform, _statusText.transform);

            _controls = transform;
            var reload = CreateButton("S06ReloadEconomy", "Cargar saldos e inventario", resources, font, 46, () => _ = LoadFromCloud());
            PlaceAfter(_statusText.transform, reload.transform);

            var guerrero = CreateButton("S06BuyGuerrero", "COMPRA_GUERRERO · 500 ORO", resources, font, 44,
                () => _ = _service != null ? _service.RealizarCompra("COMPRA_GUERRERO") : null);
            PlaceAfter(reload.transform, guerrero.transform);
            var caja = CreateButton("S06BuyCaja", "COMPRA_CAJA_BASICA · 100 ORO", resources, font, 44,
                () => _ = _service != null ? _service.RealizarCompra("COMPRA_CAJA_BASICA") : null);
            PlaceAfter(guerrero.transform, caja.transform);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var mago = CreateButton("S06TestInsufficientFunds", "PRUEBA · COMPRA_MAGO (1200 ORO)", resources, font, 42,
                () => _ = _service != null ? _service.RealizarCompra("COMPRA_MAGO") : null);
            PlaceAfter(caja.transform, mago.transform);
            var tamper = CreateButton("S06TestClientTampering", "PRUEBA · cliente escribe ORO = 999999", resources, font, 42,
                () => { if (_service != null) _service.DemostrarVulnerabilidadSaldos(); });
            PlaceAfter(mago.transform, tamper.transform);
#endif
        }

        private TextMeshProUGUI AddText(string name, string value, TMP_FontAsset font, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(transform, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            text.text = value;
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            return text;
        }

        private Button CreateButton(string name, string label, TMP_DefaultControls.Resources resources, TMP_FontAsset font, float height, UnityEngine.Events.UnityAction action)
        {
            var go = TMP_DefaultControls.CreateButton(resources);
            go.name = name;
            go.transform.SetParent(_controls, false);
            var button = go.GetComponent<Button>();
            button.onClick.AddListener(action);
            var image = go.GetComponent<Image>();
            if (image != null) image.color = new Color(0.18f, 0.27f, 0.4f, 1f);
            var labelText = go.GetComponentInChildren<TextMeshProUGUI>(true);
            if (labelText != null)
            {
                labelText.text = label;
                labelText.font = font;
                labelText.fontSize = 16;
                labelText.color = Color.white;
            }
            var layout = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            layout.preferredHeight = height;
            layout.minHeight = height;
            return button;
        }

        private void PlaceAfterProfileText(Transform item)
        {
            var profileText = GetComponentsInChildren<TextMeshProUGUI>(true)
                .FirstOrDefault(x => x.name == "ProfileText");
            item.SetSiblingIndex(profileText != null ? profileText.transform.GetSiblingIndex() + 1 : 1);
        }

        private static void PlaceAfter(Transform previous, Transform item)
        {
            item.SetSiblingIndex(previous.GetSiblingIndex() + 1);
        }

        private void RenderState()
        {
            if (_stateText == null || _service == null) return;
            var lines = new List<string> { "<b>Monedas</b>" };
            if (_service.Saldos?.monedas != null)
            {
                foreach (var balance in _service.Saldos.monedas)
                {
                    var currency = _service.Catalogo?.monedas?.FirstOrDefault(x => x.id == balance.id);
                    var name = currency != null ? currency.nombre : balance.id;
                    var cap = currency != null ? " / " + currency.tope : string.Empty;
                    lines.Add($"{name}: {balance.cantidad}{cap}");
                }
            }

            var heroes = _service.Inventario?.heroes ?? new List<string>();
            var objects = _service.Inventario?.objetos ?? new List<string>();
            lines.Add("<b>Inventario</b>");
            lines.Add("Héroes: " + (heroes.Count == 0 ? "vacío" : string.Join(", ", heroes)));
            lines.Add("Objetos: " + (objects.Count == 0 ? "vacío" : string.Join(", ", objects)));
            _stateText.text = string.Join("\n", lines);
        }

        private void ShowStatus(string message)
        {
            if (_statusText == null) return;
            _statusText.text = message;
            _statusText.color = message.Contains("faltan") || message.Contains("Conflicto") || message.Contains("no se pudo")
                ? new Color(1f, 0.75f, 0.3f) : new Color(0.4f, 0.9f, 0.6f);
        }
    }
}
