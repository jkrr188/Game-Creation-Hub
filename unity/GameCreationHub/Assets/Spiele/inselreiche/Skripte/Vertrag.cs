using System;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>
    /// Gemeinsame Maße und Farben. Ein Sechseck hat den Außenradius 1, das Brett ist also etwa zehnfach vergrößert.
    /// Team 0 sitzt im Süden (-Z), Team 1 im Norden (+Z).
    /// </summary>
    public static class Mass
    {
        /// <summary>Oberseite des Tischs, der Seekarte, des Meeres und des Landes (Rand eines Felds; Hügel dürfen höher sein).</summary>
        public const float Tisch = -0.55f, Karte = -0.52f, Meer = 0f, Land = 0.16f;
        /// <summary>Radius des Messingrings um Meer und Insel. Innen Wasser, außen Tisch.</summary>
        public const float Ring = 7.6f;
        /// <summary>Größe der Figuren: Ritter, Dorfhaus, Burg, Baum (Höhe).</summary>
        public const float Ritter = 0.42f, Haus = 0.30f, Burg = 0.85f, Baum = 0.45f, Drache = 1.5f;

        public static readonly Color[] TeamFarbe = { new Color(0.72f, 0.09f, 0.07f), new Color(0.06f, 0.22f, 0.68f) };
        /// <summary>Leuchtfarbe je Team für Hologramme (ohne Helligkeit).</summary>
        public static readonly Color[] TeamLicht = { new Color(1f, 0.32f, 0.18f), new Color(0.25f, 0.62f, 1f) };
        public static readonly Color Holo = new Color(0.30f, 0.92f, 1f);
        public static readonly Color Messing = new Color(0.80f, 0.60f, 0.30f);
    }

    /// <summary>Was die Teams im Startbild einstellen.</summary>
    [Serializable]
    public sealed class Partie
    {
        public string[] team = { "Team Rot", "Team Blau" };
        public string[] spieler0 = { "", "" }, spieler1 = { "", "" };
        /// <summary>So weit wird der Laptop zum anderen Team gedreht: 180, 150 oder 0 (alle sitzen nebeneinander).</summary>
        public int drehung = 180;
        /// <summary>Team 1 spielt der Computer.</summary>
        public bool computer;
        public bool rueckblick = true;
    }
}
