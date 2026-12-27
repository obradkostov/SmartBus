using Microsoft.Extensions.Configuration;
using NUnit.Framework;
using SmartBus.Services.Internal;

namespace SmartBus.Tests;

[TestFixture]
public class SignatureServiceTests
{
    private SignatureService _service = null!;
    private readonly DateTime _vreme = new DateTime(2030, 1, 15, 10, 30, 0);

    private static SignatureService Napravi(string tajna) =>
        new SignatureService(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["TicketSignature:Secret"] = tajna })
            .Build());

    [SetUp]
    public void SetUp() => _service = Napravi("test-secret");

    [Test]
    public void Generisi_IstiUlaz_IstiPotpis()
    {
        Assert.That(_service.GenerisiSignature(1, _vreme, 1),
                    Is.EqualTo(_service.GenerisiSignature(1, _vreme, 1)));
    }

    [Test]
    public void Generisi_RazlicitaKarta_RazlicitPotpis()
    {
        Assert.That(_service.GenerisiSignature(1, _vreme, 1),
                    Is.Not.EqualTo(_service.GenerisiSignature(2, _vreme, 1)));
    }

    [Test]
    public void Generisi_RazlicitPutnik_RazlicitPotpis()
    {
        Assert.That(_service.GenerisiSignature(1, _vreme, 1),
                    Is.Not.EqualTo(_service.GenerisiSignature(1, _vreme, 2)));
    }

    [Test]
    public void Generisi_RazlicitaTajna_RazlicitPotpis()
    {
        Assert.That(_service.GenerisiSignature(1, _vreme, 1),
                    Is.Not.EqualTo(Napravi("druga-tajna").GenerisiSignature(1, _vreme, 1)));
    }

    [Test]
    public void Proveri_ValidanPotpis_True()
    {
        var potpis = _service.GenerisiSignature(1, _vreme, 1);
        Assert.That(_service.ProveriSignature(potpis, 1, _vreme, 1), Is.True);
    }

    [Test]
    public void Proveri_DrugaKarta_False()
    {
        var potpis = _service.GenerisiSignature(1, _vreme, 1);
        Assert.That(_service.ProveriSignature(potpis, 2, _vreme, 1), Is.False);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("nije-hex")]
    [TestCase("abcdef")]
    public void Proveri_NeispravanPotpis_False(string? potpis)
    {
        Assert.That(_service.ProveriSignature(potpis!, 1, _vreme, 1), Is.False);
    }
}
