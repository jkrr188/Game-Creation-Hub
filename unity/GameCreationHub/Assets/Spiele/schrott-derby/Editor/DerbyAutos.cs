using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static Derby.DerbyTeile;

namespace Derby
{
    /// Baut die vier Wagen: Modelle/<typ>.glb (Modellbau~/autos.py) plus angeschweißte Panzerung, Waffen, Fahrer, Cockpit.
    /// Achsen im Wagen: +Z vorn, +X rechts, y 0 = Reifenunterkante
    public static class DerbyAutos
    {
        /// Alles, was beim Bau eines Wagens zusammenkommt
        class Bau
        {
            public string typ;
            public Mass mass;
            public Transform wurzel;
            public Wagenbild bild;
            public Dictionary<string, Glb.Teil> modell;
            public Dictionary<string, string> stoffe;
            public readonly List<Wagenbild.Teil> teile = new();
            public readonly List<MeshFilter> blech = new();
            public readonly List<GameObject> aussen = new(), innen = new();
            public readonly List<Transform> naben = new(), laeufer = new();
            public readonly List<int> radNr = new();

            string[] Stoff(Glb.Teil t) => t.mats.Select(m => stoffe[m]).ToArray();
            /// Teil aus dem Modell; sein Netz liegt im Raum des Wagens, am = Drehpunkt
            public GameObject Modell(string name, Transform eltern, Vector3 am = default, bool weich = true)
            {
                if (!modell.TryGetValue(name, out var t)) { Debug.LogError($"DERBY Teil fehlt: {typ}/{name}"); return Leer(name, eltern).gameObject; }
                if (am != default)
                {
                    var v = t.mesh.vertices;
                    for (int i = 0; i < v.Length; i++) v[i] -= am;
                    t.mesh.vertices = v;
                    t.mesh.RecalculateBounds();
                }
                var o = Ding(name, eltern, Lege(t.mesh), Stoff(t), eltern == wurzel ? am : default);
                if (weich) blech.Add(o.GetComponent<MeshFilter>());
                return o;
            }
            public GameObject Netz(string name, Transform eltern, Netz n, bool weich = true)
            {
                var o = Ding(name, eltern, n);
                if (weich) blech.Add(o.GetComponent<MeshFilter>());
                return o;
            }
            /// Loses Teil mit Drehpunkt am Scharnier. modellteil darf null sein, panzer kommt mit an das Teil (Punkte relativ zum Scharnier)
            public Transform Lose(string name, string modellteil, Vector3 am, Vector3 mitte, float haelt, float reicht, Vector3 klappt, Netz panzer = null)
            {
                var t = Leer(name, wurzel, am);
                if (modellteil != null) Modell(modellteil, t, am);
                if (panzer != null) Netz(name + " Panzer", t, panzer);
                teile.Add(new Wagenbild.Teil { ort = t, mitte = mitte, haelt = haelt, reicht = reicht, klappt = klappt });
                return t;
            }
            /// Räder an die Achsen setzen; das Modell zeigt das rechte Rad
            public void Raeder(string vorn, string hinten, float[] z, int[] achse)
            {
                for (int a = 0; a < z.Length; a++) for (int s = 0; s < 2; s++)
                {
                    bool v = achse[a] == 0;
                    var nabe = Leer($"Nabe {(v ? "vorn" : "hinten")} {(s == 0 ? "links" : "rechts")}", wurzel, new((s == 0 ? -1 : 1) * mass.spur, mass.rad, z[a]));
                    var rad = Modell(v ? vorn : hinten, nabe, default, false);
                    rad.transform.localRotation = Quaternion.Euler(0, s == 0 ? 180 : 0, 0);
                    naben.Add(nabe);
                    laeufer.Add(rad.transform);
                    radNr.Add(achse[a] * 2 + s);
                    if (a < 2) bild.raeder[a * 2 + s] = nabe;
                }
            }
        }

        public static Wagenbild Baue(string typ, Transform eltern)
        {
            Bereit();
            var o = new GameObject("Wagen " + typ);
            o.transform.SetParent(eltern, false);
            var w = o.AddComponent<Wagenbild>();
            w.typ = typ;
            var b = new Bau { typ = typ, mass = Mass.Von(typ), wurzel = o.transform, bild = w };
            b.modell = Glb.Lies(MODELLE + typ + ".glb").ToDictionary(t => t.name);
            b.stoffe = typ switch
            {
                "muscle" => new() { ["lack"] = "muscle_lack", ["chrom"] = "muscle_chrom", ["innen"] = "muscle_innen", ["reifen"] = "muscle_reifen", ["unten"] = "muscle_unten", ["raeder"] = "raeder", ["glas"] = "glas", ["lampen"] = "lampen", ["teile"] = "muscle_teile", ["klarglas"] = "klarglas", ["rotglas"] = "rotglas" },
                "bosstruck" => new() { ["lack"] = "boss_lack", ["chrom"] = "boss_chrom", ["raeder"] = "boss_raeder", ["teile"] = "boss_teile", ["glas_hell"] = "glas_hell" },
                "pickup" => new() { ["pickup"] = "pickup_lack", ["pickup_innen"] = "pickup_innen", ["raeder"] = "raeder", ["glas_alt"] = "glas_alt", ["glaskante"] = "glaskante", ["klarglas"] = "klarglas", ["blinker"] = "blinker", ["lampen"] = "lampen", ["ruecklicht"] = "ruecklicht" },
                _ => new() { [typ] = typ + "_lack", ["raeder"] = "raeder" },
            };
            switch (typ)
            {
                case "muscle": Muscle(b); break;
                case "pickup": Pickup(b); break;
                case "buggy": Buggy(b); break;
                default: Boss(b); break;
            }
            w.teile = b.teile.ToArray();
            w.blech = b.blech.ToArray();
            w.nurAussen = b.aussen.ToArray();
            w.nurInnen = b.innen.ToArray();
            w.naben = b.naben.ToArray();
            w.laeufer = b.laeufer.ToArray();
            w.radNr = b.radNr.ToArray();
            w.bemalt = o.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.sharedMaterials.Any(m => m && m.name.Contains("lack"))).ToArray();
            (w.heil, w.verbrannt) = Brandpaare();
            var motor = new Vector3(0, b.mass.h * (typ == "bosstruck" ? .35f : .62f), b.mass.achse * (typ == "buggy" ? -.75f : .85f));
            DerbyEffekte.Brand(w, motor, typ == "bosstruck" ? 1.7f : 1);
            foreach (var i in b.innen) i.SetActive(false);
            EditorUtility.SetDirty(w);
            return w;
        }

