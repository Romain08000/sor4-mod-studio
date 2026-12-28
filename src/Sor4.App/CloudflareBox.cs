using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Sor4.Core.Ai;

namespace Sor4.App;

/// <summary>
/// Réglage de Cloudflare, le même dans Réglages et dans Configuration initiale : le compte, le jeton, et les demandes qui lui sont
/// confiées (longues, courtes, les deux ou aucune), séparément pour les images et pour les textes.
/// </summary>
public static class CloudflareBox
{
    /// <summary><paramref name="saved"/> : appelé après un enregistrement réussi.</summary>
    public static UIElement Build(Action? saved = null)
    {
        var studio = Services.Studio!;
        var ai = studio.State.Ai;
        var account = new TextBox { Text = ai.CloudflareAccount, Width = 420, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 8) };
        AutomationProperties.SetName(account, "Identifiant du compte Cloudflare");
        var token = new PasswordBox { Width = 420, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 8) };
        AutomationProperties.SetName(token, "Jeton Cloudflare");
        var status = Ui.Text("", 13, FontWeights.SemiBold);
        status.TextWrapping = TextWrapping.Wrap; status.MaxWidth = 760;
        void Say(string t, string color) { status.Text = t; status.Foreground = Ui.Res(color); }

        (ComboBox Box, TextBlock Sum) Choice(bool images, string current)
        {
            string usual = AiStatus.Name(images ? ai.ImageProvider : ai.TextProvider, images);
            var c = new ComboBox { Width = 420, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 2) };
            foreach (var (tag, label) in new[]
            {
                (AiSettings.UseNever, "🚫 Aucune : garder l'IA habituelle"),
                (AiSettings.UseLong, "🐢 Les demandes longues seulement"),
                (AiSettings.UseShort, "⚡ Les demandes courtes seulement"),
                (AiSettings.UseAll, "🆓 Toutes : longues et courtes"),
            }) c.Items.Add(new ComboBoxItem { Tag = tag, Content = label });
            c.SelectedItem = c.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == current) ?? c.Items[0];
            AutomationProperties.SetName(c, images ? "Images confiées à Cloudflare" : "Textes confiés à Cloudflare");
            var sum = Ui.Muted(""); sum.Margin = new Thickness(0, 0, 0, 10);
            void Upd()
            {
                string use = Use(c);
                string Who(AiJob j) => AiSettings.Uses(use, j) ? "Cloudflare" : usual;
                sum.Text = images
                    ? $"🐢 Longues (carte de niveau, histoire, une arène par lieu) ➜ {Who(AiJob.Long)}\n⚡ Courtes (une arène, une retouche) ➜ {Who(AiJob.Short)}"
                    : $"🐢 Longues (imaginer une histoire, analyser plusieurs cartes) ➜ {Who(AiJob.Long)}\n⚡ Courtes (analyser une carte) ➜ {Who(AiJob.Short)}";
            }
            c.SelectionChanged += (_, _) => Upd(); Upd();
            return (c, sum);
        }
        static string Use(ComboBox c) => (string)((ComboBoxItem)c.SelectedItem).Tag;
        var (img, imgSum) = Choice(true, ai.CloudflareImages);
        var (txt, txtSum) = Choice(false, ai.CloudflareTexts);

        async Task<bool> TestAsync()
        {
            var tmp = ai.Clone(); tmp.CloudflareAccount = account.Text.Trim(); tmp.ImageProvider = AiSettings.Cloudflare;
            var k = AiKeyStore.Load();
            if (token.Password.Length > 0) k = k with { Cloudflare = token.Password };
            Say("🔌 Cloudflare : vérification…", "Texte2");
            var err = await new AiClient(Services.Http, tmp, k).TestCloudflareAsync();
            if (err == null) Say("✅ Cloudflare répond : le compte et le jeton sont bons (aucune part gratuite dépensée).", "J3");
            else Say("❌ " + err, "Rouge");
            return err == null;
        }
        var test = Ui.Button("🔌 Tester Cloudflare", async (_, _) => await TestAsync());
        AutomationProperties.SetName(test, "Tester Cloudflare");
        var save = Ui.Button("💾 Enregistrer Cloudflare", (_, _) =>
        {
            string acc = account.Text.Trim();
            bool used = Use(img) != AiSettings.UseNever || Use(txt) != AiSettings.UseNever;
            if ((used || acc.Length > 0) && !AiClient.CloudflareAccountOk(acc)) { Say("❌ L'identifiant du compte doit faire 32 caractères (chiffres et lettres a à f). Rien n'a été enregistré.", "Rouge"); return; }
            if (used && token.Password.Trim().Length == 0 && string.IsNullOrEmpty(AiKeyStore.Load().Cloudflare)) { Say("❌ Il manque le jeton : sans lui, Cloudflare ne peut rien faire. Rien n'a été enregistré.", "Rouge"); return; }
            try { if (token.Password.Trim().Length > 0) AiKeyStore.Save(null, null, null, cloudflare: token.Password); }
            catch (Exception ex) { Say("❌ Jeton non enregistré : " + ex.Message, "Rouge"); return; }
            token.Clear();
            ai.CloudflareAccount = acc; ai.CloudflareImages = Use(img); ai.CloudflareTexts = Use(txt);
            studio.SaveState();
            Say("✅ Enregistré. " + (used ? "Les demandes choisies partiront chez Cloudflare." : "Cloudflare ne sert pas : l'IA habituelle fait tout."), "J3");
            saved?.Invoke();
        });
        AutomationProperties.SetName(save, "Enregistrer Cloudflare");
        bool known = !string.IsNullOrEmpty(AiKeyStore.Load().Cloudflare);
        return Ui.Stack(
            Ui.Muted("Gratuit, sans carte bancaire et sans carte graphique. Compte : dash.cloudflare.com ➜ menu « AI » ➜ « Workers AI » ➜ « Use REST API ». " +
                     "Copiez l'« Account ID » ci-dessous, puis « Create a Workers AI API Token » ➜ « Create API Token » et copiez le jeton."),
            Ui.Text("🆔 Identifiant du compte (Account ID)", 13, FontWeights.SemiBold), account,
            Ui.Text("🔑 Jeton — " + (known ? "enregistré ✔️ (laisser vide pour le garder)" : "aucun jeton enregistré"), 13, FontWeights.SemiBold), token,
            Ui.Text("🖼️ Quelles images confier à Cloudflare ?", 13, FontWeights.SemiBold), img, imgSum,
            Ui.Text("🧠 Quels textes confier à Cloudflare ?", 13, FontWeights.SemiBold), txt, txtSum,
            Ui.Muted("Part gratuite : 10 000 neurones par jour, remis à zéro à 1 h du matin (2 h en été). Estimations : une carte de niveau 1 500 à 2 500 " +
                     "(3 000 à 5 000 en qualité haute), une arène 160 à 270, un texte moins de 500. Quand la part est épuisée, la demande s'arrête avec un message : " +
                     "le logiciel ne change pas d'IA sans vous le dire."),
            Ui.Row(test, save), status);
    }
}
