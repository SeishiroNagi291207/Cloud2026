using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using Unity.Services.CloudSave.Models;
using Unity.Services.RemoteConfig;
using UnityEngine;

namespace Cloud2026.Services
{
    [Serializable] public sealed class MonedaCatalogoS06 { public string id; public string nombre; public string tipo; public int inicial; public int tope; }
    [Serializable] public sealed class ItemCatalogoS06 { public string id; public string nombre; public string rareza; public bool apilable; }
    [Serializable] public sealed class CompraCatalogoS06 { public string id; public string cuestaMoneda; public int cuestaCantidad; public string entregaItem; public int entregaCantidad; }
    [Serializable] public sealed class CatalogoEconomiaS06 { public int version = 1; public MonedaCatalogoS06[] monedas; public ItemCatalogoS06[] items; public CompraCatalogoS06[] compras; }
    [Serializable] public sealed class MonedaSaldoS06 { public string id; public int cantidad; }
    [Serializable] public sealed class SaldosEconomiaS06 { public int version = 1; public List<MonedaSaldoS06> monedas = new List<MonedaSaldoS06>(); }
    [Serializable] public sealed class InventarioEconomiaS06 { public int version = 1; public List<string> objetos = new List<string>(); public List<string> heroes = new List<string>(); }

    /// <summary>
    /// Flujo didáctico del laboratorio S06: el catálogo viene de Remote Config y el cliente
    /// carga/guarda saldos e inventario en una sola escritura de Cloud Save. Este modo es
    /// deliberadamente manipulable desde un cliente modificado; el laboratorio S07 traslada
    /// esa autoridad a Cloud Code.
    /// </summary>
    public sealed class UGSEconomiaS06Service : MonoBehaviour
    {
        public const string KeySaldos = "saldos";
        public const string KeyInventario = "inventario";
        private const string CatalogKey = "catalogo_economia";

        public event Action OnSaldosActualizados;
        public event Action OnInventarioActualizado;
        public event Action<string> OnMensaje;

        public CatalogoEconomiaS06 Catalogo { get; private set; }
        public SaldosEconomiaS06 Saldos { get; private set; } = new SaldosEconomiaS06();
        public InventarioEconomiaS06 Inventario { get; private set; } = new InventarioEconomiaS06();
        public bool IsLoaded { get; private set; }
        public bool IsBusy { get; private set; }
        public string PlayerId => AuthenticationService.Instance.IsSignedIn ? AuthenticationService.Instance.PlayerId : string.Empty;

        private string _saldosWriteLock;
        private string _inventarioWriteLock;

        public async Task<bool> CargarEconomia()
        {
            if (IsBusy) return false;
            if (!AuthenticationService.Instance.IsSignedIn)
            {
                Notify("Inicia sesión antes de cargar la economía.");
                return false;
            }

            IsBusy = true;
            try
            {
                if (!TryLoadCatalog()) return false;
                await LoadStateFromCloudAsync(initializeMissing: true);
                IsLoaded = true;
                PublishState();
                Notify("Saldos e inventario cargados desde Cloud Save.");
                return true;
            }
            catch (Exception ex)
            {
                Notify("No se pudo cargar la economía desde Cloud Save: " + ex.Message);
                return false;
            }
            finally { IsBusy = false; }
        }

