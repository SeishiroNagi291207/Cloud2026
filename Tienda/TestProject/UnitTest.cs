using Tienda;

namespace TestProject;

public class Tests
{
    private static EstadisticasCombatiente H(string id, int vida, int ataque, int defensa, int velocidad) =>
        new() { Id = id, Vida = vida, Ataque = ataque, Defensa = defensa, Velocidad = velocidad };

    [Test]
    public void ExperienciaIncluyeVictoriaYTurnos()
    {
        var cfg = new ConfiguracionProgresion();
        Assert.That(ReglasProgresion.ExperienciaDelCombate(cfg, true, 11), Is.EqualTo(61));
        Assert.That(ReglasProgresion.ExperienciaDelCombate(cfg, true, 30), Is.EqualTo(70));
    }

    [Test]
    public void DerrotaOtorgaExperienciaConTope()
    {
        Assert.That(ReglasProgresion.ExperienciaDelCombate(new ConfiguracionProgresion(), false, 12), Is.EqualTo(27));
    }

    [Test]
    public void ExperienciaNoAceptaTurnosNegativos()
    {
        Assert.That(ReglasProgresion.ExperienciaDelCombate(new ConfiguracionProgresion(), true, -4), Is.EqualTo(50));
    }

    [Test]
    public void AplicarSubeVariosNivelesYConservaSobrante()
    {
        var r = ReglasProgresion.Aplicar(new ConfigNiveles { CostoBase = 10, Maximo = 10 }, 1, 0, 62);
        Assert.That((r.Nivel, r.Experiencia, r.NivelesSubidos), Is.EqualTo((3, 12, 2)));
    }

    [Test]
    public void AplicarDescartaExperienciaEnNivelMaximo()
    {
        var r = ReglasProgresion.Aplicar(new ConfigNiveles { Maximo = 2, CostoBase = 10 }, 1, 10, 100);
        Assert.That((r.Nivel, r.Experiencia), Is.EqualTo((2, 0)));
    }

    [Test]
    public void BotinEsReproducibleConSemillaIndependiente()
    {
        var cfg = new ConfigBotin { Premios = new() { new PremioBotin { Id = "A", Cantidad = 1, Peso = 1 } } };
        var primero = ReglasProgresion.TirarBotin(cfg, 42)?.Id;
        var repetido = ReglasProgresion.TirarBotin(cfg, 42)?.Id;
        Assert.That(repetido, Is.EqualTo(primero));
    }

    [Test]
    public void BotinCantidadCeroRepresentaNoCaida()
    {
        var cfg = new ConfigBotin { Premios = new() { new PremioBotin { Id = "NADA", Cantidad = 0, Peso = 1 } } };
        Assert.That(ReglasProgresion.TirarBotin(cfg, 42), Is.Null);
    }

    [Test]
    public void TrofeosDeDerrotaNuncaBajanDeCero()
    {
        Assert.That(ReglasProgresion.CambioDeTrofeos(3, false, 20), Is.Zero);
        Assert.That(ReglasProgresion.CambioDeTrofeos(0, false, 20), Is.Zero);
    }

    [Test]
    public void ValidarNodoExigePrerrequisitosYNivel()
    {
        var nodo = new NodoProgresion { Id = "B", Requiere = new() { "A" }, NivelCuenta = 2 };
        Assert.That(ReglasProgresion.ValidarNodo(nodo, 10, new HashSet<string>()), Does.Contain("A"));
        Assert.That(ReglasProgresion.ValidarNodo(nodo, 1, new HashSet<string> { "A" }), Does.Contain("nivel"));
        Assert.That(ReglasProgresion.ValidarNodo(nodo, 2, new HashSet<string> { "A" }), Is.Null);
    }

