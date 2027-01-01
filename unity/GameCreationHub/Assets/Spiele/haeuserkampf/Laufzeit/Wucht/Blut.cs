using Kampf;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Brett = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“
using Random = UnityEngine.Random;

/// Blut an Wand, Boden und Sicht, Lachen unter Toten. Hört nur auf Lage und Leid, greift nicht ins Spiel ein.
/// Alles aus festen Vorräten: höchstens 234 Aufkleber, mit den Einschusslöchern (116) also 350 von 512, die HDRP zeichnet
public class Blut : WuchtTeil
{
    const int SPRITZER = 64, TROPFEN = 84, SCHLEIFEN = 36, PFUETZEN = 40, LACHEN = 24, RINNSALE = 10, BLUTER = 20, SPAETER = 24;

    struct Spaeter { public bool an; public float zeit, breit, hoch, deckung; public BlutBild.Art art; public Vector3 p, n, oben; }
    struct Rinnsal { public DecalProjector d; public Vector3 oben, n; public float zeit, dauer, breit, hoch; }
    /// Verwundeter, der beim Gehen oder Kriechen eine Spur zieht
    struct Bluter { public Gegner g; public Transform teil; public Vector3 lokal, letzter; public float menge, schritt, warte, steht; public bool liegt; }
    struct Lache
    {
        public bool an, liegt; public Gegner g; public Transform teil; public Vector3 lokal, letzter, mitte, n, hang;
        public float alter, ziel, grenze, dauer, lang, naechst, groesse; public DecalProjector d; public Material m; public int folge;
    }

    readonly Spaeter[] spaeter = new Spaeter[SPAETER];
    readonly Rinnsal[] rinnsale = new Rinnsal[RINNSALE];
    readonly Bluter[] bluter = new Bluter[BLUTER];
    readonly Lache[] lachen = new Lache[LACHEN];
    readonly Material[] lachenStoffe = new Material[PFUETZEN];
    BlutVorrat spritzer, tropfen, schleifen, pfuetzen, laeufe;
    BlutSicht sicht;
    int spaeterNr, rinnsalNr, bluterNr, stoffNr;
    bool bereit;

    public override void Beginne()
    {
        var w = Wirkung.Eins;
        // Ohne die gebaute Vorlage gibt es keinen Blut-Aufkleber zum Kopieren
        if (w.loch == null || w.loch.Length <= (int)Grund.Mensch || !w.loch[(int)Grund.Mensch]) { enabled = false; return; }
        BlutStoffe.Beginne();
        var o = new GameObject("Blut").transform;
        o.SetParent(transform, false);
        spritzer = new BlutVorrat(o, "Spritzer", SPRITZER, 50);
        tropfen = new BlutVorrat(o, "Tropfen", TROPFEN, 25);
        schleifen = new BlutVorrat(o, "Schleifspur", SCHLEIFEN, 35);
        pfuetzen = new BlutVorrat(o, "Lache", PFUETZEN, 70);
        laeufe = new BlutVorrat(o, "Rinnsal", RINNSALE, 25);
        sicht = gameObject.AddComponent<BlutSicht>();
        Brett.Getroffen += Getroffen;
        Brett.Getoetet += Getoetet;
        Leid.Gewechselt += Gewechselt;
    }
    void OnDestroy()
    {
        Brett.Getroffen -= Getroffen;
        Brett.Getoetet -= Getoetet;
        Leid.Gewechselt -= Gewechselt;
        foreach (var m in lachenStoffe) if (m) Destroy(m);
    }

    static float Z(float a, float b) => Random.Range(a, b);

    // ---------- Ereignisse ----------
    void Getroffen(Gegner g, Treffer t)
    {
        if (t.zone == Zone.Schild || t.schaden <= 0) return;
        var auge = wucht.kamera ? wucht.kamera.transform.position : t.ort;
        if ((auge - t.ort).sqrMagnitude > 90 * 90) return;
        var r = t.richtung.sqrMagnitude > .01f ? t.richtung.normalized : -g.transform.forward;
        if (t.explosion) { Umkreis(t.ort); return; }
        WaffenWerte w = null;
        KampfDaten.Waffen?.TryGetValue(t.waffe ?? "", out w);
        float stark = w == null ? 1 : Mathf.Clamp(Mathf.Sqrt(w.dmg * Mathf.Max(1, w.pellets) / 35), .75f, 1.6f);
        float weg = Brett.spieler != null ? Vector3.Distance(Brett.spieler.Auge, t.ort) : 99;
        bool nah = t.von == Seite.Spieler && weg < 2 && Vector3.Dot(t.ort - Brett.spieler.Auge, r) > 0;
        if (nah) stark *= 1.12f;

        Nebel(t.ort, r, t.zone, stark, nah);
        Dahinter(t.ort, r, t.zone, stark);
        if (nah && !wucht.kaempfer.Bildkamera) sicht.Spritz(Mathf.RoundToInt((t.zone == Zone.Kopf ? 6 : t.zone == Zone.Rumpf ? 3.4f : 1.6f) * stark * (1 - weg * .3f)));
        // Den kleinen Spritzer, den Wirkung selbst setzt, auch abwechseln
        if (bereit) Wirkung.Eins.loch[(int)Grund.Mensch] = BlutStoffe.Hol(BlutBild.Art.Fein);
    }