        public async Task<bool> RealizarCompra(string idCompra)
        {
            if (IsBusy) return false;
            if (!IsLoaded && !await CargarEconomia()) return false;
            if (Catalogo == null || string.IsNullOrWhiteSpace(idCompra)) return false;

            var compra = Catalogo.compras?.FirstOrDefault(x => x != null && x.id == idCompra);
            if (compra == null)
            {
                Notify("La compra '" + idCompra + "' no existe en catalogo_economia.");
                return false;
            }

            IsBusy = true;
            try
            {
                var saldoActual = Saldos.monedas?.FirstOrDefault(x => x.id == compra.cuestaMoneda);
                if (saldoActual == null)
                {
                    Notify("La moneda " + compra.cuestaMoneda + " no tiene saldo inicial configurado.");
                    return false;
                }

                if (saldoActual.cantidad < compra.cuestaCantidad)
                {
                    // Volvemos a leer para que el rechazo y el panel reflejen la nube; no se escribe.
                    await LoadStateFromCloudAsync(initializeMissing: false);
                    saldoActual = Saldos.monedas?.FirstOrDefault(x => x.id == compra.cuestaMoneda);
                    var tienes = saldoActual != null ? saldoActual.cantidad : 0;
                    var faltan = Math.Max(0, compra.cuestaCantidad - tienes);
                    PublishState();
                    Notify($"Te faltan {faltan} {compra.cuestaMoneda} para {idCompra}: tienes {tienes}, cuesta {compra.cuestaCantidad}. No se escribió nada.");
                    return false;
                }

                // Trabajamos sobre copias; si Cloud Save rechaza la escritura no contaminamos memoria.
                var nuevosSaldos = Clone(Saldos);
                var nuevoInventario = Clone(Inventario);
                var nuevoSaldo = nuevosSaldos.monedas.First(x => x.id == compra.cuestaMoneda);
                nuevoSaldo.cantidad -= compra.cuestaCantidad;

                var item = Catalogo.items?.FirstOrDefault(x => x != null && x.id == compra.entregaItem);
                if (item == null)
                {
                    Notify("El ítem " + compra.entregaItem + " no está definido en el catálogo.");
                    return false;
                }

                var destino = compra.entregaItem.StartsWith("HEROE_", StringComparison.Ordinal)
                    ? nuevoInventario.heroes : nuevoInventario.objetos;
                for (var i = 0; i < Math.Max(1, compra.entregaCantidad); i++) destino.Add(compra.entregaItem);

                var locks = await SaveStateAsync(nuevosSaldos, nuevoInventario, _saldosWriteLock, _inventarioWriteLock);
                _saldosWriteLock = locks.TryGetValue(KeySaldos, out var saldoLock) ? saldoLock : null;
                _inventarioWriteLock = locks.TryGetValue(KeyInventario, out var invLock) ? invLock : null;
                Saldos = nuevosSaldos;
                Inventario = nuevoInventario;
                PublishState();
                Notify($"Compra {idCompra} guardada en una sola escritura de Cloud Save.");
                return true;
            }
            catch (CloudSaveConflictException ex)
            {
                await LoadStateFromCloudAsync(initializeMissing: false);
                IsLoaded = true;
                PublishState();
                Notify("Conflicto de Cloud Save: otra sesión cambió el saldo o el inventario. Se recargó el estado de la nube; no se aplicó la compra. " + ex.Message);
                return false;
            }
            catch (CloudSaveException ex) when (ex.Reason == CloudSaveExceptionReason.Conflict)
            {
                await LoadStateFromCloudAsync(initializeMissing: false);
                IsLoaded = true;
                PublishState();
                Notify("Conflicto de Cloud Save. Se recargó el estado de la nube y no se aplicó la compra.");
                return false;
            }
            catch (Exception ex)
            {
                Notify("Cloud Save rechazó la compra; el estado local conserva la copia anterior. " + ex.Message);
                return false;
            }
            finally { IsBusy = false; }
        }

        public async void ComprarGuerrero() => await RealizarCompra("COMPRA_GUERRERO");
        public async void ComprarCajaBasica() => await RealizarCompra("COMPRA_CAJA_BASICA");
        public async void ComprarMago() => await RealizarCompra("COMPRA_MAGO");

        [ContextMenu("Lab 06/Probar fondos insuficientes (COMPRA_MAGO)")]
        public async void ProbarFondosInsuficientes() => await RealizarCompra("COMPRA_MAGO");

        [ContextMenu("Lab 06/Restaurar estado inicial de prueba")]
        public async void RestaurarEstadoInicialDePrueba()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (IsBusy) return;
            if (!IsLoaded && !await CargarEconomia()) return;

            IsBusy = true;
            try
            {
                // Este reinicio solo se expone en Editor/Development Build para poder
                // devolver al jugador de laboratorio al estado que acabamos de probar.
                var saldosIniciales = CreateInitialBalances();
                var inventarioVacio = new InventarioEconomiaS06();
                var locks = await SaveStateAsync(saldosIniciales, inventarioVacio, _saldosWriteLock, _inventarioWriteLock);
                _saldosWriteLock = locks.TryGetValue(KeySaldos, out var saldoLock) ? saldoLock : null;
                _inventarioWriteLock = locks.TryGetValue(KeyInventario, out var invLock) ? invLock : null;
                Saldos = saldosIniciales;
                Inventario = inventarioVacio;
                PublishState();
                Notify("Estado de prueba restaurado: saldos iniciales e inventario vacío.");
            }
            catch (Exception ex)
            {
                Notify("No se pudo restaurar el estado de prueba: " + ex.Message);
            }
            finally { IsBusy = false; }
#else
            Notify("La restauración de prueba solo está disponible en Editor o Development Build.");
#endif
        }

        /// <summary>Acción explícita de desarrollo para documentar que el cliente puede adulterar saldo.</summary>
        [ContextMenu("Lab 06/Demostrar vulnerabilidad: escribir ORO 999999")]
        public async void DemostrarVulnerabilidadSaldos()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!IsLoaded && !await CargarEconomia()) return;
            if (IsBusy) return;
            IsBusy = true;
            try
            {
                var copia = Clone(Saldos);
                var oro = copia.monedas.FirstOrDefault(x => x.id == "ORO");
                if (oro == null) { Notify("El catálogo no define la moneda ORO."); return; }
                oro.cantidad = 999999;
                var locks = await CloudSaveService.Instance.Data.Player.SaveAsync(
                    new Dictionary<string, SaveItem> { { KeySaldos, new SaveItem(copia, _saldosWriteLock) } });
                _saldosWriteLock = locks.TryGetValue(KeySaldos, out var saldoLock) ? saldoLock : null;
                Saldos = copia;
                OnSaldosActualizados?.Invoke();
                Notify("Demostración S06: el cliente escribió ORO = 999999 en Cloud Save. S07 debe mover esta validación al servidor.");
            }
            catch (Exception ex) { Notify("La demostración no se pudo completar: " + ex.Message); }
            finally { IsBusy = false; }
