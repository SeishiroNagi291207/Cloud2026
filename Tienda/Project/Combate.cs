using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;
using Unity.Services.CloudCode.Shared;
using Unity.Services.CloudSave.Model;

namespace Tienda;

public sealed class EstadisticasCombatiente
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("vida")] public int Vida { get; set; }
    [JsonPropertyName("ataque")] public int Ataque { get; set; }
    [JsonPropertyName("defensa")] public int Defensa { get; set; }
    [JsonPropertyName("velocidad")] public int Velocidad { get; set; }
}

public sealed class RivalNpc
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("nombre")] public string Nombre { get; set; } = "";
    [JsonPropertyName("premioOro")] public int PremioOro { get; set; }
    [JsonPropertyName("trofeos")] public int Trofeos { get; set; }
    [JsonPropertyName("nivel")] public int Nivel { get; set; } = 1;
    [JsonPropertyName("heroes")] public List<EstadisticasCombatiente> Heroes { get; set; } = new();
}

public sealed class TablaHeroesCombate
{
    [JsonPropertyName("heroes")] public List<EstadisticasCombatiente> Heroes { get; set; } = new();
}

public sealed class TablaRivalesNpc
{
    [JsonPropertyName("rivales")] public List<RivalNpc> Rivales { get; set; } = new();
    [JsonPropertyName("pvp")] public RivalNpc Pvp { get; set; } = new() { Id = "pvp", Nombre = "Jugador", PremioOro = 200, Trofeos = 10 };
}

public sealed class AccionBattleLog
{
    [JsonPropertyName("turno")] public int Turno { get; set; }
    [JsonPropertyName("atacante")] public string Atacante { get; set; } = "";
    [JsonPropertyName("objetivo")] public string Objetivo { get; set; } = "";
    [JsonPropertyName("dano")] public int Dano { get; set; }
    [JsonPropertyName("vidaRestante")] public int VidaRestante { get; set; }
    [JsonPropertyName("estadoResultante")] public string EstadoResultante { get; set; } = "";
    [JsonPropertyName("vidasPropias")] public List<int> VidasPropias { get; set; } = new();
    [JsonPropertyName("vidasRivales")] public List<int> VidasRivales { get; set; } = new();
}

public sealed class ResultadoSimulacion
{
    [JsonPropertyName("victoria")] public bool Victoria { get; set; }
    [JsonPropertyName("turnos")] public int Turnos { get; set; }
    [JsonPropertyName("equipoPropio")] public List<EstadisticasCombatiente> EquipoPropio { get; set; } = new();
    [JsonPropertyName("equipoRival")] public List<EstadisticasCombatiente> EquipoRival { get; set; } = new();
    [JsonPropertyName("vidaFinalPropio")] public List<int> VidaFinalPropio { get; set; } = new();
    [JsonPropertyName("battleLog")] public List<AccionBattleLog> BattleLog { get; set; } = new();
}

public sealed class ProgresoCombate
{
    [JsonPropertyName("ganados")] public int Ganados { get; set; }
    [JsonPropertyName("perdidos")] public int Perdidos { get; set; }
    [JsonPropertyName("trofeos")] public int Trofeos { get; set; }
}

public sealed class CombateGuardado
{
    [JsonPropertyName("idOperacion")] public string IdOperacion { get; set; } = "";
    [JsonPropertyName("semilla")] public int Semilla { get; set; }
    [JsonPropertyName("idRival")] public string IdRival { get; set; } = "";
    [JsonPropertyName("nivelRival")] public int NivelRival { get; set; } = 1;
    [JsonPropertyName("equipoPropio")] public List<EstadisticasCombatiente> EquipoPropio { get; set; } = new();
    [JsonPropertyName("equipoRival")] public List<EstadisticasCombatiente> EquipoRival { get; set; } = new();
    [JsonPropertyName("victoria")] public bool Victoria { get; set; }
    [JsonPropertyName("fechaUtc")] public string FechaUtc { get; set; } = "";
    [JsonPropertyName("premioOro")] public int PremioOro { get; set; }
    [JsonPropertyName("saldoOro")] public int SaldoOro { get; set; }
    [JsonPropertyName("experienciaCuenta")] public int ExperienciaCuenta { get; set; }
    [JsonPropertyName("botin")] public PremioBotin? Botin { get; set; }
}

