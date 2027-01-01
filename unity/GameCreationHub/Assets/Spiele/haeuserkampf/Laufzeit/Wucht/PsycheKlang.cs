using System;
using Basis.Ton;

/// Was der Spieler im eigenen Kopf hört: Die Welt wird dumpf, dazu Ohrenpfeifen, Atem, Herzschlag und ein ferner Widerhall.
/// Rein gerechnet, ohne Unity-Aufrufe und ohne neuen Speicher im Audio-Faden. Die Zielwerte setzt Psyche je Bild, geglättet wird hier
public sealed class PsycheKlang
{
    /// Welt: 0 = klar … 1 = wie unter Wasser · wie viel von ihr fehlt (0…1)
    public volatile float dumpf, leise;
    /// Eigene Klänge, je 0…1; muehe = wie schwer der Atem geht, zittern = wie unruhig
    public volatile float pfeifen, atem, muehe, zittern, herz;
    /// Herzschläge je Minute · Lautstärke aus dem Menü (der Filter am Zuhörer liegt hinter ihr)
    public volatile float puls = 70, laut = 1;

    const float TAU = 6.2831853f, ATEM = .5f, HERZ = .24f, PFEIFEN = .010f, HALL = .24f;
    readonly float dt, kGlatt;
    readonly int kurz, lang;
    readonly float[] hallL, hallR;
    readonly float[] tief1 = new float[8], tief2 = new float[8];
    AtemKlang lunge;
    volatile AtemKlang neueLunge;
    volatile int ruf; // 1 … n: neuer Widerhall, 0 = keiner wartet
    volatile float rufSeite;
    float gDumpf, gLeise, gPfeif, gAtem, gMuehe, gZittern, gHerz, gLaut;
    float phPfeif, phPfeif2, phZittern, phHerz, phStimme, phSchlag, tSchlag = 9, tStimme = 99, hoehe = 1, seite, schlagHz;
    Band mund1, mund2;
    float stimmTief;
    int ort;
    uint wuerfel = 88172645;
    bool zweiter;

    struct Band
    {
        float a1, a2, b0, x1, x2, y1, y2;
        public Band(float hz, float q, float rate)
        {
            float w = TAU * hz / rate, al = (float)Math.Sin(w) / (2 * q), a0 = 1 + al;
            b0 = al / a0; a1 = -2 * (float)Math.Cos(w) / a0; a2 = (1 - al) / a0; x1 = x2 = y1 = y2 = 0;
        }
        public float Durch(float x)
        {
            float y = b0 * (x - x2) - a1 * y1 - a2 * y2;
            x2 = x1; x1 = x; y2 = y1; y1 = y;
            return y;
        }
    }

    public PsycheKlang(float rate)
    {
        dt = 1 / rate;
        kGlatt = 1 - (float)Math.Exp(-dt / .025f);
        kurz = (int)(.087f * rate); lang = (int)(.131f * rate);
        hallL = new float[kurz]; hallR = new float[lang];
        lunge = new AtemKlang(rate, 5);
        mund1 = new Band(720, 5, rate); mund2 = new Band(1180, 7, rate);
        this.rate = rate;
    }
    readonly float rate;

    /// Der Atem setzt mit einem frischen Zug ein (nach dem Loch). Vom Hauptfaden
    public void Luftholen(int saat) => neueLunge = new AtemKlang(rate, saat);
    /// Ferner, gedämpfter Schrei. art ab 0 ändert die Stimme, seite −1 … 1. Vom Hauptfaden
    public void Widerhall(int art, float vonSeite) { rufSeite = vonSeite; ruf = art + 1; }

