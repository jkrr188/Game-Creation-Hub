using UnityEngine;

/// Die Momente, die man treffen kann: Abdrücken an der Kante, Scrub, Gas genau in der Landung, Anlieger, Drift, knapp vorbei.
/// Ein Treffer gibt Schwung (kick), der das Motorrad gut eine Sekunde lang anschiebt. Wer nichts davon tut, fährt wie ohne
public partial class Fahrwerk
{
    // ---------- Stellwerte ----------
    /// Schub bei vollem kick (m/s²), so weit darf er über die Spitze tragen (Anteil), so lange hält er am Gas und in der Luft oder beim Bremsen (s) · so viel besser beißen so lange Reifen und Bremse
    const float KICK_SCHUB = 9.5f, KICK_SPITZE = .09f, KICK_DAUER = 1.5f, KICK_LUFT = 3.5f, KICK_HALT = .24f, KICK_BISS = .35f;
    /// Abdrücken: So lange spannt sich die Federung (s), dann zählt der Zeitpunkt. Zwischen FRUEH und SPAET vor der Kante losgelassen ist es voll getroffen, bis RAND davor lässt es nach
    const float SPANNEN = .22f, DRUCK_SPAET = .065f, DRUCK_FRUEH = .165f, DRUCK_RAND = .36f;
    /// So viel mehr Steigen bringt ein voller Abdruck · so viel nimmt ein voller Scrub an der Tastatur weg (Controller .17: dort macht das Gewicht den Rest)
    const float DRUCK_HOCH = .17f, SCRUB_FLACH = .32f;
    /// Fenster im Landehang (0 = oben, 1 = unten), in das der Fahrer mit Gas von selbst noch findet: Was darin liegt, macht allein das Tempo
    const float HANG_AB = .20f, HANG_BIS = .70f, HANG_DRUCK = .78f, HANG_SCRUB = .30f;
    /// Mehr Tempo als geplant darf man an die Kante mitbringen (Anteil): Der Sprung geht dann weiter, und was zu weit ginge, schluckt der Fahrer mit den Beinen und bleibt flacher
    const float MEHR_ANLAUF = .10f;
    /// Wer das Gas den ganzen Flug stehen lässt, kommt mit der Nase so weit über dem Hang auf (Bogenmaß)
    const float GAS_NASE = .15f;
    /// Gas im Flug zu und genau zur Landung wieder auf: So früh zählt es noch ganz, so spät gerade noch (s) · wer es nur stehen lässt, bekommt diesen Anteil
    const float GAS_FRUEH = .16f, GAS_SPAET = .17f, GAS_STEHT = .4f;

    /// Nur Gegner: Anteil eines vollen Treffers, den sie in jeder Landung und jedem Anlieger holen
    public float treffer;
    /// Federung vor der Kante gespannt, 0…1
    public float spannung;
    /// Druck im Anlieger, 0…1: So viel mehr trägt der Wall, und so viel Schub gibt er am Ausgang her
    public float anDruck;
    float losSeit = 9, gespannt, gasSeit = 9, landeGuete, landeZeit, anWeg, driftZeit, driftWeit, ruheDrift, ruheKnapp, scrubGuete, druckGuete; bool gasDrin, nahGas, warTief;

    void TrefferNeu() { kick = spannung = gespannt = landeGuete = landeZeit = anDruck = anWeg = driftZeit = driftWeit = scrubGuete = druckGuete = 0; losSeit = gasSeit = 9; gasDrin = nahGas = warTief = false; }
    void Getroffen(string art, float guete, float schwung) { kick = Mathf.Max(kick, Mathf.Clamp01(schwung)); if (!aufstehen && guete > .2f) Moment?.Invoke(art, Mathf.Clamp01(guete)); }
    /// Etwas Hartes oder ein anderer Fahrer knapp verfehlt. Höchstens alle vier Sekunden
    public void Knapp(float guete) { if (ruheKnapp > 0 || aufstehen || sturz > 0) return; ruheKnapp = 4; Getroffen("knapp", guete, 0); }