public sealed class RespuestaCombate
{
    [JsonPropertyName("exito")] public bool Exito { get; set; }
    [JsonPropertyName("repeticion")] public bool Repeticion { get; set; }
    [JsonPropertyName("mismoBattleLog")] public bool MismoBattleLog { get; set; }
    [JsonPropertyName("mensaje")] public string Mensaje { get; set; } = "";
    [JsonPropertyName("idRival")] public string IdRival { get; set; } = "";
    [JsonPropertyName("nivelRival")] public int NivelRival { get; set; } = 1;
    [JsonPropertyName("semilla")] public int Semilla { get; set; }
    [JsonPropertyName("victoria")] public bool Victoria { get; set; }
    [JsonPropertyName("turnos")] public int Turnos { get; set; }
    [JsonPropertyName("premioOro")] public int PremioOro { get; set; }
    [JsonPropertyName("saldoOro")] public int SaldoOro { get; set; }
    [JsonPropertyName("equipoPropio")] public List<EstadisticasCombatiente> EquipoPropio { get; set; } = new();
    [JsonPropertyName("equipoRival")] public List<EstadisticasCombatiente> EquipoRival { get; set; } = new();
    [JsonPropertyName("experienciaGanada")] public int ExperienciaGanada { get; set; }
    [JsonPropertyName("botin")] public PremioBotin? Botin { get; set; }
    [JsonPropertyName("idOperacion")] public string IdOperacion { get; set; } = "";
    [JsonPropertyName("puestoEnRanking")] public int PuestoEnRanking { get; set; }
    [JsonPropertyName("battleLog")] public List<AccionBattleLog> BattleLog { get; set; } = new();
}

/// <summary>Simulación pura y determinista. No muta los equipos recibidos.</summary>
public static class SimuladorCombate
{
    private sealed class Unidad
    {
        public EstadisticasCombatiente Datos { get; init; } = new();
        public int VidaActual { get; set; }
        public bool EsPropia { get; init; }
        public int Orden { get; init; }
    }

    public static string? ValidarEquipo(IReadOnlyList<string>? equipo)
    {
        if (equipo == null || equipo.Count is < 1 or > 3)
            return "El equipo debe incluir de uno a tres héroes.";
        if (equipo.Any(string.IsNullOrWhiteSpace))
            return "Cada héroe debe tener un identificador válido.";
        if (equipo.Distinct(StringComparer.OrdinalIgnoreCase).Count() != equipo.Count)
            return "No se permiten héroes duplicados en el equipo.";
        return null;
    }

    public static ResultadoSimulacion Simular(
        IReadOnlyList<EstadisticasCombatiente> propio,
        IReadOnlyList<EstadisticasCombatiente> rival,
        int semilla,
        int maxTurnos = 100)
    {
        if (propio == null || propio.Count == 0) throw new ArgumentException("El equipo propio está vacío.", nameof(propio));
        if (rival == null || rival.Count == 0) throw new ArgumentException("El equipo rival está vacío.", nameof(rival));
        if (maxTurnos < 1) throw new ArgumentOutOfRangeException(nameof(maxTurnos));

        var unidadesPropias = propio.Select((h, i) => CrearUnidad(h, true, i)).ToList();
        var unidadesRivales = rival.Select((h, i) => CrearUnidad(h, false, i)).ToList();
        var ordenBase = unidadesPropias.Concat(unidadesRivales).ToList();
        var random = new Random(semilla);
        var log = new List<AccionBattleLog>();
        var turnos = 0;

        for (var turno = 1; turno <= maxTurnos && HayVivos(unidadesPropias) && HayVivos(unidadesRivales); turno++)
        {
            turnos = turno;
            // LINQ OrderByDescending conserva el orden original en empates.
            var orden = ordenBase.Where(u => u.VidaActual > 0).OrderByDescending(u => u.Datos.Velocidad).ToList();
            foreach (var atacante in orden)
            {
                if (atacante.VidaActual <= 0) continue;
                var objetivos = atacante.EsPropia ? unidadesRivales : unidadesPropias;
                var objetivo = objetivos.FirstOrDefault(u => u.VidaActual > 0);
                if (objetivo == null) break;

                var variacion = random.Next(-2, 3);
                var dano = Math.Max(1, atacante.Datos.Ataque + variacion - objetivo.Datos.Defensa);
                objetivo.VidaActual = Math.Max(0, objetivo.VidaActual - dano);
                log.Add(new AccionBattleLog
                {
                    Turno = turno,
                    Atacante = atacante.Datos.Id,
                    Objetivo = objetivo.Datos.Id,
                    Dano = dano,
                    VidaRestante = objetivo.VidaActual,
                    EstadoResultante = $"{objetivo.Datos.Id}: {objetivo.VidaActual}/{objetivo.Datos.Vida}",
                    VidasPropias = unidadesPropias.Select(u => u.VidaActual).ToList(),
                    VidasRivales = unidadesRivales.Select(u => u.VidaActual).ToList()
                });

                if (!HayVivos(objetivos)) break;
            }
        }

        return new ResultadoSimulacion
        {
            Victoria = HayVivos(unidadesPropias) && !HayVivos(unidadesRivales),
            Turnos = turnos,
            EquipoPropio = unidadesPropias.Select(Congelar).ToList(),
            EquipoRival = unidadesRivales.Select(Congelar).ToList(),
            VidaFinalPropio = unidadesPropias.Select(u => u.VidaActual).ToList(),
            BattleLog = log
        };
    }

