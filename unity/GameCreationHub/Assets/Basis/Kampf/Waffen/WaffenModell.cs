using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Lage einer Hand an der Waffe (System der Waffe) und Name der Fingerhaltung
    [Serializable]
    public class Griff
    {
        public string name,
            haltung;
        public Vector3 ort;
        public Quaternion dreh = Quaternion.identity;
    }

    [Serializable]
    public class Anker
    {
        /// Visierlinie (Seite, Höhe) und Abstand der Waffe vom Auge beim Zielen
        public float sichtX,
            sichtY,
            zielZ;
        public Vector3 muendung,
            auswurf,
            laser,
            kammerachse;
        public bool hatAuswurf,
            hatLaser;
    }

    [Serializable]
    public class AufsatzTeil
    {
        public string id,
            platz;
        public Anker anker;
        public Griff[] griffe;
    }

    /// Netz, das nur bei einem Aufsatz da ist (an) oder bei bestimmten fehlt (ohne)
    [Serializable]
    public class SichtTeil
    {
        public GameObject teil;
        public string an;
        public string[] ohne;
    }

    /// Sitzt auf jeder Waffen-Vorlage (Resources „Waffen/<id>“, gebaut von WaffenBau). Ursprung = Griff der Schusshand, vorn = +Z
    public class WaffenModell : MonoBehaviour
    {
        public string id,
            linksAn;
        public Vector3 huefte;
        public bool zweihand;
        public Anker anker;
        public Griff[] griffe;
        public AufsatzTeil[] aufsaetze;
        public SichtTeil[] teile;
        public Transform magazin,
            schlitten,
            verschluss,
            spannhebel,
            abzug,
            pumpe,
            kammer,
            rakete,
            granate,
            patrone,
            deckel;

        /// Schulterstütze, die beim Zielen dicht vor dem Auge läge: Dann blendet die Ansicht sie aus. Sonst leer
        public GameObject schaft;

        /// Scharnier des Deckels (Maschinengewehr): Achse quer durch diesen Punkt
        public Vector3 deckelachse;

        /// Visierlinie, Mündung und Griffe mit den montierten Aufsätzen
        [NonSerialized]
        public Anker aktiv;
        readonly Dictionary<string, Griff> griff = new();

        public Griff G(string name) => griff.TryGetValue(name, out var g) ? g : null;

        public void Setze(ICollection<string> an)
        {
            aktiv = JsonUtility.FromJson<Anker>(JsonUtility.ToJson(anker));
            Uebernimm(griffe);
            foreach (var a in aufsaetze)
            {
                if (!an.Contains(a.id))
                    continue;
                switch (a.platz)
                {
                    case "Optik":
                        aktiv.sichtX = a.anker.sichtX;
                        aktiv.sichtY = a.anker.sichtY;
                        aktiv.zielZ = a.anker.zielZ;
                        break;
                    case "Mündung":
                        aktiv.muendung = a.anker.muendung;
                        break;
                    case "Vorderschaft":
                        Uebernimm(a.griffe);
                        break;
                    case "Seite":
                        aktiv.laser = a.anker.laser;
                        aktiv.hatLaser = a.anker.hatLaser;
                        break;
                }
            }
            foreach (var t in teile)
            {
                bool da = t.an == "" || an.Contains(t.an);
                foreach (var o in t.ohne)
                    if (an.Contains(o))
                        da = false;
                t.teil.SetActive(da);
            }
        }

        void Uebernimm(Griff[] l)
        {
            foreach (var g in l)
                griff[g.name] = g;
        }
    }
}
