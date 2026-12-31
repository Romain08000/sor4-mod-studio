using System.Collections.Concurrent;
using System.IO;
using Sor4.Core;
using Sor4.Core.Characters;

namespace Sor4.App.Pages;

/// <summary>Personnage reçu d'un autre PC : ses images sont repeintes ici, à partir du jeu installé.</summary>
public sealed partial class CharactersPage
{
    internal static async Task ReceiveAsync(Sor4.Core.ModStudio studio, string file)
    {
        NewCharacter? c = null; var doubts = new ConcurrentBag<Doubt>(); bool inGame = false;
        void Clean()
        {
            if (c == null || studio.State.Characters.Concat(studio.State.Settings.Characters).Any(x => x.Id == c.Id)) return;
            try { if (Directory.Exists(studio.CharacterDir(c.Id))) Directory.Delete(studio.CharacterDir(c.Id), true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* dossier occupé : sans conséquence */ }
        }
        bool ok = await MainWindow.Instance.RunBusy("📥 Personnage reçu : ses images sont peintes une à une…", p => Task.Run(() =>
        {
            var (got, save) = ShareFile.ReadCharacter(file, studio.State.Characters.Concat(studio.State.Settings.Characters)); c = got;
            PreparePhotoCharacter(studio, got, new PhotoDraft { Body = PhotoBody.ByOutfit(got.Outfit), Colors = save.Colors, Heads = new(save.Heads) }, p, doubts);
        }), "📥");
        if (!ok || c == null || (!doubts.IsEmpty && !AcceptDoubts(c.Name, doubts))) { Clean(); return; }
        ok = await MainWindow.Instance.RunBusy($"{c.Name} : enregistrement…", _ => Task.Run(() =>
        {
            inGame = studio.State.Settings.Characters.Count < NewCharactersTweak.Max;
            if (inGame) studio.AddCharacter(c); else studio.KeepCharacter(c);
        }), "🌟");
        if (!ok) { Clean(); return; }
        Services.Log($"Partage ouvert : personnage, {doubts.Count} image(s) à vérifier, dans le jeu : {(inGame ? "oui" : "non")}.");
        MainWindow.Instance.Navigate("personnages");
        if (MainWindow.ShotDir == null) MainWindow.ShowInfo($"« {c.Name} » est arrivé 🎉\n\n" + (inGame ? "À la sélection du personnage, il est à droite de Shiva." : $"Il y a déjà {NewCharactersTweak.Max} personnages en plus dans le jeu : retirez-en un, puis « Mettre dans le jeu »."));
    }
}