        // ---------- Spieler ----------
        static void Muscle(Bau b)
        {
            b.Modell("karosse", b.wurzel);
            var glas = b.Modell("glas", b.wurzel, default, false);
            Ruecklichter(glas);
            b.aussen.Add(glas);
            b.Raeder("rad", "rad", new[] { b.mass.achse, -b.mass.achse }, new[] { 0, 1 });

            // Rammbügel: Pflugblech, Rohre, Stacheln – hängt an der Stoßstange
            Vector3 sv = new(0, .55f, 2.30f);
            var n = new Netz();
            Beide(s =>
            {
                Platte(n, "derby_platte", new(s * .46f, -.06f, .30f), new(.98f, .44f, .03f), Dreh(-12, s * 15, 0), 5);
                Platte(n, "warn", new(s * .46f, .20f, .285f), new(.94f, .10f, .03f), Dreh(-12, s * 15, 0), 5);
                Rohre(n, "stahl", .032f, new(s * .30f, -.18f, .28f), new(s * .30f, .40f, .30f), new(s * .22f, .52f, .24f), new(0, .52f, .24f));
                Rohre(n, "stahl", .028f, new(s * .30f, .36f, .30f), new(s * .88f, .32f, .14f), new(s * .92f, .02f, .08f));
                Rohre(n, "stahl", .035f, new(s * .62f, -.05f, .16f), new(s * .62f, -.10f, -.25f));
                for (int i = 0; i < 3; i++) Stachel(n, new(s * (.20f + i * .28f), -.16f, .37f - i * .07f), new(s * .25f, 0, 1), .17f);
            });
            b.Lose("Stoßstange vorn", "stoss_v", sv, new(0, .55f, 2.45f), 1.7f, 1.3f, new(9, 0, 3), n);

            n = new Netz();
            Beide(s => Rohre(n, "stahl", .03f, new(s * .85f, -.08f, .02f), new(s * .78f, -.06f, -.20f), new(0, -.06f, -.26f)));
            Platte(n, "derby_platte", new(0, .02f, -.17f), new(1.1f, .22f, .02f), Dreh(0, 180, 0), 5);
            b.Lose("Stoßstange hinten", "stoss_h", new(0, .60f, -2.36f), new(0, .6f, -2.45f), 1.1f, 1.2f, new(-14, 0, 5), n);

            b.Lose("Haube", "haube", new(0, .98f, .70f), new(0, .95f, 1.45f), 1.3f, 1.2f, new(-26, 0, 0));
            foreach (float s in new[] { -1f, 1f })
            {
                n = new Netz();
                Platte(n, "derby_platte", new(s * .075f, -.285f, -.70f), new(1.32f, .22f, .018f), Dreh(0, s * 90, 0), 6);
                // Fensterblech mit Sehschlitz
                Platte(n, "riffel", new(s * -.045f, .43f, -.62f), new(.98f, .11f, .016f), Dreh(-24, s * 90, 0), 4);
                Platte(n, "derby_platte", new(s * -.135f, .625f, -.58f), new(.86f, .10f, .016f), Dreh(-24, s * 90, 0), 4);
                b.Lose(s < 0 ? "Tür links" : "Tür rechts", s < 0 ? "tuer_l" : "tuer_r", new(s * .95f, .65f, .66f), new(s, .65f, 0), 1.25f, 1.1f, new(0, s * -24, 0), n);
            }

            // fest verschweißt: Schweller, Auspuff an der Seite, Dachträger, Kofferraum
            n = new Netz();
            Beide(s =>
            {
                for (int i = 0; i < 4; i++) Rohre(n, "auspuff", .030f, new(s * .86f, .60f, 1.02f - i * .13f), new(s * 1.04f, .55f, .98f - i * .13f), new(s * 1.07f, .33f, .80f - i * .10f));
                n.Rohr("auspuff", new(s * 1.07f, .31f, .86f), new(s * 1.07f, .30f, -.86f), .052f, -1, 12);
                n.Rohr("dunkel", new(s * 1.07f, .30f, -.86f), new(s * 1.13f, .33f, -1.02f), .05f, .062f, 12, true);
                // Kotflügelverbreiterung, genietet
                for (int i = 0; i < 6; i++)
                {
                    float w = (20 + i * 28) * Mathf.Deg2Rad;
                    foreach (float z in new[] { 1.426f, -1.426f }) Platte(n, i % 2 == 0 ? "derby_platte" : "riffel", new(s * 1.015f, .36f + Mathf.Sin(w) * .45f, z + Mathf.Cos(w) * .45f), new(.21f, .11f, .014f), Quaternion.LookRotation(new(0, Mathf.Sin(w), Mathf.Cos(w)), Vector3.right), 2);
                }
                Rohre(n, "stahl", .022f, new(s * .62f, 1.30f, .12f), new(s * .62f, 1.44f, .02f), new(s * .62f, 1.44f, -.72f), new(s * .66f, 1.26f, -.98f));
            });
            Rohre(n, "stahl", .022f, new(-.62f, 1.44f, .02f), new(.62f, 1.44f, .02f));
            Rohre(n, "stahl", .022f, new(-.62f, 1.44f, -.72f), new(.62f, 1.44f, -.72f));
            // Ersatzrad und Kanister auf dem Kofferraum
            n.Push(Matrix4x4.TRS(new(-.48f, 1.135f, -1.72f), Dreh(-2, 0, 0), Vector3.one));
            Reifen(n, "reifen_alt", default, .33f, .2f, 18);
            n.Rohr("rostig", new(0, -.05f, 0), new(0, .05f, 0), .19f, .17f, 14, true);
            n.Pop();
            b.Netz("Panzerung", b.wurzel, n);

            // Kompressor durch die Haube
            n = new Netz();
            n.Kasten("stahl", new(0, 1.06f, 1.22f), new(.36f, .16f, .52f), .02f);
            for (int i = 0; i < 7; i++) n.Kasten("muscle_chrom", new(0, 1.15f, 1.02f + i * .066f), new(.33f, .035f, .022f), .004f);
            n.Kasten("derby_platte", new(0, 1.24f, 1.20f), new(.44f, .13f, .40f), .03f);
            Beide(s => n.Kasten("dunkel", new(s * .105f, 1.245f, 1.402f), new(.16f, .085f, .01f)));
            n.Rohr("schwarz", new(0, 1.05f, 1.50f), new(0, 1.05f, 1.56f), .085f, -1, 14, true);
            Beide(s => n.Rohr("schwarz", new(s * .08f, 1.05f, 1.53f), new(s * .04f, .80f, 1.60f), .02f));
            b.aussen.Add(b.Netz("Kompressor", b.wurzel, n));

            Turm(b, b.wurzel, new(0, 1.44f, -.30f), 1, true);
            b.bild.raketen = Raketenkasten(b, new(.42f, 1.20f, -1.62f), Dreh(-4, 0, 0), 3, 2, 1);

            // Fahrer nur von außen, Cockpit nur von innen
            b.aussen.Add(Fahrer(b, new(-.42f, .44f, -.28f), new(-.42f, .93f, .10f)));
            Cockpit(b);
            Lenkrad(b, KRANZ, 15);
            Haende(b, KRANZ);
            b.bild.auge = Leer("Auge", b.wurzel, new(-.44f, 1.165f, -.18f));
        }

