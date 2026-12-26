using System;
using UnityEngine;

namespace Spiele.Meridian
{
    /// <summary>Gemeinsame Maße und Farben. Der Globus hat den Radius 5 und seine Mitte im Ursprung, die Kamera steht bei -Z und schaut nach +Z.</summary>
    public static class Mass
    {
        public const float Radius = 5f;
        /// <summary>Oberseite des Landes über dem Meer (ohne Berge).</summary>
        public const float Land = 0.05f;
        /// <summary>Höhe der Figuren und Bauten.</summary>
        public const float Soldat = 0.26f, Panzer = 0.20f, Laeufer = 0.42f, Bunker = 0.16f, Hauptstadt = 0.46f, Flugzeug = 0.12f, Wuerfel = 0.62f;
        /// <summary>Innenradius des Messingrings um den Globus. Er steht in der Ebene z = 0 und schaut zur Kamera.</summary>
        public const float Ring = 5.55f;
        /// <summary>Boden der Sternwarte.</summary>
        public const float Boden = -8.5f;

        /// <summary>Lack der Figuren: Rubin, Saphir, Smaragd, Bernstein, Amethyst, Onyx.</summary>
        public static readonly Color[] Farbe =
        {
            new Color(0.70f, 0.07f, 0.08f), new Color(0.05f, 0.23f, 0.66f), new Color(0.04f, 0.42f, 0.20f),
            new Color(0.86f, 0.46f, 0.04f), new Color(0.38f, 0.13f, 0.58f), new Color(0.10f, 0.11f, 0.13f),
        };
        /// <summary>Leuchtfarbe für Ränder, Pfeile, Treffer (ohne Helligkeit).</summary>
        public static readonly Color[] Licht =
        {
            new Color(1f, 0.28f, 0.24f), new Color(0.30f, 0.60f, 1f), new Color(0.25f, 0.95f, 0.50f),
            new Color(1f, 0.72f, 0.20f), new Color(0.76f, 0.45f, 1f), new Color(0.82f, 0.86f, 0.92f),
        };
        /// <summary>Farbe des Landes auf der Karte. Das Relief liegt darunter, deshalb heller als der Lack.</summary>
        public static readonly Color[] Karte =
        {
            new Color(0.86f, 0.24f, 0.20f), new Color(0.22f, 0.47f, 0.86f), new Color(0.24f, 0.66f, 0.36f),
            new Color(0.96f, 0.66f, 0.18f), new Color(0.60f, 0.34f, 0.80f), new Color(0.30f, 0.32f, 0.37f),
        };
        public static readonly Color Frei = new Color(0.90f, 0.85f, 0.74f);
        public static readonly Color Gold = new Color(1f, 0.78f, 0.36f);
        public static readonly Color Gefahr = new Color(1f, 0.36f, 0.16f);
    }

    /// <summary>Was im Startbild eingestellt wird.</summary>
    [Serializable]
    public sealed class Partie
    {
        /// <summary>2 bis 6 Plätze. Farbe = Platznummer.</summary>
        public string[] name = { "", "", "", "" };
        /// <summary>0 = Mensch, 1 = Computer leicht, 2 = normal, 3 = stark.</summary>
        public int[] wer = { 0, 0, 0, 0 };
        /// <summary>Zwei Teams: Platz 1, 3, 5 gegen 2, 4, 6. Nur bei gerader Zahl.</summary>
        public bool teams;
        /// <summary>Sterne bis zum Sieg. 0 = Weltherrschaft (nur wer allein übrig bleibt).</summary>
        public int sterne = 3;
        /// <summary>Stürme, Vulkane, Finsternis.</summary>
        public bool weltlage = true;
        public bool geheim = true;
    }

    /// <summary>Klänge. Dateien: Resources/MeridianTon/&lt;Name&gt;1.ogg bis 3 oder &lt;Name&gt;.ogg.</summary>
    public enum Ton
    {
        Klick, Fehler, Waehlen, Papier, Truppe, Marsch, WuerfelRollen, WuerfelLiegt, Schuss, Kanone, Einschlag, Explosion, Fallen,
        Erobert, Verloren, Hauptstadt, Bunker, Karte, KarteSpielen, Flugzeug, Sabotage, Sturm, Vulkan, Finsternis, Aufschwung, Ausrollen, Einrollen,
        ZugEnde, Glocke, Stern, Geheim, Aufstand, Sieg
    }
}
