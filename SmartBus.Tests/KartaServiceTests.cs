using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NUnit.Framework;
using SmartBus.Data;
using SmartBus.DTOs.KartaDto;
using SmartBus.Models;
using SmartBus.Services.Internal;

namespace SmartBus.Tests;

[TestFixture]
public class KartaServiceTests
{
    private AppDbContext _context = null!;
    private SignatureService _signature = null!;
    private KartaService _service = null!;

    // Podaci iz SetUp-a: putnik (id 1), kontrolor (id 2), polazak (id 1) sa 10 sedista
    private const int PutnikId = 1;
    private const int KontrolorId = 2;
    private const int PolazakId = 1;
    private const string PutnikEmail = "putnik@test.rs";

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
        _signature = new SignatureService(config);
        _service = new KartaService(_context, _signature);

        _context.Korisnici.AddRange(
            new Korisnik { Id = 1, Ime = "Putnik", Email = PutnikEmail, Lozinka = "x", Uloga = "putnik" },
            new Korisnik { Id = 2, Ime = "Kontrolor", Email = "kontrolor@test.rs", Lozinka = "x", Uloga = "kontrolor" },
            new Korisnik { Id = 3, Ime = "Drugi", Email = "drugi@test.rs", Lozinka = "x", Uloga = "putnik" });
        _context.Stanice.AddRange(
            new Stanica { Id = 1, Naziv = "Nis", BrojPerona = 5 },
            new Stanica { Id = 2, Naziv = "Beograd", BrojPerona = 5 });
        _context.Autobusi.Add(new Autobus { Id = 1, Model = "Mercedes", BrojSedista = 10, Prevoznik = "Test" });
        for (int i = 1; i <= 10; i++)
            _context.Sedista.Add(new Sediste { AutobusId = 1, Broj = i, Status = "slobodno" });
        _context.Polasci.Add(new Polazak
        {
            Id = PolazakId, AutobusId = 1, StanicaOd = 1, StanicaDo = 2,
            VremePolaska = DateTime.UtcNow.AddDays(1), Peron = 1, Cena = 1000, Status = "aktivan"
        });
        _context.SaveChanges();
    }

    [TearDown]
    public void TearDown() => _context.Dispose();

    private Task<ResponseKartaDto> Kupi(int sediste, string email = PutnikEmail, int polazakId = PolazakId) =>
        _service.Create(new CreateKartaDto { Email = email, PolazakId = polazakId, Sediste = sediste });

    // ---------- KUPOVINA KARTE ----------

    [Test]
    public async Task Create_Valid_VracaKartuSaCenomPolaska()
    {
        var karta = await Kupi(3);

        Assert.That(karta.Sediste, Is.EqualTo(3));
        Assert.That(karta.Cena, Is.EqualTo(1000));
        Assert.That(karta.Status, Is.EqualTo("kupljena"));
        Assert.That(karta.Email, Is.EqualTo(PutnikEmail));
    }

    [Test]
    public async Task Create_Valid_SedistePostajeZauzeto()
    {
        await Kupi(3);

        var sediste = _context.Sedista.First(s => s.AutobusId == 1 && s.Broj == 3);
        Assert.That(sediste.Status, Is.EqualTo("zauzeto"));
    }

    [TestCase(1)]   // prvo sediste
    [TestCase(10)]  // poslednje sediste
    public async Task Create_GranicaSedista_Valid(int broj)
    {
        var karta = await Kupi(broj);
        Assert.That(karta.Sediste, Is.EqualTo(broj));
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(11)]
    [TestCase(1000)]
    public void Create_NepostojeceSediste_BacaIzuzetak(int broj)
    {
        var ex = Assert.ThrowsAsync<ArgumentException>(() => Kupi(broj));
        Assert.That(ex!.Message, Does.Contain("ne postoji"));
    }

    [Test]
    public async Task Create_ZauzetoSediste_BacaIzuzetak()
    {
        await Kupi(5);

        var ex = Assert.ThrowsAsync<Exception>(() => Kupi(5, "drugi@test.rs"));
        Assert.That(ex!.Message, Is.EqualTo("Sediste je zauzeto"));
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Create_PrazanEmail_BacaIzuzetak(string email)
    {
        Assert.ThrowsAsync<ArgumentException>(() => Kupi(1, email));
    }

    [Test]
    public void Create_NepostojeciPolazak_BacaIzuzetak()
    {
        var ex = Assert.ThrowsAsync<Exception>(() => Kupi(1, PutnikEmail, 9999));
        Assert.That(ex!.Message, Is.EqualTo("Nema polaska"));
    }

    [Test]
    public void Create_NepostojeciKorisnik_BacaIzuzetak()
    {
        var ex = Assert.ThrowsAsync<Exception>(() => Kupi(1, "nema@test.rs"));
        Assert.That(ex!.Message, Is.EqualTo("Nema korisnika"));
    }

    // ---------- PREGLED KARATA / ZAUZETA SEDISTA ----------

    [Test]
    public async Task Read_VracaSamoKarteTogKorisnika()
    {
        await Kupi(1);
        await Kupi(2);
        await Kupi(3, "drugi@test.rs");

        var karte = await _service.Read(PutnikId);

        Assert.That(karte.Count(), Is.EqualTo(2));
    }

    [Test]
    public void Read_NepostojeciKorisnik_BacaIzuzetak()
    {
        var ex = Assert.ThrowsAsync<Exception>(() => _service.Read(9999));
        Assert.That(ex!.Message, Is.EqualTo("Nema korisnika"));
    }

    [Test]
    public async Task ZauzetaSedista_VracaKupljenaSedista()
    {
        await Kupi(2);
        await Kupi(7);

        var zauzeta = (await _service.ZauzetaSedista(PolazakId)).ToList();

        Assert.That(zauzeta, Is.EquivalentTo(new[] { 2, 7 }));
    }

    [Test]
    public async Task ZauzetaSedista_OtkazanaKartaSeNeBroji()
    {
        var karta = await Kupi(2);
        await _service.OtkaziKartu(karta.Id);

        var zauzeta = await _service.ZauzetaSedista(PolazakId);

        Assert.That(zauzeta, Is.Empty);
    }

    // ---------- OTKAZIVANJE ----------

    [Test]
    public async Task OtkaziKartu_Valid_OslobadjaSediste()
    {
        var karta = await Kupi(4);

        var rezultat = await _service.OtkaziKartu(karta.Id);

        Assert.That(rezultat, Is.True);
        Assert.That(_context.Karte.Find(karta.Id)!.Status, Is.EqualTo("otkazana"));
        Assert.That(_context.Sedista.First(s => s.Broj == 4).Status, Is.EqualTo("slobodno"));
    }

    [Test]
    public async Task OtkaziKartu_PosleOtkazivanjaSedisteSeMozeKupitiPonovo()
    {
        var karta = await Kupi(4);
        await _service.OtkaziKartu(karta.Id);

        var nova = await Kupi(4, "drugi@test.rs");

        Assert.That(nova.Sediste, Is.EqualTo(4));
    }

    [Test]
    public async Task OtkaziKartu_VecOtkazana_BacaIzuzetak()
    {
        var karta = await Kupi(4);
        await _service.OtkaziKartu(karta.Id);

        Assert.ThrowsAsync<Exception>(() => _service.OtkaziKartu(karta.Id));
    }

    [Test]
    public async Task OtkaziKartu_VecValidirana_BacaIzuzetak()
    {
        var karta = await Kupi(4);
        await _service.ValidirajKartu(NovaValidacija(karta.Id, PutnikId), KontrolorId);

        var ex = Assert.ThrowsAsync<Exception>(() => _service.OtkaziKartu(karta.Id));
        Assert.That(ex!.Message, Does.Contain("validirana"));
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(9999)]
    public void OtkaziKartu_NepostojecaKarta_BacaIzuzetak(int id)
    {
        var ex = Assert.ThrowsAsync<Exception>(() => _service.OtkaziKartu(id));
        Assert.That(ex!.Message, Is.EqualTo("Karta ne postoji"));
    }

    // ---------- POTPIS I VALIDACIJA (kontrolor) ----------

    private ValidacijaKarteDto NovaValidacija(int kartaId, int putnikId)
    {
        var potpis = _service.GetSignature(kartaId, putnikId).Result;
        return new ValidacijaKarteDto { KartaId = kartaId, Signature = potpis! };
    }

    [Test]
    public async Task GetSignature_Vlasnik_VracaPotpis()
    {
        var karta = await Kupi(1);

        var potpis = await _service.GetSignature(karta.Id, PutnikId);

        Assert.That(potpis, Is.Not.Null.And.Not.Empty);
    }

    [Test]
    public async Task GetSignature_DrugiKorisnik_VracaNull()
    {
        var karta = await Kupi(1);

        var potpis = await _service.GetSignature(karta.Id, 3);

        Assert.That(potpis, Is.Null);
    }

    [Test]
    public async Task GetSignature_NepostojecaKarta_VracaNull()
    {
        Assert.That(await _service.GetSignature(9999, PutnikId), Is.Null);
    }

    [Test]
    public async Task ValidirajKartu_ValidanPotpis_Uspeva()
    {
        var karta = await Kupi(1);

        var rez = await _service.ValidirajKartu(NovaValidacija(karta.Id, PutnikId), KontrolorId);

        Assert.That(rez.Validirana, Is.True);
        var u_bazi = _context.Karte.Find(karta.Id)!;
        Assert.That(u_bazi.Status, Is.EqualTo("validirana"));
        Assert.That(u_bazi.KontrolorId, Is.EqualTo(KontrolorId));
    }

    [Test]
    public async Task ValidirajKartu_DrugiPutVecValidirana()
    {
        var karta = await Kupi(1);
        await _service.ValidirajKartu(NovaValidacija(karta.Id, PutnikId), KontrolorId);

        var rez = await _service.ValidirajKartu(NovaValidacija(karta.Id, PutnikId), KontrolorId);

        Assert.That(rez.Validirana, Is.False);
        Assert.That(rez.Poruka, Is.EqualTo("Karta je vec validirana."));
    }

    [TestCase("pogresan-potpis")]
    [TestCase("abcdef")]
    [TestCase("")]
    public async Task ValidirajKartu_NeispravanPotpis_Odbijena(string potpis)
    {
        var karta = await Kupi(1);

        var rez = await _service.ValidirajKartu(
            new ValidacijaKarteDto { KartaId = karta.Id, Signature = potpis }, KontrolorId);

        Assert.That(rez.Validirana, Is.False);
        Assert.That(_context.Karte.Find(karta.Id)!.Status, Is.EqualTo("kupljena"));
    }

    [Test]
    public async Task ValidirajKartu_PotpisDrugeKarte_Odbijen()
    {
        var k1 = await Kupi(1);
        var k2 = await Kupi(2);
        var potpisK2 = (await _service.GetSignature(k2.Id, PutnikId))!;

        var rez = await _service.ValidirajKartu(
            new ValidacijaKarteDto { KartaId = k1.Id, Signature = potpisK2 }, KontrolorId);

        Assert.That(rez.Validirana, Is.False);
    }

    [Test]
    public async Task ValidirajKartu_NepostojecaKarta_Odbijena()
    {
        var rez = await _service.ValidirajKartu(
            new ValidacijaKarteDto { KartaId = 9999, Signature = "abc" }, KontrolorId);

        Assert.That(rez.Validirana, Is.False);
        Assert.That(rez.Poruka, Is.EqualTo("Karta ne postoji."));
    }

    [Test]
    public async Task ValidirajKartu_OtkazanaKarta_Odbijena()
    {
        var karta = await Kupi(1);
        var dto = NovaValidacija(karta.Id, PutnikId);
        await _service.OtkaziKartu(karta.Id);

        var rez = await _service.ValidirajKartu(dto, KontrolorId);

        Assert.That(rez.Validirana, Is.False);
    }

    [Test]
    public async Task ValidirajKartu_PolazakVecProsao_Odbijena()
    {
        var karta = await Kupi(1);
        // pomerimo polazak u proslost, pa tek onda uzmemo potpis (potpis zavisi od vremena polaska)
        _context.Polasci.Find(PolazakId)!.VremePolaska = DateTime.UtcNow.AddDays(-1);
        _context.SaveChanges();
        var dto = NovaValidacija(karta.Id, PutnikId);

        var rez = await _service.ValidirajKartu(dto, KontrolorId);

        Assert.That(rez.Validirana, Is.False);
        Assert.That(rez.Poruka, Is.EqualTo("Polazak je vec prosao."));
    }
}
