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

    // ---------- Stellwerte ----------
    /// Haftung längs gegenüber der seitlichen, Tastatur und Controller: Kleiner = das Hinterrad dreht früher durch · Vorderrad beim Bremsen · Anteil, der mit der Tastatur immer ankommt
    const float HAFT_TASTEN = 1.3f, HAFT_SIM = .85f, HAFT_VORN = 1.15f, FUEHRUNG = 1.15f, FUEHRUNG_BREMSE = 1.6f;
    /// Stärke der kleinen Löcher, die man nicht sieht, nur spürt: ohne Relief, auf dem Relief, daneben. rau stellt alles zusammen (0 im Test)
    const float RAU_GLATT = .4f, RAU_RELIEF = .12f, RAU_WIESE = .5f;
    public float rau = 1;
    /// Halber Radstand und Radumfang wie im Modell · Drehmasse der Räder (kg m²) und Nickträgheit von Motorrad und Fahrer in der Luft
    const float A = Federung.HALB, RADIUS = .335f, DREH_H = 1.1f, DREH_V = .55f, NICKMASSE = 45;
    /// So stark ziehen Rillen das Rad zur Mitte (rad/s je Quergefälle), Tastatur und Controller
    const float RILLE_TASTEN = .15f, RILLE_SIM = .9f, RILLE_HALT = 1.3f;
    /// und so schnell rutscht es dabei die Wand hinunter (m/s je Quergefälle)
    const float RUTSCH_TASTEN = .25f, RUTSCH_SIM = 1.6f;

    readonly Federung feder = new();
    float umfV, umfH, ladV = 1, ladH = 1, kuppelSchwung, anschlagRuhe, blockiert, bahnY, bahnNeig, zeigY = float.NaN, zeigNeig = float.NaN, rauV, rauH, gasAlt;
    bool warKupplung;
    /// Das Fahrerfeld rechnet mit masselosen Rädern in einem Schritt
    bool Einfach => aufstehen;
    /// Eigenanteil: 0 = Tastatur, voll geführt … 1 = alles selbst
    float Frei => 1 - hilfe;

    void RaederNeu(float v)
    {
        feder.Neu(); umfV = umfH = v; ladV = ladH = 1; kuppelSchwung = wuchtRuhe = blockiert = schubJetzt = beine = 0; warKupplung = false; erde = Erdreich.Neutral;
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

    void LiesErde(bool auf)
    {
        bool sand = auf && Bei(s)?.art == "sand";
        if (relief == null || !auf) { erde = new Erdreich { locker = sand ? 1 : auf ? .4f : .55f, nass = .3f }; return; }
        float fx = Mathf.Sin(yaw), fz = Mathf.Cos(yaw); var h = Erdreich.Lies(relief, x - fx * A, z - fz * A, fz, -fx);
        erde = Einfach ? h : Erdreich.Mittel(h, Erdreich.Lies(relief, x + fx * A, z + fz * A, fz, -fx), heben > .05f ? 0 : .6f); if (sand) erde.locker = 1;
    }

    /// Schub am Boden: Motor und Hinterbremse über das Hinterrad, Vorderbremse über das Vorderrad, jedes nur so weit, wie es Last und Halt hat
    float Traktion(Steuer e, float top, float kraft, float bremsV, float bremsH)
    {
        float v = tempo, haft = Mathf.Lerp(1, erde.Halt, 1 - .6f * hilfe), grund = B.grip * haft * (hartBei != null ? .85f : 1), limit = B.gaenge[Mathf.Min(gang, B.gaenge.Length - 1)] * 1.05f;
        float voll = B.leistung * kraft * 175 / B.gewicht, motor, frei;
        if (e.kupplung) motor = frei = 0;
        else
        {
            // Der Motor hängt an der Raddrehzahl, nicht am Tempo über Grund: Dreht das Rad durch, läuft er hoch bis in den Begrenzer
            float walk = .12f * Mathf.Abs(v), zieht = v + (umfH > v ? Mathf.Max(0, umfH - v - walk) : Mathf.Min(0, umfH - v + walk)); // die ersten 12 % sind nur Verformung der Stollen
            motor = Mathf.Max(-3 * B.motorbremse, voll * (gas - zieht / top)); if (umfH > limit && motor > 0) motor *= Mathf.Clamp01(1 - (umfH - limit) / (.06f * limit));
            frei = Mathf.Max(-3 * B.motorbremse, voll * (gas - v / top));
            if (kuppelSchwung > .01f) { float stoss = 42 * kuppelSchwung * B.schwung; motor += stoss; frei += stoss * .5f; }
        }
        // Reibungskreis: Was die Kurve braucht, fehlt beim Gas und beim Bremsen
        float seitlich = Mathf.Clamp01(Mathf.Abs(quer) / Mathf.Max(1, B.grip * Mathf.Max(.3f, last))), kreis = Mathf.Lerp(Mathf.Sqrt(1 - .75f * seitlich * seitlich), 1, hilfe > .9f ? 1 : hilfe * .5f), druck = Mathf.Clamp01(last * 1.3f);
        float gH = grund * Mathf.Lerp(HAFT_TASTEN, HAFT_SIM, Frei / .65f) * ladH * kreis, gV = grund * HAFT_VORN * ladV * Mathf.Sqrt(kreis);
        // Fahrhilfe: Mit der Tastatur kommt fast alles an, was der Motor gibt. Am Controller nur, was der Boden hält
        gH = Mathf.Max(gH, FUEHRUNG * hilfe * druck * Mathf.Max(Mathf.Abs(frei), bremsH * 1.4f)); gV = Mathf.Max(gV, FUEHRUNG_BREMSE * hilfe * druck * bremsV);
        float uebersetzt = 20 / B.gaenge[gang], traegeH = .05f + (e.kupplung ? 0 : .05f * B.schwung * Mathf.Clamp(uebersetzt * uebersetzt, .3f, 3));
        int teile = Einfach ? 1 : 4;
        float a = Reifen.Rad(ref umfH, v, motor - bremsH, Mathf.Max(.2f, gH), traegeH, bremsH > 0, DT, teile);
        if (heben > .05f) umfV *= bremsV > 0 ? .8f : .999f; else a += Reifen.Rad(ref umfV, v, -bremsV, Mathf.Max(.2f, gV), .03f, bremsV > 0, DT, teile);
        return schubJetzt = a;
    }
    static float Schlupf(float umfang, float v) => Mathf.Clamp((umfang - v) / Mathf.Max(Mathf.Abs(v), 3), -1, 3);

    /// Kupplung gezogen: Der Motor dreht frei hoch. Loslassen gibt die Schwungmasse auf einen Schlag ans Hinterrad
    void Kupplung(Steuer e, float thr)
    {
        if (e.kupplung) { float ziel = .19f + .81f * Mathf.Max(0, thr); drehzahl = Mathf.MoveTowards(drehzahlFrei, ziel, DT * (ziel > drehzahlFrei ? 3.2f : 1.6f) / (.35f + .65f * B.schwung)); drehzahlFrei = drehzahl; }
        else { if (warKupplung && boden) kuppelSchwung = Mathf.Max(0, drehzahlFrei - drehzahl); kuppelSchwung *= Mathf.Exp(-DT * 7); if (kuppelSchwung < .01f) kuppelSchwung = 0; drehzahl = Mathf.Min(1, drehzahl + kuppelSchwung); drehzahlFrei = drehzahl; }
        warKupplung = e.kupplung;
    }
    float drehzahlFrei = .2f;

    /// In der Luft: Gas und Bremse drehen die Räder schneller oder halten sie an, das Motorrad dreht sich dagegen (Nase hoch, Nase runter)
    float LuftRaeder(Steuer e)
    {
        float vorH = umfH, vorV = umfV, limit = Mathf.Max(B.gaenge[gang] * 1.04f, tempo * 1.25f);
        if (e.hinten || e.handbremse) umfH = Mathf.MoveTowards(umfH, 0, 230 * DT);
        else if (gas > .05f && !e.kupplung) { if (umfH < limit) umfH = Mathf.Min(limit, umfH + 75 * gas * DT / (.6f + .4f * B.schwung)); }
        else if (!e.kupplung) umfH = Mathf.MoveTowards(umfH, 0, 9 * B.motorbremse * DT);
        if (e.lt > .1f) umfV = Mathf.MoveTowards(umfV, 0, 260 * e.lt * DT);
        return ((umfH - vorH) * DREH_H + (umfV - vorV) * DREH_V) / RADIUS / NICKMASSE;
    }

    /// Rillen führen: Das Rad läuft zur tiefsten Stelle. Quer herausfahren kostet Tempo
    float Rillen(float v)
    {
        if (relief == null || v < 3) return 0; float frei = Frei / .65f, ein = Mathf.Abs(lenk);
        tempo -= Mathf.Sign(tempo) * Mathf.Min(v, Mathf.Abs(erde.quer) * ein * (1.2f + 3 * frei) * DT);
        float quer1 = -erde.quer * Mathf.Lerp(RUTSCH_TASTEN, RUTSCH_SIM, frei) * (1 - .5f * ein) * DT; x += Mathf.Cos(hd) * quer1; z -= Mathf.Sin(hd) * quer1;
        float stark = Mathf.Lerp(RILLE_TASTEN, RILLE_SIM, frei), rate = -erde.quer * stark * Mathf.Min(1, 12 / v) * (1 - .6f * ein); return Mathf.Clamp(rate, -.14f - .4f * frei, .14f + .4f * frei);
    }
    /// Wer in der Rille steht, lehnt sich an ihre Wand: mehr Halt in der Kurve
    float RillenHalt => 1 + Mathf.Clamp(erde.rille, 0, .15f) * RILLE_HALT;

    /// Hinterrad beim Bremsen so weit in der Luft, dass es über den Lenker geht (Bogenmaß), nur am Controller
    const float UEBER_LENKER = .62f;
    bool Vornueber => feder.Schief < -UEBER_LENKER && schubJetzt < -4;
    /// Blockiertes Vorderrad in Schräglage rutscht weg, nur am Controller. true = gestürzt
    bool VornWeg()
    {
        bool weg = heben <= 0 && tempo > 5 && radV.schlupf < -.6f && Mathf.Abs(kipp) > .32f; blockiert = weg ? blockiert + DT : 0;
        return blockiert > .20f + .12f * B.standfest;
    }

    // ---------- Übergänge ----------
    /// An der Kante: Die Räder verlassen den Boden dort, wo sie gerade stehen. Am Controller gibt die Federung ihren Schwung mit
    void RaederAb(Steuer e)
    {
        float hoch = K(feder.Mitte - (rauV + rauH) * .5f, -.15f, .2f), schief = K(feder.Schief - (rauV - rauH) / (2 * A), -.12f, .12f); feder.Versetze(-hoch, -schief, 0, 0); gestreift = false; y += hoch + A * Mathf.Sin(heben); neig += schief;
        // Gerade erst hart gegen die Kante der Landung geschlagen: Die Federung ist noch unten und schluckt den Schwung, statt einen hochzuschleudern
        float schluck = wuchtRuhe > 0 ? K((wucht - 7) * .08f, 0, .65f) : 0; wuchtRuhe = 0;
        // Zu kurz gesprungen: Die Rückseite der Landung ist keine Rampe, dort geht jeder in die Knie. Am Controller muss man dafür ducken
        if (!T.frei || AufBahn) { var f = Bei(s); if (f is { max: > 0 } && s > f.s + f.rampe + 3) schluck = Mathf.Max(schluck, .65f - Frei * .6f * (1 - ducken)); }
        if (vy > 0) vy *= 1 - schluck;
        if (!e.sim) return; vy += K(feder.Hub * .35f, -.35f, .6f);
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
    void Raeder(Steuer e)
    {
        float fx = Mathf.Sin(yaw), fz = Mathf.Cos(yaw), hart = B.federweg, lehn = gewicht * .24f, hocke = ducken * .26f; int teile = Einfach ? 1 : 4;
        if (!boden || sturz > 0)
        {
            for (int i = 0; i < teile; i++) feder.Schritt(DT / teile, float.NaN, float.NaN, 0, 0, 0, hocke, hart, !Einfach);
            float dh = A * Mathf.Sin(neig); zeigY = zeigNeig = float.NaN; ladV = ladH = 0; gasAlt = gas; Melde(y + dh, y - dh, false, false); return;
        }
        bool auf = T.lat[T.Zelle(x, z)] < T.W + 1.5f, vornLuft = heben > .03f; float hang = Mathf.Tan(gp), weg = tempo * DT, schwer = K(last, 0, 1.8f), bV = 0, bH = 0;
        // Bremsen drückt die Gabel, Gas das Heck. Einen Teil davon fangen Schwinge und Kette ab, der geht direkt auf die Räder
        const float DURCH_GAS = .5f; float durchBremse = .7f + .17f * Frei / .65f; float ax = K(schubJetzt, -24, 24), durch = ax > 0 ? DURCH_GAS : durchBremse, moment = (Federung.FAHRGESTELL + Federung.FAHRER) * ax * Federung.SCHWERPUNKT * durch;
        // Mit der Tastatur bleibt das Hinterrad unten. Am Controller hebt es beim harten Bremsen ab, bis man über den Lenker geht
        float kippt = A * (Federung.FAHRGESTELL + Federung.FAHRER) * 9.81f * schwer * Mathf.Lerp(.60f, 1.10f, Frei / .65f); moment = K(moment, -kippt, kippt); if (vornLuft) moment = A * (Federung.FAHRGESTELL + Federung.FAHRER) * 9.81f * schwer * Mathf.Min(1, heben / .1f);
        for (int i = 0; i < teile; i++)
        {
            float zurueck = weg * (1 - (i + 1f) / teile), qx = x - Mathf.Sin(hd) * zurueck, qz = z - Mathf.Cos(hd) * zurueck, linie = y - hang * zurueck * Mathf.Cos(gp);
            float vx1 = qx + fx * A, vz1 = qz + fz * A, hx1 = qx - fx * A, hz1 = qz - fz * A;
            if (i == 0 || !Einfach) { rauV = RauBei(vx1, vz1, auf); rauH = RauBei(hx1, hz1, auf); }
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
        if (relief != null && auf)
        {
            var hin = new Vector2(Mathf.Sin(hd), Mathf.Cos(hd)); float v = Mathf.Abs(tempo), dreh = Mathf.Abs(umfH - tempo), q = Mathf.Abs(schlupf);
            if (lV > 0 && v > .3f) relief.Rolle(x + fx * A, z + fz * A, hin, Mathf.Min(1.5f, lV / Federung.LAST_V), Mathf.Clamp01(Mathf.Abs(radV.schlupf) + q * .4f), v * DT);
            if (lH > 0 && (v > .3f || dreh > 2)) relief.Rolle(x - fx * A, z - fz * A, hin, Mathf.Min(1.5f, lH / Federung.LAST_H), Mathf.Clamp01(Mathf.Abs(radH.schlupf) + q), Mathf.Max(v, dreh * .3f) * DT);
        }
    }
    void Melde(float hoeheV, float hoeheH, bool bodenV, bool bodenH)
    {
        gabel = K(feder.wegV - Federung.RUHE_V, -.075f, .23f); daempfer = K(feder.wegH - Federung.RUHE_H, -.065f, .24f); beine = feder.Beine;
        radV = Rad(true, hoeheV, umfV, bodenV ? Schlupf(umfV, tempo) : 0); radH = Rad(false, hoeheH, umfH, bodenH ? Schlupf(umfH, tempo) : 0); radV.boden = bodenV; radH.boden = bodenH;
        if (!bodenV) radV.last = 0; if (!bodenH) radH.last = 0; radH.schraeg = boden ? Dreh(yaw - hd) : 0; radV.schraeg = boden && Mathf.Abs(tempo) > 2 ? radH.schraeg * .25f : 0;
    }
    RadLage Rad(bool vorn, float hoehe, float umfang, float schlupf) => new()
    {
        federweg = Mathf.Clamp(vorn ? feder.wegV : feder.wegH, 0, Federung.WEG), federV = vorn ? feder.wegVV : feder.wegHV, last = vorn ? feder.lastV : feder.lastH,
        drehzahl = umfang / RADIUS, schlupf = schlupf, hoehe = hoehe, boden = true,
    };
}