    [Test]
    public void DescuentoEventoSoloAplicaAHeroesIndicados()
    {
        var ids = new[] { "HEROE_MAGO" };
        Assert.That(ReglasProgresion.PrecioConDescuento(1200, true, ids, "HEROE_MAGO", .3m), Is.EqualTo(840));
        Assert.That(ReglasProgresion.PrecioConDescuento(1200, true, ids, "HEROE_GUERRERO", .3m), Is.EqualTo(1200));
        Assert.That(ReglasProgresion.PrecioConDescuento(1200, false, ids, "HEROE_MAGO", .3m), Is.EqualTo(1200));
    }

    [Test]
    public void RankingSumaTrofeosDelRivalEnVictoria()
    {
        Assert.That(ReglasProgresion.CambioDeTrofeos(0, true, 5), Is.EqualTo(5));
    }

    [Test]
    public void RankingRestaLaMitadDeTrofeosEnDerrota()
    {
        Assert.That(ReglasProgresion.CambioDeTrofeos(10, false, 8), Is.EqualTo(6));
    }

    [Test]
    public void RankingConvierteIndiceCeroEnPrimerPuesto()
    {
        Assert.That(ReglasRanking.PuestoVisual(0), Is.EqualTo(1));
    }

    [Test]
    public void RankingClasificaCorteOro()
    {
        Assert.That(ReglasRanking.NivelPorTrofeos(200), Is.EqualTo("Oro"));
    }

    [Test]
    public void RankingClasificaCortePlata()
    {
        Assert.That(ReglasRanking.NivelPorTrofeos(100), Is.EqualTo("Plata"));
    }

    [Test]
    public void RankingCalculaCincoVecinosPorLadoEnCentro()
    {
        Assert.That((ReglasRanking.InicioVecinos(50, 5), ReglasRanking.LimiteVecinos(100, 50, 5)),
            Is.EqualTo((45, 11)));
    }

    [Test]
    public void EventoAumentaDanoMientrasEstaActivo()
    {
        var evento = EventoPrueba();
        Assert.That(ReglasEvento.AplicarFactorDano(12, evento, Utc("2026-12-06T18:00:00Z")), Is.EqualTo(15));
    }

    [Test]
    public void EventoNoAumentaDanoFueraDeVentana()
    {
        Assert.That(ReglasEvento.AplicarFactorDano(12, EventoPrueba(), Utc("2026-12-06T19:00:00Z")), Is.EqualTo(12));
    }

    [Test]
    public void EventoAplicaDescuentoAlItemElegido()
    {
        var evento = EventoPrueba();
        Assert.That(ReglasEvento.PrecioConDescuento(1200, evento, Utc("2026-12-06T18:00:00Z"), "HEROE_MAGO"), Is.EqualTo(840));
    }

    [Test]
    public void EventoAgregaBotinExclusivoSoloDuranteVentana()
    {
        var baseBotin = new ConfigBotin { Premios = new() { new PremioBotin { Id = "ORO", Cantidad = 1, Peso = 1 } } };
        var evento = EventoPrueba();
        var activo = ReglasEvento.BotinConEvento(baseBotin, evento, Utc("2026-12-06T18:00:00Z"));
        var apagado = ReglasEvento.BotinConEvento(baseBotin, evento, Utc("2026-12-06T19:00:00Z"));
        Assert.That(activo.Exists(p => p.Id == "EMBLEMA_FESTIVAL"), Is.True);
        Assert.That(apagado.Exists(p => p.Id == "EMBLEMA_FESTIVAL"), Is.False);
    }

    [Test]
    public void VentanaEventoIncluyeInicioYExcluyeFin()
    {
        var evento = EventoPrueba();
        Assert.That(evento.EstaActivo(Utc("2026-12-06T17:00:00Z")), Is.True);
        Assert.That(evento.EstaActivo(Utc("2026-12-06T19:00:00Z")), Is.False);
    }

    private static DateTime Utc(string value) => DateTime.Parse(value, null, System.Globalization.DateTimeStyles.RoundtripKind);