        /// Das Modell kennt nur eine Lampenfarbe: alles hinter der Mitte leuchtet rot
        static void Ruecklichter(GameObject o)
        {
            var r = o.GetComponent<MeshRenderer>();
            var stoff = r.sharedMaterials;
            int nr = System.Array.FindIndex(stoff, m => m && m.name == "lampen");
            if (nr < 0) return;
            var m = o.GetComponent<MeshFilter>().sharedMesh;
            var v = m.vertices;
            var t = m.GetTriangles(nr);
            var vorn = new List<int>();
            var hinten = new List<int>();
            for (int i = 0; i < t.Length; i += 3) (v[t[i]].z < 0 ? hinten : vorn).AddRange(new[] { t[i], t[i + 1], t[i + 2] });
            m.subMeshCount = stoff.Length + 1;
            m.SetTriangles(vorn, nr);
            m.SetTriangles(hinten, stoff.Length);
            EditorUtility.SetDirty(m);
            r.sharedMaterials = stoff.Append(Stoffe.Hol("ruecklicht")).ToArray();
        }

        /// Handschuhe und Arme kommen aus dem Cockpit der Rallye, der Kranz ist gleich groß
        static void Haende(Bau b, Vector3 am)
        {
            var teile = Glb.Lies("Assets/Spiele/rallye/Modelle/rallyeauto.glb").ToDictionary(t => t.name);
            var alle = Leer("Arme", b.wurzel);
            b.innen.Add(alle.gameObject);
            Transform Teil(string n, Transform an) => Ding(n, an, Lege(teile[n].mesh), teile[n].mats.Select(m => m switch { "handschuh" => "handschuh", "handschuh_grau" or "handschuh_rot" => "leder", _ => "jacke" }).ToArray()).transform;
            b.bild.haende = Leer("Hände", alle, am);
            Teil("hand_l", b.bild.haende);
            Teil("hand_r", b.bild.haende);
            b.bild.oberarme = new[] { Teil("oberarm", alle), Teil("oberarm", alle) };
            b.bild.unterarme = new[] { Teil("unterarm", alle), Teil("unterarm", alle) };
        }

        /// Mitte des Lenkradkranzes: das Modell hat links einen Hebel, sein Mittelpunkt liegt daneben
        static readonly Vector3 KRANZ = new(-.4475f, .93f, .154f);
        static void Lenkrad(Bau b, Vector3 am, float neigung)
        {
            b.bild.lenkrad = Leer("Lenkrad", b.wurzel, am);
            b.bild.lenkradNeigung = neigung;
            b.Modell("lenkrad", b.bild.lenkrad, am, false);
        }

