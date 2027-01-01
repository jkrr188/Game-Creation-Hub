using UnityEngine;

/// Räder, Federung und Reifen des Fahrwerks. Fahrwerk.cs führt das Motorrad über die Bahn, hier entsteht, was die beiden Räder dabei tun:
/// Federweg, Radlast, Drehzahl, Schlupf, Rillen. Von hier kommt auch, wie viel Schub und Bremse der Boden wirklich annimmt.
public partial class Fahrwerk
{
    // ---------- Ausgaben für Anzeige, Klang, Dreck und Kamera ----------
    /// Vorderrad und Hinterrad, nach jedem Schritt aktuell (Felder siehe RadLage)
    public RadLage radV, radH;
    /// So tief geht der Fahrer gerade in die Knie (Meter, etwa −0,1 … 0,42). Landungen und Wellen schluckt er damit
    public float beine;
    /// Erde unter den Rädern: locker, nass, Rille. Ohne Relief neutral
    public Erdreich erde = Erdreich.Neutral;
    /// Beschleunigung nach vorn, die gerade am Boden ankommt (m/s², − = Bremse)
    public float schubJetzt;

    /// Was die Hände am Controller spüren, 0…1: handTief = schwerer Motor (Gabel und Federbein arbeiten, Vorderrad rutscht beim Bremsen), handFein = feiner Motor (Motor, durchdrehendes Rad, Rillenwand, loser Boden)
    public float handTief, handFein;

    // ---------- Stellwerte ----------
    /// Haftung längs gegenüber der seitlichen, Tastatur und Controller: Kleiner = das Hinterrad dreht früher durch · Vorderrad beim Bremsen · Anteil, der mit der Tastatur immer ankommt
    const float HAFT_TASTEN = 1.3f, HAFT_SIM = .85f, HAFT_VORN = .70f, HAFT_HINTEN = .7f, FUEHRUNG = 1.15f, FUEHRUNG_BREMSE = 1.6f;
    /// Bremse: So viel m/s² gibt ein Punkt des Reglers „Bremse“ bei S und bei den Gegnern (22 → rund 1 g, mehr trägt Erde nicht) · an der Vorderbremse am Controller. Ganz gezogen ist es mehr, als der Reifen hält: Das Rad blockiert
    const float BISS = .42f, ZUG_FINGER = .61f;
    /// Stärke der kleinen Löcher, die man nicht sieht, nur spürt: ohne Relief, auf dem Relief, daneben. rau stellt alles zusammen (0 im Test)
    const float RAU_GLATT = .4f, RAU_RELIEF = .12f, RAU_WIESE = .5f;
    public float rau = 1;
    /// Halber Radstand und Radumfang wie im Modell · Drehmasse der Räder (kg m²) und Nickträgheit von Motorrad und Fahrer in der Luft
    const float A = Federung.HALB, RADIUS = .335f, DREH_H = 1.1f, DREH_V = .55f, NICKMASSE = 45;
    /// So stark ziehen Rillen das Rad zur Mitte (rad/s je Quergefälle), Tastatur und Controller
    const float RILLE_TASTEN = .15f, RILLE_SIM = 1.1f, RILLE_HALT = 1.3f;
    /// und so schnell rutscht es dabei die Wand hinunter (m/s je Quergefälle)
    const float RUTSCH_TASTEN = .25f, RUTSCH_SIM = 1.6f;

    /// Halt an der Außenwand einer Rille, nur Controller (m/s² je Quergefälle)
    const float RILLE_WAND = 18;
    /// Whip am Controller: so weit bringen einen Lenker und Gewicht (Anteile von WHIP). Kraft dahinter in rad/s²: Hüfte allein, Kreisel des Vorderrads bei vollem Lenker und 80 km/h, Gewicht ganz zur Seite
    const float WHIP_LENKER = .85f, WHIP_GEWICHT = .55f, LUFT_HUEFTE = 6, LUFT_KREISEL = 8, LUFT_GEWICHT = 11;
    /// Kupplung: So schnell geht der Hebel auf und zu (1/s) · Greifpunkt (Anteil des Wegs, ab dem sie zieht, und ab dem sie ganz hält)
    const float HEBEL_AUF = 22, HEBEL_ZU = 14, GREIFT = .2f, HAELT = .8f;
    /// So stark reißt eine schnalzende Kupplung das Vorderrad hoch (rad/s²), und so schnell ist das vorbei (1/s)
    const float KNALL = 52, KNALL_AB = 6;

    readonly Federung feder = new();
    float umfV, umfH, ladV = 1, ladH = 1, kuppelSchwung, anschlagRuhe, blockiert, bahnY, bahnNeig, zeigY = float.NaN, zeigNeig = float.NaN, rauV, rauH, gasAlt;
    /// Kupplung geschlossen: 0 = gezogen … 1 = ganz zu
    public float griff = 1;
    float Fasst => Mathf.Min(1, 1.5f * Weich(GREIFT, HAELT, griff));
    /// Vorderrad rutscht in Schräglage weg: 0 = hält … 1 = man liegt. Nur am Controller
    public float vorderrad;
    float querV, knall; bool schleift;
    /// Das Fahrerfeld rechnet mit masselosen Rädern in einem Schritt
    bool Einfach => aufstehen;
    /// Eigenanteil: 0 = Tastatur, voll geführt … 1 = alles selbst
    float Frei => 1 - hilfe;

