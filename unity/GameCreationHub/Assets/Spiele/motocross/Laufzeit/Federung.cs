using UnityEngine;

/// Ein Rad, in jedem Schritt neu. Fahrwerk.radV = vorn, Fahrwerk.radH = hinten
public struct RadLage
{
    /// Federweg in Metern: 0 = ganz ausgefedert (Luft), rund 0,07 = Fahrer steht ruhig drauf, 0,30 = Anschlag. federV + = federt gerade ein (m/s)
    public float federweg, federV;
    /// Kraft auf den Boden in Newton, 0 = Rad in der Luft. Ruhig stehend rund 900 je Rad
    public float last;
    /// Winkelgeschwindigkeit in rad/s, + = vorwärts. Läuft auch in der Luft weiter
    public float drehzahl;
    /// Längsschlupf: 0 = rollt, + = dreht durch (1 = doppelt so schnell wie der Boden), −1 = blockiert
    public float schlupf;
    /// Schräglauf im Bogenmaß: so weit rutscht das Rad seitlich weg
    public float schraeg;
    /// Unterkante des Rads in der Welt (Meter). Am Boden = sichtbarer Boden samt Relief
    public float hoehe;
    /// Das Rad berührt den Boden
    public bool boden;
}

/// Zwei Räder mit eigener Feder, das Motorrad dazwischen und der Fahrer auf seinen Beinen: fünf bewegte Massen, gerechnet in Teilschritten.
/// Alles ist gemessen an der gedachten Bahnlinie des Fahrwerks (0 = steht ruhig). Zahlen nach Vasquez, „Motocross-Simulation“.
public sealed class Federung
{
    // ---- Maße (Radstand kommt vom Modell, siehe Motorrad.VORN/HINTEN) ----
    public const float HALB = .74f, WEG = .30f, RUHE_V = .075f, RUHE_H = .065f, SCHWERPUNKT = .59f;
    public const float FAHRGESTELL = 81, FAHRER = 75, RAD_V = 12, RAD_H = 18, MASSE = FAHRGESTELL + FAHRER + RAD_V + RAD_H;
    const float TRAEG = 21, G = 9.81f;
    // ---- Federn: vorn 9800 N/m, hinten 4836 N/rad an 0,59 m Schwinge. Tief im Weg werden sie härter ----
    const float FEDER_V = 9800, FEDER_H = 12230, PROGRESSIV = 1.6f, DAEMPF_V = 533, DAEMPF_H = 678;
    /// Druckstufe etwas weicher, Zugstufe straffer · Zusatzdämpfung tief im Weg (hydraulischer Anschlag) · Gummi ab hier (Anteil des Wegs)
    const float DRUCK = .85f, ZUG = 1.35f, TIEF = 1.5f, GUMMI = .9f, GUMMI_HART = 2500000;
    const float REIFEN = 150000, REIFEN_D = 483;
    // ---- Beine: So weich steht der Fahrer in den Rasten ----
    const float BEIN = 5200, BEIN_D = 620, BEIN_WEG = .42f;
    public const float LAST_V = (FAHRGESTELL + FAHRER) * .5f * G + RAD_V * G, LAST_H = (FAHRGESTELL + FAHRER) * .5f * G + RAD_H * G;

    // Höhe und Tempo: Räder, Rahmen (dazu Nicken), Fahrer
    float zv, vv, zh, vh, y, vy, nick, nickV, fy, fv;
    public float lastV = LAST_V, lastH = LAST_H, wegV = RUHE_V, wegH = RUHE_H, wegVV, wegHV;
    /// So weit sind die Beine zusammengedrückt (Meter, + = in den Knien)
    public float Beine => Mathf.Clamp(y - fy, -.1f, BEIN_WEG);
    /// Stärkster Anschlag seit Leeren(): Tempo in m/s, mit dem eine Feder auf Block ging
    public float anschlag;
    /// Höhe der Radmitte über der Bahnlinie und Neigung der Radlinie dazu
    public float Mitte => (zv + zh) * .5f;
    public float Schief => (zv - zh) / (2 * HALB);
    public float RadV => zv; public float RadH => zh;
    /// Was der Rahmen gerade selbst tut: gibt beim Absprung Schwung mit
    public float Hub => vy; public float Nickt => nickV;

    public void Neu() { zv = vv = zh = vh = y = vy = nick = nickV = fy = fv = anschlag = 0; lastV = LAST_V; lastH = LAST_H; wegV = RUHE_V; wegH = RUHE_H; wegVV = wegHV = 0; }