    private static ConfiguracionEvento EventoPrueba() => new()
    {
        Activo = true,
        InicioUtc = "2026-12-06T17:00:00Z",
        FinUtc = "2026-12-06T19:00:00Z",
        MultiplicadorDano = 1.25m,
        DescuentoTienda = .3m,
        HeroesEspeciales = new() { "HEROE_MAGO" },
        BotinExclusivo = new() { new PremioBotin { Id = "EMBLEMA_FESTIVAL", Tipo = "objeto", Cantidad = 1, Peso = 100 } }
    };

    [Test]
    public void MismaSemillaProduceElMismoBattleLog()
    {
        var propio = new[] { H("guerrero", 140, 12, 9, 8) };
        var rival = new[] { H("bandido", 110, 14, 2, 9) };

        var a = SimuladorCombate.Simular(propio, rival, 856593371);
        var b = SimuladorCombate.Simular(propio, rival, 856593371);

        Assert.That(b.Victoria, Is.EqualTo(a.Victoria));
        Assert.That(b.BattleLog, Has.Count.EqualTo(a.BattleLog.Count));
        Assert.That(b.BattleLog.Select(x => (x.Turno, x.Atacante, x.Objetivo, x.Dano, x.VidaRestante)),
            Is.EqualTo(a.BattleLog.Select(x => (x.Turno, x.Atacante, x.Objetivo, x.Dano, x.VidaRestante))));
        Assert.That(a.Victoria, Is.True);
        Assert.That(a.Turnos, Is.EqualTo(11));
        Assert.That(a.BattleLog, Has.Count.EqualTo(22));
    }

    [Test]
    public void EmpateDeVelocidadConservaElOrdenDelEquipo()
    {
        var propio = new[] { H("primero", 30, 100, 0, 5), H("segundo", 30, 100, 0, 5) };
        var rival = new[] { H("rival", 30, 1, 0, 5) };

        var resultado = SimuladorCombate.Simular(propio, rival, 7);

        Assert.That(resultado.BattleLog[0].Atacante, Is.EqualTo("primero"));
    }

    [Test]
    public void DanoNuncaEsMenorQueUno()
    {
        var resultado = SimuladorCombate.Simular(
            new[] { H("debil", 20, 1, 0, 10) },
            new[] { H("blindado", 100, 1, 99, 1) },
            123);

        Assert.That(resultado.BattleLog[0].Dano, Is.EqualTo(1));
    }

    [Test]
    public void CombateTerminaAlQuedarUnEquipoSinVivos()
    {
        var resultado = SimuladorCombate.Simular(
            new[] { H("fuerte", 50, 200, 0, 20) },
            new[] { H("debil", 20, 1, 0, 1) },
            4);

        Assert.That(resultado.Victoria, Is.True);
        Assert.That(resultado.Turnos, Is.EqualTo(1));
        Assert.That(resultado.BattleLog, Has.Count.EqualTo(1));
    }

    [Test]
    public void SimulacionRespetaElLimiteDeTurnos()
    {
        var resultado = SimuladorCombate.Simular(
            new[] { H("tanque-a", 1000, 1, 100, 5) },
            new[] { H("tanque-b", 1000, 1, 100, 5) },
            99,
            maxTurnos: 3);

        Assert.That(resultado.Turnos, Is.EqualTo(3));
        Assert.That(resultado.Victoria, Is.False);
        Assert.That(resultado.BattleLog, Has.Count.EqualTo(6));
    }

    [Test]
    public void SimulacionNoMutaLosEquiposDeEntradaYDevuelveVidasIniciales()
    {
        var propio = H("guerrero", 140, 12, 9, 8);
        var rival = H("bandido", 110, 14, 2, 9);

        var resultado = SimuladorCombate.Simular(new[] { propio }, new[] { rival }, 856593371);

        Assert.That(propio.Vida, Is.EqualTo(140));
        Assert.That(rival.Vida, Is.EqualTo(110));
        Assert.That(resultado.EquipoPropio[0].Vida, Is.EqualTo(140));
        Assert.That(resultado.EquipoRival[0].Vida, Is.EqualTo(110));
        Assert.That(resultado.BattleLog.Last().VidaRestante, Is.LessThanOrEqualTo(110));
    }