        static void Cockpit(Bau b)
        {
            var o = Leer("Cockpit", b.wurzel);
            b.innen.Add(o.gameObject);
            var n = new Netz();
            // Armaturenbrett aus Blech mit Schaltern
            Platte(n, "derby_platte", new(0, .985f, .50f), new(1.50f, .17f, .02f), Dreh(-18, 180, 0), 9);
            n.Kasten("tuch", new(0, 1.075f, .60f), new(1.56f, .03f, .30f), .012f);
            for (int i = 0; i < 5; i++)
            {
                float x = .02f + i * .085f;
                n.Rohr("stahl", new(x, .975f, .485f), new(x, .985f, .455f), .009f, .007f, 8, true);
                n.Kasten(i == 0 ? "licht_rot" : "schwarz", new(x, 1.025f, .478f), new(.03f, .018f, .012f), .003f);
            }
            // Überrollkäfig und Stäbe vor der Scheibe
            Beide(s =>
            {
                Rohre(n, "stahl", .024f, new(s * .74f, .62f, .52f), new(s * .72f, 1.04f, .58f), new(s * .62f, 1.335f, .14f), new(s * .62f, 1.35f, -.62f), new(s * .70f, .5f, -.75f));
                n.Rohr("tuch", new(s * .62f, 1.335f, .10f), new(s * .62f, 1.348f, -.58f), .038f, -1, 10, true);
            });
            Rohre(n, "stahl", .024f, new(-.62f, 1.335f, .14f), new(.62f, 1.335f, .14f));
            foreach (float x in new[] { -.02f, .34f }) Platte(n, "rostig", new(x, 1.205f, .44f), new(.022f, .46f, .012f), Dreh(-56, 180, 0), 2);
            // Innenspiegel
            n.Kasten("schwarz", new(.02f, 1.275f, .30f), new(.24f, .062f, .025f), .012f);
            Ding("Blech", o, n);
            // Glas mit echtem Bild nach hinten, läuft nur in der Cockpit-Sicht
            n = new Netz();
            n.Kasten("spiegelbild", new(.02f, 1.275f, .288f), new(.215f, .045f, .004f));
            var glas = Ding("Rückspiegel", o, Lege(Rueckspiegel.Flaeche(n.AlsMesh("Spiegelkasten", out _), 0)), new[] { "spiegelbild" });
            glas.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var rs = glas.AddComponent<Rueckspiegel>();
            rs.heck = new Vector3(0, 1.25f, -2.5f);
            rs.winkel = 16;
            // Rundinstrumente: links Tempo, rechts Drehzahl
            var uhren = Leer("Uhren", o, new(-.42f, .972f, .386f), Dreh(-18, 180, 0));
            for (int i = 0; i < 2; i++)
            {
                // Fläche zeigt zum Fahrer (+Z des gedrehten Halters); links vom Fahrer aus = +X des Halters
                var e = Leer(i == 0 ? "Tacho" : "Drehzahl", uhren, new(i == 0 ? .10f : -.10f, 0, 0));
                n = new Netz();
                float r = .078f;
                n.Flaeche("anzeigen", new(-r, -r, 0), new(-r, r, 0), new(r, r, 0), new(r, -r, 0), Vector3.forward, new Rect(i * .5f + .5f, 0, -.5f, 1));
                for (int k = 0; k < 20; k++)
                {
                    float a = k * Mathf.PI / 10, c = (k + 1) * Mathf.PI / 10;
                    n.Rohr("stahl", new(Mathf.Cos(a) * r, Mathf.Sin(a) * r, .002f), new(Mathf.Cos(c) * r, Mathf.Sin(c) * r, .002f), .008f, -1, 6);
                }
                Ding("Zifferblatt", e, n);
                // der Halter schaut zum Fahrer, deshalb dreht der Zeiger spiegelverkehrt: noch einmal um 180 Grad gewendet
                var gegen = Leer("Achse", e, new(0, 0, .006f), Dreh(0, 180, 0));
                var nadel = Leer("Zeiger", gegen);
                n = new Netz();
                n.Kasten("nadel", new(0, .026f, 0), new(.0045f, .078f, .002f));
                n.Rohr("schwarz", new(0, 0, -.004f), new(0, 0, .002f), .009f, -1, 10, true);
                Ding("Nadel", nadel, n);
                if (i == 0) b.bild.tachoNadel = nadel; else b.bild.drehNadel = nadel;
            }
        }

