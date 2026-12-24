using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Basis.Hub.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Bau = Basis.Hub.Editor.HubSzenenBau;

namespace Basis.Repertoire
{
    // Himmel, Sonne, Nebel und Belichtung aus einem Guss.
    public static partial class Repertoire
    {
        const string LaubProfil = "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipelineResources/FoliageDiffusionProfile.asset";

        /// <summary>
        /// Ganze Lichtstimmung in einem Aufruf: Foto-Himmel, dazu passende Sonne (oder Mond), Nebel, Belichtung und Farblook aus dem Katalog.
        /// sonnenRichtung = Kompass, wo die Sonne stehen soll (0 = Nord, 90 = Ost); der Himmel dreht sich mit.
        /// abweichung: Alles, was darin anders ist als bei new HimmelWerte(), gilt statt des Katalogs, zum Beispiel new HimmelWerte { nebelSicht = 120 }.
        /// sonnenHoehe 0 = wie im Bild. Ersetzt Bau.Sonne und Bau.Himmel, nicht beides benutzen.
        /// </summary>
        public static Volume Stimmung(string id, float sonnenRichtung = 235f, HimmelWerte abweichung = null, float sonnenHoehe = 0f)
        {
            RepertoireEintrag e = RepertoireKatalog.Zu(Verweis(id));
            HimmelWerte w = StimmungsWerte(id, sonnenRichtung);
            Uebernimm(abweichung, w);
            Himmelslicht(e, sonnenRichtung, sonnenHoehe);
            Volume volume = Bau.Himmel(w);

            // Laub leuchtet nur gegen die Sonne, wenn HDRP das Profil dafür kennt. Im Standardprofil des Projekts steht es schon,
            // hier noch einmal für den Fall, dass dort jemand aufräumt (doppelte Einträge überspringt HDRP).
            var laub = AssetDatabase.LoadAssetAtPath<DiffusionProfileSettings>(LaubProfil);
            VolumeProfile p = volume.sharedProfile;
            if (laub != null && !p.Has<DiffusionProfileList>()) Bau.Teil<DiffusionProfileList>(p).diffusionProfiles.Override(new[] { laub });
            // HDRP misst sonst vor allem den hellen Himmel, und Boden, Wände und Figuren versinken im Dunkeln. So zählt mehr, was unter dem Horizont liegt.
            if (e.stimmung != "innen" && p.TryGet(out Exposure belichtung)) belichtung.histogramPercentages.Override(new Vector2(20f, 72f));
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssetIfDirty(p);
            return volume;
        }

        /// <summary>Nur die Werte zu einer Stimmung, zum Ändern und Weiterreichen an Bau.Himmel.</summary>
        public static HimmelWerte StimmungsWerte(string id, float sonnenRichtung = 235f)
        {
            RepertoireEintrag e = RepertoireKatalog.Zu(Verweis(id));
            bool nacht = e.stimmung == "nacht", innen = e.stimmung == "innen", tief = e.stimmung == "abend" || e.stimmung == "morgen";
            var w = new HimmelWerte
            {
                hdriLux = e.himmelLux > 0f ? e.himmelLux : nacht ? 0.3f : innen ? 600f : e.weich ? 8000f : tief ? 4500f : 16000f,
                nebelSicht = e.nebelSicht,
                nebelFarbe = e.nebelFarbe ?? Color.white,
                korrektur = e.korrektur,
                // Bedeckter Himmel wirft kaum Schatten: Die weiche Verschattung in Ecken trägt dann das Bild.
                umgebungsSchatten = e.weich ? 1.1f : 0.8f,
                kontrast = nacht ? 12f : e.weich ? 10f : 6f,
                saettigung = e.stimmung == "regen" ? -4f : 4f,
                bluete = nacht ? 0.28f : 0.18f,
                korn = nacht ? 0.2f : 0.1f,
            };
            Vector2 hell = e.belichtung ?? (nacht ? new Vector2(-1.5f, 4.5f) : innen ? new Vector2(4.5f, 9f) : new Vector2(8f, 14f));
            w.belichtungMin = hell.x;
            w.belichtungMax = hell.y;

            string datei = HimmelDatei(id);
            if (datei == null) return w; // der berechnete Himmel springt ein
            w.hdri = datei;
            HimmelMass mass = Miss(datei);
            float u = float.IsNaN(e.sonneU) ? mass.u : e.sonneU;
            w.hdriDrehung = HimmelsDrehung(u, sonnenRichtung);
            w.hdriOberlicht = mass.oberlicht;
            return w;
        }