    void Getoetet(Gegner g, Treffer t)
    {
        Vergiss(g);
        Lege(g, t, t.explosion ? .55f : t.zone switch { Zone.Kopf => .62f, Zone.Rumpf => .52f, Zone.Bein => .46f, _ => .3f }, t.zone == Zone.Kopf ? 14 : 24);
    }

    void Gewechselt(Gegner g, Leidstand s, Treffer t)
    {
        if (!g || s is Leidstand.Heil) return;
        if (s == Leidstand.Tot) { Vergiss(g); return; } // die Lache beginnt mit Lage.Getoetet
        int i = System.Array.FindIndex(bluter, b => b.g == g);
        if (i < 0)
        {
            if (s == Leidstand.Ergeben) return; // gibt auf, ohne getroffen zu sein
            i = bluterNr = (bluterNr + 1) % BLUTER;
            var teil = Teil(g, t, out var lokal);
            bluter[i] = new Bluter { g = g, teil = teil, lokal = lokal, letzter = teil.TransformPoint(lokal), menge = t.zone == Zone.Arm ? .7f : 1, schritt = .4f };
        }
        bluter[i].liegt = s == Leidstand.AmBoden;
        bluter[i].warte = s == Leidstand.AmBoden ? 1.4f : .2f; // erst fallen lassen
        if (s == Leidstand.AmBoden) Lege(g, t, t.zone == Zone.Arm ? .24f : .38f, 34);
    }
    void Vergiss(Gegner g) { for (int i = 0; i < BLUTER; i++) if (bluter[i].g == g) bluter[i] = default; }

    /// Das getroffene Körperteil: Lache und Spur gehen von der Wunde aus, nicht von der Mitte der Figur
    static Transform Teil(Gegner g, in Treffer t, out Vector3 lokal)
    {
        if (g.koerper is Figur.Mensch { teile: not null } m)
        {
            Rigidbody nah = null;
            float best = 1e9f;
            for (int i = 0; i < m.teile.Length; i++)
            {
                var k = m.teile[i];
                if (!k) continue;
                float a = (k.worldCenterOfMass - t.ort).sqrMagnitude;
                var rolle = i < m.rollen.Length ? m.rollen[i] : Figur.Knochenrolle.Rumpf;
                if (t.zone switch { Zone.Kopf => rolle == Figur.Knochenrolle.Kopf, Zone.Arm => rolle == Figur.Knochenrolle.Arm, Zone.Bein => rolle == Figur.Knochenrolle.Bein, _ => rolle == Figur.Knochenrolle.Rumpf }) a *= .25f;
                if (a < best) { best = a; nah = k; }
            }
            if (nah)
            {
                var ort = (nah.worldCenterOfMass - t.ort).sqrMagnitude < .09f ? t.ort : nah.worldCenterOfMass;
                lokal = nah.transform.InverseTransformPoint(ort);
                return nah.transform;
            }
        }
        lokal = Vector3.up * .3f;
        return g.transform;
    }

