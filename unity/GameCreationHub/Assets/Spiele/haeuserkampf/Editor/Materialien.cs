using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using static Stoffe;

/// Baut alle Materialien aus den CC0-Texturen (Ordner CC0), der Textur-Bibliothek des Hubs (assets/library)
/// und den eigenen Texturen (Ordner Texturen). Ergebnis liegt in Assets/Erzeugt (nicht im Repo).
public static class Materialien
{
    public const string Spiel = "Assets/Spiele/haeuserkampf", Aus = "Assets/Erzeugt";
    public static readonly string[] Putz = { "#c9b183", "#a8ab8f", "#b9a48c", "#b98f7a", "#98a0a0", "#cdc3aa", "#a68a5f", "#8f8a7c" };
    public static readonly string[] Lacke = { "#5e1512", "#1d2f45", "#b9b6a8", "#2f3a2c", "#6e6a5c", "#8a6a26", "#23262a", "#4d6470", "#7d3a1e" };
    public static Material Hol(string n) => Stoffe.Hol(n);
    public static bool Gibt(string n) => Stoffe.Gibt(n);
    public static Color Hex(string h) => Stoffe.Hex(h);

    public static void Alle()
    {
        Neustart(Aus, Spiel + "/CC0");
        string T = Spiel + "/Texturen/"; Color w = Color.white;
        Satz putz = CC0("painted_plaster_wall"), grob = CC0("plastered_wall_03"), ziegel = CC0("broken_brick_wall"), schutt = CC0("concrete_debris"), alt = CC0("damaged_plaster");
        var strM = Tex(T + "strasse_maske.png", linear: true, strom: false);
        for (int i = 0; i < Putz.Length; i++)
        {
            var c = Hex(Putz[i]); var d = Color.Lerp(c, Hex("#3a342b"), .62f);
            foreach (var st in "abc") Schichten("putz" + i + st, Tex(T + "wand_maske_" + st + ".png", linear: true, strom: false), (putz, 3, Color.Lerp(c, w, .08f) * 1.05f, 0, .5f, 1), (ziegel, 1.8f, new Color(.80f, .70f, .64f), 0, .4f, 1.4f), (grob, 2.6f, d * 1.5f, 0, .3f, 1.1f), (grob, 1.6f, new Color(1.12f, 1.06f, .96f), 0, .25f, 1.8f));
            Lit("stuck" + i, putz, 2, Color.Lerp(c, Hex("#e6dcc6"), .55f) * .92f, 0, .5f, .9f);
            Lit("sockel" + i, grob, 2.2f, Color.Lerp(c, Hex("#6b6458"), .6f) * 1.15f, 0, .45f, 1.4f);
        }
        Lit("klinker", Bib("aussen", "backstein_rot"), 1.4f, new Color(.72f, .62f, .56f), 0, .55f, 1.2f); Lit("klinker_hell", Bib("aussen", "backstein_hell"), 1.5f, new Color(.78f, .68f, .52f), 0, .5f, 1.2f);
        Lit("ziegel", ziegel, 1.8f, new Color(.9f, .78f, .7f), 0, .4f, 1.4f); Lit("altputz", alt, 1.85f, new Color(.82f, .78f, .72f), 0, .4f, 1.2f);
        Lit("dach", Bib("aussen", "dachziegel"), 2.5f, new Color(.62f, .52f, .48f), 0, .5f); Lit("schiefer", Bib("aussen", "schieferdach"), 3, new Color(.6f, .6f, .62f), 0, .7f);
        Glatt("blech", "#454a48", .25f, 0); Lit("eisen", Bib("aussen", "rost"), 1.2f, new Color(.20f, .19f, .18f), .1f, .6f, .5f); Lit("rost", Bib("aussen", "rost"), 1, w, 0, .6f);
        Lit("holz", Bib("innen", "holz_dunkel"), 2, new Color(.75f, .62f, .50f), 0, .6f); Lit("bretter", Bib("aussen", "holz_fassade"), 1.57f, new Color(1.45f, 1.32f, 1.1f), 0, .45f);
        Lit("moebel_alt", Bib("innen", "moebelholz"), 1.4f, new Color(.62f, .52f, .42f), 0, .55f); Lit("moebel_weiss", Bib("aussen", "holz_fassade"), 1.1f, new Color(1.5f, 1.45f, 1.32f), 0, .4f, .7f);
        Lit("tuer_gruen", Bib("innen", "holz_dunkel"), 2, new Color(.42f, .62f, .48f), 0, .6f); Lit("tuer_rot", Bib("innen", "holz_dunkel"), 2, new Color(.72f, .32f, .24f), 0, .6f);
        Lit("rahmen0", putz, 1, new Color(.72f, .69f, .62f), .1f, .65f, .5f); Lit("rahmen1", Bib("innen", "holz_dunkel"), 2, new Color(.42f, .27f, .18f), 0, .6f); Lit("rahmen2", putz, 1, new Color(.27f, .33f, .28f), .1f, .6f, .5f);
        Lit("dielen", Bib("innen", "eiche_dielen"), 1.7f, new Color(.5f, .42f, .34f), 0, .5f); Lit("tapete", Bib("innen", "tapete_alt"), 2.5f, new Color(.55f, .5f, .4f), 0, .4f); Glatt("dunkel", "#0b0a09", .1f);
        // Fenster: innen gemalt, außen Glas als Klarlack-Schicht → spiegelt Himmel und Straße, bleibt günstig
        Lit("scheibe", new Satz { farbe = Tex(T + "fenster_farbe.jpg", klemmen: true) }, 1, new Color(.8f, .8f, .8f), 0, .3f, 1, x => { x.SetFloat("_CoatMask", 1); Leuchtet(x, new Color(1, .8f, .55f), 900, Tex(T + "fenster_licht.jpg", klemmen: true)); });
        Glatt("glas_leer", "#050607", .96f);
        Glatt("markise0", "#5a2a22", .15f); Glatt("markise1", "#33453a", .15f); Lit("schilder", new Satz { farbe = Tex(T + "schilder.jpg", klemmen: true) }, 1, w * .8f, 0, .35f);
        // Straße
        Satz asph = CC0("asphalt_02"), pfl = CC0("cobblestone_05"), geh = Bib("stadt", "gehwegplatten");
        Schichten("fahrbahn", strM, (asph, 3, new Color(.98f, .95f, .91f), .05f, .62f, 1.2f), (pfl, 2.4f, new Color(.80f, .76f, .70f), 0, .6f, 1.2f), (asph, 3, new Color(.16f, .155f, .15f), .93f, .97f, .10f), (schutt, 2, new Color(.55f, .5f, .45f), 0, .3f, 1));
        Schichten("gehweg", strM, (geh, 1.8f, new Color(.66f, .64f, .61f), 0, .55f, 1.2f), (schutt, 2, new Color(.6f, .55f, .5f), 0, .3f, 1), (geh, 1.8f, new Color(.27f, .26f, .25f), .55f, .88f, .6f), (geh, 1.8f, new Color(.45f, .42f, .38f), 0, .4f, 1));
        Lit("pflaster", pfl, 2.4f, new Color(.55f, .52f, .48f), 0, .6f, 1.2f); Lit("bordstein", Bib("stadt", "beton_glatt"), 1.6f, new Color(1.5f, 1.45f, 1.36f), 0, .1f, .9f); Lit("beton", Bib("stadt", "beton_roh"), 2.7f, new Color(1.0f, .94f, .85f), 0, .4f, 1.2f);
        Lit("schutt", schutt, 2, new Color(.72f, .66f, .6f), 0, .3f, 1.3f); Lit("sandsack", new Satz { farbe = Tex(T + "jute_farbe.jpg"), normal = Tex(T + "jute_normal.png", normal: true) }, .5f, new Color(.95f, .92f, .86f), 0, .12f, 1.2f);
        Lit("bruch", Bib("stadt", "beton_roh"), 1.3f, new Color(.56f, .53f, .49f), 0, .3f, 1.6f); Lit("bruch_putz", alt, .9f, new Color(.62f, .57f, .5f), 0, .3f, 1.6f);
        Glatt("papier", "#7a7466", .1f); Glatt("kabel", "#0c0c0c", .35f);
        // Autos
        // Lack, Schmutz und Räder malt werkzeuge/autolack/malen.py
        var am = Tex(T + "auto_maske.png", linear: true, klemmen: true); var an = Tex(T + "auto_normal.png", normal: true, klemmen: true); void Klar(Material x) { x.SetFloat("_MetallicRemapMax", .25f); x.SetFloat("_CoatMask", .3f); }
        for (int i = 0; i < Lacke.Length; i++) Lit("lack" + i, new Satz { farbe = Tex(T + $"auto_lack{i}.jpg", klemmen: true), maske = am, normal = an }, 1, w, .05f, .93f, .5f, Klar);
        Lit("lack_streife", new Satz { farbe = Tex(T + "auto_streife.jpg", klemmen: true), maske = am, normal = an }, 1, w, .05f, .93f, .4f, Klar); Glatt("streifen_blau", "#14284f", .7f); Glatt("blaulicht", "#0a1c58", .9f);
        Glatt("autoglas", "#0b0f0e", .96f, 0, x => Durchsichtig(x, .62f)); Lit("autoglas_kaputt", new Satz { normal = Tex(T + "riss_normal.png", normal: true) }, .9f, new Color(.17f, .19f, .19f), 0, .75f, 2, x => Durchsichtig(x, .5f));
        Lit("scheinwerfer", new Satz { normal = Tex(T + "riffel_normal.png", normal: true) }, .08f, Hex("#c4c4ba"), 0, .9f, 1, x => { x.SetFloat("_Metallic", .85f); x.SetFloat("_CoatMask", 1); }); Glatt("ruecklicht", "#4a0503", .9f, 0, x => x.SetFloat("_CoatMask", 1)); Glatt("blinker", "#8a3a04", .9f, 0, x => x.SetFloat("_CoatMask", 1));
        Glatt("chrom", "#a9a9a6", .82f, 1); Satz rad = new Satz { farbe = Tex(T + "rad.jpg", klemmen: true), maske = Tex(T + "rad_maske.png", linear: true, klemmen: true), normal = Tex(T + "rad_normal.png", normal: true, klemmen: true) }; Lit("auto_felge", rad, 1, w, 0, 1, 1.2f); Lit("auto_reifen", rad, 1, w, 0, 1, 1.2f); Glatt("felge", "#6f7072", .55f, .8f); Glatt("reifen", "#101010", .22f); Glatt("kunststoff", "#111111", .35f); Glatt("innenraum", "#1a1714", .2f); Glatt("kennzeichen", "#b5b2a6", .4f);
        Lit("brandblech", Bib("aussen", "rost"), 1.1f, new Color(.50f, .43f, .38f), 0, .3f, 1.2f, x => x.SetFloat("_MetallicRemapMax", 0)); Glatt("verkohlt", "#1b1816", .12f);
        Glatt("glut", "#1a0702", .2f, 0, x => Leuchtet(x, new Color(1, .25f, .04f), 6000)); Glatt("lampenglas", "#d8c9a4", .6f, 0, x => Leuchtet(x, new Color(1, .74f, .42f), 14000)); Glatt("lampe_aus", "#6c6a62", .85f);
        // Decals
        Decal("d_einschuss", Tex(T + "einschuss.png", klemmen: true), Tex(T + "einschuss_normal.png", normal: true, klemmen: true), w, .1f); Decal("d_russ", Tex(T + "russ.png", klemmen: true), null, w, .1f); Decal("d_brand", Tex(T + "brandfleck.png", klemmen: true), null, w, .15f, .9f);
        Decal("d_strich", Tex(T + "strich.png"), null, w, .35f); Decal("d_riss", Tex(T + "riss.png", klemmen: true), Tex(T + "riss_normal.png", normal: true, klemmen: true), w, .1f);
        for (int i = 0; i < 4; i++) { Decal("d_plakat" + i, Tex(T + "plakate.png", klemmen: true), null, w * .8f, .2f); }
        Decal("d_lauf", Tex(T + "laufspur.png", klemmen: true), null, w, .25f, .9f); Decal("d_reifen", Tex(T + "reifenspur.png", klemmen: true), null, w, .4f); Decal("d_ausbruch", Tex(T + "ausbruch.png", klemmen: true), Tex(T + "ausbruch_normal.png", normal: true, klemmen: true), w, .15f);
        foreach (var id in new[] { "concrete_road_barrier", "concrete_road_barrier_02", "metal_trash_can", "water_manhole_cover", "old_tyre", "utility_box_01", "utility_box_02", "trashbag", "barrel_03", "wooden_military_crate", "covered_car" })
            Lit("ph_" + id, CC0(id), 1, w, 0, 1, 1, x => { x.SetFloat("_MetallicRemapMax", 1); x.SetFloat("_Metallic", 1); });
        var ra = Neu("rauch", "Basis/Rauch"); ra.SetTexture("_Bild", Tex(T + "rauch.png", linear: true, klemmen: true)); var rh = Neu("rauch_hell", "Basis/Rauch"); rh.SetTexture("_Bild", ra.GetTexture("_Bild")); rh.SetColor("_Farbe", new Color(.36f, .34f, .32f)); var fe = Neu("feuer", "Basis/Feuer"); fe.SetTexture("_Bild", Tex(T + "feuer.png", linear: true, klemmen: true));
        // Bei Nacht öffnet sich das Auge weit: Mit den Abendwerten wären Rauch und Flammen weiß ausgebrannt
        foreach (var n in new[] { "rauch", "rauch_hell" }) { var x = Neu(n + "_nacht", "Basis/Rauch"); x.SetTexture("_Bild", ra.GetTexture("_Bild")); x.SetColor("_Farbe", n == "rauch" ? ra.GetColor("_Farbe") : rh.GetColor("_Farbe")); x.SetColor("_Sonne", new Color(60, 32, 15)); x.SetColor("_Himmel", new Color(20, 24, 36)); }
        var fn = Neu("feuer_nacht", "Basis/Feuer"); fn.SetTexture("_Bild", fe.GetTexture("_Bild")); fn.SetFloat("_Nits", 1500);
        AssetDatabase.SaveAssets();
    }
}
