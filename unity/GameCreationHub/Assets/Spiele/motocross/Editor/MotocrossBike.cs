using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mx;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

/// Liest die Baugruppen aus Bike/bike.glb und die Stoffe aus Bike/stoffe.json. Beides gehört zu Assets/Spiele/motocross/Modellbau~ (dort werden Formen und Dekor gebaut).
/// Zusammengesetzt wird in MotocrossFuhrpark.cs
public static class MotocrossBike
{
    const string ORDNER = MotocrossBau.Spiel + "/Bike/", BILDER = MotocrossBau.Spiel + "/Texturen/bike_";
    /// So viele Meter deckt das Dekorbild ab (SEIT in teile.py)
    public const float DEKOR = 1.6f;
    /// Glanz des Kunststoffs, Stärke der Fugen im Dekorbild, Leuchtkraft der Lichtbänder
    const float LACK_GLATT = .68f, FUGEN = 1, LEUCHTET = 9000;
    public const string LACK = "lack";

    /// Eine Baugruppe: an welches bewegliche Teil sie gehört und wann sie zu sehen ist. Leere Listen = immer
    public class Gruppe
    {
        public string wo, name;
        public string[] bikes, arten, stoffe;
        public Steck steck;
        /// 0 = nah, 1 = mittel (Gegner, ein paar Meter weg), 2 = fern
        public int stufe;
        public Mesh netz;
        /// Bewegt sich in der Laufzeit (Bikeleben.cs): Regung, Drehpunkt, Achse. Oder Takt der Kette (0…) und Zähne des Kettenblatts
        public Bikeleben.Regung? regung;
        public Vector3 ort, achse;
        public int takt = -1, zaehne;
    }

    static JObject liste;
    static JObject Liste => liste ??= JObject.Parse(File.ReadAllText(ORDNER + "stoffe.json"));

    static readonly string[] STUFEN = { "nah", "mittel", "fern" };
    /// Name im Modell: wo|bikes|Steckplatz|Teile|nah, mittel oder fern|Bezeichnung, dazu bei Beweglichem |dreh:Regung:Drehpunkt:Achse oder |kette:Takt:Zähne
    public static List<Gruppe> Gruppen()
    {
        string[] L(string s) => s.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var o = new List<Gruppe>();
        foreach (var t in Glb.Lies(ORDNER + "bike.glb"))
        {
            var n = t.name.Split('|');
            t.mesh.name = $"Bike {n[0]} {n[5]} {n[1]} {n[3]}{(n[4] == "nah" ? "" : " " + n[4])}".Trim();
            var g = new Gruppe
            {
                wo = n[0], bikes = L(n[1]), steck = n[2] == "" ? default : Enum.Parse<Steck>(n[2]), arten = L(n[3]), stufe = Array.IndexOf(STUFEN, n[4]), name = n[5],
                netz = t.mesh, stoffe = t.mats,
            };
            if (n.Length > 6) Bewege(g, n[6].Split(':'));
            o.Add(g);
        }
        return o;
    }