        // ---------- Rammer ----------
        static void Pickup(Bau b)
        {
            b.Modell("karosse", b.wurzel);
            b.Modell("glas", b.wurzel, default, false);
            b.Modell("motor", b.wurzel, default, false);
            b.Raeder("rad_v", "rad_h", new[] { b.mass.achse, -b.mass.achse }, new[] { 0, 1 });
            Lenkrad(b, new(-.47f, 1.32f, .57f), 30);
            b.Lose("Haube", "haube", new(0, 1.42f, 1.04f), new(0, 1.35f, 1.75f), 1.1f, 1.2f, new(-30, 0, 0));

            // Pflug: zwei schwere Träger, spitze Stacheln, Ketten
            var n = new Netz();
            Beide(s =>
            {
                Platte(n, "rostig", new(s * .56f, .02f, .42f), new(1.22f, .62f, .045f), Dreh(-8, s * 20, 0), 6);
                Platte(n, "riffel", new(s * .56f, .17f, .455f), new(1.0f, .16f, .02f), Dreh(-8, s * 20, 0), 4);
                for (int i = 0; i < 4; i++) Stachel(n, new(s * (.16f + i * .27f), -.12f, .60f - i * .098f), new(s * .3f, .04f, 1), .30f, .045f);
                Rohre(n, "stahl", .045f, new(s * .72f, .02f, .25f), new(s * .72f, -.02f, -.35f));
                Rohre(n, "stahl", .040f, new(s * .52f, .22f, .36f), new(s * .52f, .78f, .28f), new(0, .84f, .28f));
                Rohre(n, "stahl", .034f, new(s * .52f, .60f, .30f), new(s * .98f, .50f, .10f), new(s * 1.02f, .06f, .10f));
            });
            n.Kasten("rostig", new(0, .02f, .60f), new(.09f, .70f, .09f), .015f);
            b.Lose("Stoßstange vorn", "stoss_v", new(0, .63f, 2.33f), new(0, .65f, 2.6f), 1.9f, 1.4f, new(8, 0, 4), n);
            b.Lose("Stoßstange hinten", "stoss_h", new(0, .62f, -2.85f), new(0, .62f, -2.9f), .9f, 1.3f, new(-16, 0, 6));
            b.Lose("Heckklappe", "klappe", new(0, .82f, -2.80f), new(0, 1.05f, -2.85f), .9f, 1.2f, new(-55, 0, 0));
            foreach (float s in new[] { -1f, 1f })
            {
                n = new Netz();
                Platte(n, "derby_platte", new(s * .015f, -.42f, -.48f), new(.98f, .34f, .02f), Dreh(0, s * 90, 0), 5);
                // Stäbe vor dem Fenster, unten und oben am Blech, hinter dem Spiegel
                for (int i = 0; i < 5; i++) n.Rohr("stahl", new(s * -.01f, .07f, -.28f - i * .165f), new(s * -.19f, .70f, -.30f - i * .155f), .013f);
                b.Lose(s < 0 ? "Tür links" : "Tür rechts", s < 0 ? "tuer_l" : "tuer_r", new(s * .98f, 1.2f, .74f), new(s, 1.1f, .2f), 1.1f, 1.1f, new(0, s * -34, 0), n);
            }
            n = new Netz();
            // Gitter vor der Scheibe, Hörner aus Rohr, Schrottladung
            for (int i = 0; i < 7; i++) { float x = -.66f + i * .22f; Rohre(n, "stahl", .014f, new(x, 1.40f, 1.118f), new(x * .92f, 1.93f, .715f), new(x * .9f, 1.955f, .52f)); }
            for (int i = 0; i < 3; i++) { float t = i / 2f; n.Rohr("stahl", new(-.70f, Mathf.Lerp(1.50f, 1.9f, t), Mathf.Lerp(1.042f, .738f, t)), new(.70f, Mathf.Lerp(1.50f, 1.9f, t), Mathf.Lerp(1.042f, .738f, t)), .014f); }
            Beide(s =>
            {
                Rohre(n, "stahl", .04f, new(s * .84f, 1.38f, -.42f), new(s * .84f, 2.10f, -.46f), new(0, 2.14f, -.46f));
                Rohre(n, "stahl", .034f, new(s * .84f, 2.05f, -.46f), new(s * .88f, 1.40f, -1.75f));
                n.Rohr("auspuff", new(s * .92f, 1.3f, -.52f), new(s * .92f, 2.25f, -.58f), .06f, -1, 12);
                n.Rohr("dunkel", new(s * .92f, 2.25f, -.58f), new(s * .92f, 2.36f, -.66f), .058f, .07f, 12, true);
                Platte(n, "derby_platte", new(s * 1.035f, 1.03f, -1.6f), new(.55f, .22f, .02f), Dreh(0, s * 90, s * 3), 3);
                Platte(n, "blech_ocker", new(s * 1.0f, .72f, -.62f), new(.72f, .26f, .02f), Dreh(0, s * 90, -s * 2), 4);
            });
            Beide(s => { n.Rohr("schwarz", new(s * .42f, 2.20f, -.44f), new(s * .42f, 2.20f, -.36f), .095f, .105f, 14, true); n.Rohr("lampen", new(s * .42f, 2.20f, -.36f), new(s * .42f, 2.20f, -.352f), .09f, -1, 14, true); });
            Reifen(n, "reifen_alt", new(-.35f, 1.0f, -1.35f), .40f, .24f, 18);
            Reifen(n, "reifen_alt", new(-.30f, 1.22f, -1.30f), .40f, .24f, 18);
            Reifen(n, "reifen_rot", new(-.38f, 1.43f, -1.38f), .38f, .22f, 18);
            n.Push(Matrix4x4.TRS(new(.45f, 1.05f, -1.65f), Dreh(4, 25, 90), Vector3.one));
            n.Rohr("fass", new(0, -.42f, 0), new(0, .42f, 0), .27f, -1, 16, true);
            n.Pop();
            var z = new Zufall(5);
            for (int i = 0; i < 12; i++) n.Brocken(z.Aus("rostig", "derby_platte", "blech_rot", "stahl"), new(z.Z(-.7f, .7f), z.Z(.92f, 1.12f), z.Z(-2.6f, -1.9f)), new(z.Z(.2f, .6f), z.Z(.05f, .2f), z.Z(.2f, .5f)), z.r);
            b.Netz("Panzerung", b.wurzel, n);
            Fahrer(b, new(-.47f, .82f, .06f), new(-.47f, 1.32f, .50f));
            b.bild.auge = Leer("Auge", b.wurzel, new(-.45f, 1.62f, .28f));
            b.bild.toene = new[] { Color.white, new Color(1f, .72f, .58f), new Color(.72f, .80f, .90f), new Color(1f, .92f, .66f), new Color(.66f, .62f, .60f) };
        }

        // ---------- Schütze ----------
        static void Buggy(Bau b)
        {
            b.Modell("karosse", b.wurzel);
            b.Raeder("rad_v", "rad_h", new[] { b.mass.achse, -b.mass.achse }, new[] { 0, 1 });
            Lenkrad(b, new(0, 1.05f, .16f), 28);
            var n = new Netz();
            Platte(n, "blech_rot", new(0, .055f, .42f), new(.46f, .5f, .014f), Dreh(-78, 0, 0), 4);
            b.Lose("Haube", "haube", new(0, 1.05f, .62f), new(0, 1.0f, 1.2f), 1f, 1.1f, new(-28, 0, 0), n);

            // Rammbügel aus Rohr mit Sägeblatt
            n = new Netz();
            Beide(s =>
            {
                Rohre(n, "stahl", .030f, new(s * .28f, .10f, -.15f), new(s * .42f, .02f, .16f), new(s * .42f, .34f, .16f), new(s * .24f, .42f, .02f));
                Rohre(n, "stahl", .030f, new(s * .42f, .02f, .16f), new(s * .84f, -.02f, .02f), new(s * .84f, .22f, .02f), new(s * .42f, .34f, .16f));
                Platte(n, "derby_platte", new(s * .22f, .17f, .165f), new(.42f, .30f, .016f), Dreh(0, s * 4, 0), 4);
                for (int i = 0; i < 3; i++) Stachel(n, new(s * (.10f + i * .16f), .04f, .18f), new(0, -.1f, 1), .16f, .028f);
            });
            b.Lose("Stoßstange vorn", null, new(0, .55f, 1.72f), new(0, .6f, 1.85f), 1.2f, 1.1f, new(10, 0, 5), n);
            foreach (float s in new[] { -1f, 1f })
            {
                n = new Netz();
                Platte(n, s < 0 ? "derby_platte" : "blech_gruen", new(0, -.02f, -.42f), new(.92f, .40f, .016f), Dreh(8, s * 90, 0), 5);
                Platte(n, "warn", new(s * .012f, .15f, -.42f), new(.90f, .07f, .016f), Dreh(8, s * 90, 0), 5);
                b.Lose(s < 0 ? "Seitenblech links" : "Seitenblech rechts", null, new(s * .70f, .78f, .38f), new(s * .72f, .75f, 0), .8f, 1, new(0, s * -30, 0), n);
            }
            n = new Netz();
            Platte(n, "rostig", new(0, 1.655f, -.42f), new(.62f, .50f, .02f), Dreh(-90, 0, 0), 4);
            // Kanister, Peitschenantenne mit Fähnchen, Schädelblech am Heck
            Beide(s => n.Kasten(s < 0 ? "blech_rot" : "blech_gruen", new(s * .36f, .98f, -1.72f), new(.30f, .42f, .16f), .03f));
            n.Rohr("schwarz", new(.40f, 1.25f, -1.45f), new(.46f, 2.75f, -1.75f), .010f, .004f, 6);
            n.Flaeche("reifen_rot", new(.455f, 2.42f, -1.69f), new(.462f, 2.72f, -1.75f), new(.50f, 2.66f, -2.12f), new(.47f, 2.48f, -2.05f), Vector3.right);
            n.Flaeche("reifen_rot", new(.450f, 2.42f, -1.69f), new(.457f, 2.72f, -1.75f), new(.495f, 2.66f, -2.12f), new(.465f, 2.48f, -2.05f), Vector3.left);
            Beide(s => { n.Rohr("schwarz", new(s * .26f, 1.60f, .02f), new(s * .26f, 1.60f, .10f), .07f, .078f, 12, true); n.Rohr("lampen", new(s * .26f, 1.60f, .10f), new(s * .26f, 1.60f, .106f), .068f, -1, 12, true); });
            b.Netz("Panzerung", b.wurzel, n);
            Turm(b, b.wurzel, new(0, 1.67f, -.42f), .85f, false);
            Fahrer(b, new(0, .52f, -.38f), new(0, 1.04f, .10f));
            b.bild.auge = Leer("Auge", b.wurzel, new(0, 1.30f, -.12f));
            b.bild.toene = new[] { Color.white, new Color(1, .70f, .55f), new Color(.70f, .86f, .82f), new Color(.80f, .78f, .76f) };
        }