    private static Unidad CrearUnidad(EstadisticasCombatiente datos, bool propia, int orden) => new()
    {
        Datos = Copiar(datos),
        VidaActual = Math.Max(0, datos.Vida),
        EsPropia = propia,
        Orden = orden
    };

    private static bool HayVivos(IEnumerable<Unidad> equipo) => equipo.Any(u => u.VidaActual > 0);

    private static EstadisticasCombatiente Congelar(Unidad unidad)
    {
        var copia = Copiar(unidad.Datos);
        copia.Vida = Math.Max(0, unidad.Datos.Vida);
        return copia;
    }

    private static EstadisticasCombatiente Copiar(EstadisticasCombatiente h) => new()
    {
        Id = h.Id,
        Vida = h.Vida,
        Ataque = h.Ataque,
        Defensa = h.Defensa,
        Velocidad = h.Velocidad
    };
}

internal sealed class EstadoCombateProtegido
{
    public SaldosJugador Saldos { get; set; } = new();
    public ProgresoCombate Progreso { get; set; } = new();
    public CombateGuardado? UltimoCombate { get; set; }
    public InventarioJugador Inventario { get; set; } = new();
    public PerfilProgresion Perfil { get; set; } = new();
    public OperacionesJugador Operaciones { get; set; } = new();
    public string? LockSaldos { get; set; }
    public string? LockProgreso { get; set; }
    public string? LockUltimoCombate { get; set; }
    public string? LockInventario { get; set; }
    public string? LockPerfil { get; set; }
    public string? LockOperaciones { get; set; }
}

/// <summary>Endpoints de combate. PlayerId y estadísticas salen del servidor.</summary>
public sealed partial class CombateModule
{
    private const string KeyTablaHeroes = "tabla_heroes";
    private const string KeyRivales = "rivales_npc";
    private const string KeyInventario = "inventario";
    private const string KeySaldos = "saldos";
    private const string KeyProgreso = "progreso";
    private const string KeyUltimoCombate = "ultimo_combate";
    private const string KeyPerfil = "perfil";
    private const string KeyOperaciones = "operaciones";
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly IGameApiClient _api;
    private readonly ILogger<CombateModule> _logger;

    public CombateModule(IGameApiClient api, ILogger<CombateModule> logger)
    {
        _api = api;
        _logger = logger;
    }

