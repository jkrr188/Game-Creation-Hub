using System;
using System.Collections.Generic;
using UnityEngine;

public struct Steuer
{
    public float gas, lt; // gas −1…1 (− = Bremse), lt = nur Vorderradbremse
    /// Lenken und Gewicht sind zwei getrennte Eingaben. Tastatur: A/D lenkt, Gewicht nur über Shift, Q, F. Gamepad: linker Stick lenkt, rechter verlagert das Gewicht
    public float lenken, gewicht, gewichtQuer; // −1 links … 1 rechts · −1 vorn … 1 hinten · −1 links … 1 rechts
    public bool handbremse, zurueck, hinten, trick, scrub, zuruecksetzen, pad, kupplung;
    /// vorn = ducken und Gewicht nach vorn (Strg) · sim = ein Mensch am Controller: weniger Hilfe, mehr eigene Arbeit
    public bool vorn, sim;
    /// Kupplungshebel 0…1 gezogen, stufenlos (kupplung = ganz gezogen)
    public float hebel;
}
public struct Sprung { public string name; public float weite, hoehe, zeit, aufprall; public int note, daneben; }

/// Fahrphysik aus src/kit/moto.js + moto/ride.js übertragen (reiner Rechenkern, feste 1/60-s-Schritte, ohne Unity-Physik).
/// Lage: x/y/z = Aufstandspunkt (Mitte zwischen den Rädern, am Boden samt Rillen), yaw rechts +, neig (nicken) + = Nase hoch, kipp − = rechts.
/// Räder, Federung und Reifen stehen in FahrwerkRaeder.cs, Federung.cs und Reifen.cs
public partial class Fahrwerk
{
    public const float DT = 1 / 60f, WHIP = 1.35f, LEGEN = .95f, STEIF = 16, NICK = .7f, GAS_DRIFT = 1.4f; // größter Whip-Winkel und wie flach sich das Motorrad dabei legt (Bogenmaß) · Seitenkraft je Schräglauf · so weit heben/senken W und S die Nase · Driftwinkel je Schlupf des Hinterrads (nur Controller)
    public readonly Strecke T; public MotorradWerte B;
    /// Rillen, Wülste und lose Erde unter den Rädern. null = glatte Bahn (Planung, alte Tests)
    public Relief relief;
    /// false = fährt auf dem Relief, ohne es zu verändern (Rechentests teilen sich eins)
    public bool spuren = true;
    public float x, y, z, yaw, neig, kipp, tempo, vx, vy, vz, hd, hv, gas, brems, lenk, last = 1, gabel, daempfer, gewicht, heben, hebRate, trick, seite, rueck, drehzahl = .2f, quer, aufprall;
    public float sturz, sturzRoll; public bool boden = true; public int gang = 1; public Vector3 fahrerOrt; public float fahrerRoll;
    float pv, yv, nachWhip, gp, wh, rutsch = .6f, schaltet, cpv, cSeite, wheelieM; Vector3 fahrerV;
    float lT, lNick, lDreh, lTrick, lWhip, lHoch, lx, lz; bool lScharf; string lName; Hindernis lF;
    public float s, prog, rundenzeit, letzteRunde, bestzeit, gesamt; public int runde = 1, stuerze, resets; public bool rundeGueltig = true; public float sturzDauer = 1.5f; public readonly List<(string warum, float s)> sturzOrte = new();
    public readonly List<Sprung> spruenge = new(); public Action<string> Sturz; public Action<Sprung> Landung; public Action<float> Runde; public Action Absprung; public List<Vector4> baeume = new();
    // ---- Gewicht, Schlingern und Hindernisse ----
    /// ducken 0…1 = Fahrer tief über dem Tank · gewichtQuer −1…1 (+ = rechts) · enge 0…1 = auf einem Enduro-Trail
    public float ducken, gewichtQuer, enge;
    /// Schlingern nach einer schlechten Landung oder einem Stamm, 0…1. Gas weg und gegenlenken fängt es, bei 1 liegt man
    public float wackeln, wackelPhase;
    /// 0 = wegrutschen · 1 = Abwurf zur Seite · 2 = über den Lenker · 3 = nach hinten vom Rad gefallen
    public int sturzArt;
    /// Etwas Hartes trifft die Räder: Art des Hindernisses oder „federung“ (durchgeschlagen), Stärke 0…1
    public Action<string, float> Schlag;
    /// Etwas ist gelungen: abdruck · landung · anlieger · drift · scrub · knapp, Güte 0…1. Klang, Bild, Anzeige und Publikum hören darauf
    public Action<string, float> Moment;
    /// Schwung nach einem gelungenen Moment, 0…1, klingt von selbst ab: schiebt das Motorrad spürbar an
    public float kick;
    float hilfe = 1, wackelSeite; int hart = -1; Hindernis hartMild, hartBei;
    /// Wer an derselben Stelle zum zweiten Mal liegt, bekommt dort mehr Nachsicht (Zahl der Wiederholungen): Sonst hängt ein starkes Motorrad in einer Sturzschleife fest
    int gnade; float sturzProg = -999;
    float Gnade => gnade > 0 && !aufstehen && Mathf.Abs(prog - sturzProg) < 60 ? 1 + .45f * gnade : 1;
    /// Landehilfe: Am Controller bleibt ein Drittel, den Rest macht der Fahrer
    float LH => B.landehilfe * hilfe;
    /// Hilfe zum passenden Absprungtempo. Am Controller zwei Drittel (die Bikes, auf die keine Strecke gebaut ist: ganz), aber nur wer mit vollem Gas sauber anfährt: Aus lockerer Erde kommt man langsamer an als geplant und fiele sonst auf fast jedem Sprung ein paar Meter zu kurz
    float Anlaufhilfe => K(LH / 3.2f * (hilfe < .9f && gas > .85f ? B.sprunghilfe ? 3 : 2 : 1), 0, 1);
    /// Was ein harter Umbau oder ein giftiges Bike schlechter macht (> 1), kommt an der Tastatur nur gut zur Hälfte an. Vorteile (< 1) wirken überall ganz
    float Haerte(float f) => f > 1 && hilfe > .9f ? 1 + (f - 1) * .6f : f;
    void Wackeln(float stark, float seite) { if (stark <= wackeln) return; wackeln = Mathf.Min(stark, .95f); wackelSeite = seite >= 0 ? 1 : -1; }
    /// Schlingern: Mit Gas hält es sich, ab der Hälfte schaukelt es sich auf. Gas weg beruhigt, gegenlenken fängt es ganz
    bool Schlingern(Steuer e)
    {
        if (wackeln <= 0) return false; wackelPhase += DT * 21; if (!boden) return false;
        float lenkt = K(e.lenken * wackelSeite, -1, 1), rate = e.gas > .5f ? wackeln > .6f ? .42f : -.35f : -1.15f; rate += lenkt > 0 ? lenkt * .7f : lenkt * 1.1f; if (tempo < 7) rate -= 1;
        float ruhe = 1 / Haerte(1 / B.ruhe); rate = rate < 0 ? rate * ruhe : rate / ruhe; wackeln += rate * DT; if (wackeln <= .02f) { wackeln = 0; return false; }
        float s = Mathf.Sin(wackelPhase) * wackeln; hd += (wackelSeite * wackeln * .16f + s * .35f) * DT; kipp += s * 4.5f * DT; tempo -= Mathf.Min(tempo, 3.5f * wackeln * DT); return wackeln >= 1;
    }
    /// Stämme, Wurzeln und Steine. Vorderrad leicht und ruhiges Tempo = drüber, geduckt oder gebremst dagegen = hängen bleiben. true = gestürzt
    bool Hartes(int c, Steuer e)
    {
        var f = T.lat[c] < T.W + .5f ? Bei(s) : null; if (hartMild != null && (f != hartMild && s > hartMild.ende || s < hartMild.s - 40)) hartMild = null; if (f == null || !f.Hart) { hartBei = null; return false; }
        bool stamm = f.art == "stamm"; int nr = Mathf.FloorToInt(stamm ? (s - f.s) / f.welle + .5f : (s - f.s) / 1.7f); bool neu = f == hartBei && nr != hart; hartBei = f; hart = nr; if (!neu || y - Hoch(x, z) > .3f) return false;
        float v = Mathf.Abs(tempo), leicht = heben > .05f || gewicht > .3f ? .3f : 1, falsch = ducken > .5f || brems > .5f ? hilfe > .9f ? 1.35f : 1.7f : 1, wucht = K((v - 6) / 14, 0, 1.4f) * leicht * falsch * Haerte(B.schlaege) * B.sturzhaerte * Haerte(1 / B.standfest);
        if (!stamm)
        {   // viele kleine Schläge: versetzen das Vorderrad, erst bei zu viel Tempo wird es ernst
            float q = Bewuchs.Zahl(nr, (int)f.s, 77) - .5f, st = f.art == "steine" ? 1 : .6f; if (!aufstehen) { if (B.schlaege > 1) tempo *= 1 - .05f * (B.schlaege - 1) * st * Mathf.Min(1.3f, v / 12); hd += q * .05f * B.schlaege * st * Mathf.Min(1.3f, v / 12) * (.5f + .5f * leicht); if (wucht * st > .62f) Wackeln(.18f + wucht * st * .35f, q); }
            Schlag?.Invoke(f.art, K(v / 22 * st, .05f, .7f)); return false;
        }
        Schlag?.Invoke("stamm", K(.25f + wucht * .7f, 0, 1)); tempo *= 1 - .10f * Mathf.Min(1, wucht); if (aufstehen) return false;
        if (f == hartMild) wucht = Mathf.Min(wucht, .8f); // hier lag man gerade: nur wackeln, sonst hängt ein starkes Motorrad in einer Sturzschleife fest
        if (wucht > 1.1f) { hartMild = f; Stuerzen("stamm"); return true; } if (wucht > .5f) Wackeln(.15f + wucht * .5f, Bewuchs.Zahl(nr, (int)f.s, 78) - .5f); return false;
    }
    // ---- Nur fürs Fahrerfeld (Feld.cs). In der Grundstellung ändert nichts davon die Fahrt ----
    /// spur = eigene Linie, Meter neben der Mitte: Rampen und Landehilfe führen dann dorthin statt zur Mitte
    public float spur;
    /// aufstehen = nach einem Sturz an Ort und Stelle weiterfahren statt vor den Sprung zurückzuspringen
    public bool aufstehen;
    /// leise = Sprünge nicht aufschreiben (kein Text, keine Liste)
    public bool leise;
    /// So nah an der Mitte steht kein Baum: Dort wird gar nicht erst gesucht. 0 = immer suchen
    public float baumFrei;
    readonly List<Vector4> nahe = new(); List<Vector4> naheVon; int naheZahl = -1; float naheX, naheZ;
    /// Nur die Hindernisse im Umkreis: Im Park sind es über zehntausend, und gefragt wird 60-mal je Sekunde
    List<Vector4> Nahe()
    {
        const float WEG = 8; float dx = x - naheX, dz = z - naheZ; if (naheVon == baeume && naheZahl == baeume.Count && dx * dx + dz * dz < WEG * WEG) return nahe;
        naheVon = baeume; naheZahl = baeume.Count; naheX = x; naheZ = z; nahe.Clear(); foreach (var b in baeume) { float ax = b.x - x, az = b.z - z, r = b.w + WEG + 1; if (ax * ax + az * az < r * r) nahe.Add(b); } return nahe;
    }
    float schubX, schubZ;
    /// Stoß von einem anderen Fahrer: seitlich in m/s (+ = nach rechts), laengs = Tempo dazu oder weg. Klingt in etwa 0,3 s ab
    public void Anstoss(float seitlich, float laengs)
    {
        if (sturz > 0) return;
        schubX += Mathf.Cos(hd) * seitlich; schubZ -= Mathf.Sin(hd) * seitlich;
        kipp -= K(seitlich * .10f, -.22f, .22f);
        if (boden)
        {
            hd += K(seitlich * .012f, -.03f, .03f); yaw += K(seitlich * .012f, -.03f, .03f);
            tempo = Mathf.Max(0, tempo + laengs); hv = tempo * Mathf.Cos(gp);
        }
        else { vx += Mathf.Sin(hd) * laengs; vz += Mathf.Cos(hd) * laengs; }
    }
    /// Nur den Ort verschieben (Meter, + = rechts und nach vorn), damit zwei Motorräder nicht ineinander stecken
    public void Ruecke(float seitlich, float laengs) { float si = Mathf.Sin(hd), co = Mathf.Cos(hd); x += co * seitlich + si * laengs; z += co * laengs - si * seitlich; if (boden) y = Hoch(x, z); }
    /// Zurück auf Anfang, aber an einem anderen Startplatz (Meter neben der Mitte)
    public void Aufstellen(float quer) { Neustart(); Setze(T.Start, 0, quer); prog = T.Start; spur = quer; }
    void Aufstehen()
    {
        int i = T.nah[T.Zelle(x, z)]; if (i < 0) { Zuruecksetzen(); return; }
        var p = T.pts[i]; float quer = (x - p.x) * Mathf.Cos(p.yaw) - (z - p.z) * Mathf.Sin(p.yaw), ds = p.s - s; ds -= Mathf.Round(ds / T.L) * T.L;
        if (Mathf.Abs(ds) > 60) { Zuruecksetzen(); return; }
        prog += ds; resets++; Setze(p.s, 3, K(quer, 1.2f - T.Halb(p.s), T.Halb(p.s) - 1.2f));
    }
    /// Wie T.Bei, aber ohne neuen Speicher: läuft in jedem Schritt mehrmals
    Hindernis Bei(float s, float vor = 0, float nach = 0) { foreach (var f in T.teile) if (f.Laenge > 0 && s >= f.s - vor && s < f.ende + nach) return f; return null; }
    float Hoch(float a, float b) => T.Hoch(a, b);
    static float Dreh(float a) => Mathf.Atan2(Mathf.Sin(a), Mathf.Cos(a));
    static float K(float v, float a, float b) => Mathf.Clamp(v, a, b);
    static float Weich(float a, float b, float q) { float t = Mathf.Clamp01((q - a) / (b - a)); return t * t * (3 - 2 * t); }