        // ---------- Boss ----------
        static void Boss(Bau b)
        {
            b.Modell("karosse", b.wurzel);
            b.aussen.Add(b.Modell("glas", b.wurzel, default, false));
            b.Raeder("rad_v", "rad_h", new[] { b.mass.achse, -1.63f, -2.97f }, new[] { 0, 1, 1 });
            // Räumschild so breit wie der Wagen
            var n = new Netz();
            Beide(s =>
            {
                Platte(n, "derby_platte", new(s * .76f, .10f, .62f), new(1.62f, .82f, .05f), Dreh(-14, s * 17, 0), 7);
                Platte(n, "warn", new(s * .76f, .44f, .555f), new(1.58f, .15f, .05f), Dreh(-14, s * 17, 0), 7);
                Platte(n, "rostig", new(s * .76f, -.20f, .70f), new(1.50f, .20f, .05f), Dreh(-14, s * 17, 0), 7);
                for (int i = 0; i < 6; i++) Stachel(n, new(s * (.14f + i * .255f), -.12f, .84f - i * .075f), new(s * .3f, .05f, 1), .42f, .055f);
                Rohre(n, "stahl", .06f, new(s * .85f, .1f, .5f), new(s * .85f, .05f, -.4f));
                Rohre(n, "stahl", .05f, new(s * .62f, .48f, .48f), new(s * .62f, 1.35f, .34f), new(0, 1.42f, .34f));
                Rohre(n, "stahl", .045f, new(s * .62f, 1.12f, .36f), new(s * 1.36f, 1.02f, .10f), new(s * 1.38f, .10f, .10f));
                n.Rohr("schwarz", new(s * .34f, 1.02f, .36f), new(s * .34f, 1.02f, .48f), .15f, .165f, 16, true);
                n.Rohr("licht_weiss", new(s * .34f, 1.02f, .48f), new(s * .34f, 1.02f, .49f), .145f, -1, 16, true);
            });
            b.Lose("Räumschild", "stoss_v", new(0, .60f, 3.10f), new(0, .7f, 3.6f), 5.5f, 1.8f, new(5, 0, 2), n);
            foreach (float s in new[] { -1f, 1f })
            {
                n = new Netz();
                Platte(n, "riffel", new(0, .30f, .55f), new(1.05f, .34f, .025f), Dreh(0, s * 90, 0), 5);
                Platte(n, "derby_platte", new(s * .01f, .72f, .52f), new(1.12f, .30f, .025f), Dreh(0, s * 90, s * 1.5f), 5);
                b.Lose(s < 0 ? "Fensterpanzer links" : "Fensterpanzer rechts", null, new(s * 1.47f, 2.02f, 1.75f), new(s * 1.5f, 2.4f, 2.3f), 2.5f, 1.4f, new(0, s * -14, 0), n);
                n = new Netz();
                Platte(n, "blech_ocker", new(0, 0, 0), new(1.35f, .52f, .025f), Dreh(0, s * 90, 0), 6);
                Platte(n, "derby_platte", new(s * .02f, -.05f, -1.15f), new(1.0f, .62f, .025f), Dreh(0, s * 90, s * 2), 5);
                b.Lose(s < 0 ? "Schürze links" : "Schürze rechts", null, new(s * 1.52f, .72f, .35f), new(s * 1.5f, .7f, -.2f), 2.2f, 1.6f, new(0, 0, s * 12), n);
            }
            n = new Netz();
            // Scheibenpanzer mit Sehschlitz, Lichtbalken, Dachkäfig
            Beide(s => { Platte(n, "derby_platte", new(s * .67f, 2.86f, 3.20f), new(1.26f, .24f, .03f), Dreh(7, 0, 0), 5); Platte(n, "derby_platte", new(s * .67f, 2.32f, 3.29f), new(1.26f, .42f, .03f), Dreh(7, 0, 0), 5); });
            for (int i = 0; i < 9; i++) n.Rohr("stahl", new(-1.2f + i * .3f, 2.10f, 3.36f), new(-1.2f + i * .3f, 3.0f, 3.23f), .02f);
            Beide(s => Rohre(n, "stahl", .045f, new(s * 1.3f, 3.24f, 2.9f), new(s * 1.3f, 3.62f, 2.7f), new(s * 1.3f, 3.62f, .4f), new(s * 1.3f, 3.2f, .1f)));
            Rohre(n, "stahl", .045f, new(-1.3f, 3.62f, 2.7f), new(1.3f, 3.62f, 2.7f));
            Rohre(n, "stahl", .045f, new(-1.3f, 3.62f, .4f), new(1.3f, 3.62f, .4f));
            for (int i = 0; i < 6; i++) { float x = -1.05f + i * .42f; n.Kasten("schwarz", new(x, 3.76f, 2.7f), new(.32f, .20f, .12f), .02f); n.Kasten("licht_weiss", new(x, 3.76f, 2.765f), new(.27f, .15f, .01f)); }
            Beide(s => Tafel(n, "banner", 14, new(s * 1.475f, 1.62f, 1.15f), 2.2f, .52f, Dreh(0, s * 90, s * -2)));
            // Pritsche: Stahlwanne mit Reifen, Fässern und Generator
            n.Kasten("riffel", new(0, 1.56f, -1.95f), new(2.5f, .08f, 2.9f), .01f);
            Beide(s =>
            {
                Platte(n, "blech_rot", new(s * 1.27f, 1.92f, -1.95f), new(2.9f, .66f, .04f), Dreh(0, s * 90, 0), 9);
                Platte(n, "rostig", new(s * 1.30f, 2.12f, -1.5f), new(1.1f, .5f, .03f), Dreh(0, s * 90, s * 4), 5);
                for (int i = 0; i < 5; i++) Stachel(n, new(s * 1.27f, 2.24f, -3.1f + i * .55f), new(s * .35f, 1, 0), .42f, .045f);
                Tafel(n, "banner", 14, new(s * 1.335f, 1.86f, -2.45f), 1.7f, .42f, Dreh(0, s * 90, 0));
            });
            Platte(n, "blech_rot", new(0, 1.92f, -3.4f), new(2.5f, .66f, .04f), Dreh(0, 180, 0), 8);
            Tafel(n, "banner", 7, new(0, 1.92f, -3.43f), 2.1f, .52f, Dreh(0, 180, 0));
            for (int i = 0; i < 3; i++) n.Rohr("fass", new(-.8f + i * .62f, 1.6f, -3.0f), new(-.8f + i * .62f, 2.5f, -3.0f), .29f, -1, 16, true);
            Reifen(n, "reifen_alt", new(.68f, 1.76f, -2.15f), .55f, .32f, 20);
            Reifen(n, "reifen_alt", new(.68f, 2.07f, -2.15f), .55f, .32f, 20);
            // Fahnenmast
            n.Rohr("stahl", new(-1.15f, 1.6f, -.65f), new(-1.15f, 4.9f, -.75f), .03f, .02f);
            for (int s = 0; s < 6; s++)
            {
                Vector3 P(int i, float y) => new(-1.15f + Mathf.Sin(i * .9f) * .10f, y - i * .03f, -.76f - i * .24f);
                foreach (var nn in new[] { Vector3.right, Vector3.left }) n.Flaeche("reifen_rot", P(s, 3.95f), P(s, 4.8f), P(s + 1, 4.8f), P(s + 1, 3.95f), nn);
            }
            b.Netz("Panzerung", b.wurzel, n);
            // Geschützstand hinter der Kabine, höher als das Dach
            n = new Netz();
            n.Rohr("derby_platte", new(0, 1.6f, -1.05f), new(0, 3.10f, -1.05f), .30f, .24f, 14, true);
            for (int i = 0; i < 6; i++) { float w = i * Mathf.PI / 3; Stachel(n, new(Mathf.Cos(w) * .3f, 1.62f, -1.05f + Mathf.Sin(w) * .3f), new(-Mathf.Cos(w) * .2f, 1, -Mathf.Sin(w) * .2f), .8f, .04f); }
            b.Netz("Geschützsockel", b.wurzel, n);
            Turm(b, b.wurzel, new(0, 3.10f, -1.05f), 1.9f, true);
            b.bild.raketen = Raketenkasten(b, new(.78f, 3.42f, 1.1f), Dreh(-3, 0, 0), 4, 3, 1.5f);
            b.bild.auge = Leer("Auge", b.wurzel, new(-.6f, 2.62f, 2.7f));
        }