    /// Vor jedem Schritt: Federung spannen, Uhren, Schwung ausklingen lassen
    void Spannen(bool tief, float thr)
    {
        losSeit += DT; ruheKnapp -= DT; ruheDrift -= DT;
        if (boden) { if (tief) { spannung = Mathf.Min(1, spannung + DT / SPANNEN); warTief = true; } else { if (warTief && spannung > .3f) { gespannt = spannung; losSeit = 0; } /* nur im Augenblick des Loslassens, danach fällt die Spannung ab */ warTief = false; spannung = Mathf.MoveTowards(spannung, 0, DT * 12); if (spannung <= .3f) spannung = 0; } }
        bool auf = thr > .6f; gasSeit += DT; if (auf && !gasDrin) gasSeit = 0; if (auf) gasDrin = true; else if (thr < .35f) gasDrin = false;
        kick = Mathf.Max(0, kick - DT / (!boden || gas < .4f ? KICK_LUFT : KICK_DAUER * (1 + .6f * druckGuete))); /* hoch abgedrückt und dann sauber gelandet trägt am längsten */
        if (landeZeit > 0 && boden) { landeZeit -= DT; if (gasSeit <= 0) { float g = landeGuete * (1 - .5f * (1 - landeZeit / GAS_SPAET)); landeZeit = 0; Getroffen("landung", g, g); } }
    }
    /// 0…1: wie gut die Kante getroffen ist. Kein Zufall, nur der Zeitpunkt
    float Kante() => losSeit < DRUCK_SPAET ? Mathf.Lerp(.45f, 1, losSeit / DRUCK_SPAET) : losSeit <= DRUCK_FRUEH ? 1 : 1 - Weich(DRUCK_FRUEH, DRUCK_RAND, losSeit);

    /// Wo im Landehang setzt man auf, wenn man mit diesen Anteilen des Tempos abhebt? 0 = oben, 1 = unten
    float Anteil(Hindernis f, float quer1, float hoch1, float luft = 0)
    {
        float h = Mathf.Sqrt(vx * vx + vz * vz), ex = vx / h, ez = vz / h, hv1 = h * quer1, vy1 = vy * hoch1, w = 0, yy = y;
        for (int i = 0; i < 260; i++) { vy1 -= B.schwerkraft * DT; float k = 1 - .0015f * Mathf.Sqrt(hv1 * hv1 + vy1 * vy1) * DT; hv1 *= k; vy1 *= k; w += hv1 * DT; yy += vy1 * DT; if (vy1 < 0 && w > 3 && yy - luft <= Hoch(x + ex * w, z + ez * w)) break; }
        return (s + w - f.s - f.rampe - f.luecke) / f.hang;
    }
    /// 0 = gleich hinter der Landung muss man bremsen, 1 = dort ist Platz für mehr Tempo
    float Auslauf(Hindernis f)
    {
        float land = f.s + f.rampe + f.luecke + f.hang * .5f, frei = K((T.ecken[T.Index(land + 8)] / f.vKante - .95f) / .12f, 0, 1);
        if (frei > 0) foreach (var g in T.teile) if (g.max > 0 && g.s > f.s && g.s < land + 25) frei = Mathf.Min(frei, Auslauf(g)); /* steht dort schon der nächste Sprung, zählt dessen Platz */
        return frei;
    }
    /// Kleinster oder größter Faktor in [a, b], mit dem man noch bis ziel kommt (Anteil wächst mit dem Faktor)
    float Faktor(float a, float b, float ziel, System.Func<float, float> wo) { for (int i = 0; i < 9; i++) { float m = (a + b) * .5f; if (wo(m) < ziel) a = m; else b = m; } return (a + b) * .5f; }

