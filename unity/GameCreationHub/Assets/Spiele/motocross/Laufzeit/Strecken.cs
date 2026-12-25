/// Was Menü und Karriere über eine Strecke wissen. Jede Strecke hat ihre eigene Unity-Szene mit eigenem Licht und eigener Kulisse
public class StreckenInfo { public string id, name, ort, text, szene; }

public static class Strecken
{
    public static readonly StreckenInfo[] Alle =
    {
        new() { id = "heide", name = "Waldheide", ort = "Abend", text = "Zwölf Sprünge über Hügel und durch den Wald.", szene = "Assets/Spiele/motocross/Motocross.unity" },
    };
    /// Kennung der Strecke, die gerade geladen ist
    public static string Aktiv = "heide";
}