    void RaederNeu(float v)
    {
        feder.Neu(); umfV = umfH = v; ladV = ladH = 1; kuppelSchwung = wuchtRuhe = blockiert = schubJetzt = beine = 0; griff = 1; querV = knall = wumm = stempel = stempelt = ueber = vornBremst = 0; schleift = false; erde = Erdreich.Neutral;
        zeigY = zeigNeig = float.NaN; radV = Rad(true, y, v, 0); radH = Rad(false, y, v, 0);
    }
    /// y und neig zeigen am Boden, wo die Räder wirklich stehen. Gerechnet wird auf der glatten Bahnlinie: vor dem Schritt zurückholen
    void AufBahnlinie() { if (y == zeigY) y = bahnY; if (neig == zeigNeig) neig = bahnNeig; }

    float BodenBei(float a, float b) => T.Sicht(a, b) + (relief?.Hoehe(a, b) ?? 0);
    /// Der Reifen ist breiter als ein Punkt: über die Aufstandsfläche gemittelt
    float BodenRad(float a, float b, float fx, float fz)
    {
        float s = T.Sicht(a, b); if (relief == null) return s; const float L = .14f;
        return s + relief.Hoehe(a, b) * .5f + (relief.Hoehe(a + fx * L, b + fz * L) + relief.Hoehe(a - fx * L, b - fz * L)) * .25f;
    }
    /// Kleine Löcher, die man nicht sieht. Auf der Fahrbahn mit Relief übernimmt das Relief fast alles
    float RauBei(float a, float b, bool auf) => rau <= 0 ? 0 : rau * Strecke.Rau(a, b) * (relief == null ? RAU_GLATT : auf ? RAU_RELIEF : RAU_WIESE);

    /// Reifen auf diesem Boden: Halt gegenüber der Serie und zusätzlicher Rollwiderstand
    float stollen = 1, walkt, lenkt = 1;
    void LiesErde(bool auf) { Erde(auf); Stollen(); }
    void Stollen()
    {
        stollen = lenkt = 1; walkt = 0; if (B.haltSand == 1 && B.haltFest == 1 && B.haltMatsch == 1 && B.haltFels == 1 && B.walk == 0) return;
        float lose = K((erde.locker - .28f) / .40f, 0, 1) * K(.45f + erde.nass * 2.6f, 0, 1) /* trocken gebacken ist auch lose Erde hart */, matsch = K((erde.nass - .45f) / .30f, 0, 1); walkt = B.walk * (1 - lose) * (1 - .5f * matsch);
        // Auf einem Enduro-Weg liegen überall Wurzeln und Steine, nicht nur an den großen Hindernissen
        float erde1 = Mathf.Lerp(Mathf.Lerp(B.haltFest, B.haltSand, lose), B.haltMatsch, matsch); stollen = hartBei != null ? B.haltFels : Mathf.Lerp(erde1, B.haltFels, enge * .45f);
        lenkt = 1 + (stollen - 1) * .6f; // das Vorderrad beißt genauso besser oder schlechter
    }
    /// Mit Handschutz: Einen Stamm, den man nur streift, schiebt es einen zur Seite, statt einen abzuwerfen. true = vorbei
    bool Gestreift(Vector4 b)
    {
        if (B.schutz <= 0 || aufstehen || !boden || tempo <= 5.5f) return false; float ax = x - b.x, az = z - b.z, l = Mathf.Max(.01f, Mathf.Sqrt(ax * ax + az * az)); ax /= l; az /= l;
        float hinein = -(Mathf.Sin(hd) * ax + Mathf.Cos(hd) * az) * tempo; if (hinein > B.schutz) return false;
        x = b.x + ax * (b.w + .03f); z = b.z + az * (b.w + .03f); if (hinein <= 0) return true;
        float seite = Mathf.Sign(Mathf.Cos(hd) * ax - Mathf.Sin(hd) * az); hd += seite * (hinein / tempo + .03f); yaw += seite * hinein / tempo * .7f; tempo *= 1 - .05f * hinein; Schlag?.Invoke("stamm", .3f + .08f * hinein); Wackeln(.15f + .06f * hinein, -seite); return true;
    }
    void Erde(bool auf)
    {
        bool sand = auf && Bei(s)?.art == "sand";
        querV = 0; if (relief == null || !auf) { erde = new Erdreich { locker = sand ? 1 : auf ? .4f : .55f, nass = .3f }; return; }
        float fx = Mathf.Sin(yaw), fz = Mathf.Cos(yaw); var h = Erdreich.Lies(relief, x - fx * A, z - fz * A, fz, -fx);
        if (Einfach) erde = h; else { var v = Erdreich.Lies(relief, x + fx * A, z + fz * A, fz, -fx); querV = heben > .05f ? 0 : v.quer; erde = Erdreich.Mittel(h, v, heben > .05f ? 0 : .6f); } if (sand) erde.locker = 1;
    }