    public void Rechne(float[] d, int kanaele)
    {
        int n = d.Length / kanaele, kan = Math.Min(kanaele, 8);
        if (neueLunge is { } l) { lunge = l; neueLunge = null; }
        if (ruf != 0)
        {
            hoehe = 1 + .13f * ((ruf - 1) % 3 - 1); seite = rufSeite; ruf = 0;
            tStimme = 0; phStimme = 0;
        }
        float zDumpf = dumpf, zLeise = leise, zPfeif = pfeifen, zAtem = atem, zMuehe = muehe, zZittern = zittern, zHerz = herz, zLaut = laut;
        float takt = puls / 60 * dt;
        // Grenzfrequenz einmal je Block, der Übergang darin ist linear
        float kVon = Grenze(gDumpf), gEnde = zDumpf + (gDumpf - zDumpf) * (float)Math.Exp(-n * dt / .025f), kSchritt = (Grenze(gEnde) - kVon) / Math.Max(1, n), kTief = kVon;
        for (int i = 0, p = 0; i < n; i++, p += kanaele)
        {
            gDumpf += (zDumpf - gDumpf) * kGlatt; gLeise += (zLeise - gLeise) * kGlatt; gPfeif += (zPfeif - gPfeif) * kGlatt; gAtem += (zAtem - gAtem) * kGlatt;
            gMuehe += (zMuehe - gMuehe) * kGlatt; gZittern += (zZittern - gZittern) * kGlatt; gHerz += (zHerz - gHerz) * kGlatt; gLaut += (zLaut - gLaut) * kGlatt;
            kTief += kSchritt;
            // ---------- eigener Kopf ----------
            float kopf = 0;
            if (gPfeif > .001f)
            {
                phPfeif += TAU * 5870 * dt; if (phPfeif > TAU) phPfeif -= TAU;
                phPfeif2 += TAU * 5883 * dt; if (phPfeif2 > TAU) phPfeif2 -= TAU;
                kopf += ((float)Math.Sin(phPfeif) + .5f * (float)Math.Sin(phPfeif2)) * PFEIFEN * gPfeif;
            }
            if (gAtem > .001f)
            {
                phZittern += TAU * 5.3f * dt; if (phZittern > TAU) phZittern -= TAU;
                kopf += lunge.Naechster(gMuehe, true) * ATEM * gAtem * (1 - .38f * gZittern * (.5f + .5f * (float)Math.Sin(phZittern)));
            }
            if (gHerz > .001f) kopf += Herzschlag(takt) * HERZ * gHerz;
            float links = kopf, rechts = kopf;
            if (tStimme < 5) Fern(ref links, ref rechts);
            // ---------- Welt ----------
            float misch = Math.Min(1, gDumpf * 4), pegel = 1 - gLeise;
            for (int c = 0; c < kan; c++)
            {
                float x = d[p + c];
                tief1[c] += (x - tief1[c]) * kTief + 1e-18f; tief2[c] += (tief1[c] - tief2[c]) * kTief;
                d[p + c] = (x + (tief2[c] - x) * misch) * pegel + (c == 0 ? links : c == 1 ? rechts : 0) * gLaut;
            }
        }
    }
    /// 16 kHz … 420 Hz
    float Grenze(float w) => 1 - (float)Math.Exp(-TAU * 16000 * Math.Exp(-3.64 * w) * dt);

    /// Zwei dumpfe Schläge, der zweite leiser; der Oberton macht sie auch auf kleinen Lautsprechern hörbar
    float Herzschlag(float takt)
    {
        phHerz += takt;
        if (phHerz >= 1) { phHerz -= 1; zweiter = false; tSchlag = 0; phSchlag = 0; schlagHz = 58; }
        if (!zweiter && phHerz > .31f) { zweiter = true; tSchlag = 0; phSchlag = 0; schlagHz = 70; }
        if (tSchlag > .4f) return 0;
        tSchlag += dt;
        phSchlag += TAU * (schlagHz - 60 * Math.Min(.25f, tSchlag)) * dt;
        float h = Math.Min(1, tSchlag / .008f) * (float)Math.Exp(-tSchlag / .07f);
        return ((float)Math.Sin(phSchlag) + .35f * (float)Math.Sin(2 * phSchlag)) * h * (zweiter ? .6f : 1);
    }

    /// Ein Schrei, wie man ihn im Gedächtnis behält: weit weg, ohne Höhen, mit langem Nachhall. Kommt weich, erschreckt nicht
    void Fern(ref float links, ref float rechts)
    {
        const float DAUER = 1.15f;
        tStimme += dt;
        float roh = 0;
        if (tStimme < DAUER)
        {
            wuerfel ^= wuerfel << 13; wuerfel ^= wuerfel >> 17; wuerfel ^= wuerfel << 5;
            float r = (int)wuerfel * (1f / 2147483648f), q = tStimme / DAUER;
            // steigt kurz an, bricht dann weg; die Stimme flattert
            float hz = hoehe * (q < .25f ? 250 + 340 * q : 335 - 190 * (q - .25f)) * (1 + .025f * (float)Math.Sin(tStimme * 41) + .02f * r);
            phStimme += hz * dt; if (phStimme > 1) phStimme -= 1;
            float h = (float)Math.Sin(Math.PI * Math.Sqrt(q)); h *= h;
            float quelle = (1 - 2 * phStimme) + .25f * r;
            roh = (mund1.Durch(quelle) + .6f * mund2.Durch(quelle)) * h;
        }
        stimmTief += (roh - stimmTief) * (1 - (float)Math.Exp(-TAU * 750 * dt));
        ort = (ort + 1) % (kurz * lang);
        int a = ort % kurz, b = ort % lang;
        float hl = hallL[a], hr = hallR[b], aus = Math.Min(1, (5 - tStimme) * 2);
        hallL[a] = stimmTief * .6f + hr * .66f; hallR[b] = stimmTief * .6f + hl * .66f;
        links += (hl + .3f * stimmTief) * HALL * aus * (1 - .6f * Math.Max(0, seite)); rechts += (hr + .3f * stimmTief) * HALL * aus * (1 + .6f * Math.Min(0, seite));
        if (tStimme >= 5) { Array.Clear(hallL, 0, kurz); Array.Clear(hallR, 0, lang); stimmTief = 0; }
    }
}
