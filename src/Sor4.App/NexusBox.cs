using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Sor4.Core.Catalog;

namespace Sor4.App;

/// <summary>Réglage des téléchargements directs depuis Nexus Mods : clé personnelle et association des liens.</summary>
public static class NexusBox
{
    public static UIElement Build()
    {
        var host = new StackPanel();
        void Draw(string? message = null, string color = "J3")
        {
            host.Children.Clear();
            bool known = !string.IsNullOrEmpty(AiKeyStore.Nexus), linked = NexusLinks.IsRegistered;
            var status = Ui.Text(message ?? "", 13, FontWeights.SemiBold, Ui.Res(color));
            status.TextWrapping = TextWrapping.Wrap;
            var key = new PasswordBox { Width = 420, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 8) };
            AutomationProperties.SetName(key, "Clé personnelle Nexus Mods");
            var save = Ui.Button("💾 Vérifier et enregistrer la clé", async (s, _) =>
            {
                string k = key.Password.Trim();
                if (k.Length == 0) { status.Text = "Collez d'abord votre clé."; status.Foreground = Ui.Res("Rouge"); return; }
                ((Button)s).IsEnabled = false;
                status.Text = "Vérification auprès de Nexus Mods…"; status.Foreground = Ui.Res("Texte2");
                try
                {
                    string name = await new NexusMods(Services.Http, k, Services.Version).CheckKeyAsync();
                    AiKeyStore.SaveNexus(k);
                    Draw($"✅ Bonjour {name}, votre clé est enregistrée.");
                }
                catch (Exception ex) { status.Text = "❌ " + ex.Message; status.Foreground = Ui.Res("Rouge"); ((Button)s).IsEnabled = true; }
            });
            var link = Ui.Button(linked ? "⏸️ Ne plus ouvrir les liens Nexus ici" : "🔗 Ouvrir les liens Nexus avec ce logiciel", (_, _) =>
            {
                try
                {
                    if (linked) { NexusLinks.Unregister(); Draw("Les liens Nexus ne s'ouvrent plus avec ce logiciel."); return; }
                    if (NexusLinks.OtherHandler() != null && !MainWindow.Confirm("Un autre logiciel (Vortex par exemple) ouvre déjà les liens Nexus Mods.\n\n" +
                        "SOR4 Mod Studio prendra ceux de Streets of Rage 4 et lui transmettra ceux des autres jeux. Vous pourrez revenir en arrière ici.\n\nContinuer ?")) return;
                    NexusLinks.Register();
                    Draw("✅ Les liens « Mod Manager Download » de Streets of Rage 4 s'ouvriront ici.");
                }
                catch (Exception ex) { status.Text = "❌ " + ex.Message; status.Foreground = Ui.Res("Rouge"); }
            });
            var row = Ui.Row(Ui.Button("🌐 Créer ma clé sur Nexus Mods", (_, _) => { try { Sor4.Core.Game.GameLauncher.OpenUrl(NexusMods.KeyPageUrl); } catch (Exception ex) { MainWindow.ShowWarning(ex.Message); } }), save);
            if (known) row.Children.Add(Ui.Button("🗑️ Effacer la clé", (_, _) => { AiKeyStore.SaveNexus(""); Draw("Clé effacée."); }));
            foreach (UIElement e in new UIElement[]
            {
                Ui.Muted("Un compte Nexus Mods gratuit suffit. Une fois ces deux étapes faites, cliquez sur « Mod Manager Download » sur la page d'un mod : il arrive directement dans votre bibliothèque."),
                Ui.Text("① Ma clé personnelle (en bas de la page « API Keys ») : " + (known ? "enregistrée ✔️" : "aucune clé"), 13, FontWeights.SemiBold, Ui.Res("Texte")), key, row,
                Ui.Text("② Liens Nexus : " + (linked ? "ouverts par ce logiciel ✔️" : "pas encore ouverts par ce logiciel"), 13, FontWeights.SemiBold, Ui.Res("Texte")), Ui.Row(link),
                status,
            }) host.Children.Add(e);
        }
        Draw();
        return new Expander { Header = Ui.Text("🔗 Télécharger directement depuis Nexus Mods", 14, FontWeights.SemiBold, Ui.Res("Texte")), Content = host, IsExpanded = false, Foreground = Ui.Res("Texte"), Margin = new Thickness(0, 6, 0, 10) };
    }
}