        /// <summary>
        /// Drehung für HDRISky, damit die Stelle u (0 bis 1 von links) des Rundum-Bilds in der Himmelsrichtung steht.
        /// Unity legt die Bildmitte nach Norden (+Z), HDRP dreht das Bild gegen den Kompass (HDRISkyRenderer: phi = -rotation, HDRISky.shader: RotationUp).
        /// Belfast mit u = 0,6047 ergibt 37,7 - Richtung, wie in Stimmung.cs und der Vorlage.
        /// </summary>
        internal static float HimmelsDrehung(float u, float richtung)
        {
            return Mathf.Repeat((u - 0.5f) * 360f - richtung, 360f);
        }

        /// <summary>Sonne, Mond oder weiches Licht. Ohne Licht im Katalog (Innenraum) kommt nichts.</summary>
        static void Himmelslicht(RepertoireEintrag e, float richtung, float sonnenHoehe)
        {
            bool nacht = e.stimmung == "nacht";
            float lux = e.sonnenLux;
            if (lux <= 0f)
            {
                if (e.stimmung == "innen") return;
                lux = nacht ? 0.5f : e.weich ? Mathf.Max(300f, e.himmelLux * 0.15f) : 60000f;
            }
            float kelvin = e.kelvin > 0f ? e.kelvin : nacht ? 7500f : e.weich ? 6200f : 5600f;
            float hoehe = sonnenHoehe > 0f ? sonnenHoehe : float.IsNaN(e.sonneHoehe) ? 35f : e.sonneHoehe;
            // Unter 3 Grad reicht ein Schatten hunderte Meter weit und besteht nur noch aus Stufen.
            hoehe = Mathf.Clamp(hoehe, e.weich ? 25f : 3f, 88f);

            Light licht = Bau.Sonne(hoehe, richtung, lux, kelvin);
            licht.name = nacht ? "Mond" : e.weich ? "Weiches Himmelslicht" : "Sonne";
            var hd = licht.GetComponent<HDAdditionalLightData>();
            if (!e.weich) return;
            // Große Lichtquelle: weiche Schattenkanten, kein harter Glanzpunkt auf nassen Flächen.
            hd.angularDiameter = 12f;
            hd.useContactShadow.useOverride = true;
            hd.useContactShadow.@override = false;
            licht.shadowStrength = 0.75f;
        }

        /// <summary>Felder, die von der Vorgabe abweichen, von der einen in die andere Einstellung übernehmen.</summary>
        static void Uebernimm(HimmelWerte von, HimmelWerte nach)
        {
            if (von == null) return;
            var vorgabe = new HimmelWerte();
            foreach (FieldInfo f in typeof(HimmelWerte).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object wert = f.GetValue(von);
                if (!Equals(wert, f.GetValue(vorgabe))) f.SetValue(nach, wert);
            }
        }

        static string HimmelDatei(string id)
        {
            string ordner = Bau.Voll(Verweis(id)); // fehlt er, steht der Hinweis schon in der Liste
            if (!RepertoireKatalog.Vorhanden(id)) return null;
            string datei = Directory.GetFiles(Bau.Platte(ordner), "*.hdr").Select(Path.GetFileName).OrderBy(f => f, StringComparer.Ordinal).FirstOrDefault();
            if (datei == null) Bau.Hinweis("Kein Himmelsbild (.hdr) in " + ordner);
            return datei == null ? null : ordner + "/" + datei;
        }

        // ---------- Himmelsbild ausmessen ----------

        struct HimmelMass
        {
            /// <summary>Stelle der hellsten Fläche im Bild (0 bis 1 von links) und ihre Höhe in Grad.</summary>
            public float u, hoehe;
            /// <summary>Lux am Boden, wenn man das Bild ungeändert als Himmel nimmt.</summary>
            public float oberlicht;
        }

        static readonly Dictionary<string, HimmelMass> gemessen = new Dictionary<string, HimmelMass>();