    [CloudCodeFunction("ResolverCombate")]
    public async Task<RespuestaCombate> ResolverCombate(IExecutionContext context, List<string>? equipo, string? idRival, string? idOperacion)
    {
        var playerId = context.PlayerId;
        if (string.IsNullOrWhiteSpace(playerId)) return Error("Jugador no autenticado.");
        var errorEquipo = SimuladorCombate.ValidarEquipo(equipo);
        if (errorEquipo != null) return Error(errorEquipo);
        if (string.IsNullOrWhiteSpace(idRival)) return Error("El identificador del rival es obligatorio.");

        try
        {
            if (string.IsNullOrWhiteSpace(idOperacion)) return Error("idOperacion es obligatorio para proteger el reintento.");
            var (tablaHeroes, tablaRivales, configuracion, evento) = await LeerTablasAsync(context);
            var eventoActivo = evento.EstaActivo(DateTime.UtcNow);
            var estado = await LeerEstadoAsync(context, playerId);
            var inventario = estado.Inventario;
            if (estado.Operaciones.Ids.Contains(idOperacion, StringComparer.Ordinal))
            {
                var anterior = estado.UltimoCombate;
                if (anterior == null || !string.Equals(anterior.IdOperacion, idOperacion, StringComparison.Ordinal))
                    return new RespuestaCombate { Exito = true, Repeticion = true, IdOperacion = idOperacion,
                        Mensaje = "La operación ya se procesó; no se volvió a premiar." };
                var replay = SimuladorCombate.Simular(anterior.EquipoPropio, anterior.EquipoRival, anterior.Semilla);
                var respuestaRepetida = CrearRespuesta(replay, anterior.IdRival, anterior.Semilla, anterior.PremioOro,
                    anterior.SaldoOro, "Este combate ya se había resuelto: mismo resultado, sin volver a premiar.", true,
                    SonMismosBattleLogs(replay.BattleLog, replay.Victoria, anterior.Victoria,
                        anterior.EquipoPropio, anterior.EquipoRival, anterior.Semilla));
                respuestaRepetida.IdOperacion = idOperacion;
                respuestaRepetida.NivelRival = anterior.NivelRival;
                respuestaRepetida.ExperienciaGanada = anterior.ExperienciaCuenta;
                respuestaRepetida.Botin = anterior.Botin;
                return respuestaRepetida;
            }
            foreach (var id in equipo!)
            {
                if (!inventario.Heroes.Contains(id, StringComparer.OrdinalIgnoreCase))
                    return Error($"El héroe '{id}' no está en el inventario Protected del jugador.");
            }

            if (string.Equals(playerId, idRival, StringComparison.Ordinal))
                return Error("No puedes combatir contra tu propio jugador.");

            List<EstadisticasCombatiente> equipoRival;
            string rivalNombre;
            int premioVictoria;
            int trofeosRival;
            int nivelRival;
            var rivalNpc = tablaRivales.Rivales.FirstOrDefault(r => r.Id.Equals(idRival, StringComparison.OrdinalIgnoreCase));
            if (rivalNpc != null)
            {
                equipoRival = CopiarEquipo(rivalNpc.Heroes);
                rivalNombre = rivalNpc.Id;
                premioVictoria = rivalNpc.PremioOro;
                trofeosRival = rivalNpc.Trofeos;
                nivelRival = Math.Max(1, rivalNpc.Nivel);
            }
            else
            {
                var datosPublicos = await _api.CloudSaveData.GetPublicItemsAsync(
                    context, context.ServiceToken, context.ProjectId, idRival,
                    new List<string> { "defensa" });
                var defensaItem = datosPublicos.Data?.Results?.FirstOrDefault(i => i.Key == "defensa");
                var defensa = defensaItem?.Value == null ? null : DefensaPublicaParser.Parse(defensaItem.Value);
                if (defensa == null) return Error("El rival no tiene una defensa pública disponible.");
                nivelRival = Math.Max(1, defensa.NivelCuenta);
                var equipoDefensa = defensa.Equipo?.Select(LeerIdHeroe).ToList() ?? new List<string>();
                if (equipoDefensa.Count == 0)
                    return Error("La defensa del rival está vacía.");
                var errorDefensa = SimuladorCombate.ValidarEquipo(equipoDefensa);
                if (errorDefensa != null) return Error($"La defensa pública no es válida: {errorDefensa}");

                var inventarioRival = await LeerInventarioAsync(context, idRival);
                foreach (var heroId in equipoDefensa)
                    if (!inventarioRival.Heroes.Contains(heroId, StringComparer.OrdinalIgnoreCase))
                        return Error($"La defensa declara '{heroId}', que no está en el inventario Protected del rival.");

                equipoRival = new List<EstadisticasCombatiente>();
                foreach (var heroId in equipoDefensa)
                {
                    var statsId = NormalizarIdHeroe(heroId);
                    var stats = tablaHeroes.Heroes.FirstOrDefault(h => h.Id.Equals(statsId, StringComparison.OrdinalIgnoreCase));
                    if (stats == null) return Error($"No hay estadísticas para '{heroId}' en tabla_heroes.");
                    equipoRival.Add(Copiar(stats, heroId));
                }
                rivalNombre = idRival;
                premioVictoria = tablaRivales.Pvp.PremioOro;
                trofeosRival = tablaRivales.Pvp.Trofeos;
            }
            if (equipoRival.Count == 0) return Error($"El rival '{idRival}' no tiene combatientes configurados.");

            var propio = new List<EstadisticasCombatiente>();
            foreach (var itemId in equipo!)
            {
                var idTabla = NormalizarIdHeroe(itemId);
                var stats = tablaHeroes.Heroes.FirstOrDefault(h => h.Id.Equals(idTabla, StringComparison.OrdinalIgnoreCase));
                if (stats == null) return Error($"No hay estadísticas para '{itemId}' en tabla_heroes.");
                var datos = Copiar(stats, itemId);
                datos.Ataque = ReglasEvento.AplicarFactorDano(datos.Ataque, evento, DateTime.UtcNow);
                propio.Add(datos);
            }
            var semilla = Random.Shared.Next();
            var combate = SimuladorCombate.Simular(propio, equipoRival, semilla);
            var saldoOro = estado.Saldos.De("ORO");
            var premio = combate.Victoria ? premioVictoria : 0;
            var experiencia = ReglasProgresion.ExperienciaDelCombate(configuracion, combate.Victoria, combate.Turnos);
            var nivelCuenta = ReglasProgresion.Aplicar(configuracion.Niveles, estado.Perfil.NivelCuenta,
                estado.Perfil.Experiencia, experiencia);
            estado.Perfil.NivelCuenta = nivelCuenta.Nivel;
            estado.Perfil.Experiencia = nivelCuenta.Experiencia;
            foreach (var (heroId, index) in equipo!.Select((heroId, index) => (heroId, index)))
            {
                if (!configuracion.Experiencia.CaidosGanan && combate.VidaFinalPropio[index] <= 0) continue;
                var hero = estado.Inventario.HeroesProgreso.FirstOrDefault(h => h.Id.Equals(heroId, StringComparison.OrdinalIgnoreCase));
                if (hero == null)
                {
                    hero = new HeroeProgreso { Id = heroId };
                    estado.Inventario.HeroesProgreso.Add(hero);
                }
                var subida = ReglasProgresion.Aplicar(configuracion.Niveles, hero.Nivel, hero.Experiencia, experiencia);
                hero.Nivel = subida.Nivel;
                hero.Experiencia = subida.Experiencia;
            }
            var botinDuranteCombate = new ConfigBotin
                { Premios = ReglasEvento.BotinConEvento(configuracion.Botin, evento, DateTime.UtcNow) };
            var botin = combate.Victoria ? ReglasProgresion.TirarBotin(botinDuranteCombate, semilla) : null;
            if (botin != null)
            {
                if (string.Equals(botin.Tipo, "moneda", StringComparison.OrdinalIgnoreCase))
                {
                    var monedaBotin = estado.Saldos.Monedas.FirstOrDefault(m => m.Id == botin.Id);
                    if (monedaBotin == null) { monedaBotin = new MonedaSaldo { Id = botin.Id }; estado.Saldos.Monedas.Add(monedaBotin); }
                    monedaBotin.Cantidad = checked(monedaBotin.Cantidad + botin.Cantidad);
                    if (botin.Id.Equals("ORO", StringComparison.OrdinalIgnoreCase)) saldoOro = monedaBotin.Cantidad;
                }
                else estado.Inventario.Objetos.AddRange(Enumerable.Repeat(botin.Id, botin.Cantidad));
            }
            if (premio > 0)
            {
                var moneda = estado.Saldos.Monedas.FirstOrDefault(m => m.Id == "ORO");
                if (moneda == null)
                {
                    moneda = new MonedaSaldo { Id = "ORO", Cantidad = 0 };
                    estado.Saldos.Monedas.Add(moneda);
                }
                moneda.Cantidad = checked(moneda.Cantidad + premio);
                saldoOro = moneda.Cantidad;
            }

            if (combate.Victoria)
            {
                estado.Progreso.Ganados++;
                estado.Progreso.Trofeos += trofeosRival;
            }
            else
            {
                estado.Progreso.Perdidos++;
                estado.Progreso.Trofeos = Math.Max(0, estado.Progreso.Trofeos - trofeosRival / 2);
            }

            var guardado = new CombateGuardado
            {
                IdOperacion = idOperacion,
                Semilla = semilla,
                IdRival = rivalNombre,
                NivelRival = nivelRival,
                EquipoPropio = combate.EquipoPropio,
                EquipoRival = CopiarEquipo(equipoRival),
                Victoria = combate.Victoria,
                FechaUtc = DateTime.UtcNow.ToString("O"),
                PremioOro = premio,
                SaldoOro = saldoOro
                ,ExperienciaCuenta = experiencia,
                Botin = botin
            };
            estado.Operaciones.Ids.Add(idOperacion);
            if (estado.Operaciones.Ids.Count > 20) estado.Operaciones.Ids = estado.Operaciones.Ids.Skip(estado.Operaciones.Ids.Count - 20).ToList();
            var lote = new SetItemBatchBody(new List<SetItemBody>
            {
                new(KeySaldos, estado.Saldos, estado.LockSaldos!),
                new(KeyInventario, estado.Inventario, estado.LockInventario!),
                new(KeyProgreso, estado.Progreso, estado.LockProgreso!),
                new(KeyPerfil, estado.Perfil, estado.LockPerfil!),
                new(KeyOperaciones, estado.Operaciones, estado.LockOperaciones!),
                new(KeyUltimoCombate, guardado, estado.LockUltimoCombate!)
            });

            try
            {
                await _api.CloudSaveData.SetProtectedItemBatchAsync(
                    context, context.ServiceToken, context.ProjectId, playerId, lote);
            }
            catch (ApiException ex) when (ex.Response.StatusCode == HttpStatusCode.Conflict)
            {
                return Error("Conflicto de concurrencia (409). El combate no se guardó; vuelve a intentar.");
            }

            var puesto = await PublicarTrofeosAsync(context, estado.Progreso.Trofeos);

            var respuesta = CrearRespuesta(combate, rivalNombre, semilla, premio, saldoOro,
                combate.Victoria ? "Victoria." : "Derrota.", false);
            respuesta.IdOperacion = idOperacion;
            respuesta.NivelRival = nivelRival;
            respuesta.PuestoEnRanking = puesto;
            respuesta.ExperienciaGanada = experiencia;
            respuesta.Botin = botin;
            return respuesta;
        }
        catch (ApiException ex)
        {
            _logger.LogError(ex, "Error UGS en ResolverCombate.");
            return Error("Error de Cloud Code/UGS al resolver el combate.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error no controlado en ResolverCombate.");
            return Error("No se pudo completar el combate por un error interno.");
        }
    }

