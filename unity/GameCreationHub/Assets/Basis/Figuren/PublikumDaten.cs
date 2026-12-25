using System;
using Figur;
using UnityEngine;

namespace Figuren
{
    /// Alles, was Publikum.cs zum Zeichnen braucht. Gebaut von Editor/PublikumBau.cs, für alle Spiele dasselbe
    public class PublikumDaten : ScriptableObject
    {
        [Serializable]
        public class Typ
        {
            public string name;
            public Masse masse;
            public Umfang umfang;
            /// Nahstufe mit Haut: Teilnetz 0 Körper, 1 Haare
            public Mesh nah;
            /// Fertige Haltungen als feste Netze, Nummer = Posen.ANFANG[satz] + bild. fern hat in Schleifen nur jedes zweite Bild
            public Mesh[] mittel, fern;
            /// Drei Fassungen (andere Farben), dazu die Haare
            public Material[] stoff;
            public Material haar;
            /// Handy oder Fahnenstange je Haltung im Raum der Figur
            public Matrix4x4[] ding;
        }

        public Typ[] typen;
        public Mesh handy;
        /// Fahne samt Stange, Bilder einer Schleife
        public Mesh[] fahne;
        public Material dinge;
        public string stand;
    }
}