    // ---------- Treffer ----------
    /// Kurzer feiner Nebel in Schussrichtung und Tropfen, die der Schwerkraft folgen. Keine Fontäne
    void Nebel(Vector3 p, Vector3 r, Zone zone, float stark, bool nah)
    {
        var w = Wirkung.Eins;
        if (!w.staub || !w.splitter) return;
        var aus = p + r * (zone == Zone.Kopf ? .16f : zone == Zone.Rumpf ? .22f : .1f);
        int n = Mathf.RoundToInt((zone == Zone.Kopf ? 7 : zone == Zone.Rumpf ? 4 : 2) * stark);
        for (int i = 0; i < n; i++)
            Stoss(w.staub, aus, r * Z(.8f, 4.2f) + Random.insideUnitSphere * .55f, Z(.035f, .08f), Z(.22f, .5f), new Color(.24f, .018f, .014f), Z(.4f, .7f));
        n = Mathf.RoundToInt((zone == Zone.Kopf ? 15 : zone == Zone.Rumpf ? 8 : 5) * stark);
        for (int i = 0; i < n; i++)
            Stoss(w.splitter, aus, r * Z(1, 5.5f) + Random.insideUnitSphere * 1.1f + Vector3.up * Z(0, .9f), Z(.0035f, .0085f), Z(.45f, .8f), new Color(.15f, .008f, .006f), 1);
        // Nahschuss: ein wenig kommt zurück
        if (nah) for (int i = 0; i < (zone == Zone.Kopf ? 5 : 2); i++) Stoss(w.splitter, p, -r * Z(.6f, 2) + Random.insideUnitSphere * .8f, Z(.003f, .006f), .5f, new Color(.15f, .008f, .006f), 1);
    }
    static void Stoss(ParticleSystem s, Vector3 p, Vector3 v, float gross, float dauer, Color c, float deck)
    {
        c.a = deck;
        s.Emit(new ParticleSystem.EmitParams { position = p, velocity = v, startSize = gross, startLifetime = dauer, startColor = c, applyShapeToPosition = false }, 1);
    }

    /// Was hinter dem Getroffenen ankommt: dicht und klein nahe der Wand, breit und dünn weiter weg, langgezogen bei schrägem Auftreffen
    void Dahinter(Vector3 p, Vector3 r, Zone zone, float stark)
    {
        float weite = zone == Zone.Kopf ? 4 : zone == Zone.Rumpf ? 3 : 1.8f, grund = zone == Zone.Kopf ? .8f : zone == Zone.Rumpf ? .55f : .34f;
        bool wand = false;
        if (Physics.Raycast(p, r + Vector3.down * .08f, out var h, weite, Ebene.WELT, QueryTriggerInteraction.Ignore))
        {
            wand = true;
            float fern = h.distance / weite, s = grund * stark * (.7f + .75f * fern) * Z(.85f, 1.15f), deck = Mathf.Lerp(1, .6f, fern), schraeg = -Vector3.Dot(r, h.normal);
            bool dicht = zone == Zone.Kopf && h.distance < 2.2f || stark > 1.3f && h.distance < 1.3f || zone == Zone.Rumpf && h.distance < .7f;
            float zeit = h.distance / 14;
            if (schraeg < .55f) Werfe(h.point, h.normal, r, s * .8f, s * Mathf.Clamp(.7f / Mathf.Max(.2f, schraeg), 1.1f, 2), deck, zeit);
            else
            {
                Warte(dicht ? BlutBild.Art.Kern : BlutBild.Art.Fein, h.point, h.normal, Random.onUnitSphere, s, s, deck, zeit);
                if (dicht && Mathf.Abs(h.normal.y) < .35f) Rinne(h.point, h.normal, s, stark);
            }
        }
        // Der Rest fliegt im Bogen weiter und fällt auf den Boden dahinter
        if (zone is not (Zone.Kopf or Zone.Rumpf) && Random.value < .5f) return;
        var flach = new Vector3(r.x, 0, r.z);
        if (flach.sqrMagnitude < .05f) return;
        flach.Normalize();
        float raus = Mathf.Min(wand ? h.distance * .5f : 9, Z(.5f, 1.1f));
        if (!Boden(p + flach * raus, 2.6f, out var b)) return;
        float gr = grund * stark * Z(.9f, 1.25f), fall = Mathf.Sqrt(2 * Mathf.Max(.05f, p.y - b.point.y) / 9.81f);
        if (wand && h.distance < 1.2f) Warte(BlutBild.Art.Tropfen, b.point, b.normal, Random.onUnitSphere, gr * .7f, gr * .7f, .9f, fall);
        else Werfe(b.point, b.normal, flach, gr, gr * Z(1.5f, 2.1f), .9f, fall);
    }
    /// Fächer in Flugrichtung; sein Ursprung sitzt bei 12 % der Bildhöhe
    void Werfe(Vector3 p, Vector3 n, Vector3 r, float breit, float hoch, float deck, float zeit)
    {
        var oben = Vector3.ProjectOnPlane(r, n).normalized;
        Warte(BlutBild.Art.Wurf, p + oben * (hoch * .38f), n, oben, breit, hoch, deck, zeit);
    }
    /// Explosion: kein Muster aus einer Richtung, nur Flecken ringsum am Boden
    void Umkreis(Vector3 p)
    {
        if (Boden(p, 2.5f, out var b)) Warte(BlutBild.Art.Fein, b.point, b.normal, Random.onUnitSphere, 1.3f, 1.3f, .9f, .2f);
        for (int i = 0; i < 4; i++)
        {
            var d = Quaternion.Euler(0, i * 90 + Z(0, 70), 0) * Vector3.forward * Z(.5f, 1.7f);
            if (!Physics.Linecast(p, p + d, Ebene.WELT, QueryTriggerInteraction.Ignore) && Boden(p + d, 2.5f, out b)) Warte(BlutBild.Art.Tropfen, b.point, b.normal, Random.onUnitSphere, Z(.25f, .5f), Z(.25f, .5f), .9f, Z(.3f, .6f));
        }
    }
    static bool Boden(Vector3 p, float weit, out RaycastHit h) => Physics.Raycast(p + Vector3.up * .1f, Vector3.down, out h, weit, Ebene.WELT, QueryTriggerInteraction.Ignore) && h.normal.y > .5f;

