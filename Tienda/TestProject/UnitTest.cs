using Tienda;

namespace TestProject;

public class Tests
{
    private static EstadisticasCombatiente H(string id, int vida, int ataque, int defensa, int velocidad) =>
        new() { Id = id, Vida = vida, Ataque = ataque, Defensa = defensa, Velocidad = velocidad };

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
}
