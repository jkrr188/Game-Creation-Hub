using System;

namespace Mx
{
    /// Muster der Kleidung: Stoffbahnen und Aufdrucke. Welches Bild dazu gehört, steht in Kleidung.cs in derselben Reihenfolge
    public enum Stoffmuster { Rennen, Retro, Karo }
    /// Was zusätzlich am Körper sitzt
    [Flags] public enum Extra { Nichts = 0, Panzer = 1, Nackenschutz = 2, Rucksack = 4 }

    /// Vier Farben eines Kleidungsstücks, wie im Netz geschrieben („#rrggbb“): Hauptfarbe, Akzent, helle Flächen, dunkle Flächen
    public class Farbsatz
    {
        public string haupt, akzent, hell, dunkel;
        public Farbsatz(string haupt, string akzent, string hell, string dunkel) { this.haupt = haupt; this.akzent = akzent; this.hell = hell; this.dunkel = dunkel; }
    }

    /// Ein Outfit: Farben für jedes Stück, ein Muster und Extras. „werk“ übernimmt die Farben des Motorrads (haupt und akzent sind dort null)
    public class Outfit
    {
        public string id, name, text;
        public Stoffmuster schnitt;
        public Extra extra;
        public Farbsatz trikot, hose, handschuh, stiefel, helm;
        /// Brillenband und Tönung des Glases
        public string band, glas = "#1a0d04";
    }

    public static class Outfits
    {
        public static readonly Outfit[] Alle =
        {
            new()
            {
                id = "werk", name = "Werksfahrer", text = "Trägt immer die Farben deines Bikes",
                trikot = new(null, null, "#d4d2ca", "#191b20"), hose = new(null, null, "#d4d2ca", "#191b20"), handschuh = new(null, null, "#d4d2ca", "#191b20"),
                stiefel = new(null, null, "#bdbab2", "#191b20"), helm = new(null, null, "#e2e0da", "#17191d"),
            },
            new()
            {
                id = "enduro", name = "Waldläufer", text = "Oliv, robust, mit Rucksack für lange Touren", extra = Extra.Rucksack,
                trikot = new("#4f5a34", "#c8742a", "#b9b39a", "#22251d"), hose = new("#3c4430", "#c8742a", "#a39d86", "#1f211b"), handschuh = new("#4a4f38", "#c8742a", "#a39d86", "#1c1e19"),
                stiefel = new("#3f4231", "#8c5a2c", "#5d5a4c", "#1a1b18"), helm = new("#59633c", "#c8742a", "#c9c4ae", "#1e211a"), band = "#c8742a", glas = "#20160a",
            },
            new()
            {
                id = "neon", name = "Neon-Nacht", text = "Schwarz mit Magenta und Türkis, man sieht dich überall", extra = Extra.Nackenschutz,
                trikot = new("#1a1430", "#ff2f92", "#1fe0d0", "#0d0c14"), hose = new("#17122a", "#ff2f92", "#1fe0d0", "#0d0c14"), handschuh = new("#ff2f92", "#1fe0d0", "#1fe0d0", "#100e18"),
                stiefel = new("#ff2f92", "#1fe0d0", "#2a2540", "#0d0c14"), helm = new("#241a44", "#ff2f92", "#1fe0d0", "#0d0c14"), band = "#1fe0d0", glas = "#3a0c30",
            },
            new()
            {
                id = "retro", name = "Retro 80er", text = "Rot, Gelb, Weiß und breite Brustringe wie früher", schnitt = Stoffmuster.Retro, extra = Extra.Panzer,
                trikot = new("#b8231c", "#eda51e", "#ddd8c8", "#23242a"), hose = new("#b8231c", "#eda51e", "#ddd8c8", "#2a2b32"), handschuh = new("#b8231c", "#eda51e", "#ddd8c8", "#26272d"),
                stiefel = new("#8f8a7c", "#b8231c", "#cfc9b8", "#1d1d20"), helm = new("#ddd8c8", "#b8231c", "#eda51e", "#26272d"), band = "#eda51e",
            },
            new()
            {
                id = "schach", name = "Schwarz-Weiß", text = "Schlicht und scharf, ohne eine einzige Farbe", extra = Extra.Nackenschutz,
                trikot = new("#d2d1cc", "#17181b", "#8b8c8e", "#17181b"), hose = new("#1c1d21", "#d2d1cc", "#d2d1cc", "#141518"), handschuh = new("#d2d1cc", "#17181b", "#8b8c8e", "#17181b"),
                stiefel = new("#26272b", "#b4b3ae", "#c6c4be", "#131417"), helm = new("#17181b", "#d2d1cc", "#d2d1cc", "#101114"), band = "#d2d1cc", glas = "#0c0d10",
            },
            new()
            {
                id = "wueste", name = "Wüste", text = "Sandfarben und luftig, für Staub und Hitze", extra = Extra.Rucksack,
                trikot = new("#b8976a", "#7a3b22", "#e0d3b6", "#4a3c2c"), hose = new("#8f7450", "#7a3b22", "#d8caa9", "#3d3226"), handschuh = new("#a5865c", "#7a3b22", "#d8caa9", "#3a2f24"),
                stiefel = new("#6b5136", "#3c2c1f", "#a78a62", "#2b231b"), helm = new("#c6a878", "#7a3b22", "#e6dbc2", "#33291f"), band = "#7a3b22", glas = "#3a2208",
            },
            new()
            {
                id = "holz", name = "Holzfäller", text = "Kariertes Hemd, Arbeitshose, kein Rennen in Sicht", schnitt = Stoffmuster.Karo,
                trikot = new("#a02a22", "#c9b48a", "#c9b48a", "#1e1a1a"), hose = new("#3a4a63", "#a9783c", "#8f98a3", "#28323f"), handschuh = new("#9a6b38", "#5b3a1e", "#c39a62", "#4a321d"),
                stiefel = new("#5b3a1e", "#a9783c", "#7a5630", "#241a13"), helm = new("#2a2b2c", "#a02a22", "#c9b48a", "#191919"), band = "#a02a22",
            },
        };
        /// Unbekannte oder leere Kennung: das erste Outfit
        public static Outfit Finde(string id) => Array.Find(Alle, o => o.id == id) ?? Alle[0];
    }
}
