using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using SmartBus.Data;
using SmartBus.Models;
using SmartBus.Services.Internal;

namespace SmartBus.Tests;

[TestFixture]
public class PolazakFilterTests
{
    private AppDbContext _context = null!;
    private PolazakService _service = null!;
    private readonly DateTime _dan = DateTime.Today.AddDays(2);

    [SetUp]
    public void SetUp()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _context = new AppDbContext(options);
        _service = new PolazakService(_context);

        _context.Stanice.AddRange(
            new Stanica { Id = 1, Naziv = "Nis", BrojPerona = 5 },
            new Stanica { Id = 2, Naziv = "Beograd", BrojPerona = 5 });
        _context.Autobusi.Add(new Autobus { Id = 1, Model = "M", BrojSedista = 10, Prevoznik = "P" });
        _context.Polasci.AddRange(
            new Polazak { Id = 1, AutobusId = 1, StanicaOd = 1, StanicaDo = 2, VremePolaska = _dan.AddHours(8), Peron = 1, Cena = 500, Status = "aktivan" },
            new Polazak { Id = 2, AutobusId = 1, StanicaOd = 1, StanicaDo = 2, VremePolaska = _dan.AddHours(15), Peron = 2, Cena = 500, Status = "otkazan" });
        _context.SaveChanges();
    }

    [TearDown]
    public void TearDown() => _context.Dispose();

    [Test]
    public async Task Filter_PostojeciPolazak_VracaSamoAktivne()
    {
        var rez = await _service.Filter("Nis", "Beograd", _dan);
        Assert.That(rez.Count, Is.EqualTo(1));
        Assert.That(rez[0].Id, Is.EqualTo(1));
    }

    [Test]
    public async Task Filter_ObrnutSmer_VracaPrazno()
    {
        Assert.That(await _service.Filter("Beograd", "Nis", _dan), Is.Empty);
    }

    [Test]
    public async Task Filter_DrugiDatum_VracaPrazno()
    {
        Assert.That(await _service.Filter("Nis", "Beograd", _dan.AddDays(1)), Is.Empty);
    }

    [Test]
    public async Task Filter_NepostojeciGrad_VracaPrazno()
    {
        Assert.That(await _service.Filter("Pariz", "Beograd", _dan), Is.Empty);
    }

    [TestCase("", "Beograd")]
    [TestCase("   ", "Beograd")]
    [TestCase("Nis", "")]
    [TestCase("Nis", "  ")]
    public void Filter_PrazanGrad_BacaIzuzetak(string od, string doGrada)
    {
        Assert.ThrowsAsync<ArgumentException>(() => _service.Filter(od, doGrada, _dan));
    }

    [Test]
    public void Filter_NevalidanDatum_BacaIzuzetak()
    {
        Assert.ThrowsAsync<ArgumentException>(() => _service.Filter("Nis", "Beograd", default));
    }
}