    /// An der Kante: Abdruck und Scrub, danach teilt sich der Fahrer den Sprung nur so weit ein, dass er noch im Hang landet. Wo genau, macht das Tempo
    void Abspringen(Steuer e, float flach)
    {
        var f = lF is { max: > 0 } g && s >= g.s + g.rampe - 3 && !(T.frei && Mathf.Abs(Dreh(hd - T.pts[T.Index(s)].yaw)) > .8f) ? lF : null; /* rückwärts über den Tisch gelten andere Maße */
        float v = Mathf.Sqrt(vx * vx + vz * vz), druck = flach < .3f && losSeit < DRUCK_RAND && vy > .5f ? gespannt * Kante() : 0, platz = f == null ? 1 : Auslauf(f), bis = HANG_BIS * (.88f + .12f * platz); /* kommt gleich eine Kurve, landet er weiter oben */ scrubGuete = 0; druckGuete = druck; gespannt = 0;
        bool kurz = f != null && v > 5 && Anlaufhilfe > 0 && (gas >= .6f || !e.sim), hilft = kurz && gas >= .6f; /* zu kurz springt, wer das Gas wegnimmt, selbst · zu weit fangen die Beine an der Tastatur auch ohne Gas ab */
        if (druck > .05f) { vy += Mathf.Max(vy * DRUCK_HOCH, 1) * druck; bis = HANG_DRUCK * (.85f + .15f * platz); if (lF != null || vy > 3) Getroffen("abdruck", druck, druck * .7f); }
        else if (flach > .05f)
        {
            float q = 1 - (e.sim ? .17f : SCRUB_FLACH) * flach, schnell = 1 + .05f * flach * platz; vx *= schnell; vz *= schnell;
            if (hilft && !e.sim && Anteil(f, 1, q, .3f) < HANG_SCRUB) q = Faktor(q, 1, HANG_SCRUB, m => Anteil(f, 1, m, .3f)); /* mit 30 cm Luft über dem Tisch */ vy *= q; scrubGuete = flach; if (lF != null) Getroffen("scrub", flach, 0);
        }
        else if (ducken > .6f) vy *= .95f;
        if (!kurz) return;
        float spiel = T.frei || B.sprunghilfe ? .10f : .07f, wo = Anteil(f, 1, 1), neu = 1; if (druck > .05f) spiel = .10f;
        if (wo > bis && druck <= .05f) { float q = Mathf.Lerp(1, Faktor(.72f, 1, bis, m => Anteil(f, 1, m)), Anlaufhilfe); vy *= q; wo = Anteil(f, 1, 1); }
        if (wo > bis + .03f) { neu = Faktor(1 - spiel, 1, bis, m => Anteil(f, m, 1)); if (druck > .05f && Anteil(f, neu, 1) > bis + .03f) vy *= Mathf.Lerp(1, Faktor(.8f, 1, bis, m => Anteil(f, neu, m)), Anlaufhilfe); }
        else if (hilft && wo < (flach > .05f ? HANG_SCRUB - .05f : HANG_AB)) { float ziel = flach > .05f ? HANG_SCRUB : HANG_AB; neu = Faktor(1, 1 + spiel, ziel, m => Anteil(f, m, m)); }
        neu = Mathf.Lerp(1, neu, Anlaufhilfe); vx *= neu; vz *= neu; if (neu > 1) vy *= neu;
    }

    /// Im Anlieger trägt der Wall mehr, je mehr Druck sich aufgebaut hat
    float WallHalt => 1 + .26f * anDruck;