    [Test]
    public void ValidacionRechazaEquipoVacioDuplicadoOMayorDeTres()
    {
        Assert.That(SimuladorCombate.ValidarEquipo(Array.Empty<string>()), Is.Not.Null);
        Assert.That(SimuladorCombate.ValidarEquipo(new[] { "HEROE_GUERRERO", "HEROE_GUERRERO" }), Is.Not.Null);
        Assert.That(SimuladorCombate.ValidarEquipo(new[] { "a", "b", "c", "d" }), Is.Not.Null);
        Assert.That(SimuladorCombate.ValidarEquipo(new[] { "HEROE_GUERRERO" }), Is.Null);
    }

    [Test]
    public void BusquedaAmpliaHastaDiezYSeDetieneAlEncontrarDos()
    {
        Assert.That(RivalesMatchmaking.Franjas, Is.EqualTo(new[] { 2, 4, 6, 8, 10 }));
        Assert.That(RivalesMatchmaking.NecesitaAmpliar(0), Is.True);
        Assert.That(RivalesMatchmaking.NecesitaAmpliar(1), Is.True);
        Assert.That(RivalesMatchmaking.NecesitaAmpliar(2), Is.False);
    }

    [Test]
    public void BusquedaExcluyeSolicitanteYDeduplicaJugadores()
    {
        var encontrados = new[]
        {
            new RivalPublico { PlayerId = "self", Nivel = 20 },
            new RivalPublico { PlayerId = "other", Nivel = 21 },
            new RivalPublico { PlayerId = "other", Nivel = 21 }
        };

        var filtrados = RivalesMatchmaking.ExcluirSolicitante(encontrados, "self");

        Assert.That(filtrados.Select(x => x.PlayerId), Is.EqualTo(new[] { "other" }));
    }

    [Test]
    public void DefensaPublicaVaciaNoEsUnEquipoValido()
    {
        Assert.That(SimuladorCombate.ValidarEquipo(Array.Empty<string>()), Is.Not.Null);
        Assert.That(SimuladorCombate.ValidarEquipo(new[] { "HEROE_COLOSO" }), Is.Null,
            "La validez sintáctica no concede posesión; ResolverCombate valida Protected en servidor.");
    }

    [Test]
    public void SimularRechazaEquipoPropioVacio()
    {
        Assert.Throws<ArgumentException>(() => SimuladorCombate.Simular(
            Array.Empty<EstadisticasCombatiente>(), new[] { H("rival", 10, 1, 0, 1) }, 1));
    }

    [Test]
    public void SimularRechazaEquipoRivalVacio()
    {
        Assert.Throws<ArgumentException>(() => SimuladorCombate.Simular(
            new[] { H("propio", 10, 1, 0, 1) }, Array.Empty<EstadisticasCombatiente>(), 1));
    }

    [Test]
    public void SimularRechazaLimiteDeTurnosNoPositivo()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SimuladorCombate.Simular(
            new[] { H("propio", 10, 1, 0, 1) }, new[] { H("rival", 10, 1, 0, 1) }, 1, maxTurnos: 0));
    }

    [Test]
    public void ValidacionRechazaEquipoNulo()
    {
        Assert.That(SimuladorCombate.ValidarEquipo(null), Is.Not.Null);
    }

    [Test]
    public void AtaqueNoDejaVidaNegativa()
    {
        var r = SimuladorCombate.Simular(new[] { H("fuerte", 20, 500, 0, 20) },
            new[] { H("frágil", 1, 1, 0, 1) }, 33);
        Assert.That(r.BattleLog[0].VidaRestante, Is.Zero);
        Assert.That(r.VidaFinalPropio.Concat(r.EquipoRival.Select(x => x.Vida)), Has.All.GreaterThanOrEqualTo(0));
    }
}
