using System;

namespace Mx
{
    /// Ein Outfit des Fahrers. Die Stoffe baut Editor/MotocrossFahrer.cs, angezogen wird es mit Fahrer.SetzeOutfit(id)
    public class Outfit
    {
        /// farbe, akzent = für die Kärtchen in der Garage
        public string id, name, text, farbe, akzent;
    }
    public static class Outfits
    {
        public static readonly Outfit[] Alle =
        {
            new() { id = "werk", name = "Werksteam", text = "Blau, Schwarz, Gelb. Der Anzug zum Donner 450.", farbe = "#1a4aac", akzent = "#f0a814" },
        };
        public static readonly Outfit Standard = Alle[0];
        public static Outfit Finde(string id) => Array.Find(Alle, o => o.id == id);
    }
}