#else
            Notify("La demostración de vulnerabilidad solo está disponible en Editor o Development Build.");
#endif
        }

        private bool TryLoadCatalog()
        {
            var appConfig = RemoteConfigService.Instance.appConfig;
            if (!appConfig.HasKey(CatalogKey))
            {
                Notify("Remote Config no contiene catalogo_economia. Publica la llave en el entorno configurado.");
                return false;
            }

            Catalogo = JsonUtility.FromJson<CatalogoEconomiaS06>(appConfig.GetJson(CatalogKey, "{}"));
            if (Catalogo?.monedas == null || Catalogo.monedas.Length == 0 || Catalogo.items == null || Catalogo.compras == null)
            {
                Notify("catalogo_economia debe incluir monedas, items y compras.");
                Catalogo = null;
                return false;
            }

            Debug.Log($"[S06 Economía] Catálogo recibido: {Catalogo.monedas.Length} monedas, {Catalogo.items.Length} ítems y {Catalogo.compras.Length} compras.");
            return true;
        }

        private async Task LoadStateFromCloudAsync(bool initializeMissing)
        {
            var data = await CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string> { KeySaldos, KeyInventario });
            var hasSaldos = data.TryGetValue(KeySaldos, out var saldoItem);
            var hasInventario = data.TryGetValue(KeyInventario, out var inventarioItem);

            _saldosWriteLock = hasSaldos ? saldoItem.WriteLock : null;
            _inventarioWriteLock = hasInventario ? inventarioItem.WriteLock : null;
            Saldos = hasSaldos ? saldoItem.Value.GetAs<SaldosEconomiaS06>() : CreateInitialBalances();
            Inventario = hasInventario ? inventarioItem.Value.GetAs<InventarioEconomiaS06>() : new InventarioEconomiaS06();
            NormalizeState();

            if (initializeMissing && (!hasSaldos || !hasInventario))
            {
                // El jugador nuevo recibe el saldo inicial del catálogo y un inventario vacío.
                var locks = await SaveStateAsync(Saldos, Inventario, _saldosWriteLock, _inventarioWriteLock);
                _saldosWriteLock = locks.TryGetValue(KeySaldos, out var saldoLock) ? saldoLock : _saldosWriteLock;
                _inventarioWriteLock = locks.TryGetValue(KeyInventario, out var invLock) ? invLock : _inventarioWriteLock;
                Debug.Log("[S06 Economía] Jugador nuevo inicializado desde el catálogo y guardado en Cloud Save.");
            }

            IsLoaded = true;
        }

        private async Task<Dictionary<string, string>> SaveStateAsync(SaldosEconomiaS06 saldos, InventarioEconomiaS06 inventario, string saldoLock, string inventoryLock)
        {
            // Ambas llaves viajan en el mismo SaveAsync para que cobro y entrega sean atómicos.
            return await CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, SaveItem>
            {
                { KeySaldos, new SaveItem(saldos, saldoLock) },
                { KeyInventario, new SaveItem(inventario, inventoryLock) }
            });
        }

        private SaldosEconomiaS06 CreateInitialBalances()
        {
            var result = new SaldosEconomiaS06();
            foreach (var currency in Catalogo.monedas)
                result.monedas.Add(new MonedaSaldoS06 { id = currency.id, cantidad = currency.inicial });
            return result;
        }

        private void NormalizeState()
        {
            Saldos ??= new SaldosEconomiaS06();
            Saldos.monedas ??= new List<MonedaSaldoS06>();
            Inventario ??= new InventarioEconomiaS06();
            Inventario.heroes ??= new List<string>();
            Inventario.objetos ??= new List<string>();

            foreach (var currency in Catalogo.monedas)
            {
                if (Saldos.monedas.All(x => x.id != currency.id))
                    Saldos.monedas.Add(new MonedaSaldoS06 { id = currency.id, cantidad = currency.inicial });
            }
        }

        private void PublishState()
        {
            OnSaldosActualizados?.Invoke();
            OnInventarioActualizado?.Invoke();
        }

        private void Notify(string message)
        {
            Debug.Log("[S06 Economía] " + message);
            OnMensaje?.Invoke(message);
        }

        private static T Clone<T>(T value) where T : class
        {
            return JsonUtility.FromJson<T>(JsonUtility.ToJson(value));
        }
    }
}
