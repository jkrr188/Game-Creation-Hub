/// Was Menü und Karriere über eine Strecke wissen. Jede Strecke hat ihre eigene Unity-Szene mit eigenem Licht und eigener Kulisse
public class StreckenInfo { public string id, name, ort, text, szene; }

public static class Strecken
{
    const string ORDNER = "Assets/Spiele/motocross/";
    public static readonly StreckenInfo[] Alle =
    {
        new() { id = "heide", name = "Waldheide", ort = "Abend", text = "Zwölf Sprünge über Hügel und durch den Wald.", szene = ORDNER + "Motocross.unity" },
        new() { id = "grube", name = "Rote Grube", ort = "Goldene Stunde", text = "Enge Anlieger und Sprünge im Takt zwischen roten Lehmwänden.", szene = ORDNER + "RoteGrube.unity" },
        new() { id = "wald", name = "Waldkessel", ort = "Nebelmorgen", text = "Step-ups, Wellen und Pfützen unter hohen Fichten im Dunst.", szene = ORDNER + "Waldkessel.unity" },
    };
    /// Kennung der Strecke, die gerade geladen ist
    public static string Aktiv = "heide";
    /// Nie null: Unbekannte Kennungen ergeben die Waldheide
    public static StreckenInfo Info(string id) => System.Array.Find(Alle, s => s.id == id) ?? Alle[0];
}