    [CloudCodeFunction("RepetirCombate")]
    public async Task<RespuestaCombate> RepetirCombate(IExecutionContext context)
    {
        var playerId = context.PlayerId;
        if (string.IsNullOrWhiteSpace(playerId)) return Error("Jugador no autenticado.");
        try
        {
            var estado = await LeerEstadoAsync(context, playerId);
            var anterior = estado.UltimoCombate;
            if (anterior == null) return Error("No existe un combate anterior para repetir.");

            var resultado = SimuladorCombate.Simular(anterior.EquipoPropio, anterior.EquipoRival, anterior.Semilla);
            var igualdad = SonMismosBattleLogs(
                resultado.BattleLog,
                resultado.Victoria,
                anterior.Victoria,
                anterior.EquipoPropio,
                anterior.EquipoRival,
                anterior.Semilla);
            return CrearRespuesta(resultado, anterior.IdRival, anterior.Semilla, anterior.PremioOro,
                anterior.SaldoOro, "Combate repetido sin premio ni escrituras.", true, igualdad);
        }
        catch (ApiException ex)
        {
            _logger.LogError(ex, "Error UGS en RepetirCombate.");
            return Error("Error de Cloud Code/UGS al repetir el combate.");
        }
    }

    [CloudCodeFunction("LeerProgreso")]
    public async Task<ProgresoCombate> LeerProgreso(IExecutionContext context)
    {
        var playerId = context.PlayerId;
        if (string.IsNullOrWhiteSpace(playerId))
            throw new InvalidOperationException("Jugador no autenticado.");
        var estado = await LeerEstadoAsync(context, playerId);
        return estado.Progreso;
    }