        // ---------- Waffen ----------
        /// Drehkranz mit Maschinengewehr; doppelt = zwei Rohre
        static void Turm(Bau b, Transform eltern, Vector3 ort, float g, bool doppelt)
        {
            var sockel = Leer("MG", eltern, ort);
            var n = new Netz();
            n.Rohr("stahl", new(0, 0, 0), new(0, .05f * g, 0), .21f * g, .20f * g, 18, true);
            Ding("Kranz", sockel, n);
            var turm = Leer("Turm", sockel, new(0, .05f * g, 0));
            n = new Netz();
            n.Rohr("derby_platte", default, new(0, .04f * g, 0), .17f * g, -1, 16, true);
            Beide(s => n.Kasten("stahl", new(s * .10f * g, .13f * g, 0), new(.022f * g, .22f * g, .13f * g), .006f));
            // Schild mit Sehschlitz
            Beide(s => Platte(n, "derby_platte", new(s * .235f * g, .24f * g, .13f * g), new(.24f * g, .30f * g, .014f * g), Dreh(-10, s * 16, 0), 3));
            Platte(n, "derby_platte", new(0, .10f * g, .15f * g), new(.24f * g, .10f * g, .014f * g), Dreh(-10, 0, 0), 2);
            n.Kasten("blech_gruen", new(-.22f * g, .13f * g, -.06f * g), new(.13f * g, .20f * g, .26f * g), .012f);
            var o = Ding("Lafette", turm, n);
            var rohr = Leer("Rohr", turm, new(0, .215f * g, 0));
            n = new Netz();
            foreach (float x in doppelt ? new[] { -.055f, .055f } : new[] { 0f })
            {
                n.Kasten("schwarz", new Vector3(x, 0, -.08f) * g, new Vector3(.07f, .10f, .42f) * g, .008f);
                n.Rohr("stahl", new Vector3(x, .01f, .12f) * g, new Vector3(x, .01f, .52f) * g, .030f * g, -1, 12, true);
                for (int i = 0; i < 6; i++) n.Rohr("dunkel", new Vector3(x, .01f, .16f + i * .06f) * g, new Vector3(x, .01f, .185f + i * .06f) * g, .0315f * g, -1, 12);
                n.Rohr("schwarz", new Vector3(x, .01f, .52f) * g, new Vector3(x, .01f, .78f) * g, .014f * g, -1, 10);
                n.Rohr("schwarz", new Vector3(x, .01f, .78f) * g, new Vector3(x, .01f, .86f) * g, .024f * g, .02f * g, 10, true);
                // Gurt aus Patronen
                for (int i = 0; i < 9; i++) { float t = i / 8f; var p = new Vector3(Mathf.Lerp(-.18f, x - .04f, t), .02f + .05f * Mathf.Sin(t * 3.1f), -.04f) * g; n.Rohr("lampen", p, p + new Vector3(0, 0, .065f) * g, .008f * g, .005f * g, 6, true); }
            }
            Ding("Rohre", rohr, n);
            b.bild.turm = turm;
            b.bild.rohr = rohr;
            b.bild.mg = Leer("Mündung", rohr, new Vector3(0, .01f, .88f) * g);
            b.aussen.Add(o);
        }