    void Warte(BlutBild.Art art, Vector3 p, Vector3 n, Vector3 oben, float breit, float hoch, float deck, float zeit)
        => spaeter[spaeterNr = (spaeterNr + 1) % SPAETER] = new Spaeter { an = true, art = art, p = p, n = n, oben = oben, breit = breit, hoch = hoch, deckung = deck, zeit = zeit };

    /// Vom dichten Fleck an der Wand rinnt es herab
    void Rinne(Vector3 p, Vector3 n, float s, float stark)
    {
        if (!bereit) return;
        var m = BlutStoffe.Hol(BlutBild.Art.Lauf);
        float hoch = Z(.4f, .8f) * Mathf.Min(1.3f, stark);
        // nicht über den Boden hinaus
        if (Boden(p + n * .05f, 2, out var b)) hoch = Mathf.Min(hoch, p.y - b.point.y);
        if (hoch < .15f) return;
        rinnsale[rinnsalNr = (rinnsalNr + 1) % RINNSALE] = new Rinnsal { d = laeufe.Setze(m, p, n, Vector3.up, s * .5f, .01f, 0, .05f), oben = p - Vector3.up * (s * .03f), n = n, breit = Mathf.Min(.5f, s * .5f), hoch = hoch, dauer = Z(7, 13), zeit = -.35f };
    }

    // ---------- Lachen ----------
    void Lege(Gegner g, in Treffer t, float ziel, float dauer)
    {
        for (int i = 0; i < LACHEN; i++)
        {   // lag er schon und blutet, wird dieselbe Lache größer
            if (!lachen[i].an || lachen[i].g != g) continue;
            lachen[i].ziel = Mathf.Max(lachen[i].ziel, lachen[i].liegt ? Mathf.Min(ziel, lachen[i].grenze) : ziel);
            lachen[i].dauer = Mathf.Min(lachen[i].dauer, dauer);
            return;
        }
        var teil = Teil(g, t, out var lokal);
        Neue(new Lache { an = true, g = g, teil = teil, lokal = lokal, letzter = teil.TransformPoint(lokal), ziel = ziel * Z(.85f, 1.15f), dauer = dauer });
    }
    void Neue(in Lache l)
    {
        // freier Platz, sonst die älteste: Die hört dann nur auf zu wachsen
        int platz = 0;
        for (int i = 0; i < LACHEN; i++)
        {
            if (!lachen[i].an) { platz = i; break; }
            if (lachen[i].alter > lachen[platz].alter) platz = i;
        }
        lachen[platz] = l;
    }