    /// Beim Abheben und Landen wechselt die Bahnlinie: alles um dieselbe Strecke versetzen, dann springt nichts
    public void Versetze(float hoch, float neigung, float hochV, float neigungV)
    {
        zv += hoch + HALB * neigung; zh += hoch - HALB * neigung; vv += hochV + HALB * neigungV; vh += hochV - HALB * neigungV;
        y += hoch; vy += hochV; nick += neigung; nickV += neigungV; fy += hoch; fv += hochV;
    }

    static float Feder(float x, float v, float k, float c, float hart)
    {
        float t = Mathf.Clamp(x / WEG, -.2f, 1.1f), f = k * x * (1 + PROGRESSIV * hart * t * t), g = c * (v > 0 ? DRUCK * (1 + TIEF * hart * t * t) : ZUG);
        if (x < 0) f = k * 6 * x; // Zuganschlag
        float gummi = x - WEG * GUMMI; if (gummi > 0) f += GUMMI_HART * gummi * gummi + (v > 0 ? 900 * v : 0);
        return f + g * v;
    }

    /// bodenV/H = Boden unter dem Rad gegenüber der Bahnlinie (NaN = Rad ist in der Luft) · schwer = Last in g (0 im Flug)
    /// moment = Nickmoment aus Antrieb und Bremse in Nm (+ = Nase hoch) · gewicht = Fahrer in Metern nach hinten · hocke = Meter tiefer · hart = Faktor des Bikes
    public void Schritt(float dt, float bodenV, float bodenH, float schwer, float moment, float gewicht, float hocke, float hart, bool genau)
    {
        float ge = schwer * G; bool luftV = float.IsNaN(bodenV), luftH = float.IsNaN(bodenH);
        if (!genau)
        {   // Billige Fassung fürs Fahrerfeld: Räder ohne Masse, sie folgen dem Boden, bis die Feder ganz ausgefahren ist
            Folge(ref zv, ref vv, luftV ? 0 : bodenV, y + HALB * nick - RUHE_V, luftV, dt); Folge(ref zh, ref vh, luftH ? 0 : bodenH, y - HALB * nick - RUHE_H, luftH, dt);
        }
        wegV = zv - y - HALB * nick + RUHE_V; wegH = zh - y + HALB * nick + RUHE_H; wegVV = vv - vy - HALB * nickV; wegHV = vh - vy + HALB * nickV;
        float fV = Feder(wegV, wegVV, FEDER_V, DAEMPF_V, hart), fH = Feder(wegH, wegHV, FEDER_H, DAEMPF_H, hart);
        if (wegV > WEG * .97f && wegVV > anschlag) anschlag = wegVV; if (wegH > WEG * .97f && wegHV > anschlag) anschlag = wegHV;
        float beine = y - (fy + hocke), bein = FAHRER * G * Mathf.Min(1, schwer) + BEIN * beine + BEIN_D * (vy - fv); if (beine > BEIN_WEG) bein += 40000 * (beine - BEIN_WEG); bein = Mathf.Max(-300, bein);
        if (genau)
        {
            float rV = luftV ? 0 : Mathf.Max(0, REIFEN * (bodenV - zv + LAST_V / REIFEN) - REIFEN_D * vv), rH = luftH ? 0 : Mathf.Max(0, REIFEN * (bodenH - zh + LAST_H / REIFEN) - REIFEN_D * vh);
            lastV = rV; lastH = rH;
            // In der Luft halten die Räder die Fluglinie, die das Fahrwerk rechnet
            vv += (luftV ? -zv * 3600 - vv * 90 : (rV - fV) / RAD_V - ge) * dt; vh += (luftH ? -zh * 3600 - vh * 90 : (rH - fH) / RAD_H - ge) * dt; zv += vv * dt; zh += vh * dt;
        }
        else { lastV = luftV || wegV <= .002f ? 0 : Mathf.Max(0, fV + RAD_V * ge); lastH = luftH || wegH <= .002f ? 0 : Mathf.Max(0, fH + RAD_H * ge); }
        vy = Mathf.Clamp(vy + ((fV + fH - bein) / FAHRGESTELL - ge) * dt, -14, 14);
        nickV = Mathf.Clamp(nickV + (HALB * (fV - fH) + gewicht * Mathf.Max(0, bein) + moment) / TRAEG * dt, -9, 9);
        fv = Mathf.Clamp(fv + (bein / FAHRER - ge) * dt, -14, 14); y += vy * dt; nick = Mathf.Clamp(nick + nickV * dt, -.9f, .9f); fy = Mathf.Clamp(fy + fv * dt, y - BEIN_WEG - .1f, y + .35f);
    }
    static void Folge(ref float z, ref float v, float boden, float tiefstens, bool luft, float dt) { float neu = luft ? z * .5f : Mathf.Max(boden, tiefstens); v = Mathf.Clamp((neu - z) / dt, -12, 12); z = neu; }
}
