using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Sor4.Core.Levels;

namespace Sor4.App;

/// <summary>Choix du lieu des éléments de décor : reconnu dans la description, ou imposé par l'utilisateur.</summary>
internal static class PlaceBox
{
    public static ComboBox Create(NewMapSpec spec, Action changed)
    {
        var box = new ComboBox { Width = 330 };
        AutomationProperties.SetName(box, "Lieu des éléments de décor");
        var found = MapPlaces.Detect(spec.Prompt);
        box.Items.Add(new ComboBoxItem { Content = "✨ D'après la description" + (found != null ? $" ({found.Label})" : " (lieu non reconnu)"), Tag = "" });
        foreach (var p in MapPlaces.All) box.Items.Add(new ComboBoxItem { Content = p.Label, Tag = p.Key });
        box.SelectedItem = box.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == (spec.Place ?? "")) ?? box.Items[0];
        box.SelectionChanged += (_, _) =>
        {
            if ((box.SelectedItem as ComboBoxItem)?.Tag is not string k) return;
            spec.Place = k.Length == 0 ? null : k;
            changed();
        };
        return box;
    }

    public static UIElement Row(NewMapSpec spec, Action changed) =>
        Ui.Row(new TextBlock { Text = "Lieu :", VerticalAlignment = VerticalAlignment.Center }, Create(spec, changed),
            Ui.Muted(spec.Arena == null ? "Décide de la matière des lance-flammes, des murs et des objets cassables." : "Décide de la matière des lance-flammes et des supports de flammes."));
}
