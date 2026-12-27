using Sor4.Core.Ai;
using Xunit;

namespace Sor4.Core.Tests;

/// <summary>Cloudflare Workers AI : formulaire envoyé, lecture de la réponse, messages d'erreur, estimation de la part gratuite.</summary>
public class CloudflareTests
{
    static AiSettings Settings(string account = "0123456789abcdef0123456789ABCDEF") => new() { ImageProvider = AiSettings.Cloudflare, CloudflareAccount = account };

    [Fact]
    public void PretSeulementAvecCompteEtJeton()
    {
        var http = new HttpClient();
        Assert.True(new AiClient(http, Settings(), new AiKeys(null, null, null, Cloudflare: "jeton")).CanDraw);
        Assert.False(new AiClient(http, Settings(), new AiKeys(null, null, null)).CanDraw);
        Assert.False(new AiClient(http, Settings("pas-un-compte"), new AiKeys(null, null, null, Cloudflare: "jeton")).CanDraw);
        var c = new AiClient(http, Settings(), new AiKeys(null, null, null, Cloudflare: "jeton"));
        Assert.True(c.PaintsSections);
        Assert.True(c.EditsByReference);
        Assert.False(c.CanChain); // pas de finition par zones masquées
        Assert.Equal((1920, 832), c.ImageSize);
        c.Tall = true;
        Assert.Equal((1920, 1408), c.ImageSize);
    }

    [Fact]
    public async Task FormulaireMultipartAvecReference()
    {
        using var form = AiClient.CloudflareForm("une ruelle", new byte[] { 1, 2, 3 }, (1L << 40) + 5, 1925, 830);
        var parts = form.ToDictionary(p => p.Headers.ContentDisposition!.Name!.Trim('"'), p => p);
        Assert.Equal(new[] { "prompt", "width", "height", "seed", "input_image_0" }, parts.Keys);
        Assert.Equal("1920", await parts["width"].ReadAsStringAsync());   // borné à 1 920 et multiple de 16
        Assert.Equal("816", await parts["height"].ReadAsStringAsync());
        Assert.True(long.Parse(await parts["seed"].ReadAsStringAsync()) <= int.MaxValue);
        Assert.Equal("image/png", parts["input_image_0"].Headers.ContentType!.MediaType);
        using var sans = AiClient.CloudflareForm("x", null, 1, 1024, 832);
        Assert.DoesNotContain(sans, p => p.Headers.ContentDisposition!.Name!.Contains("input_image"));
    }

    [Fact]
    public void LitImageEtErreurs()
    {
        Assert.Equal(new byte[] { 1, 2, 3 }, AiClient.CloudflareImage("{\"result\":{\"image\":\"AQID\"},\"success\":true}"));
        Assert.Null(AiClient.CloudflareImage("{\"result\":{},\"success\":false}"));
        Assert.Null(AiClient.CloudflareImage("pas du json"));
        string quota = AiClient.CloudflareError(429, "{\"errors\":[{\"code\":4006,\"message\":\"you have used up your daily free allocation of 10,000 neurons\"}]}");
        Assert.Contains("part gratuite du jour", quota);
        Assert.Contains("jeton", AiClient.CloudflareError(401, "{\"errors\":[{\"code\":10000,\"message\":\"Authentication error\"}]}"));
        Assert.Contains("identifiant du compte", AiClient.CloudflareError(404, "{}"));
    }

    [Fact]
    public void EstimationDesNeurones()
    {
        Assert.Equal(104.2, AiClient.CloudflareNeurons(512, 512), 1);              // le premier mégapixel est toujours compté
        Assert.InRange(AiClient.CloudflareNeurons(1920, 832), 150, 165);
        double niveau = AiClient.CloudflareMapNeurons(21000, false, 0);              // 7 tronçons et 6 raccords
        Assert.InRange(niveau, 1500, 2500);
        Assert.True(AiClient.CloudflareMapNeurons(21000, true, 0) > niveau);
        Assert.InRange(AiClient.CloudflareMapNeurons(2400, false, 0, arena: true), 150, 165);
        Assert.True(AiClient.CloudflareAccountOk(" 0123456789abcdef0123456789abcdef "));
        Assert.False(AiClient.CloudflareAccountOk("0123"));
    }