    private async Task<(TablaHeroesCombate heroes, TablaRivalesNpc rivales, ConfiguracionProgresion progresion, ConfiguracionEvento evento)> LeerTablasAsync(IExecutionContext context)
    {
        var resp = await _api.RemoteConfigSettings.AssignSettingsGetAsync(
            context, context.AccessToken, context.ProjectId, context.EnvironmentId, null!,
            new List<string> { KeyTablaHeroes, KeyRivales, "progresion", "campana_evento" });
        var settings = resp.Data?.Configs?.Settings;
        if (settings == null ||
            !settings.TryGetValue(KeyTablaHeroes, out var valorHeroes) ||
            !settings.TryGetValue(KeyRivales, out var valorRivales))
            throw new InvalidOperationException("Remote Config no devolvió tabla_heroes y rivales_npc.");
        var progresion = settings.TryGetValue("progresion", out var valorProgresion) && valorProgresion != null
            ? LeerJson<ConfiguracionProgresion>(valorProgresion) : new ConfiguracionProgresion();
        var evento = settings.TryGetValue("campana_evento", out var valorEvento) && valorEvento != null
            ? LeerJson<ConfiguracionEvento>(valorEvento) : new ConfiguracionEvento();
        return (LeerJson<TablaHeroesCombate>(valorHeroes), LeerJson<TablaRivalesNpc>(valorRivales), progresion, evento);
    }