    /// Schub am Boden: Motor und Hinterbremse über das Hinterrad, Vorderbremse über das Vorderrad, jedes nur so weit, wie es Last und Halt hat
    float Traktion(Steuer e, float top, float kraft, float bremsV, float bremsH)
    {
        float v = tempo, haft = Mathf.Lerp(1, erde.Halt, 1 - .6f * hilfe), grund = B.grip * haft * stollen * (hartBei != null ? .85f : 1), limit = B.gaenge[Mathf.Min(gang, B.gaenge.Length - 1)] * 1.05f;
        float voll = B.leistung * kraft * 175 / B.gewicht, motor, frei;
        float fasst = Fasst; if (fasst <= 0) motor = frei = 0;
        else
        {
            // Der Motor hängt an der Raddrehzahl, nicht am Tempo über Grund: Dreht das Rad durch, läuft er hoch bis in den Begrenzer
            float walk = .12f * Mathf.Abs(v), zieht = v + (umfH > v ? Mathf.Max(0, umfH - v - walk) : Mathf.Min(0, umfH - v + walk)); // die ersten 12 % sind nur Verformung der Stollen
            motor = Mathf.Max(-3 * B.motorbremse, voll * (gas - zieht / top)); if (umfH > limit && motor > 0) motor *= Mathf.Clamp01(1 - (umfH - limit) / (.06f * limit));
            frei = Mathf.Max(-3 * B.motorbremse, voll * (gas - v / top));
            motor *= fasst; frei *= fasst; if (kuppelSchwung > .01f) { float stoss = 42 * kuppelSchwung * B.schwung; motor += stoss; frei += stoss * .5f; }
        }
        // Reibungskreis: Was die Kurve braucht, fehlt beim Gas und beim Bremsen
        float seitlich = Mathf.Clamp01(Mathf.Abs(quer) / Mathf.Max(1, B.grip * Mathf.Max(.3f, last))), kreis = Mathf.Lerp(Mathf.Sqrt(1 - .75f * seitlich * seitlich), 1, hilfe > .9f ? 1 : hilfe * .5f), druck = Mathf.Clamp01(last * 1.3f);
        float gH = grund * Mathf.Lerp(HAFT_TASTEN, HAFT_SIM, Frei / .65f) * ladH * kreis * (bremsH > 1 && gas < .1f ? HAFT_HINTEN : 1), gV = grund * HAFT_VORN * B.blockiert * ladV * Mathf.Sqrt(kreis);
        vornBremst = heben > .05f ? 0 : bremsV / Mathf.Max(1, grund * HAFT_VORN * B.blockiert * Mathf.Clamp(ladV, .8f, 1.05f));
        // Fahrhilfe: Mit der Tastatur kommt fast alles an, was der Motor gibt. Am Controller nur, was der Boden hält
        gH = Mathf.Max(gH, FUEHRUNG * Mathf.Min(1, stollen) * hilfe * druck * Mathf.Max(Mathf.Abs(frei), bremsH * 1.4f)); gV = Mathf.Max(gV, FUEHRUNG_BREMSE * hilfe * druck * bremsV);
        float uebersetzt = 20 / B.gaenge[gang], traegeH = .05f + (fasst <= 0 ? 0 : fasst * .05f * B.schwung * Mathf.Clamp(uebersetzt * uebersetzt, .3f, 3));
        int teile = Einfach ? 1 : 4;
        float a = Reifen.Rad(ref umfH, v, motor - bremsH, Mathf.Max(.2f, gH), traegeH, bremsH > 0, DT, teile);
        if (heben > .05f) umfV *= bremsV > 0 ? .8f : .999f; else a += Reifen.Rad(ref umfV, v, -bremsV, Mathf.Max(.2f, gV), .03f, bremsV > 0, DT, teile);
        return schubJetzt = a;
    }
    static float Schlupf(float umfang, float v) => Mathf.Clamp((umfang - v) / Mathf.Max(Mathf.Abs(v), 3), -1, 3);