    [Theory]
    [InlineData(AiSettings.UseNever, AiSettings.Local, AiSettings.Local)]
    [InlineData(AiSettings.UseLong, AiSettings.Cloudflare, AiSettings.Local)]
    [InlineData(AiSettings.UseShort, AiSettings.Local, AiSettings.Cloudflare)]
    [InlineData(AiSettings.UseAll, AiSettings.Cloudflare, AiSettings.Cloudflare)]
    public void DemandesConfieesSelonLeurLongueur(string use, string forLong, string forShort)
    {
        var s = new AiSettings { ImageProvider = AiSettings.Local, TextProvider = AiSettings.Local, CloudflareImages = use };
        Assert.Equal(forLong, s.For(AiJob.Long).ImageProvider);
        Assert.Equal(forShort, s.For(AiJob.Short).ImageProvider);
        Assert.Equal(AiSettings.Local, s.For(AiJob.Long).TextProvider);   // images et textes se règlent séparément
        s.CloudflareImages = AiSettings.UseNever; s.CloudflareTexts = use;
        Assert.Equal(forLong, s.For(AiJob.Long).TextProvider);
        Assert.Equal(forShort, s.For(AiJob.Short).TextProvider);
        Assert.Equal(AiSettings.Local, s.ImageProvider);                  // l'IA habituelle n'est pas modifiée
    }

    [Fact]
    public void ReglageDe033Repris()
    {
        var s = new AiSettings { ImageProvider = AiSettings.Cloudflare, LocalUrl = "http://localhost:8888" };
        s.Upgrade();
        Assert.Equal(AiSettings.UseAll, s.CloudflareImages);
        Assert.Equal(AiSettings.Local, s.ImageProvider);
        Assert.Equal(AiSettings.Cloudflare, s.For(AiJob.Short).ImageProvider);
    }

    private sealed class Fake(int status, string answer) : HttpMessageHandler
    {
        public string Url = "", Body = "", Auth = "";
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Url = r.RequestUri!.ToString(); Body = await r.Content!.ReadAsStringAsync(ct); Auth = r.Headers.Authorization?.ToString() ?? "";
            return new HttpResponseMessage((System.Net.HttpStatusCode)status) { Content = new StringContent(answer) };
        }
    }

    private static AiClient Text(Fake f, string? token = "jeton") =>
        new(new HttpClient(f), new AiSettings { CloudflareAccount = Settings().CloudflareAccount, CloudflareTexts = AiSettings.UseAll }.For(AiJob.Long), new AiKeys(null, null, null, Cloudflare: token));

    [Fact]
    public async Task TexteEtRegardChezCloudflare()
    {
        var f = new Fake(200, "{\"choices\":[{\"message\":{\"content\":\"{\\\"ok\\\":true}\"}}]}");
        var c = Text(f);
        Assert.True(c.CanDesign); Assert.True(c.CanSee);
        Assert.Contains("ok", await c.DesignAsync("sys", "demande"));
        Assert.EndsWith("/0123456789abcdef0123456789ABCDEF/ai/v1/chat/completions", f.Url);
        Assert.Equal("Bearer jeton", f.Auth);
        Assert.Contains(AiSettings.CloudflareGemma, f.Body);
        Assert.Contains("max_completion_tokens", f.Body);
        Assert.DoesNotContain("response_format", f.Body);
        await c.SeeAsync("sys", "regarde", new byte[] { 1, 2, 3 });
        Assert.Contains("image_url", f.Body);
        Assert.False(Text(f, null).CanDesign);
        Assert.False(Text(f, null).CanSee);
    }

    [Fact]
    public async Task PartEpuiseeDiteClairementPourLesTextes()
    {
        var f = new Fake(429, "{\"errors\":[{\"code\":4006,\"message\":\"you have used up your daily free allocation of 10,000 neurons\"}]}");
        var ex = await Assert.ThrowsAsync<AiException>(() => Text(f).DesignAsync("sys", "demande"));
        Assert.Contains("part gratuite du jour", ex.Message);
        Assert.Contains("IA habituelle", ex.Message);
    }
}