    public Fahrwerk(Strecke t, MotorradWerte b) { T = t; B = b; Neustart(); }
    /// Freeride: rollend auf eine beliebige Linie stellen (s wie Punkt.s)
    public void Aufsetzen(float s, float v) { Neustart(); Setze(s, v); }
    // ---- Freeride: Zurücksetzen spult ein Stück zurück, egal ob auf einer Linie oder mitten in der Wiese ----
    struct Stelle { public float x, z, yaw, v; }
    readonly Stelle[] stellen = new Stelle[48]; int stellenZahl; float stellenZeit;
    void Merken()
    {
        if ((stellenZeit += DT) < .25f || !boden || tempo < 4 || heben > .2f || Mathf.Abs(Dreh(yaw - hd)) > .4f) return; var h = AufBahn ? Bei(s, 3, 2) : null;
        if (h != null && h.art == "sprung" || Mathf.Abs(T.Neigung(x, z, hd, -1, 1)) > .5f) return; stellenZeit = 0; stellen[stellenZahl++ % stellen.Length] = new Stelle { x = x, z = z, yaw = hd, v = tempo };
    }
    void Zurueckspulen()
    {
        // Mindestens 25 m zurück, damit man nicht direkt wieder vor demselben Baum steht. Mehrmals drücken geht weiter zurück
        float ox = x, oz = z; int alt = Mathf.Max(0, stellenZahl - stellen.Length); while (stellenZahl > alt) { var q = stellen[--stellenZahl % stellen.Length]; if ((q.x - ox) * (q.x - ox) + (q.z - oz) * (q.z - oz) < 25 * 25) continue; yaw = q.yaw; Hinstellen(new(q.x, Hoch(q.x, q.z), q.z), K(q.v, 9, 20)); int i = T.nah[T.Zelle(x, z)]; if (i >= 0) s = T.pts[i].s; return; }
        stellenZahl = 0; Setze(T.Start, 0);
    }
    /// Letzte Stelle mit festem Boden: Im Sprung die vom letzten sicheren Punkt
    public (float x, float z, float yaw) Halt { get { if (boden && sturz <= 0 || stellenZahl == 0) return (x, z, yaw); var q = stellen[(stellenZahl - 1) % stellen.Length]; return (q.x, q.z, q.yaw); } }
    /// Weiterfahren nach dem Neuladen: auf Strecken wie nach dem Zurücksetzen (mit Schwung, passend vor dem nächsten Sprung), im Freeride aus dem Stand am genauen Ort
    /// q = Meter neben der Mitte, nachMir = Ende des Abstands zum Fahrer davor: So stehen nach einem Sprung nicht alle auf demselben Punkt
    public void Fortsetzen(float wo, int inRunde, float nx, float nz, float nyaw, float q = 0, float nachMir = float.MaxValue)
    {
        runde = Mathf.Max(1, inRunde); rundeGueltig = false;
        if (T.frei) { yaw = nyaw; Hinstellen(new(nx, Hoch(nx, nz), nz), 0); int i = T.nah[T.Zelle(x, z)]; if (i >= 0) s = T.pts[i].s; return; }
        prog = wo; s = Mathf.Repeat(wo, T.L); Zuruecksetzen(); resets = 0;
        float zurueck = Mathf.Max(0, prog - nachMir); prog -= zurueck; Setze(s - zurueck, tempo, K(q, 1.2f - T.Halb(s - zurueck), T.Halb(s - zurueck) - 1.2f));
    }
    /// Meter neben der Mitte (+ = rechts)
    public float Seite { get { int i = T.nah[T.Zelle(x, z)]; if (i < 0) return 0; var p = T.pts[i]; return (x - p.x) * Mathf.Cos(p.yaw) - (z - p.z) * Mathf.Sin(p.yaw); } }
    /// Freeride: fährt gerade auf einer Linie (und nicht in der Wiese daneben)
    public bool AufBahn => T.lat[T.Zelle(x, z)] < T.W + 1.5f;
    public void Neustart() { stellenZahl = 0; runde = 1; gnade = 0; sturzProg = -999; rundenzeit = gesamt = 0; prog = T.Start; rundeGueltig = true; spruenge.Clear(); stuerze = resets = 0; Setze(T.Start, 0); prog = T.Start; }
    void Setze(float ns, float v, float q = 0)
    {
        if (!T.frei) ns = Mathf.Repeat(ns, T.L); var p = T.Ort(ns, q, out yaw); s = ns; Hinstellen(p, v);
    }
    void Hinstellen(Vector3 p, float v)
    {
        x = p.x; y = p.y; z = p.z; tempo = hv = v; hd = yaw; vx = vy = vz = pv = yv = 0; schubX = schubZ = sturz = trick = heben = hebRate = gewicht = rueck = gabel = daempfer = wh = nachWhip = quer = kipp = brems = lenk = ducken = gewichtQuer = wackeln = vorderrad = 0; TrefferNeu(); hartBei = null; rutsch = .6f; last = 1; boden = true; gas = v > 0 ? B.gas : 0;
        gang = 1; foreach (var g in B.gaenge) if (g > 0 && g < v) gang++; gang = Mathf.Min(gang, B.gaenge.Length - 1); gp = neig = T.Neigung(x, z, yaw, -.7f, .7f); RaederNeu(v);
    }
    /// Direkt vor dem verpatzten (oder nächsten) Sprung einsetzen, mit genau dem Tempo, das er braucht
    /// freiwillig = R in voller Fahrt: hilft beim Festhängen, bringt aber weder Weg noch Tempo
    public void Zuruecksetzen(bool freiwillig = false)
    {
        bool rollt = freiwillig && tempo > 8; float vorher = tempo; resets++; if (T.frei) { Zurueckspulen(); return; } Hindernis cur = null, next = null; foreach (var f in T.teile) if (f.v0 > 0) { if (f.s <= s) cur = f; else next ??= f; }
        var t = cur != null && s < cur.ende + 2 ? cur : next != null && next.s - s < 30 ? next : null; float ns, v;
        if (t != null) { float d = Mathf.Min(t.anlauf, 12) - 1; ns = t.s - d; v = Mathf.Sqrt(Mathf.Max(49, t.v0 * t.v0 - 2 * d * Mathf.Max(0, B.Zug(t.v0, 1, 0, B.spitze, .3f)))); } else { ns = s - 4; v = 12; }
        foreach (var f in T.teile) if (f.Hart && ns > f.s - 14 && ns < f.ende) v = Mathf.Min(v, f.Ruhig * .7f); // vor einem Stamm langsam aufsetzen, sonst liegt man gleich wieder da
        if (rollt) { ns = Mathf.Min(ns, s - 6); v = Mathf.Min(v, vorher * .92f); }
        float ds = Mathf.Repeat(ns, T.L) - s; ds -= Mathf.Round(ds / T.L) * T.L; prog += ds; if (ds > 5) rundeGueltig = false; Setze(ns, v);
    }
    public void Stuerzen(string warum)
    {
        if (sturz > 0) return; gnade = Mathf.Abs(prog - sturzProg) < 45 ? Mathf.Min(gnade + 1, 4) : 0; sturzProg = prog; stuerze++; sturzOrte.Add((warum, s)); neig += heben; heben = 0; sturz = sturzDauer; if (boden) { vx = Mathf.Sin(yaw) * tempo; vz = Mathf.Cos(yaw) * tempo; vy = 2; }
        cSeite = Mathf.Abs(kipp) > .06f ? Mathf.Sign(kipp) : wackelSeite != 0 ? -wackelSeite : 1; bool nase = Dreh(neig - T.Neigung(x, z, yaw, -.7f, .7f)) < -.35f;
        sturzArt = warum switch { "wackeln" or "vorderrad" => 0, "hart" or "wand" or "stamm" or "baum" or "lenker" => 2, "schief" => nase ? 2 : Mathf.Abs(Whip) > .4f ? 1 : 0, "überschlag" => 3, _ => 1 };
        float weit = sturzArt == 0 ? .7f : sturzArt == 1 ? .6f : sturzArt == 3 ? .35f : .85f, auf = sturzArt == 0 ? 1.2f : sturzArt == 1 ? 3.4f : sturzArt == 3 ? 1.6f : 4.6f, seit = sturzArt == 1 ? -cSeite * 3.2f : sturzArt == 3 ? -cSeite * .9f : 0; // kipp − = rechts, also fliegt er zur Gegenseite des Vorzeichens
        fahrerOrt = new(x, y + 1.0f, z); fahrerV = new(vx * weit + Mathf.Cos(yaw) * seit, Mathf.Abs(vy) * .3f + auf, vz * weit - Mathf.Sin(yaw) * seit); fahrerRoll = 0; float roll = sturzArt == 3 ? .72f : .55f; /* Überschlag: Das Motorrad schießt unter ihm weg, er rutscht hinten herunter */ vx *= roll; vz *= roll; vy = sturzArt == 0 ? .8f : 3; sturzRoll = kipp; cpv = sturzArt == 0 ? 0 : sturzArt == 1 ? 1.5f : sturzArt == 3 ? 2 : -4.5f; boden = false; wackeln = ducken = 0; Sturz?.Invoke(warum);
    }
    float Bogen() { float h = Mathf.Sqrt(vx * vx + vz * vz), v2 = h * h + vy * vy; return v2 > 9 ? -B.schwerkraft * h / v2 : 0; }
    void Abheben(Steuer e)
    {
        nickAb = 0; RaederAb(e);
        // Geduckt und quer über die Kante bleibt man flach und schnell. Wer sich kurz vorher aufrichtet, drückt sich ab und fliegt höher (FahrwerkTreffer.cs)
        float legt = e.scrub && Mathf.Abs(lenk) > .18f ? 1 : ScrubGewicht(e); neig -= .095f * legt;
        neig += heben; heben = hebRate = wheelieM = 0; boden = false; lF = !T.frei || AufBahn ? Bei(s, 2) : null; pv = Bogen() + nickAb; yv = lF == null && !T.frei ? yv * .3f : e.sim ? Schwung() : K(lenk * 1.8f, -1.8f, 1.8f); /* wer schon einlenkt, nimmt den Schwung in den Whip mit */ lT = lNick = lDreh = lTrick = lWhip = 0; lScharf = !(e.gas > 0); lHoch = y; lx = x; lz = z; nahGas = false; if (aufstehen) Einteilen(); else Abspringen(e, legt); lName = lF?.name ?? "Kuppe"; Absprung?.Invoke();
    }
    /// Gegner teilen sich jeden Sprung genau ein: bis 7 % schneller oder langsamer, je nachdem was der Landehang braucht
    void Einteilen()
    {
        if (lF is not { max: > 0 } f || gas < .6f || s < f.s + f.rampe - 3) return; float h = Mathf.Sqrt(vx * vx + vz * vz), v = Mathf.Sqrt(h * h + vy * vy); if (v < 5) return;
        float spiel = T.frei || B.sprunghilfe ? .10f : .07f, q = Mathf.Lerp(1, K(f.vKante / v, 1 - spiel, 1 + spiel), Anlaufhilfe); if (T.frei && Mathf.Abs(Dreh(hd - T.pts[T.Index(s)].yaw)) > .8f) return; /* rückwärts über den Tisch gelten andere Maße */ vx *= q; vy *= q; vz *= q;
    }
    (float t, float n) Ziel() { float t = BisBoden(); return (t, T.Neigung(x + vx * t, z + vz * t, Mathf.Atan2(vx, vz), -.7f, .7f)); }
    float BisBoden() { for (float t = .1f; t < .6f; t += .1f) if (y + vy * t - B.schwerkraft * t * t / 2 <= Hoch(x + vx * t, z + vz * t)) return t; return .6f; }
    /// Freeride: Wer mit Gas auf einen Sprung zurollt, wird auf den letzten Metern sanft an das Tempo herangezogen, für das er gebaut ist. So klappt jede Kombination, egal woher man kommt
    float Mitnehmen(int idx)
    {
        if (Mathf.Abs(Dreh(hd - T.pts[idx].yaw)) > .6f) return 0;
        foreach (var f in T.teile) if (f.max > 0 && s > f.s - 22 && s < f.s + f.rampe) { float soll = Mathf.Lerp(f.v0, f.vKante, (s - f.s) / f.rampe); if (!aufstehen) soll = K(tempo, soll, soll * (1 + MEHR_ANLAUF * Auslauf(f))); if (B.sprungrand > 0) soll = K(tempo, soll * (1 - B.sprungrand), soll * (1 + B.sprungrand * .5f)) / 1.01f; return K((soll * 1.01f - tempo) * 2.2f, B.sprunghilfe ? -13 : -9, 14) * Anlaufhilfe; }
        return 0;
    }
    bool AufRampe() { foreach (var f in T.teile) if (f.max > 0 && s > f.s - 10 && s < f.s + f.rampe) return true; return false; }
    void Landen()
    {
        float gpb = T.Neigung(x, z, yaw, -.7f, .7f), h = Mathf.Sqrt(vx * vx + vz * vz), d = Mathf.Atan2(vx, vz), yd = h > 2 ? Mathf.Abs(Dreh(yaw - d)) : 0, kopf = Mathf.Abs(Dreh(neig - gpb)), schief = Mathf.Max(kopf, yd * .8f);
        if (T.Neigung(x, z, d, -.5f, .5f) > 1) { Stuerzen("wand"); return; }
        // Wie viel Fehler geht noch durch? Gutmütige Bikes mehr, der Regler Sturz-Härte weniger. Gegner behalten die alten Grenzen
        float nachsicht = aufstehen ? 1 : K(1 / Haerte(1 / B.standfest) / Mathf.Max(.05f, B.sturzhaerte), .6f, 2.2f);
        if (lT > (lF == null ? .8f : .35f)) { if (trick > .5f) { Stuerzen("trick"); return; } if (kopf > (gpb > .1f ? 1.35f : .95f) * Mathf.Min(1.4f, nachsicht) * Gnade || yd > 1.5f * Mathf.Min(1.3f, nachsicht) * Gnade) { /* quer gibt einen Rutscher, erst ganz verdreht einen Sturz */ Stuerzen("schief"); return; } }
        float gs = h > 2 ? T.Neigung(x, z, d, -.7f, .7f) : gpb, sp = h * Mathf.Cos(gs) + vy * Mathf.Sin(gs), auf = Mathf.Max(0, h * Mathf.Sin(gs) - vy * Mathf.Cos(gs)); if (auf > 20 * (aufstehen ? 1 : B.federweg * Mathf.Min(1.5f, nachsicht)) * Gnade) { Stuerzen("hart"); return; }
        if (!aufstehen && lT > .45f)
        {   // Dazwischen liegt das Schlingern: schief, quer oder zu hart. Loser Boden neben der Bahn und enge Trails verzeihen weniger
            float schlag = Mathf.Max(0, auf - 10.5f * B.federweg), fehler = Mathf.Max(0, kopf - .38f) * 1.1f + Mathf.Max(0, yd - .5f) * .75f + schlag * .075f; if (schlag > 0) Schlag?.Invoke("federung", K(.3f + schlag * .09f, 0, 1));
            if (fehler > .05f) fehler += AufBahn ? enge * .10f : .12f; fehler /= nachsicht * Gnade; if (fehler > 1.05f) { Stuerzen(schlag * .075f > fehler * .5f ? "hart" : "schief"); return; } if (fehler > .16f) Wackeln(.22f + fehler * .62f, Mathf.Abs(yd) > .1f ? Dreh(yaw - d) : lenk);
        }
        aufprall = auf; boden = true; float unten = Hoch(x, z); RaederAuf(y - unten, auf, gs); y = unten; gp = gs; pv *= .4f; yv *= .5f; rutsch = Mathf.Max(.6f, yd); nachWhip = lWhip > .25f && Mathf.Abs(lenk) > .3f ? Mathf.Sign(lenk) * .3f : 0; last = 1.6f; tempo = sp; hd = h > 2 ? d : yaw; hv = sp * Mathf.Cos(gs); vy = sp * Mathf.Sin(gs); if (lT < .35f) return; wumm = K(auf / 8, 0, 1);
        int daneben = 0; if (!T.frei && lT > .6f && lF is { max: > 0 } f) daneben = s < f.s + f.rampe + f.luecke - 1 ? -1 : s > f.ende - 1 && s < f.ende + 40 ? 1 : 0;
        int note = schief < .24f && auf < 7.5f && daneben == 0 ? 2 : schief < .55f && auf < 13 ? 1 : 0; tempo *= (note == 2 ? 1 : note == 1 ? .98f : kopf > .55f || auf >= 13 || daneben != 0 ? .86f : .96f) * (1 - .18f * K((yd - .35f) / .9f, 0, 1)) * (1 - Strecke.Landeverlust(auf / B.landen));
        GutGelandet(kopf, yd, auf, daneben); if (leise) return; int salto = (int)((Mathf.Abs(lNick) + .9f) / (2 * Mathf.PI)); string n = lName + (salto > 0 ? lNick > 0 ? " · Backflip" : " · Frontflip" : lWhip > .45f ? $" · Whip {lWhip * Mathf.Rad2Deg:0}°" : "") + (lTrick > .3f ? " · Superman" : "");
        var q = new Sprung { name = n, weite = Mathf.Sqrt((x - lx) * (x - lx) + (z - lz) * (z - lz)), hoehe = lHoch, zeit = lT, aufprall = auf, note = note, daneben = daneben }; spruenge.Add(q); Landung?.Invoke(q);
    }