    /// Kupplung, stufenlos: Was sie nicht überträgt, dreht den Motor hoch. Beim Schließen gibt die Schwungmasse ihren Überschuss ans Hinterrad ab, schnell losgelassen auf einen Schlag, schleifend nach und nach
    void Kupplung(Steuer e, float thr)
    {
        float hebel = 1 - (e.kupplung ? 1 : K(e.hebel, 0, 1)); griff = Mathf.MoveTowards(griff, hebel, DT * (hebel < griff ? HEBEL_AUF : HEBEL_ZU)); float fasst = Fasst; knall = knall < .01f ? 0 : knall * Mathf.Exp(-KNALL_AB * DT);
        if (fasst < 1) schleift = true; else if (drehzahlFrei <= drehzahl + .01f) schleift = false; if (!schleift) { kuppelSchwung = 0; drehzahlFrei = drehzahl; return; }
        float ziel = .19f + .81f * Mathf.Max(0, thr); drehzahlFrei = Mathf.MoveTowards(drehzahlFrei, ziel, (1 - fasst) * DT * (ziel > drehzahlFrei ? 3.2f : 1.6f) / (.35f + .65f * B.schwung));
        if (boden || fasst <= 0) drehzahlFrei = drehzahl + (drehzahlFrei - drehzahl) * Mathf.Exp(-DT * 7 * fasst); kuppelSchwung = boden ? Mathf.Max(0, drehzahlFrei - drehzahl) * fasst : 0; if (hebel > griff - .001f) knall = Mathf.Max(knall, kuppelSchwung); drehzahl = fasst > 0 ? Mathf.Min(1, Mathf.Max(drehzahl, drehzahlFrei)) : drehzahlFrei;
    }
    float drehzahlFrei = .2f;

    /// In der Luft: Gas und Bremse drehen die Räder schneller oder halten sie an, das Motorrad dreht sich dagegen (Nase hoch, Nase runter)
    float LuftRaeder(Steuer e)
    {
        float vorH = umfH, vorV = umfV, limit = Mathf.Max(B.gaenge[gang] * 1.04f, tempo * 1.25f);
        if (e.hinten || e.handbremse) umfH = Mathf.MoveTowards(umfH, 0, 230 * DT);
        else if (gas > .05f && Fasst > .5f) { if (umfH < limit) umfH = Mathf.Min(limit, umfH + 75 * gas * DT / (.6f + .4f * B.schwung)); }
        else if (Fasst > .5f) umfH = Mathf.MoveTowards(umfH, 0, 9 * B.motorbremse * DT);
        if (e.lt > .1f) umfV = Mathf.MoveTowards(umfV, 0, 260 * e.lt * DT);
        return ((umfH - vorH) * DREH_H + (umfV - vorV) * DREH_V) / RADIUS / NICKMASSE;
    }

    /// Rillen führen: Das Rad läuft zur tiefsten Stelle. Quer herausfahren kostet Tempo
    float Rillen(float v)
    {
        if (relief == null || v < 3) return 0; float frei = Frei / .65f, ein = Mathf.Abs(lenk); ein = Mathf.Lerp(ein, Mathf.Max(0, lenk * Mathf.Sign(Mathf.Lerp(erde.quer, querV, frei))), frei); // am Controller stört nur, wer gegen die Wand lenkt. Wer sich an sie lehnt, wird von ihr herumgeführt
        tempo -= Mathf.Sign(tempo) * Mathf.Min(v, Mathf.Abs(erde.quer) * ein * (1.2f + 3 * frei) * DT);
        float quer1 = -erde.quer * Mathf.Lerp(RUTSCH_TASTEN, RUTSCH_SIM, frei) * (1 - .5f * ein) * DT; x += Mathf.Cos(hd) * quer1; z -= Mathf.Sin(hd) * quer1;
        // Mit der Tastatur zieht die Rille das ganze Motorrad sanft mit, am Controller führt sie das Vorderrad: Es läuft in ihr wie in einer Schiene
        float stark = Mathf.Lerp(RILLE_TASTEN, RILLE_SIM, frei), rate = -Mathf.Lerp(erde.quer, querV, frei) * stark * Mathf.Min(1, 12 / v) * (1 - .6f * ein); return Mathf.Clamp(rate, -.14f - .4f * frei, .14f + .4f * frei);
    }
    /// Wer in der Rille steht, lehnt sich an ihre Wand: mehr Halt in der Kurve
    float RillenHalt => 1 + Mathf.Clamp(erde.rille, 0, .15f) * RILLE_HALT;
    /// Am Controller trägt die Außenwand der Rille wie ein kleiner Anlieger (m/s²): je weiter außen das Rad an ihr hochläuft, desto mehr
    float RillenWand(float dreht) => Frei < .1f ? 0 : Frei / .65f * RILLE_WAND * K(-(erde.quer * .5f + querV * .5f) * Mathf.Sign(dreht), 0, .6f);

    // ---------- In der Luft, nur Controller ----------
    /// Drehschwung von der Rampe: Wer einlenkt und das Gewicht zur Seite wirft, bevor die Räder abheben, nimmt ihn mit (rad/s)
    float Schwung() => K(lenk * 1.5f + gewichtQuer * 1.5f, -2.8f, 2.8f);
    /// Gewicht vorn und zur Seite an der Kante: Das Motorrad legt sich flach und bleibt unten. 0…1
    float ScrubGewicht(Steuer e) => !e.sim ? e.vorn ? ducken * K((Mathf.Abs(lenk) - .25f) / .45f, 0, 1) : 0 : K((Mathf.Abs(gewichtQuer * .75f + lenk * .5f) - .3f) / .6f, 0, 1) * K((-e.gewicht - .15f) / .5f, 0, 1);
    /// Ohne Boden gibt es nichts zum Abstützen: Gegen das Motorrad drehen nur die Hüfte, das eigene Gewicht und der Kreisel des Vorderrads. Steht das Rad (Bremse), fehlt der. rad/s² in diese Richtung (±1)
    float LuftMoment(float richtung) => (LUFT_HUEFTE + LUFT_KREISEL * Mathf.Max(0, lenk * richtung) * K(umfV / 22, 0, 1.2f) + LUFT_GEWICHT * Mathf.Max(0, gewichtQuer * richtung)) * Mathf.Lerp(1, B.luftDrehen / 8.5f, .6f) /* ein leichtes Motorrad lässt sich leichter werfen */ * .65f / Mathf.Max(.02f, Frei);