    /// Landung: Nase im Hang, weich aufgesetzt, nicht quer. Den Schub holt das Gas: im Flug zu, genau zur Landung auf
    void GutGelandet(float kopf, float yd, float auf, int daneben)
    {
        if (daneben != 0 || lT < .5f) return; float g = (1 - K((kopf - .05f) / .20f, 0, 1)) * (1 - K((auf - 6) / 6, 0, 1)) * (1 - K((yd - .12f) / .5f, 0, 1));
        if (aufstehen) { kick = Mathf.Max(kick, treffer * Mathf.Min(1, g + .3f)); return; }
        if (scrubGuete > .3f) g = Mathf.Min(1, g + .35f * scrubGuete); /* früher am Boden, früher am Gas */
        if (gasDrin) { g *= gasSeit <= GAS_FRUEH ? 1 : Mathf.Lerp(1, GAS_STEHT, K((gasSeit - GAS_FRUEH) / .24f, 0, 1)); Getroffen("landung", g, g); } else { landeGuete = g; landeZeit = GAS_SPAET; }
    }

    /// Jeder Schritt am Boden: Druck im Anlieger sammeln und am Ausgang entladen, Drift zählen. Gibt den Schub dazu zurück (m/s²)
    float Nachschub(int idx, bool auf, float top)
    {
        float k = idx >= 0 && auf ? T.pts[idx].k : 0, enge1 = Mathf.Abs(k); bool wall = enge1 > .022f && Mathf.Abs(Rivale.Quer(this)) < T.Halb(s) + 1.5f && (T.neigAnteil?[idx] ?? 1) > .6f;
        if (wall && tempo > 7)
        {
            var p = T.pts[idx]; float off = (x - p.x) * Mathf.Cos(p.yaw) - (z - p.z) * Mathf.Sin(p.yaw), aussen = -off * Mathf.Sign(k) / Mathf.Max(2, T.HalbBei(idx)), lehnt = K(Mathf.Abs(quer) / (B.grip * .8f), 0, 1);
            if (aufstehen) aussen = .2f + .5f * treffer; anWeg = Mathf.Min(1, anWeg + tempo * DT / 14);
            anDruck = Mathf.Clamp01(anDruck + DT * (K((aussen - .03f) / .17f, 0, 1) * lehnt * (.55f + .45f * gas) * 2.2f - (aussen < 0 ? .6f : .1f)));
        }
        else if (anDruck > 0)
        {   // Ausgang: Wer jetzt am Gas ist, den schleudert der Wall heraus
            if (gas > .7f && enge1 < .012f) { float g = T.lat[T.Zelle(x, z)] < T.Halb(s) + 1 ? anDruck * anWeg : 0; anDruck = anWeg = 0; if (g > .15f) Getroffen("anlieger", g, g * .9f); } else if ((anDruck -= DT * 1.6f) <= 0) anDruck = anWeg = 0;
        }
        if (!aufstehen)
        {
            if (schlupf > .19f && tempo > 8 && gas > .35f) { driftZeit += DT; driftWeit = Mathf.Max(driftWeit, schlupf); }
            else if (driftZeit > 0 && schlupf < .11f) { float g = K((driftZeit - .3f) / .9f, 0, 1) * K(driftWeit / .5f, 0, 1); if (g > .25f && wackeln <= 0 && ruheDrift <= 0) { ruheDrift = 1.5f; Getroffen("drift", g, g * .45f); } driftZeit = driftWeit = 0; }
        }
        float platz = idx < 0 ? 1 : K((T.ecken[T.Index(s + tempo * .7f)] * 1.04f - tempo) / 2, 0, 1); /* vor einer engen Kurve hebt er sich den Schwung für den Ausgang auf, und vor einem Sprung mit wenig Auslauf */
        if (kick > 0) foreach (var f in T.teile) if (f.max > 0 && f.s > s - 1 && f.s < s + 55 && Auslauf(f) < 1) platz *= K((f.v0 * (1 + MEHR_ANLAUF * Auslauf(f)) - tempo) / 2, 0, 1);
        return kick <= 0 || gas < .4f ? 0 : KICK_SCHUB * kick * platz * K((top * (1 + KICK_SPITZE * kick) - tempo) / 3, 0, 1) * Mathf.Min(1, last * 1.5f);
    }
}
