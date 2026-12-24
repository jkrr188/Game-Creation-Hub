using System.Collections.Generic;
using Spiele.Inselreiche.Regeln;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>Netze und Materialien der Würfel und das Zusammensetzen eines Würfels.</summary>
    public static class Wuerfel
    {
        public const float Kante = 0.62f;
        const float Fase = 0.065f;
        /// <summary>Team 0, Team 1, Drache.</summary>
        public const int Drache = 2;

        /// <summary>Richtungen der sechs Flächen und was auf ihnen steht: 3x Schwert, 2x Schild, 1x Stern.</summary>
        public static readonly Vector3[] Flaeche = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        public static readonly Vector3[] Oben = { Vector3.forward, Vector3.back, Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        public static readonly Seite[] Zeichen = { Seite.Stern, Seite.Schwert, Seite.Schwert, Seite.Schild, Seite.Schwert, Seite.Schild };

        static Mesh koerper;
        static readonly Mesh[] zeichenNetz = new Mesh[3];
        static readonly Material[] stoff = new Material[3];
        static Material gold;

        /// <summary>Baut einen Würfel: Wurzel = Körper der Physik, darunter das gedrehte Bild mit Netz und sechs Zeichen.</summary>
        public static WuerfelStueck Neu(Transform eltern, int art, Seite seite)
        {
            Bereite();
            var s = new WuerfelStueck { wurzel = new GameObject("Wuerfel").transform, seite = seite, art = art };
            s.wurzel.SetParent(eltern, false);
            s.bild = new GameObject("Bild").transform;
            s.bild.SetParent(s.wurzel, false);
            Effekt.Teil("Koerper", s.bild, koerper, stoff[art], true);
            for (int i = 0; i < 6; i++)
            {
                MeshRenderer r = Effekt.Teil(Zeichen[i].ToString(), s.bild, zeichenNetz[(int)Zeichen[i]], art == Drache ? Effekt.HoloStoff : gold, false);
                r.transform.localPosition = Flaeche[i] * (Kante * 0.5f - 0.002f);
                r.transform.localRotation = Quaternion.LookRotation(Oben[i], Flaeche[i]);
                r.transform.localScale = new Vector3(1.05f, 1.5f, 1.05f);
                if (art == Drache) Effekt.Holo(r, new Color(1f, 0.42f, 0.10f), 700f, deckung: 1f, zeilen: 0f);
                s.zeichen[i] = r;
            }
            s.gold = gold;
            return s;
        }

        static void Bereite()
        {
            if (koerper == null) koerper = Koerper();
            if (zeichenNetz[0] == null) { zeichenNetz[0] = Schwert(); zeichenNetz[1] = Schild(); zeichenNetz[2] = Stern(); }
            Katalog k = Katalog.Da;
            for (int i = 0; i < 3; i++)
            {
                if (stoff[i] != null) continue;
                Material vorlage = k == null ? null : i < 2 && k.teamStoff.Length > i ? k.teamStoff[i] : k.teamStoff.Length > 0 ? k.teamStoff[0] : null;
                if (vorlage == null) continue;
                stoff[i] = Glatt(new Material(vorlage), i == Drache ? new Color(0.018f, 0.016f, 0.020f) : Mass.TeamFarbe[i] * 0.8f, 0f, i == Drache ? 0.5f : 0.36f);
            }
            if (gold == null && k != null && k.messing != null) gold = Glatt(new Material(k.messing), new Color(1f, 0.66f, 0.17f), 0.75f, 0.48f);
        }

        /// <summary>Einfarbig poliert: Bilder und Relief der Vorlage weg, Glanz direkt.</summary>
        static Material Glatt(Material m, Color farbe, float metall, float glanz)
        {
            foreach (string b in new[] { "_BaseColorMap", "_MainTex" }) if (m.HasProperty(b)) m.SetTexture(b, null);
            farbe.a = 1f;
            foreach (string f in new[] { "_BaseColor", "_Color" }) if (m.HasProperty(f)) m.SetColor(f, farbe);
            void Zahl(string n, float w) { if (m.HasProperty(n)) m.SetFloat(n, w); }
            Zahl("_Metallic", metall); Zahl("_Smoothness", glanz); Zahl("_NormalScale", 0f);
            // Mit Maskenbild zählen statt der festen Werte die Grenzen
            Zahl("_SmoothnessRemapMin", glanz - 0.06f); Zahl("_SmoothnessRemapMax", glanz + 0.04f); Zahl("_MetallicRemapMin", metall); Zahl("_MetallicRemapMax", metall); Zahl("_AORemapMin", 1f);
            return m;
        }

        /// <summary>Würfel mit rundum gerundeten Kanten und Ecken.</summary>
        static Mesh Koerper()
        {
            const int runde = 6;
            float h = Kante * 0.5f, innen = h - Fase;
            var raster = new List<float>();
            for (int i = 0; i <= runde; i++) raster.Add(-innen - Mathf.Tan((1f - (float)i / runde) * Mathf.PI / 4f) * Fase);
            for (int i = 0; i <= runde; i++) raster.Add(innen + Mathf.Tan((float)i / runde * Mathf.PI / 4f) * Fase);
            var n = new EffektNetz();
            int z = raster.Count;
            for (int f = 0; f < 6; f++)
            {
                Vector3 vorn = Flaeche[f], u = Oben[f], r = Vector3.Cross(u, vorn);
                int start = -1;
                for (int a = 0; a < z; a++)
                    for (int b = 0; b < z; b++)
                    {
                        Vector3 p = vorn * h + r * raster[a] + u * raster[b];
                        var kern = new Vector3(Mathf.Clamp(p.x, -innen, innen), Mathf.Clamp(p.y, -innen, innen), Mathf.Clamp(p.z, -innen, innen));
                        Vector3 q = (p - kern).normalized;
                        int e = n.Punkt(kern + q * Fase, q, new Vector2(raster[a] / Kante + 0.5f, raster[b] / Kante + 0.5f), Color.white);
                        if (start < 0) start = e;
                    }
                for (int a = 0; a < z - 1; a++)
                    for (int b = 0; b < z - 1; b++) { int e = start + a * z + b; n.Viereck(e, e + z, e + z + 1, e + 1); }
            }
            return n.Fertig("Wuerfelkoerper");
        }

        // Zeichen liegen in der XZ-Ebene, +Z = oben, +Y = aus der Fläche heraus. Breite Facetten statt feiner Linien, damit man sie von weitem liest.
        static Mesh Schwert()
        {
            var n = new EffektNetz { lage = Matrix4x4.Rotate(Quaternion.Euler(0, 45, 0)) };
            n.Koerper(new[] { new Vector2(-0.066f, -0.10f), new Vector2(-0.066f, 0.205f), new Vector2(0, 0.315f), new Vector2(0.066f, 0.205f), new Vector2(0.066f, -0.10f) }, 0.010f, 0.030f);
            n.Koerper(new[] { new Vector2(-0.150f, -0.150f), new Vector2(-0.165f, -0.105f), new Vector2(0, -0.090f), new Vector2(0.165f, -0.105f), new Vector2(0.150f, -0.150f), new Vector2(0, -0.142f) }, 0.018f, 0.034f);
            n.Koerper(new[] { new Vector2(-0.036f, -0.250f), new Vector2(-0.036f, -0.140f), new Vector2(0.036f, -0.140f), new Vector2(0.036f, -0.250f) }, 0.014f, 0.024f);
            n.Koerper(Vieleck(8, 0.056f, 0.056f, new Vector2(0, -0.275f)), 0.014f, 0.032f);
            return n.Fertig("Schwert");
        }

        static Mesh Schild()
        {
            var n = new EffektNetz();
            Vector2[] rand = Schildrand(1f), innen = Schildrand(0.70f);
            n.Koerper(rand, 0.012f, 0.020f, new Vector2(0, 0.02f));
            n.lage = Matrix4x4.Translate(new Vector3(0, 0.010f, 0));
            n.Koerper(innen, 0.016f, 0.036f, new Vector2(0, 0.03f));
            n.lage = Matrix4x4.Translate(new Vector3(0, 0.034f, 0.03f));
            n.Koerper(Vieleck(10, 0.05f, 0.05f, Vector2.zero), 0.006f, 0.022f);
            return n.Fertig("Schild");
        }

        static Vector2[] Schildrand(float g)
        {
            var halb = new[] { new Vector2(0, 0.225f), new Vector2(0.10f, 0.195f), new Vector2(0.195f, 0.200f), new Vector2(0.200f, 0.06f), new Vector2(0.165f, -0.06f), new Vector2(0.095f, -0.165f), new Vector2(0, -0.235f) };
            var l = new List<Vector2>();
            foreach (Vector2 p in halb) l.Add(p * g);
            for (int i = halb.Length - 2; i > 0; i--) l.Add(new Vector2(-halb[i].x, halb[i].y) * g);
            return l.ToArray();
        }

        static Mesh Stern()
        {
            var n = new EffektNetz();
            n.Koerper(Vieleck(16, 0.255f, 0.105f, Vector2.zero), 0.008f, 0.052f);
            return n.Fertig("Stern");
        }

        static Vector2[] Vieleck(int ecken, float aussen, float innen, Vector2 mitte)
        {
            var p = new Vector2[ecken];
            for (int i = 0; i < ecken; i++)
            {
                float w = i * Mathf.PI * 2f / ecken, r = i % 2 == 0 ? (i % 4 == 0 ? aussen : aussen * (innen < aussen ? 0.72f : 1f)) : innen;
                p[i] = mitte + new Vector2(Mathf.Sin(w), Mathf.Cos(w)) * r;
            }
            return p;
        }

        /// <summary>Drehung des Bildes im Körper, damit die gewünschte Seite in Richtung oben (Körperachse) zeigt. Würfelsymmetrisch, also von außen unsichtbar.</summary>
        public static Quaternion Drehe(Seite seite, Vector3 oben, out int flaeche)
        {
            var passend = new List<int>();
            for (int i = 0; i < 6; i++) if (Zeichen[i] == seite) passend.Add(i);
            flaeche = passend[Random.Range(0, passend.Count)];
            Vector3 quer = Flaeche[(Random.Range(0, 2) * 2 + (Mathf.Abs(oben.y) > 0.5f ? 2 : Mathf.Abs(oben.x) > 0.5f ? 4 : 0)) % 6];
            return Quaternion.LookRotation(quer, oben) * Quaternion.Inverse(Quaternion.LookRotation(Oben[flaeche], Flaeche[flaeche]));
        }
    }

    /// <summary>Ein Würfel auf dem Tablett.</summary>
    public sealed class WuerfelStueck
    {
        public Transform wurzel, bild;
        public Seite seite;
        public int art, flaeche;
        public readonly MeshRenderer[] zeichen = new MeshRenderer[6];
        public Vector3[] orte;
        public Quaternion[] lagen;
        internal Material gold;
        internal MeshRenderer schein;

        public bool Schwert => seite != Seite.Schild;
        public bool Schild => seite != Seite.Schwert;
        public Vector3 Ort => wurzel.position;

        /// <summary>Lässt das gewürfelte Zeichen leuchten (0 = wieder Metall, 1 = hell).</summary>
        public void Leuchte(float wert, Color farbe)
        {
            MeshRenderer r = zeichen[flaeche];
            if (r == null) return;
            if (wert <= 0.01f && art != Wuerfel.Drache) { r.sharedMaterial = gold; r.SetPropertyBlock(null); return; }
            r.sharedMaterial = Effekt.HoloStoff;
            Effekt.Holo(r, farbe, 60f + 1100f * wert, deckung: 1f, zeilen: 0f);
        }

        /// <summary>Drehung der Wurzel, bei der das gewürfelte Zeichen in Richtung blick zeigt und aufrecht steht.</summary>
        public Quaternion Zeige(Vector3 blick, Vector3 auf) => Quaternion.LookRotation(auf, blick) * Quaternion.Inverse(bild.localRotation * Quaternion.LookRotation(Wuerfel.Oben[flaeche], Wuerfel.Flaeche[flaeche]));
    }
}