    void Lachen(float dt)
    {
        for (int i = 0; i < LACHEN; i++)
        {
            ref var l = ref lachen[i];
            if (!l.an) continue;
            l.alter += dt;
            if ((l.naechst -= dt) > 0) continue;
            float takt = l.liegt ? l.alter < 40 ? .08f : .5f : .15f;
            l.naechst = takt;
            bool da = l.teil;
            var wo = da ? l.teil.TransformPoint(l.lokal) : l.letzter;
            if (!l.liegt)
            {
                float v = (wo - l.letzter).magnitude / takt;
                l.letzter = wo;
                if (!da || l.alter > 8) { l.an = false; continue; }
                // warten, bis er liegt; die Wunde muss am Boden sein
                if (!bereit || l.alter < .7f || v > .35f && l.alter < 4) continue;
                if (!Boden(wo, l.alter < 3 ? .65f : 1.3f, out var b)) continue;
                Breite(ref l, b);
                continue;
            }
            if (!l.d) { l.an = false; continue; }
            // Weggekrochen oder fortgeschleudert: Diese Lache ist fertig, am neuen Ort beginnt eine kleinere
            if (da && l.g && l.folge < 2 && new Vector2(wo.x - l.letzter.x, wo.z - l.letzter.z).sqrMagnitude > .55f * .55f)
            {
                var rest = new Lache { an = true, g = l.g, teil = l.teil, lokal = l.lokal, letzter = wo, ziel = l.ziel * .7f, dauer = l.dauer, folge = l.folge + 1 };
                l.ziel = l.groesse; // bleibt, wie sie ist, und trocknet weiter
                l.g = null;
                l.teil = null;
                Neue(rest);
                continue;
            }
            Wachse(ref l, takt);
            if (l.alter > 150) l.an = false; // trocken, bleibt liegen
        }
    }

    /// Platz suchen: weg von der Wand, damit sie nicht in den Nachbarraum reicht, und mit dem Gefälle
    void Breite(ref Lache l, RaycastHit b)
    {
        var p = b.point;
        Vector3 schub = Vector3.zero, n = b.normal;
        float weit = l.ziel * 1.2f, eng = weit;
        for (int k = 0; k < 8; k++)
        {
            var d = Vector3.ProjectOnPlane(Quaternion.Euler(0, k * 45, 0) * Vector3.forward, b.normal).normalized;
            float frei = Physics.Raycast(p + b.normal * .12f, d, out var h, weit, Ebene.WELT, QueryTriggerInteraction.Ignore) ? h.distance : weit;
            schub += d * (frei - weit);
            if (k % 2 == 0 && Boden(p + d * Mathf.Min(.3f, frei * .8f), .3f, out var s) && s.normal.y > .9f) n += s.normal;
        }
        schub = Vector3.ClampMagnitude(schub * .3f, l.ziel * .6f);
        p += schub;
        for (int k = 0; k < 8; k++)
        {
            var d = Vector3.ProjectOnPlane(Quaternion.Euler(0, k * 45, 0) * Vector3.forward, b.normal).normalized;
            if (Physics.Raycast(p + b.normal * .12f, d, out var h, weit, Ebene.WELT, QueryTriggerInteraction.Ignore)) eng = Mathf.Min(eng, h.distance);
        }
        l.grenze = Mathf.Clamp(eng * 1.1f, .16f, .8f);
        l.ziel = Mathf.Min(l.ziel, l.grenze);
        l.n = n.normalized;
        var hang = Vector3.ProjectOnPlane(Vector3.down, l.n);
        float grad = Mathf.Asin(Mathf.Clamp01(hang.magnitude)) * Mathf.Rad2Deg;
        l.hang = grad > 1 ? hang.normalized : Vector3.ProjectOnPlane(Random.onUnitSphere, l.n).normalized;
        // auf schrägem Boden läuft sie bergab in die Länge
        l.lang = grad > 1 ? 1.1f + Mathf.Min(1.2f, (grad - 1) * .13f) : Z(1, 1.25f);
        l.mitte = p;
        // letzter = Wunde beim Hinlegen: von dort misst Lachen, ob er weggekrochen ist
        l.liegt = true;
        l.alter = 0;
        stoffNr = (stoffNr + 1) % PFUETZEN;
        if (!lachenStoffe[stoffNr]) lachenStoffe[stoffNr] = BlutStoffe.Lache(stoffNr);
        l.m = lachenStoffe[stoffNr];
        l.d = pfuetzen.Setze(l.m, p, l.n, l.hang, .05f, .05f, 1, .12f);
        // Aufkleber und Stoff laufen im selben Ring: Wer sie vorher hatte, darf sie nicht mehr verändern
        for (int i = 0; i < LACHEN; i++) if (lachen[i].liegt && lachen[i].d == l.d && lachen[i].mitte != l.mitte) lachen[i].an = false;
        Wachse(ref l, .5f);
    }