    void Getriebe()
    {
        var GAENGE = B.gaenge; int hoechster = GAENGE.Length - 1; if (gang > hoechster) gang = hoechster; // mitten in der Fahrt das Bike gewechselt
        schaltet = Mathf.Max(0, schaltet - DT); float v = Mathf.Abs(tempo); int g = gang; if (boden && schaltet <= 0) { if (g < hoechster && v > GAENGE[g]) g++; else if (g > 1 && v < GAENGE[g - 1] - .95f) g--; }
        if (g != gang) { schaltet = .095f; gang = g; } drehzahl = K(.19f + .76f * Mathf.Max(v, umfH) / GAENGE[gang] + (boden ? .075f : .22f) * gas, .19f, 1);
    }
    public bool Schaltet => schaltet > 0;
    /// Am Controller hebt auch der Schub selbst das Vorderrad: Moment am Schwerpunkt gegen das Gewicht davor. Kupplung schnalzen lassen gibt den Kick
    float Steigen(bool halt) => halt || Frei < .1f ? 0 : Frei / .65f * B.wheelie * (K(schubJetzt * .93f - 6.2f, 0, 3.6f) + KNALL * knall * (.4f + .6f * B.schwung));
    bool Wheelie(Steuer e, bool halt, bool hinten, float steig)
    {
        float zug = K((gas - .19f) / .61f, 0, 1) * (1 - .8f * ducken), v = halt ? K((tempo - 1.5f) / 2.5f, 0, 1) * K((52 - tempo) / 16, .6f, 1) : K((tempo - 3) / 4, 0, 1) * K((34 - tempo) / 10, 0, 1), m = zug * v * K(1.05f - steig * .6f, .25f, 1.15f) * B.wheelie, w = e.gewicht;
        if (halt) { float ziel = .62f * K(1 - steig * 4, .1f, 1), niv = 4.1f + 3.8f * heben + 2.7f * Mathf.Abs(lenk) - K(heben / .42f, 0, 1) * m * 2.7f; w = m > .05f ? K((niv + 12 * (ziel - heben) - 2 * hebRate) / (11 * m), -.4f, 1) : 1; }
        gewicht += (w - gewicht) * (1 - Mathf.Exp(-11 * DT)); float zieh = gewicht > 0 ? gewicht * m : gewicht, br = hinten ? 1 : e.lt, hilf = K(heben / .42f, 0, 1), mo = 11 * zieh + hilf * m * 2.7f + Steigen(halt) - 4.1f - 3.8f * heben - 14 * br - 2.7f * Mathf.Abs(lenk);
        hebRate += (mo - 5.65f * hebRate) * DT; heben += hebRate * DT; if (heben <= 0) heben = hebRate = 0; if (heben > .21f) wheelieM += Mathf.Max(0, tempo) * DT; else if (heben < .08f) wheelieM = 0; return heben > 1.22f;
    }
    /// Ein Schritt von 1/60 s: erst der Weg des Motorrads, dann Räder und Federung in feineren Teilschritten
    public void Schritt(Steuer e) { Fahre(e); Raeder(e); }
    void Fahre(Steuer e)
    {
        rundenzeit += DT; gesamt += DT; aufprall = 0;
        if (sturz > 0) { SturzSchritt(e); return; }
        if (e.zuruecksetzen) { Zuruecksetzen(true); return; }
        if (boden) AufBahnlinie();
        hilfe = e.sim ? B.hilfe : 1; if (e.vorn && e.gewicht == 0 && boden) e.gewicht = -.55f;
        float tief = e.vorn ? 1 : e.sim ? K((-e.gewicht - .35f) / .5f, 0, 1) : 0; Spannen(tief > .5f, e.gas); ducken = Mathf.MoveTowards(ducken, boden ? tief : 0, DT * (tief > ducken ? 6 : 9)); gewichtQuer += ((e.pad ? e.gewichtQuer : lenk * .55f) - gewichtQuer) * Mathf.Min(1, DT * 9);
        if (Schlingern(e)) { Stuerzen("wackeln"); return; }
        Getriebe(); Kupplung(e, e.gas); float thr = K(e.gas, -1, 1), st = K(e.lenken, -1, 1); bool hand = e.handbremse, hinten = e.hinten || hand;
        rueck += ((e.zurueck ? 1 : 0) - rueck) * Mathf.Min(1, DT * 9); static float Geh(float a, float b, float auf, float ab) => a + Mathf.Clamp(b - a, -ab * DT, auf * DT);
        gas = Geh(gas, hand ? 0 : K(thr, 0, 1), aufstehen ? (gas < .75f ? 4 : 1.6f) * B.ansprechen : (gas < .6f ? 9 : 4.5f) * Mathf.Max(1, Mathf.Sqrt(B.ansprechen)), 6 * Mathf.Max(1, B.ansprechen)); brems = Geh(brems, Mathf.Max(Mathf.Max(0, -thr), e.lt * .8f), 7, 12); // nur vorn bremst etwas schwächer als vorn und hinten zusammen
        int c = T.Zelle(x, z), idx = T.nah[c]; bool auf = T.lat[c] < T.W + 1.5f, trail = T.frei && auf && idx >= 0 && T.LinieBei(idx).stil == 'E'; enge = Mathf.MoveTowards(enge, trail ? 1 : 0, DT * 1.2f);
        // Wer den Whip noch hält, wenn die Räder aufsetzen, will nicht sofort abbiegen: Die Taste zählt am Boden erst nach kurzer Zeit wieder
        if (boden && nachWhip != 0) { if (st * nachWhip <= 0) nachWhip = 0; else { nachWhip = Mathf.MoveTowards(nachWhip, 0, DT); st = 0; } }
        // Tasten kennen nur an und aus: Der Lenker läuft in 0,1 bis 0,2 s ein (bei Tempo ruhiger) und kommt schneller zurück. Der Stick ist schon stufenlos
        if (e.pad) lenk += (st - lenk) * Mathf.Min(1, DT * 14); else lenk = Mathf.MoveTowards(lenk, st, DT * (Mathf.Abs(st) > Mathf.Abs(lenk) && st * lenk >= 0 ? Mathf.Lerp(9, 5.5f, Mathf.Abs(tempo) / 35) : 11));
        float innen = K(e.gewichtQuer * (Mathf.Abs(lenk) > .05f ? Mathf.Sign(lenk) : 0), -1, 1); // Gewicht zur Kurveninnenseite: mehr Halt und engerer Bogen
        if (boden)
        {
            float vorn = T.Neigung(x, z, hd, 0, 1); if (vorn > 1.1f) { if (tempo > 8) { Stuerzen("wand"); return; } tempo = Mathf.Min(tempo, -1.5f); }
            float gn = T.Neigung(x, z, hd, -.35f, .35f), top = B.spitze * (auf ? 1 : T.frei ? .74f : .45f), kraft = B.Kraft(drehzahl, tempo), motor = Mathf.Max(-3 * B.motorbremse, B.leistung * kraft * 175 / B.gewicht * (gas - tempo / top));
            LiesErde(auf); bool nurVorn = thr >= 0 && e.lt > .04f; float stopp = tempo > .5f && (thr < 0 || e.lt > .04f) ? B.bremse * (nurVorn && e.sim ? ZUG_FINGER * Mathf.Pow(brems / .8f, 1.25f) : brems * BISS) * (1 + KICK_BISS * kick) : 0, stoppH = (nurVorn ? 0 : stopp * .32f) + (hinten ? Mathf.Min(hand ? 8 : 11, Mathf.Max(0, tempo) * 4) : 0);
            float schub = B.Zug(tempo, gas, gn, top, auf ? .3f : T.frei ? 1.1f : 4.5f, kraft) - motor + Traktion(e, top, kraft, nurVorn ? stopp : stopp * .68f, stoppH) - (erde.Zaeh * (.15f + .85f * Frei) + walkt) * K(tempo, -1, 1);
            if ((thr < 0 || e.lt > .04f) && tempo <= .5f && thr <= 0 && tempo > -4) { schub -= 5; umfH = umfV = tempo; } // rückwärts mit den Füßen
            if ((T.frei || B.sprunghilfe || e.sim) && auf && gas > .6f && idx >= 0) schub += Mitnehmen(idx);
            // Im Stand hält der Fuß das Motorrad: Ohne Gas rollte es am Start still rückwärts den Hang hinunter. Bis -4,3: Auch wer mit S zurückschiebt und loslässt, bleibt stehen, sonst rollte es ab 9 Grad mit 3 m/s weiter
            if (Mathf.Abs(thr) < .05f && e.lt <= .04f && !e.zurueck && tempo < .6f && tempo > -4.3f && Mathf.Abs(gn) < .45f) { tempo = Mathf.MoveTowards(tempo, 0, 3 * DT); schub = 0; }
            schub += Nachschub(idx, auf, top); tempo += schub * DT; wh += (K(schub * .009f, -.07f, .09f) - wh) * Mathf.Min(1, DT * 7); if (Wheelie(e, e.zurueck && e.gewicht == 0, hinten, gn)) { Stuerzen("überschlag"); return; }
            float v = Mathf.Abs(tempo), rate = (1 + .12f * innen) * (1 - .62f * Mathf.Min(1, heben)) * Mathf.Min(B.lenkung * lenkt, v * .35f) / (1 + v * .02f), will = lenk * rate * (tempo < 0 ? -1 : 1) * (hand ? 1.7f : 1) * (radV.schlupf < -.6f ? 1 - .7f * Frei : 1) + Rillen(v); // so schnell soll sich die Fahrtrichtung drehen
            if (idx >= 0 && auf && tempo > 4) { var tp = T.pts[idx]; float off = (x - tp.x) * Mathf.Cos(tp.yaw) - (z - tp.z) * Mathf.Sin(tp.yaw) - spur, d = Dreh(tp.yaw - off * .025f - hd); if (Mathf.Abs(d) < 1) { float rampe = AufRampe() ? 1 : 0; will = will * (1 - .5f * rampe) + tp.k * tempo * .5f + K(d * (2.2f + 1.4f * rampe), -.5f, .5f) * (Mathf.Abs(tp.k) > .01f ? .3f : 1) * (1 - Mathf.Min(1, Mathf.Abs(lenk) * 2) * (1 - .4f * rampe)); } } // Anlieger tragen einen halb mit (den Rest muss man lenken), auf Geraden zieht es sanft in Fahrtrichtung. Rampen führen: Einlenken auf der Rampe holt Schwung für den Whip, statt schräg von der Bahn zu springen
            float kurve = 0; if (v > 2)
            {   // Reifen: Bis zur Haftgrenze fährt das Motorrad genau den Bogen, den der Lenker will. Wer mehr verlangt, bringt das Heck zum Rutschen: mit Gas weit, ohne Gas wenig.
                // Der Winkel hängt immer am Lenker, deshalb fängt sich das Heck beim Loslassen sofort und Gegenlenken wirft es auf die andere Seite
                float bank = auf && idx >= 0 ? Mathf.Min(T.bank, Mathf.Abs(T.pts[idx].k) * 20) * (T.neigAnteil?[idx] ?? 1) * B.schwerkraft : 0; rutsch = Mathf.Max(hand ? .95f : .6f, rutsch - DT * 1.2f);
                // Gewicht vorn: Vorderrad beißt, Heck wird leicht. Gewicht hinten: Hinterrad zieht, das Vorderrad schiebt. Auf Wurzeln, Steinen und beim Schlingern hält alles weniger
                float vorn2 = K(-gewicht, 0, 1), hinten2 = K(gewicht, 0, 1), belag = (hartBei != null ? .8f : 1 - .12f * enge) * Mathf.Lerp(1, erde.Halt, 1 - .55f * hilfe) * RillenHalt * stollen; if (wackeln > 0) belag *= 1 - .25f * wackeln;
                float max = (auf ? B.grip + bank : B.grip * (T.frei ? .92f : .75f)) * belag * (1 + .10f * vorn2 - .08f * hinten2) * (1 - .15f * e.lt) * (1 - .3f * K(gas - .5f, 0, .5f)) * (hand ? .6f : 1) * (1 + .12f * innen) * (1 + KICK_HALT * kick) * WallHalt * K(last, .3f, 1.25f) / v + (e.sim ? RillenWand(will) / v : 0), hang = 0, slip = K(Dreh(yaw - hd), -rutsch, rutsch);
                if (e.sim) { hang = Seitenhang(bank) / v; if (Einklappen(Mathf.Abs(will) / max)) { Stuerzen("vorderrad"); return; } max *= 1 - .35f * vorderrad; Aufsteller(); }
                float drift = K(Mathf.Abs(will) / max - 1, 0, 1) * (hand ? .75f : (.08f + (aufstehen ? .32f : .42f) * gas * gas * B.heck * (1 + .5f * vorn2 - .45f * hinten2) + .12f * brems + (e.sim && e.hinten ? .22f : 0)) * K(1.45f - v * .025f, .5f, 1)), soll;
                // Durchdrehendes Hinterrad schiebt das Heck nach außen: Am Controller stellt man den Winkel mit dem Gas ein
                drift += GAS_DRIFT * Frei * K(radH.schlupf - .06f, 0, .7f) * Mathf.Min(1, Mathf.Abs(will) / max) * B.heck * DriftBoden; soll = K(will, -max, max) / STEIF + Mathf.Sign(will) * Mathf.Min(drift, rutsch - .05f);
                kurve = K(slip * STEIF, hang - max, hang + max); yv = Mathf.MoveTowards(yv, yv + (K(K(will, -max, max) + (soll - slip) * 7, -3.4f, 3.4f) - yv) * DT * 18, DT * 20); yaw = hd + slip + yv * DT; hd += kurve * DT; schlupf = Mathf.Abs(slip); tempo -= Mathf.Sign(tempo) * Mathf.Max(0, schlupf - .1f) * 10 * DT;
            } else { yv = will; yaw += yv * DT; hd = yaw; schlupf = 0; }
            quer = kurve * tempo; if (e.sim && VornWeg()) { Stuerzen("vorderrad"); return; } if (e.sim && Vornueber) { Stuerzen("lenker"); return; } float druck = Dreh(gn - gp) / DT * tempo; last += (K(Mathf.Cos(gn) + druck / B.schwerkraft, 0, 2.2f) - last) * Mathf.Min(1, DT * 10); gp = gn;
            // Der Boden kann nur drücken, nie ziehen: Fällt er schneller weg als die Schwerkraft zieht, fliegt das Motorrad
            float frei = vy - B.schwerkraft * DT, ober = Mathf.Sin(gn) * tempo; // Über gewöhnliche Kuppen drückt der Fahrer das Motorrad mit Beinen und Federung am Boden, abgehoben wird nur an Sprüngen und echten Kanten. In Bremszone und Anlieger klebt es noch fester, sonst wirft einen die Außenwand raus
            // Im Freeride ist jede Kuppe ein Sprung: Neben den Linien klebt nichts am Boden
            // Über Stämme und Steine rollt man, die Räder springen nur bei zu viel Tempo. Geduckt schluckt der Fahrer Kuppen
            var hin = !T.frei || auf ? Bei(s, 1, 2) : null;
            bool fliegt = tempo > 3 && frei - (hin != null ? hin.Hart ? 4.5f : hin.art == "sprung" ? 0 : 2.5f * ducken : T.frei && !auf ? .45f : T.frei && T.ecken[idx] > B.spitze ? 1.1f : idx >= 0 && T.ecken[idx] < B.spitze ? 5 : 1.6f) * B.schwerkraft * DT > ober + .12f; if (fliegt) { vy = frei; tempo = Mathf.Sqrt(hv * hv + frei * frei); } else { vy = ober; hv = Mathf.Cos(gn) * tempo; }
            vx = Mathf.Sin(hd) * hv; vz = Mathf.Cos(hd) * hv; x += vx * DT; y += vy * DT; z += vz * DT; if (!fliegt) { pv += (Dreh(gn - neig) * 900 - pv * 50) * DT; neig += pv * DT; }
            float h = Hoch(x, z); if (y - h > (fliegt ? .1f : .3f)) Abheben(e); else if (!fliegt || y < h) y = h; if (Hartes(c, e)) return;
        }
        else
        {
            lT += DT; vy -= B.schwerkraft * DT; wh *= 1 - Mathf.Min(1, DT * 5); if (thr <= 0) lScharf = true; if (gasSeit <= 0) nahGas = BisBoden() < .35f; // Gas kurz vor dem Boden ist Gas für die Landung und hebt die Nase nicht mehr
            bool voll = e.gewicht != 0 && (!e.sim || Mathf.Abs(e.gewicht) > .8f); // am Controller dreht erst der volle Ausschlag ganz herum, davor stellt man die Nase fein ein
            float p = e.gewicht != 0 ? e.gewicht : e.vorn ? -1 : e.pad && thr != 0 ? 0 : lScharf && !(nahGas && thr > 0) ? thr : 0, h = Mathf.Sqrt(vx * vx + vz * vz), d = h > 1 ? Mathf.Atan2(vx, vz) : yaw, luft = 1 - .0015f * Mathf.Sqrt(h * h + vy * vy) * DT; vx *= luft; vy *= luft; vz *= luft;
            // Landehilfe führt auch die Flugbahn ganz leicht (höchstens 5° je Sekunde) zurück über die Bahn: Ein paar Grad schief abgesprungen sind sonst nach 60 m schon neben der Strecke
            if (idx >= 0 && lF != null && h > 8 && Mathf.Abs(T.pts[idx].k) < .01f) { var tp = T.pts[idx]; float ab = (x - tp.x) * Mathf.Cos(tp.yaw) - (z - tp.z) * Mathf.Sin(tp.yaw) - spur, zu = Dreh(tp.yaw - K(ab * .025f, -.12f, .12f) - d); if (Mathf.Abs(zu) < .6f) { float w = K(zu * 1.5f, -.09f, .09f) * Mathf.Min(1.5f, LH / 3.2f) * DT, si = Mathf.Sin(w), co = Mathf.Cos(w), a = vx; vx = a * co + vz * si; vz = vz * co - a * si; yaw += w; d += w; } }
            // Gas dreht nach hinten (Nase hoch), Bremse nach vorn. Ohne Eingabe folgt die Nase der Flugkurve
            if (Mathf.Abs(p) > .1f && (voll || e.zurueck || LH <= 0)) pv = K(pv + p * B.luftNicken * DT, -5.2f, 5.2f); /* volle Drehung: Gewicht (Q, F, rechter Stick) oder Shift + W/S */ else { var (tb, nb) = Ziel(); float nah = (1 - Weich(.2f, .6f, tb)) * Mathf.Min(1, LH / (aufstehen || e.sim ? 3 : 3.6f)), neigen = Mathf.Abs(p) > .1f ? p * NICK : !lScharf && !aufstehen && !e.sim ? GAS_NASE : 0, soll = Mathf.Lerp(Mathf.Atan2(vy, Mathf.Max(h, 1)) + neigen, nb + neigen * (aufstehen ? .25f : .9f), nah) /* wer W oder S bis zum Boden hält, landet auch so */; pv += (Dreh(soll - neig) * Mathf.Lerp(neigen != 0 ? B.luftNicken * 1.4f : B.landehilfe, aufstehen || e.sim ? 60 : 46, nah) - (pv - Bogen() * (1 - nah)) * Mathf.Lerp(neigen != 0 ? 7 : 3, 12, nah)) * DT; } // kurz vor dem Boden dreht sich das Motorrad in den Hang
            float off = Dreh(yaw - d), heim = (1 - Weich(.15f, .55f, BisBoden())) * Mathf.Min(1, LH / 2), ein = (e.sim ? K(st * WHIP_LENKER + gewichtQuer * WHIP_GEWICHT, -1.05f, 1.05f) : K(st + e.gewichtQuer * .5f, -1, 1)) * (1 - heim), frei = y - Hoch(x, z), erh = vy < -1 ? K(frei / (-vy * .34f), 0, 1) : 1; if (e.sim) erh = Mathf.Lerp(1, erh, hilfe); float ziel = Mathf.Abs(ein) > .1f ? ein * WHIP * erh * (lF == null && !T.frei ? .3f : 1) : 0, k = ziel != 0 && erh == 1 ? B.luftDrehen * 4 : 40 + (22 + B.landehilfe * 9) * heim; // erst mit Schwung raus, dann weich zurück, kurz vor dem Boden zügig
            float drall = (ziel - off) * k - yv * 1.88f * Mathf.Sqrt(k); if (e.sim) drall = K(drall, -LuftMoment(-1), LuftMoment(1)); /* am Controller nur so viel Kraft, wie Fahrer und Räder hergeben */ yv = K(yv + drall * DT, -5.2f, 5.2f); neig += pv * DT; yaw += yv * DT; lNick += pv * DT; lDreh += yv * DT; lWhip = Mathf.Max(lWhip, Mathf.Abs(off)); if (e.sim) pv += LuftRaeder(e); else { if (hinten) pv -= 4 * DT; LuftRaeder(e); } gewicht += (e.gewicht - gewicht) * Mathf.Min(1, DT * 8);
            if (e.trick) { if (lTrick == 0) seite = Mathf.Abs(st) > .1f ? Mathf.Sign(st) : 0; lTrick += DT; } x += vx * DT; y += vy * DT; z += vz * DT; lHoch = Mathf.Max(lHoch, y); schlupf = 0; float unter = Hoch(x, z); if (y <= unter || RadUnten(y - unter)) { float hoch = lHoch - y; lHoch = hoch; Landen(); if (sturz > 0) return; }
        }
        trick += ((!boden && e.trick ? 1 : 0) - trick) * Mathf.Min(1, DT * 9);
        float whip = boden ? 0 : Whip; kipp += ((boden ? -Mathf.Atan(quer / B.schwerkraft) * .72f - lenk * .07f - vorderrad * .45f * Mathf.Sign(quer) : K(-whip * .82f - st * .08f, -LEGEN, LEGEN)) - kipp) * Mathf.Min(1, DT * (boden ? 8 : 10));
        if (schubX != 0 || schubZ != 0) { x += schubX * DT; z += schubZ * DT; schubX *= .9f; schubZ *= .9f; if (Mathf.Abs(schubX) + Mathf.Abs(schubZ) < .02f) schubX = schubZ = 0; }
        if (baumFrei <= 0 || T.lat[c] > baumFrei) foreach (var b in Nahe()) if ((b.x - x) * (b.x - x) + (b.z - z) * (b.z - z) < b.w * b.w && y < b.y + 4)
        {
            if (Gestreift(b)) continue;
            if (!boden || tempo > 5.5f || aufstehen) { Stuerzen("baum"); return; }
            // Langsam angestoßen: Man bleibt stehen und kann daran vorbei, statt gleich zu liegen
            float ax = x - b.x, az = z - b.z, l = Mathf.Max(.01f, Mathf.Sqrt(ax * ax + az * az)); if (tempo > 1.5f) Schlag?.Invoke("stamm", .4f); x = b.x + ax / l * (b.w + .02f); z = b.z + az / l * (b.w + .02f); tempo = Mathf.Min(tempo, .8f);
        }
        if (!aufstehen && ruheKnapp <= 0 && Mathf.Abs(tempo) > 12 && T.lat[c] > T.W) foreach (var b in Nahe())
        {   // Genau auf gleicher Höhe und weniger als einen halben Meter daneben
            float ax = b.x - x, az = b.z - z, l = Mathf.Sqrt(ax * ax + az * az) - b.w; if (l > .55f || y > b.y + 2.5f || Mathf.Abs(Mathf.Sin(hd) * ax + Mathf.Cos(hd) * az) > .3f) continue; Knapp(1 - Mathf.Max(0, l) / .55f * .7f); break;
        }
        x = K(x, T.x0 + 3, T.x0 + T.weit - 3); z = K(z, T.z0 + 3, T.z0 + T.weit - 3); int i = T.nah[T.Zelle(x, z)];
        if (T.frei)
        {   // Keine Runden: Nur auf der Großen Runde zählt der Weg, damit Bilder und Messung wissen, wo der Bot ist
            Merken(); if (i < 0) return; float ns = T.pts[i].s, ds = ns - s; if (ns < T.L && s < T.L) { ds -= Mathf.Round(ds / T.L) * T.L; if (Mathf.Abs(ds) < 25) prog += ds; } s = ns; return;
        }
        if (i >= 0)
        {
            float ns = T.pts[i].s, ds = ns - s; ds -= Mathf.Round(ds / T.L) * T.L; if (Mathf.Abs(ds) < 25) prog += ds; s = ns;
            if (prog >= T.Start + runde * T.L) { letzteRunde = rundenzeit; if (rundeGueltig && (bestzeit <= 0 || rundenzeit < bestzeit)) bestzeit = rundenzeit; runde++; Runde?.Invoke(rundenzeit); rundenzeit = 0; rundeGueltig = true; }
        }
    }
    public float schlupf; public float Whip => boden || Mathf.Sqrt(vx * vx + vz * vz) < 1 ? 0 : Dreh(yaw - Mathf.Atan2(vx, vz));