    static void Bewege(Gruppe g, string[] a)
    {
        Vector3 V(string s) { var x = s.Split(',').Select(w => float.Parse(w, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); return new(x[0], x[1], x[2]); }
        if (a[0] == "kette") (g.takt, g.zaehne) = (int.Parse(a[1]), int.Parse(a[2]));
        else (g.regung, g.ort, g.achse) = (Enum.Parse<Bikeleben.Regung>(a[1]), V(a[2]), V(a[3]));
        g.netz.name += a[0] == "kette" ? " " + a[1] : "";
    }

    /// Steckplatz, Teil, Stoff im Modell, Stoff stattdessen
    public static IEnumerable<(Steck steck, string art, string von, string nach)> Tausche() =>
        Liste["tausch"].Select(t => (Enum.Parse<Steck>((string)t[0]), (string)t[1], (string)t[2], (string)t[3]));

    /// Farbe hängt am Bike
    public static bool Eigen(string stoff) => stoff == LACK || ((string)Liste["stoffe"][stoff][0]).StartsWith("@");
    public static string Name(string stoff, string bike) => Eigen(stoff) ? $"bike_{bike}_{stoff}" : "bx_" + stoff;

    /// Welche Stoffe tragen Schlamm (MotocrossSchlamm.cs)
    public static bool TraegtSchlamm(string name)
    {
        if (!name.StartsWith("bx_") && !name.StartsWith("bike_") && !name.EndsWith("_eloxal")) return false;
        string s = name[(name.StartsWith("bx_") ? 3 : name.LastIndexOf('_') + 1)..];
        return Liste["ohne_schlamm"].All(x => (string)x != s);
    }
    public static bool IstDekor(string name) => (name.StartsWith("bike_") || name.StartsWith("gegner_")) && name.EndsWith("_" + LACK);

    static Texture2D Bild(string n, bool normal = false, bool klemmen = false) => Stoffe.Tex(BILDER + n, normal: normal, klemmen: klemmen);

    public static void Material()
    {
        liste = null;
        foreach (var p in ((JObject)Liste["stoffe"]).Properties())
        {
            if (!Eigen(p.Name)) Lege(p, null);
            else foreach (var b in Bikes.Alle) Lege(p, b);
        }
        var fugen = Bild("fugen_normal.jpg", true, true); // Fugen und Kanten des Dekors, für alle Bikes gleich
        foreach (var b in Bikes.Alle)
        {
            var satz = new Stoffe.Satz { farbe = Bild($"{b.id}_farbe.jpg", klemmen: true), normal = fugen };
            Stoffe.Lit(Name(LACK, b.id), satz, 1, Color.white, 0, LACK_GLATT, FUGEN);
        }
    }
    static void Lege(JProperty p, Bike b)
    {
        var a = p.Value;
        string farbe = (string)a[0], normal = (string)a[3];
        float glatt = (float)a[1], metall = (float)a[2], kacheln = (float)a[4], stark = (float)a[5];
        var satz = new Stoffe.Satz();
        var ton = Color.white;
        if (farbe.StartsWith("bild:")) satz.farbe = Bild(Path.HasExtension(farbe) ? farbe[5..] : farbe[5..] + ".png");
        else ton = Stoffe.Hex(farbe.StartsWith("@") ? Farbe(b, farbe[1..]) : farbe);
        if (normal != "") satz.normal = Bild(Path.HasExtension(normal) ? normal : normal + "_normal.png", true);
        if (((JArray)a).Count > 6) satz.maske = Stoffe.Tex(BILDER + (string)a[6], linear: true);
        Stoffe.Lit(Name(p.Name, b?.id), satz, 1 / kacheln, ton, 0, glatt, stark, x =>
        {
            x.SetFloat("_Metallic", metall);
            if (p.Name == "leucht") Stoffe.Leuchtet(x, ton.linear, LEUCHTET);
        });
    }
    static string Farbe(Bike b, string feld) => feld switch
    {
        "akzent" => b.akzent, "gabel" => b.gabel, "felge" => b.felge, "rahmen" => b.rahmen, "schild" => b.schild, "ziffer" => b.ziffer, _ => b.farbe,
    };

    /// Gegner fahren den 450er mit eigenem Dekorbild (Nummer und Name sind schon gemalt) und Eloxal in ihrer Zweitfarbe
    public static void Gegner(Rivalenstoffe s)
    {
        string bike = Bikes.Standard.id;
        s.alt = s.alt.Append(Stoffe.Hol(Name(LACK, bike))).Append(Stoffe.Hol(Name("akzent", bike))).ToArray();
        foreach (var satz in s.saetze)
        {
            var f = Array.Find(Feld.FAHRER, c => c.nummer == satz.nummer);
            var lack = Kopie($"gegner_{satz.nummer}_{LACK}", Name(LACK, bike));
            lack.SetTexture("_BaseColorMap", Bild($"gegner_{satz.nummer}.jpg", klemmen: true));
            var eloxal = Kopie($"gegner_{satz.nummer}_eloxal", Name("akzent", bike));
            eloxal.SetColor("_BaseColor", Stoffe.Hex(f.akzent));
            foreach (var x in new[] { lack, eloxal }) Stoffe.Fertig(x);
            satz.neu = satz.neu.Append(lack).Append(eloxal).ToArray();
        }
    }
    static Material Kopie(string n, string von)
    {
        var x = Stoffe.Neu(n, "HDRP/Lit");
        x.CopyPropertiesFromMaterial(Stoffe.Hol(von));
        x.enableInstancing = true;
        return x;
    }
}