    private async Task<InventarioJugador> LeerInventarioAsync(IExecutionContext context, string playerId)
    {
        var resp = await _api.CloudSaveData.GetProtectedItemsAsync(
            context, context.ServiceToken, context.ProjectId, playerId, new List<string> { KeyInventario });
        var item = resp.Data?.Results?.FirstOrDefault(i => i.Key == KeyInventario);
        return item?.Value == null
            ? new InventarioJugador()
            : LeerJson<InventarioJugador>(item.Value);
    }

    private async Task<EstadoCombateProtegido> LeerEstadoAsync(IExecutionContext context, string playerId)
    {
        var keys = new List<string> { KeySaldos, KeyInventario, KeyProgreso, KeyPerfil, KeyOperaciones, KeyUltimoCombate };
        var resp = await _api.CloudSaveData.GetProtectedItemsAsync(
            context, context.ServiceToken, context.ProjectId, playerId, keys);
        var items = resp.Data?.Results ?? new List<Item>();
        var saldos = items.FirstOrDefault(i => i.Key == KeySaldos);
        var progreso = items.FirstOrDefault(i => i.Key == KeyProgreso);
        var ultimo = items.FirstOrDefault(i => i.Key == KeyUltimoCombate);
        var inventario = items.FirstOrDefault(i => i.Key == KeyInventario);
        var perfil = items.FirstOrDefault(i => i.Key == KeyPerfil);
        var operaciones = items.FirstOrDefault(i => i.Key == KeyOperaciones);
        return new EstadoCombateProtegido
        {
            Saldos = saldos?.Value == null ? new SaldosJugador() : LeerJson<SaldosJugador>(saldos.Value),
            Progreso = progreso?.Value == null ? new ProgresoCombate() : LeerJson<ProgresoCombate>(progreso.Value),
            UltimoCombate = ultimo?.Value == null ? null : LeerJson<CombateGuardado>(ultimo.Value),
            Inventario = inventario?.Value == null ? new InventarioJugador() : LeerJson<InventarioJugador>(inventario.Value),
            Perfil = perfil?.Value == null ? new PerfilProgresion() : LeerJson<PerfilProgresion>(perfil.Value),
            Operaciones = operaciones?.Value == null ? new OperacionesJugador() : LeerJson<OperacionesJugador>(operaciones.Value),
            LockSaldos = saldos?.WriteLock,
            LockProgreso = progreso?.WriteLock,
            LockUltimoCombate = ultimo?.WriteLock,
            LockInventario = inventario?.WriteLock,
            LockPerfil = perfil?.WriteLock,
            LockOperaciones = operaciones?.WriteLock
        };
    }

