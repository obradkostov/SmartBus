using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NUnit.Framework;
using SmartBus.Data;
using SmartBus.DTOs.KartaDto;
using SmartBus.Models;
using SmartBus.Services.Internal;

namespace SmartBus.Tests;

[TestFixture]
public class KartaCrudTests
{
    private AppDbContext _context = null!;
    private KartaService _service = null!;

    [SetUp]
    public void SetUp()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _context = new AppDbContext(options);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["TicketSignature:Secret"] = "test-secret" })
            .Build();
        _service = new KartaService(_context, new SignatureService(config));

        _context.Korisnici.Add(new Korisnik { Id = 1, Ime = "Putnik", Email = "putnik@test.rs", Lozinka = "x", Uloga = "putnik" });
        _context.Stanice.AddRange(
            new Stanica { Id = 1, Naziv = "Nis", BrojPerona = 5 },
            new Stanica { Id = 2, Naziv = "Beograd", BrojPerona = 5 });
        _context.Autobusi.Add(new Autobus { Id = 1, Model = "M", BrojSedista = 10, Prevoznik = "P" });
        for (int i = 1; i <= 10; i++)
            _context.Sedista.Add(new Sediste { AutobusId = 1, Broj = i, Status = "slobodno" });
        _context.Polasci.Add(new Polazak
        {
            Id = 1, AutobusId = 1, StanicaOd = 1, StanicaDo = 2,
            VremePolaska = DateTime.UtcNow.AddDays(1), Peron = 1, Cena = 1000, Status = "aktivan"
        });
        _context.SaveChanges();
    }

    [TearDown]
    public void TearDown() => _context.Dispose();

    private Task<ResponseKartaDto> Kupi(int sediste) =>
        _service.Create(new CreateKartaDto { Email = "putnik@test.rs", PolazakId = 1, Sediste = sediste });

    [Test]
    public async Task Delete_PostojecaKarta_BrisePoKartu()
    {
        var karta = await Kupi(3);

        await _service.Delete(karta.Id);

        Assert.That(_context.Karte.Find(karta.Id), Is.Null);
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(9999)]
    public void Delete_NepostojecaKarta_BacaIzuzetak(int id)
    {
        var ex = Assert.ThrowsAsync<Exception>(() => _service.Delete(id));
        Assert.That(ex!.Message, Is.EqualTo("Nema karte"));
    }

    [Test]
    public async Task Update_PostojecaKarta_MenjaPodatke()
    {
        var karta = await Kupi(3);

        var rez = await _service.Update(new UpdateKartaDto { Id = karta.Id, Sediste = 4, Cena = 800, Status = "kupljena" });

        Assert.That(_context.Karte.Find(karta.Id)!.BrojSedista, Is.EqualTo(4));
        Assert.That(rez.Cena, Is.EqualTo(800));
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(9999)]
    public void Update_NepostojecaKarta_BacaIzuzetak(int id)
    {
        var ex = Assert.ThrowsAsync<Exception>(() =>
            _service.Update(new UpdateKartaDto { Id = id, Sediste = 1, Cena = 100, Status = "kupljena" }));
        Assert.That(ex!.Message, Is.EqualTo("Nema karte"));
    }
}