    /// Hinterrad beim Bremsen so weit in der Luft, dass es über den Lenker geht (Bogenmaß), nur am Controller
    /// Gewicht hinten schiebt die Grenze hinaus. Ein Schlag aus einer Bremswelle reicht nicht, es muss einen Moment so bleiben
    const float UEBER_LENKER = .62f, UEBER_GEWICHT = .3f, UEBER_ZEIT = .16f;
    float ueber;
    bool Vornueber { get { ueber = feder.Schief < -UEBER_LENKER - UEBER_GEWICHT * K(gewicht, 0, 1) && schubJetzt < -4 ? ueber + DT : 0; return ueber > UEBER_ZEIT; } }
    /// Blockiertes Vorderrad in Schräglage rutscht weg, nur am Controller. true = gestürzt
    bool VornWeg()
    {
        bool weg = heben <= 0 && tempo > 5 && radV.schlupf < -.6f && Mathf.Abs(kipp) > .32f; blockiert = weg ? blockiert + DT : 0;
        return blockiert > .32f + .14f * B.standfest; // gut eine Reaktionszeit: Es rattert zuerst, wer dann loslässt, fängt es
    }

    /// Vorderrad an der Grenze, nur am Controller. Der Reifen kann nur einmal alles geben: Kurve und Bremse teilen sich seinen Halt (Reibungskreis). Halb gebremst in die Kurve geht, voll gebremst in voller Schräglage klappt es ein,
    /// auf Matsch und losem Boden früher, mit Gas oder Gewicht vorn später. Es kündigt sich an (Rattern, das Motorrad kippt nach innen): Bremse los, Lenker auf oder etwas Gas fängt es, und wer sich aufrichtet, fängt neu an. true = weg
    const float EIN_GRENZE = 1.30f, EIN_GLATT = 1.6f, EIN_STEIL = 11, EIN_GAS = .35f, EIN_AB = 3.5f, EIN_HOECHST = 1.7f;
    /// So viel vom Halt des Vorderrads nimmt die Bremse gerade (1 = alles)
    float vornBremst;
    bool Einklappen(float brauchtHalt)
    {
        float schraeg = K((Mathf.Abs(kipp) - .42f) / .3f, 0, 1), kurve = Mathf.Min(1, brauchtHalt), braucht = Mathf.Sqrt(kurve * kurve + vornBremst * vornBremst);
        float zuviel = heben > .05f || tempo < 5 ? -1 : braucht - EIN_GRENZE + EIN_GLATT * K(1 - erde.Halt * stollen, 0, .15f) + .15f * vorderrad /* was schon rutscht, hält weniger */ - EIN_GAS * gas - .06f * gewichtVorn;
        float rate = zuviel > 0 && schraeg > 0 ? Mathf.Min(zuviel * EIN_STEIL, EIN_HOECHST) * schraeg * Frei / .65f / B.standfest : -EIN_AB * (Mathf.Abs(lenk) < .4f || schraeg <= 0 ? 2 : 1); vorderrad = K(vorderrad + rate * DT, 0, 1);
        if (vorderrad > .1f && Mathf.Repeat(ratter * 2, 1) < .5f) handTief = Mathf.Max(handTief, .25f + .5f * vorderrad); return vorderrad >= 1;
    }
    float gewichtVorn => K(-gewicht, -1, 1);
    /// Auf losem und nassem Boden schiebt dasselbe durchdrehende Rad das Heck weiter hinaus als auf festem
    float DriftBoden => .75f + .9f * K((erde.locker - .3f) / .6f, 0, 1) + .6f * K((erde.nass - .6f) / .35f, 0, 1);
    /// Gas mitten im Drift schlagartig zu: Das Hinterrad greift und stellt das Motorrad auf. Je fester der Boden und je weiter das Heck draußen, desto heftiger. Weich zumachen vermeidet es
    void Aufsteller()
    {
        if (gas > .15f || gasAlt - gas < .3f || schlupf < .3f) return; float greift = K((erde.Halt * stollen - .88f) / .15f, 0, 1); if (greift > 0) Wackeln(K((schlupf - .2f) * 1.5f * greift, 0, .7f), Dreh(yaw - hd));
    }
    /// Quer am Hang zieht die Schwerkraft nach unten: bergab lenkt es leichter, bergauf schwerer, und auf losem oder nassem Boden rutscht man Stück für Stück ab, mit durchdrehendem Rad schneller. Anlieger sind schon in bank gerechnet. Gibt die Querbeschleunigung zurück (m/s², + = nach rechts)
    float Seitenhang(float bank)
    {
        if (Mathf.Abs(bank) > .5f) return 0; float n = T.Neigung(x, z, hd + Mathf.PI / 2, -.8f, .8f); if (Mathf.Abs(n) < .06f) return 0; float zieht = -B.schwerkraft * Mathf.Sin(n), glatt = .10f + .22f * K((erde.locker - .2f) / .7f, 0, 1) + .32f * K((erde.nass - .55f) / .4f, 0, 1) + .25f * K(radH.schlupf - .1f, 0, 1);
        float ab = zieht * glatt / Mathf.Max(.7f, stollen) * Frei / .65f * DT; x += Mathf.Cos(hd) * ab; z -= Mathf.Sin(hd) * ab; return zieht * .6f * Frei / .65f;
    }