    private static T LeerJson<T>(object value)
    {
        var json = value switch
        {
            string s => s,
            JsonElement e => e.GetRawText(),
            JsonDocument d => d.RootElement.GetRawText(),
            _ => value.ToString() ?? JsonSerializer.Serialize(value)
        };
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind == JsonValueKind.String)
            return JsonSerializer.Deserialize<T>(doc.RootElement.GetString() ?? "{}", JsonOptions)
                ?? throw new InvalidOperationException($"Remote Config no pudo convertirse a {typeof(T).Name}.");
        return JsonSerializer.Deserialize<T>(json, JsonOptions)
            ?? throw new InvalidOperationException($"No se pudo convertir el dato a {typeof(T).Name}.");
    }

    private static string NormalizarIdHeroe(string itemId) =>
        itemId.StartsWith("HEROE_", StringComparison.OrdinalIgnoreCase)
            ? itemId.Substring("HEROE_".Length).ToLowerInvariant()
            : itemId.ToLowerInvariant();

    private static string LeerIdHeroe(object? value) => value switch
    {
        string texto => texto,
        JsonElement json when json.ValueKind == JsonValueKind.String => json.GetString() ?? "",
        JsonElement json => json.ToString(),
        _ => value?.ToString() ?? ""
    };

    private static EstadisticasCombatiente Copiar(EstadisticasCombatiente h, string? id = null) => new()
    {
        Id = id ?? h.Id,
        Vida = h.Vida,
        Ataque = h.Ataque,
        Defensa = h.Defensa,
        Velocidad = h.Velocidad
    };

    private static List<EstadisticasCombatiente> CopiarEquipo(IEnumerable<EstadisticasCombatiente> equipo) =>
        equipo.Select(h => Copiar(h)).ToList();

    private static bool SonMismosBattleLogs(
        IReadOnlyList<AccionBattleLog> log,
        bool victoria,
        bool victoriaGuardada,
        IReadOnlyList<EstadisticasCombatiente> propio,
        IReadOnlyList<EstadisticasCombatiente> rival,
        int semilla)
    {
        var repetido = SimuladorCombate.Simular(propio, rival, semilla);
        return repetido.Victoria == victoriaGuardada &&
               repetido.Victoria == victoria &&
               repetido.BattleLog.Count == log.Count &&
               repetido.BattleLog.Zip(log).All(p =>
                   p.First.Turno == p.Second.Turno &&
                   p.First.Atacante == p.Second.Atacante &&
                   p.First.Objetivo == p.Second.Objetivo &&
                   p.First.Dano == p.Second.Dano &&
                   p.First.VidaRestante == p.Second.VidaRestante);
    }

    private static RespuestaCombate CrearRespuesta(
        ResultadoSimulacion combate,
        string idRival,
        int semilla,
        int premio,
        int saldoOro,
        string mensaje,
        bool repeticion,
        bool mismoBattleLog = false) => new()
    {
        Exito = true,
        Repeticion = repeticion,
        MismoBattleLog = repeticion && mismoBattleLog,
        Mensaje = mensaje,
        IdRival = idRival,
        NivelRival = 1,
        Semilla = semilla,
        Victoria = combate.Victoria,
        Turnos = combate.Turnos,
        PremioOro = premio,
        SaldoOro = saldoOro,
        EquipoPropio = combate.EquipoPropio,
        EquipoRival = combate.EquipoRival,
        BattleLog = combate.BattleLog
    };

    private static RespuestaCombate Error(string mensaje) => new() { Exito = false, Mensaje = mensaje };
}