    void Wachse(ref Lache l, float dt)
    {
        // schnell am Anfang, dann immer langsamer
        float r = Mathf.Max(l.groesse, Mathf.Max(.05f, l.ziel * Mathf.Sqrt(1 - Mathf.Exp(-l.alter / l.dauer))));
        r = Mathf.Min(r, l.groesse + .1f * dt); // stirbt ein Verwundeter, springt sie nicht
        if (r - l.groesse > .0015f)
        {
            l.groesse = r;
            float s = 2 * r / BlutBild.FUELLUNG;
            l.d.size = new Vector3(s, s * l.lang, .12f);
            l.d.transform.position = l.mitte + l.n * .025f + l.hang * (r * (l.lang - 1) * .7f);
        }
        BlutStoffe.Altere(l.m, Mathf.Clamp01((l.alter - 6) / 130));
    }

    // ---------- Spur der Verwundeten ----------
    void Spuren(float dt)
    {
        for (int i = 0; i < BLUTER; i++)
        {
            ref var b = ref bluter[i];
            if (b.menge <= 0 || !b.g || !b.teil) continue;
            if ((b.warte -= dt) > 0) { b.letzter = b.teil.TransformPoint(b.lokal); continue; }
            var wo = b.teil.TransformPoint(b.lokal);
            var weg = new Vector3(wo.x - b.letzter.x, 0, wo.z - b.letzter.z);
            float l = weg.magnitude;
            b.steht += dt;
            if (b.liegt)
            {
                if (l < .24f) continue;
                if (Boden(wo, .55f, out var u) && Mathf.Abs(wo.y - b.letzter.y) < .4f)
                {
                    schleifen.Setze(BlutStoffe.Hol(BlutBild.Art.Schleif), u.point - weg * .5f, u.normal, weg, Z(.24f, .34f), l * 1.75f, Mathf.Clamp01(.35f + b.menge * .6f));
                    b.menge -= .035f;
                }
                b.letzter = wo;
                continue;
            }
            // Wer steht, tropft auf eine Stelle, wer geht, zieht eine Spur
            if (l < b.schritt && b.steht < 2.2f) continue;
            if (Boden(wo + new Vector3(Z(-.07f, .07f), 0, Z(-.07f, .07f)), 2.2f, out var h))
            {
                float s = Z(.14f, .32f) * (.6f + .4f * b.menge);
                tropfen.Setze(BlutStoffe.Hol(BlutBild.Art.Tropfen), h.point, h.normal, Random.onUnitSphere, s, s, .95f);
                b.menge -= .022f;
            }
            b.letzter = wo;
            b.steht = 0;
            b.schritt = Z(.25f, .6f) / Mathf.Max(.35f, b.menge);
        }
    }

    void LateUpdate()
    {
        // Der Stoff kommt aus der Szene-Vorlage, ehe loch[] durch eigene Bilder ersetzt wird
        if (!bereit) bereit = BlutStoffe.Weiter(Wirkung.Eins.loch[(int)Grund.Mensch]);
        float dt = Time.deltaTime;
        if (dt <= 0) return;
        for (int i = 0; i < SPAETER; i++)
        {
            ref var s = ref spaeter[i];
            if (!s.an || (s.zeit -= dt) > 0) continue;
            s.an = false;
            // Solange noch gerechnet wird, springt der eingebaute Aufkleber ein
            var m = BlutStoffe.Hol(s.art) ?? Wirkung.Eins.loch[(int)Grund.Mensch];
            (s.art == BlutBild.Art.Tropfen ? tropfen : spritzer).Setze(m, s.p, s.n, s.oben, s.breit, s.hoch, s.deckung, s.n.y > .5f ? .1f : .05f); // dünn an der Wand: Türen sollen es nicht auch hinten zeigen
        }
        for (int i = 0; i < RINNSALE; i++)
        {
            ref var r = ref rinnsale[i];
            if (!r.d || r.zeit >= r.dauer) continue;
            r.zeit += dt;
            if (r.zeit <= 0) continue;
            // Der Aufkleber wird von der Oberkante her aufgedeckt: Die Rinnsale laufen, statt sich zu dehnen
            float u = 1 - r.zeit / r.dauer;
            u = Mathf.Clamp(1 - u * u * u, .02f, 1);
            r.d.size = new Vector3(r.breit, r.hoch * u, .05f);
            r.d.uvScale = new Vector2(1, u);
            r.d.uvBias = new Vector2(0, 1 - u);
            r.d.transform.position = r.oben - Vector3.up * (r.hoch * u / 2) + r.n * .025f;
            r.d.fadeFactor = 1;
        }
        Lachen(dt);
        if (bereit) Spuren(dt);
        spritzer.Verblasse(dt);
        tropfen.Verblasse(dt);
        schleifen.Verblasse(dt);
        pfuetzen.Verblasse(dt);
    }
}