    // ---------- Übergänge ----------
    /// An der Kante: Die Räder verlassen den Boden dort, wo sie gerade stehen. Am Controller gibt die Federung ihren Schwung mit
    void RaederAb(Steuer e)
    {
        float hoch = K(feder.Mitte - (rauV + rauH) * .5f, -.15f, .2f), schief = K(feder.Schief - (rauV - rauH) / (2 * A), -.12f, .12f); feder.Versetze(-hoch, -schief, 0, 0); gestreift = false; y += hoch + A * Mathf.Sin(heben); neig += schief;
        // Gerade erst hart gegen die Kante der Landung geschlagen: Die Federung ist noch unten und schluckt den Schwung, statt einen hochzuschleudern
        float schluck = wuchtRuhe > 0 ? K((wucht - 7) * .08f, 0, .65f) : 0; wuchtRuhe = 0;
        // Zu kurz gesprungen: Die Rückseite der Landung ist keine Rampe, dort geht jeder in die Knie. Am Controller ist es ein harter Schlag, der Tempo kostet, geduckt weniger
        if (!T.frei || AufBahn) { var f = Bei(s); if (f is { max: > 0 } && s > f.s + f.rampe + 3) { schluck = Mathf.Max(schluck, .65f); if (e.sim && vy > 1) { float hart = Frei * (1 - .7f * ducken) * K(vy / 9, 0, 1); vx *= 1 - .22f * hart; vz *= 1 - .22f * hart; Schlag?.Invoke("federung", K(.35f + hart, 0, 1)); if (hart > .3f) Wackeln(.15f + hart * .4f, lenk); } } }
        if (vy > 0) vy *= 1 - schluck;
        if (!e.sim) return; vy += K(feder.Hub * .35f, -.15f, .6f);
        // Gas stehen lassen hält die Nase oben, zumachen lässt sie fallen. Zurücklehnen zieht das Vorderrad mit
        nickAb = K(feder.Nickt * .3f, -.5f, .5f) + gewicht * .45f + (gasAlt - .7f) * .5f;
    }
    float nickAb; bool gestreift;
    /// Stärke der letzten Landung und wie lange sie noch nachwirkt (s)
    float wucht, wuchtRuhe;

    /// Berührt ein Rad schon den Boden? Das Hinterrad setzt oft zuerst auf
    bool RadUnten(float weit)
    {
        if (weit > .75f || lT < .08f) return false; float si = Mathf.Sin(yaw) * A, co = Mathf.Cos(yaw) * A, dh = A * Mathf.Sin(neig);
        if (y + dh > BodenBei(x + si, z + co) && y - dh > BodenBei(x - si, z - co)) return false;
        float hang = Mathf.Tan(T.Neigung(x, z, Mathf.Atan2(vx, vz), -.5f, .5f)); if (vy >= Mathf.Sqrt(vx * vx + vz * vz) * hang) return false;
        if (hang < .12f) return true;
        // Knapp zu kurz: Ein Rad streift die Kante vor der Landung. Mit Hilfe rutscht es drüber, am Controller hebelt es die Nase hinunter oder hoch
        if (hilfe < .9f && !gestreift) { gestreift = true; bool hinterrad = y - dh <= BodenBei(x - si, z - co); pv += hinterrad ? -1.3f : .9f; vx *= .97f; vz *= .97f; Schlag?.Invoke("federung", .4f); }
        return false;
    }
    /// hoch = so weit über der Bahnlinie setzt es auf, auf = Tempo in den Boden
    void RaederAuf(float hoch, float auf, float hang)
    {
        feder.Versetze(K(hoch, -.25f, .6f), K(Mathf.Tan(K(neig, -1.1f, 1.1f)) - Mathf.Tan(hang), -.8f, .8f), -auf, K(pv, -5, 5)); anschlagRuhe = .35f; wucht = auf; wuchtRuhe = .45f;
        if (hilfe > .9f) umfH = umfV = tempo;
    }