    void SturzSchritt(Steuer e)
    {
        sturz -= DT; var o = new Vector3(x, y, z); var v = new Vector3(vx, vy, vz);
        void Koerper(ref Vector3 p, ref Vector3 w, float hoehe, ref float kv) { w.y -= 14 * DT; p += w * DT; float h = Hoch(p.x, p.z) + hoehe; if (p.y < h) { bool hart = w.y < -2.5f; p.y = h; w.y = hart ? -w.y * .35f : 0; if (hart) { w.x *= .8f; w.z *= .8f; kv *= .45f; } } if (p.y <= h + .05f) { float r = Mathf.Exp(-DT * 2.6f); w.x *= r; w.z *= r; } }
        float leer = 0; Koerper(ref o, ref v, .105f * Mathf.Abs(Mathf.Sin(sturzRoll)), ref cpv); Koerper(ref fahrerOrt, ref fahrerV, .22f, ref leer); x = o.x; y = o.y; z = o.z; vx = v.x; vy = v.y; vz = v.z;
        // Fahrer und Motorrad liegen nebeneinander, nicht ineinander: Zu nah am liegenden Motorrad schiebt es ihn weg, hoch darüber fliegt er frei hinweg
        float kippt = Mathf.Sin(sturzRoll) * .55f, wegX = fahrerOrt.x - x + Mathf.Cos(yaw) * kippt, wegZ = fahrerOrt.z - z - Mathf.Sin(yaw) * kippt, weg = Mathf.Max(.05f, Mathf.Sqrt(wegX * wegX + wegZ * wegZ));
        float schub = Mathf.Max(0, 1.7f - weg) * 26 * K(1.6f - (fahrerOrt.y - y), 0, 1) * DT; fahrerV.x += wegX / weg * schub; fahrerV.z += wegZ / weg * schub;
        fahrerRoll += DT * 8 * K(new Vector2(fahrerV.x, fahrerV.z).magnitude / 8, 0, 1); bool unten = y <= Hoch(x, z) + .35f; cpv *= Mathf.Exp(-DT * (unten ? 6 : 1.5f)); neig = Dreh(neig + cpv * DT); if (unten) neig += Dreh(T.Neigung(x, z, yaw, -.7f, .7f) - neig) * Mathf.Min(1, DT * 6);
        // Es liegt flach auf dem Boden, auch quer am Hang oder im Anlieger. Sonst schwebte dort eine Seite
        float hang = unten ? K(T.Neigung(x, z, yaw + Mathf.PI / 2, -.5f, .5f), -.8f, .8f) : 0;
        sturzRoll += (cSeite * 1.3f + hang - sturzRoll) * Mathf.Min(1, DT * 4); kipp = sturzRoll; gas = 0; Getriebe(); if (sturz <= 0 || e.zuruecksetzen) { sturz = 0; if (aufstehen) Aufstehen(); else Zuruecksetzen(); }
    }
}

