using System.Net;
using Sor4.Core.Catalog;
using Xunit;

namespace Sor4.Core.Tests;

public class NexusModsTests
{
    private sealed class Fake(Func<HttpRequestMessage, (HttpStatusCode, string)> reply) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Seen { get; } = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Seen.Add(r);
            var (code, body) = reply(r);
            return Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body) });
        }
    }

    private static long Later => DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds();

    [Fact]
    public void Lien_lu_sans_montrer_sa_cle()
    {
        var l = NexusLink.Parse("nxm://StreetsOfRage4/mods/12/files/34?key=a%2Bb&expires=99&user_id=5");
        Assert.Equal((12L, 34L, "a+b", 99L), (l.ModId, l.FileId, l.Key, l.Expires!.Value));
        Assert.DoesNotContain("a+b", l.ToString());
        Assert.True(l.IsExpired(DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData("https://www.nexusmods.com/streetsofrage4/mods/12")]
    [InlineData("nxm://skyrim/mods/12/files/34")]
    [InlineData("nxm://streetsofrage4/collections/abc/revisions/2")]
    [InlineData("nxm://streetsofrage4/mods/-1/files/34")]
    [InlineData("nxm://streetsofrage4/mods/12/files/../../34")]
    [InlineData("")]
    public void Liens_refuses(string lien) => Assert.Throws<FormatException>(() => NexusLink.Parse(lien));

    [Fact]
    public async Task Fichier_trouve_avec_la_cle_du_lien()
    {
        var fake = new Fake(r => (HttpStatusCode.OK, r.RequestUri!.AbsolutePath switch
        {
            var p when p.EndsWith("download_link.json") => """[{"URI":"http://non-chiffre/x"},{"URI":"https://cdn/x.zip"}]""",
            var p when p.EndsWith("/files/34.json") => """{"file_name":"..\\..\\mal.zip","size_in_bytes":123}""",
            _ => """{"name":"Mon mod","author":"Auteur"}""",
        }));
        var f = await new NexusMods(new HttpClient(fake), " cle ", "1.0").ResolveAsync(NexusLink.Parse($"nxm://streetsofrage4/mods/12/files/34?key=k&expires={Later}"));
        Assert.Equal(new NexusFile("Mon mod", "Auteur", "mal.zip", 123, "https://cdn/x.zip"), f);
        Assert.All(fake.Seen, r => Assert.Equal("cle", r.Headers.GetValues("apikey").Single()));
        Assert.Equal($"?key=k&expires={Later}"[..7], fake.Seen[^1].RequestUri!.Query[..7]);
    }

    [Fact]
    public async Task Lien_expire_refuse_sans_appel()
    {
        var fake = new Fake(_ => (HttpStatusCode.OK, "{}"));
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => new NexusMods(new HttpClient(fake), "cle", "1.0").ResolveAsync(NexusLink.Parse("nxm://streetsofrage4/mods/1/files/2?key=k&expires=5")));
        Assert.Contains("expiré", ex.Message);
        Assert.Empty(fake.Seen);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "clé personnelle")]
    [InlineData(HttpStatusCode.Forbidden, "Premium")]
    [InlineData(HttpStatusCode.InternalServerError, "500")]
    public async Task Refus_expliques_sans_montrer_la_cle(HttpStatusCode code, string attendu)
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => new NexusMods(new HttpClient(new Fake(_ => (code, "secret"))), "cle-secrete", "1.0").CheckKeyAsync());
        Assert.Contains(attendu, ex.Message);
        Assert.DoesNotContain("secret", ex.Message);
    }
}