    // ---------- Jeder Schritt ----------
    /// So viel schwerer drückt der Fahrer das Motorrad in die Federn, wenn er sich vor der Kante spannt
    const float SPANNT = .75f;
    void Raeder(Steuer e)
    {
        float fx = Mathf.Sin(yaw), fz = Mathf.Cos(yaw), hart = B.federweg, lehn = gewicht * .24f, hocke = ducken * .26f; int teile = Einfach ? 1 : 4;
        if (!boden || sturz > 0)
        {
            for (int i = 0; i < teile; i++) feder.Schritt(DT / teile, float.NaN, float.NaN, 0, 0, 0, hocke, hart, !Einfach);
            float dh = A * Mathf.Sin(neig); zeigY = zeigNeig = float.NaN; ladV = ladH = 0; gasAlt = gas; Melde(y + dh, y - dh, false, false); return;
        }
        bool auf = T.lat[T.Zelle(x, z)] < T.W + 1.5f, vornLuft = heben > .03f; float hang = Mathf.Tan(gp), weg = tempo * DT, schwer = K(last * (1 + SPANNT * spannung), 0, 1.8f), bV = 0, bH = 0;
        // Bremsen drückt die Gabel, Gas das Heck. Einen Teil davon fangen Schwinge und Kette ab, der geht direkt auf die Räder
        const float DURCH_GAS = .5f; float durchBremse = .7f + .17f * Frei / .65f; float ax = K(schubJetzt, -24, 24), durch = ax > 0 ? DURCH_GAS : durchBremse, moment = (Federung.FAHRGESTELL + Federung.FAHRER) * ax * Federung.SCHWERPUNKT * durch;
        // Mit der Tastatur bleibt das Hinterrad unten. Am Controller hebt es beim harten Bremsen ab, bis man über den Lenker geht
        float kippt = A * (Federung.FAHRGESTELL + Federung.FAHRER) * 9.81f * schwer * Mathf.Lerp(.60f, 1.10f, Frei / .65f); moment = K(moment, -kippt, kippt); if (vornLuft) moment = A * (Federung.FAHRGESTELL + Federung.FAHRER) * 9.81f * schwer * Mathf.Min(1, heben / .1f);
        float hopst = Stempeln();
        for (int i = 0; i < teile; i++)
        {
            float zurueck = weg * (1 - (i + 1f) / teile), qx = x - Mathf.Sin(hd) * zurueck, qz = z - Mathf.Cos(hd) * zurueck, linie = y - hang * zurueck * Mathf.Cos(gp);
            float vx1 = qx + fx * A, vz1 = qz + fz * A, hx1 = qx - fx * A, hz1 = qz - fz * A;
            if (i == 0 || !Einfach) { rauV = RauBei(vx1, vz1, auf); rauH = RauBei(hx1, hz1, auf) + hopst; }
            bV = BodenRad(vx1, vz1, fx, fz) + rauV - linie - A * hang; bH = BodenRad(hx1, hz1, fx, fz) + rauH - linie + A * hang;
            feder.Schritt(DT / teile, vornLuft ? float.NaN : K(bV, -.8f, .8f), K(bH, -.8f, .8f), schwer, moment, lehn, hocke, hart, !Einfach);
        }
        float rest = ax * Federung.SCHWERPUNKT / (2 * A) / 9.81f * (1 - durch) * Federung.MASSE * 9.81f, glatt = Mathf.Min(1, DT * 18), ganz = Federung.MASSE * 9.81f;
        float lV = vornLuft || feder.lastV <= 0 ? 0 : Mathf.Max(0, feder.lastV - rest), lH = feder.lastH <= 0 ? 0 : Mathf.Max(0, feder.lastH + rest); feder.lastV = lV; feder.lastH = lH;
        ladV += (K(lV / ganz, 0, 1.6f) - ladV) * glatt; ladH += (K(lH / ganz, 0, 1.6f) - ladH) * glatt; gasAlt = Mathf.MoveTowards(gasAlt, gas, DT * 4);

        bahnY = y; bahnNeig = neig; float rad1 = y + A * hang + feder.RadV - rauV, rad2 = y - A * hang + feder.RadH - rauH;
        y = zeigY = (rad1 + rad2) * .5f; neig = zeigNeig = Mathf.Atan((rad1 - rad2) / (2 * A)); Melde(rad1 + Mathf.Sin(heben) * 2 * A, rad2, lV > 0, lH > 0);

        // Durchgeschlagen (Landungen meldet Landen selbst)
        wuchtRuhe -= DT; anschlagRuhe -= DT; float an = feder.anschlag; feder.anschlag = 0; if (an > 1.2f && anschlagRuhe <= 0) { anschlagRuhe = .3f; Schlag?.Invoke("federung", K(.12f + an * .1f, 0, .8f)); if (hilfe < .9f && an > 2.6f) Wackeln(K(.12f + an * .06f * B.sturzhaerte / B.standfest, 0, .6f), lenk); }
        if (relief != null && auf && spuren)
        {
            var hin = new Vector2(Mathf.Sin(hd), Mathf.Cos(hd)); float v = Mathf.Abs(tempo), dreh = Mathf.Abs(umfH - tempo), q = Mathf.Abs(schlupf);
            if (lV > 0 && v > .3f) relief.Rolle(x + fx * A, z + fz * A, hin, Mathf.Min(1.5f, lV / Federung.LAST_V), Mathf.Clamp01(Mathf.Abs(radV.schlupf) + q * .4f), v * DT);
            if (lH > 0 && (v > .3f || dreh > 2)) relief.Rolle(x - fx * A, z - fz * A, hin, Mathf.Min(1.5f, lH / Federung.LAST_H), Mathf.Clamp01(Mathf.Abs(radH.schlupf) + q), Mathf.Max(v, dreh * .3f) * DT);
        }
    }
    /// Bremst man hart, wird das Heck leicht: Das blockierte Hinterrad krallt sich ein, springt hoch und setzt wieder auf, sieben- bis neunmal je Sekunde. Nur am Controller, mit Gewicht hinten kaum. Gibt den Hub in Metern
    const float STEMPELT = .055f;
    float stempel; public float stempelt;
    float Stempeln()
    {
        float will = Einfach || Frei < .1f || heben > .02f ? 0 : K((-radH.schlupf - .25f) / .4f, 0, 1) * K((-schubJetzt - 4.5f) / 3, 0, 1) * K((tempo - 5) / 5, 0, 1) * (1 - .65f * K(gewicht, 0, 1));
        stempelt = Mathf.MoveTowards(stempelt, will, DT * (will > stempelt ? 7 : 5)); if (stempelt <= 0) { stempel = 0; return 0; }
        stempel = Mathf.Repeat(stempel + DT * (6.5f + tempo * .1f), 1); return STEMPELT * stempelt * Mathf.Max(0, Mathf.Sin(stempel * 2 * Mathf.PI));
    }
    /// Vibration aus dem, was die Räder wirklich tun: Jede Bremswelle ist ein eigener Stoß, das rutschende Vorderrad rattert, bevor es weg ist. In der Luft ist es still
    /// Eine echte Landung liegt schwerer und länger in den Händen als jede Bremswelle
    float wumm;
    void Haende()
    {
        float feder1 = Mathf.Max(0, radV.federV) * .75f + Mathf.Max(0, radH.federV) * .25f, stoss = boden && sturz <= 0 ? Mathf.Max(K((feder1 - .35f) / 3.8f, 0, 1), stempelt * .45f * Mathf.Max(0, Mathf.Sin(stempel * 2 * Mathf.PI))) : 0; handTief = Mathf.Max(Mathf.Min(1, stoss + .5f * wumm), handTief * Mathf.Exp(-DT * 16)); wumm *= Mathf.Exp(-DT * 7);
        float motor = (.02f + .07f * gas) * (.4f + .6f * drehzahl); if (!boden || sturz > 0) { handFein = sturz > 0 ? 0 : motor * .5f; return; }
        float v = K(Mathf.Abs(tempo) / 20, 0, 1), rutscht = K((-radV.schlupf - .12f) / .35f, 0, 1) * v; ratter = Mathf.Repeat(ratter + DT * 13, 1); if (rutscht > 0 && ratter < .5f) handTief = Mathf.Max(handTief, .2f + .35f * rutscht);
        handFein = K(motor + .32f * K((radH.schlupf - .08f) / .6f, 0, 1) + .18f * K(-radH.schlupf - .2f, 0, 1) * v + (.30f * Mathf.Abs(querV) + .07f * erde.locker) * v, 0, 1);
    }
    float ratter;
    void Melde(float hoeheV, float hoeheH, bool bodenV, bool bodenH)
    {
        gabel = K(feder.wegV - Federung.RUHE_V, -.075f, .23f); daempfer = K(feder.wegH - Federung.RUHE_H, -.065f, .24f); beine = feder.Beine;
        radV = Rad(true, hoeheV, umfV, bodenV ? Schlupf(umfV, tempo) : 0); radH = Rad(false, hoeheH, umfH, bodenH ? Schlupf(umfH, tempo) : 0); radV.boden = bodenV; radH.boden = bodenH;
        if (!bodenV) radV.last = 0; if (!bodenH) radH.last = 0; radH.schraeg = boden ? Dreh(yaw - hd) : 0; radV.schraeg = boden && Mathf.Abs(tempo) > 2 ? radH.schraeg * .25f - Mathf.Sign(quer) * vorderrad * .5f : 0; if (!Einfach) Haende();
    }
    RadLage Rad(bool vorn, float hoehe, float umfang, float schlupf) => new()
    {
        federweg = Mathf.Clamp(vorn ? feder.wegV : feder.wegH, 0, Federung.WEG), federV = vorn ? feder.wegVV : feder.wegHV, last = vorn ? feder.lastV : feder.lastH,
        drehzahl = umfang / RADIUS, schlupf = schlupf, hoehe = hoehe, boden = true,
    };
}