/// Fahrer für Tests: hält das Tempo-Profil der Ideallinie. grob = fährt wie ein Mensch an der Tastatur (nur an/aus, 0,2 s Verzögerung, ungenau).
public class Bot
{
    readonly Fahrwerk b; readonly bool grob; readonly System.Random r; readonly Queue<Steuer> lag = new(); readonly float fehler; float taste, tasteT, druck;
    /// > 0: volles Gas auf jeder Geraden, auch vor Sprüngen und in der Luft. Gebremst wird nur für Kurven, durch die er mit diesem Anteil des Kurventempos fährt
    public float vollgas;
    public Bot(Fahrwerk f, bool grob = false, int saat = 1) { b = f; this.grob = grob; r = new System.Random(saat); fehler = grob ? .93f + .1f * (float)r.NextDouble() : 1; }
    /// Freeride: diese Linie fahren, ohne Angabe die Große Runde. An Kreuzungen liegt oft eine andere Linie näher, deshalb merkt sich der Bot selbst, wo er ist
    public Linie linie; int hier = -1;
    void Finde()
    {
        var T = b.T; var l = linie ??= T.linien[0]; int n = l.bis - l.ab, best = -1; float nah = 1e9f; bool neu = hier < 0;
        for (int k = neu ? 0 : -60; k < (neu ? n : 140); k++) { int i = neu ? k : hier - l.ab + k; if (l.rund) i = (i % n + n) % n; else if (i < 0 || i >= n) continue; var p = T.pts[l.ab + i]; float d = (p.x - b.x) * (p.x - b.x) + (p.z - b.z) * (p.z - b.z); if (d < nah) { nah = d; best = l.ab + i; } }
        hier = best >= 0 && nah < 60 * 60 ? best : -1;
    }
    /// Freeride: Meter bis zum Ende der Linie
    public float Rest => linie == null || hier < 0 ? 1e9f : (linie.bis - hier) * Strecke.DS;
    public Steuer Denk()
    {
        var T = b.T; if (T.frei) { Finde(); if (hier < 0) return new Steuer { gas = .5f }; } float bs = T.frei ? T.pts[hier].s : b.s, vor = T.Vor(bs, (linie?.stil == 'E' ? 3 : grob ? 7 : 9) + b.tempo * .25f); var p = T.Ort(vor, 0, out _); float d = Mathf.Atan2(p.x - b.x, p.z - b.z) - b.yaw; d = Mathf.Atan2(Mathf.Sin(d), Mathf.Cos(d));
        bool rampe = false; foreach (var f in T.teile) if (f.max > 0 && bs >= f.s - 1 && bs <= f.s + f.rampe) { rampe = true; break; } int i = T.frei ? hier : T.nah[T.Zelle(b.x, b.z)]; float zu = b.tempo - T.tempo[Mathf.Max(0, i)] * fehler; float g = rampe ? 1 : zu > 1.5f ? -Mathf.Clamp(zu * .3f, .3f, 1) : zu > 0 ? .4f : 1; if (!b.boden) g = 0;
        if (vollgas > 0) { int j = Mathf.Max(0, i); zu = b.tempo - T.ecken[j] * vollgas; g = rampe || !b.boden || zu < 0 ? 1 : zu > 1 ? -1 : 0; }
        var e = new Steuer { gas = g, lenken = b.boden ? Mathf.Clamp(d * 2.2f, -1, 1) : 0 }; if (!grob) return e;
        tasteT -= Fahrwerk.DT; if (tasteT <= 0) { tasteT = .22f; druck = Mathf.Abs(d) < .04f ? 0 : Mathf.Clamp(Mathf.Abs(d) * 2.4f + .06f * (float)r.NextDouble(), .15f, 1) * .22f; taste = Mathf.Sign(d); } druck -= Fahrwerk.DT; e.lenken = b.boden && druck > 0 ? taste : 0; e.gas = g > .5f ? 1 : g < 0 ? -1 : 0; lag.Enqueue(e); return lag.Count > 12 ? lag.Dequeue() : new Steuer { gas = 1 };
    }
}