        /// <summary>
        /// Liest das .hdr (Radiance, mit Lauflängen) und rechnet das Licht der oberen Halbkugel zusammen, so wie der Inspector von HDRISky.
        /// Aus Code gesetzt bleibt upperHemisphereLuxValue sonst auf 1, und "Lux" im Himmel stimmt nicht.
        /// </summary>
        static HimmelMass Miss(string datei)
        {
            if (gemessen.TryGetValue(datei, out HimmelMass schon)) return schon;
            var ergebnis = new HimmelMass { u = 0.5f, hoehe = 35f, oberlicht = 0f };
            try
            {
                ergebnis = Miss(File.ReadAllBytes(Bau.Platte(datei)));
            }
            catch (Exception x) when (x is IOException || x is FormatException || x is IndexOutOfRangeException)
            {
                Bau.Hinweis("Das Himmelsbild " + datei + " lässt sich nicht ausmessen (" + x.Message + "), seine Helligkeit ist geschätzt");
            }
            return gemessen[datei] = ergebnis;
        }

        static HimmelMass Miss(byte[] b)
        {
            int o = 0;
            string kopf;
            do
            {
                int ende = Array.IndexOf(b, (byte)'\n', o);
                if (ende < 0 || o > 4000) throw new FormatException("kein Radiance-Bild");
                kopf = System.Text.Encoding.ASCII.GetString(b, o, ende - o);
                o = ende + 1;
            } while (!kopf.StartsWith("-Y ", StringComparison.Ordinal));
            string[] teile = kopf.Split(' ');
            int h = int.Parse(teile[1]), w = int.Parse(teile[3]);

            var zeile = new byte[w * 4];
            double summe = 0, hellste = -1;
            var aus = new HimmelMass();
            // Hellste Stelle über Felder von 1/256 der Breite mitteln: Ein einzelner heißer Bildpunkt (Lampe, Stern) ist nicht die Sonne.
            int feld = Mathf.Max(1, w / 256);
            var felder = new double[w / feld + 1];
            for (int y = 0; y < h / 2; y++)
            {
                LiesZeile(b, ref o, zeile, w);
                double theta = (y + 0.5) / h * Math.PI;
                double gewicht = Math.Cos(theta) * Math.Sin(theta) * (Math.PI / h) * (2 * Math.PI / w);
                double reihe = 0;
                for (int x = 0; x < w; x++)
                {
                    int e = zeile[x * 4 + 3];
                    if (e == 0) continue;
                    double hell = (0.2126 * zeile[x * 4] + 0.7152 * zeile[x * 4 + 1] + 0.0722 * zeile[x * 4 + 2]) * Math.Pow(2, e - 136);
                    reihe += hell;
                    felder[x / feld] += hell;
                }
                summe += reihe * gewicht;
                if (y % feld != feld - 1) continue;
                for (int i = 0; i < felder.Length; i++)
                {
                    if (felder[i] > hellste)
                    {
                        hellste = felder[i];
                        aus.u = (i + 0.5f) * feld / w;
                        aus.hoehe = 90f - (y + 0.5f - feld * 0.5f) / h * 180f;
                    }
                    felder[i] = 0;
                }
            }
            aus.oberlicht = (float)summe;
            return aus;
        }

        static void LiesZeile(byte[] b, ref int o, byte[] zeile, int w)
        {
            if (b[o] != 2 || b[o + 1] != 2 || (b[o + 2] << 8 | b[o + 3]) != w)
            {
                // Ungepackt: vier Bytes je Bildpunkt hintereinander.
                if (o + w * 4 > b.Length) throw new FormatException("Bild ist abgeschnitten");
                Buffer.BlockCopy(b, o, zeile, 0, w * 4);
                o += w * 4;
                return;
            }
            o += 4;
            for (int k = 0; k < 4; k++)
                for (int x = 0; x < w;)
                {
                    int n = b[o++];
                    if (n > 128)
                    {
                        byte v = b[o++];
                        for (int i = 0; i < n - 128; i++) zeile[x++ * 4 + k] = v;
                    }
                    else for (int i = 0; i < n; i++) zeile[x++ * 4 + k] = b[o++];
                }
        }
    }
}