        /// Kasten mit Startrohren, liefert die Mündung
        static Transform Raketenkasten(Bau b, Vector3 ort, Quaternion dreh, int spalten, int reihen, float g)
        {
            var e = Leer("Raketen", b.wurzel, ort, dreh);
            var n = new Netz();
            float a = .135f * g, B = spalten * a, H = reihen * a, L = .78f * g;
            n.Kasten("blech_gruen", new(0, H / 2 + .05f * g, 0), new(B + .05f * g, H + .05f * g, L), .012f);
            for (int s = -1; s <= 1; s += 2) n.Kasten("derby_platte", new(0, H / 2 + .05f * g, s * L * .32f), new(B + .075f * g, H + .075f * g, .05f * g), .006f);
            Beide(s => Rohre(n, "stahl", .02f * g, new(s * B * .4f, .04f * g, L * .3f), new(s * B * .4f, -.16f * g, L * .3f)));
            Beide(s => Rohre(n, "stahl", .02f * g, new(s * B * .4f, .04f * g, -L * .3f), new(s * B * .4f, -.16f * g, -L * .3f)));
            for (int i = 0; i < spalten; i++) for (int k = 0; k < reihen; k++)
            {
                var p = new Vector3((i - (spalten - 1) / 2f) * a, .05f * g + (k + .5f) * a, L / 2);
                n.Rohr("stahl", p - Vector3.forward * .02f, p + Vector3.forward * .035f * g, a * .44f, -1, 14);
                n.Rohr("dunkel", p, p + Vector3.forward * .004f, a * .42f, -1, 14, true);
                n.Rohr("rakete", p, p + Vector3.forward * .03f * g, a * .30f, .012f, 10, true);
            }
            Platte(n, "warn", new(0, H + .078f * g, 0), new(B * .9f, L * .3f, .006f), Dreh(-90, 0, 0), 0);
            Ding("Kasten", e, n);
            return Leer("Raketenmündung", e, new(0, H / 2 + .05f * g, L / 2 + .06f));
        }

        // ---------- Fahrer ----------
        /// Sitzende Figur mit Helm und Brille. sitz = Hüfte, lenkrad = Mitte des Kranzes
        static GameObject Fahrer(Bau b, Vector3 sitz, Vector3 lenkrad)
        {
            var f = new Form();
            var lehne = Matrix4x4.TRS(sitz, Quaternion.Euler(-12, 0, 0), Vector3.one);
            f.Loft("leder", new[] { new Vector4(-.05f, .17f, .13f, 0), new(.12f, .165f, .12f, 0), new(.32f, .20f, .13f, .01f), new(.46f, .18f, .11f, 0), new(.54f, .07f, .07f, 0) }, 18, 3, lehne, 2.6f);
            Vector3 O(float x, float y, float z) => lehne.MultiplyPoint3x4(new(x, y, z));
            var kopf = O(0, .68f, .03f);
            f.Kugel("helm", kopf, new(.125f, .145f, .15f), null, 18);
            f.Kugel("visier", kopf + new Vector3(0, .015f, .045f), new(.105f, .055f, .115f), null, 16);
            f.Kugel("tuch", kopf + new Vector3(0, -.10f, .02f), new(.095f, .08f, .10f), null, 14);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 schulter = O(s * .20f, .43f, 0), hand = lenkrad + new Vector3(s * .16f, .04f, -.02f), ellbogen = (schulter + hand) / 2 + new Vector3(s * .10f, -.12f, -.02f);
                f.Kugel("leder", schulter, new(.085f, .08f, .085f), null, 12);
                f.Schlauch("leder", .055f, schulter, ellbogen);
                f.Schlauch("leder", .045f, ellbogen, hand);
                f.Kugel("schwarz", hand, new(.045f, .055f, .05f), null, 10);
                Vector3 knie = sitz + new Vector3(s * .17f, .10f, .42f), fuss = sitz + new Vector3(s * .14f, -.16f, .72f);
                f.Schlauch("tuch", .078f, sitz + new Vector3(s * .10f, 0, .02f), knie, fuss);
            }
            var m = Lege(f.AlsMesh("Fahrer " + b.typ, out var mats));
            return Ding("Fahrer", b.wurzel, m, mats);
        }
    }
}
