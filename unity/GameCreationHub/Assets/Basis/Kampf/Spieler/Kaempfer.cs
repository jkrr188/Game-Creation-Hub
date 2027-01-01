using System;
using UnityEngine;

namespace Kampf
{
    /// Der Spieler: laufen, sprinten, hocken, rutschen, springen, über Deckung steigen, lehnen, Schaden und Erholung.
    /// Verhalten und Zahlen aus src/kit/foot/bewegung.js. Rechnet in festen 1/60-s-Schritten, das Bild liegt dazwischen.
    [RequireComponent(typeof(CharacterController))]
    public class Kaempfer : MonoBehaviour, ISpieler
    {
        public const float DT = 1 / 60f;
        const float HOCH = 1.76f, TIEF = 1.16f, RADIUS = .33f, AUGE_STEHT = 1.62f, AUGE_HOCKT = 1.02f;
        const float RUTSCH_ZEIT = .75f, RUTSCH_SPERRE = .4f, RUTSCH_REIBUNG = 6, RUTSCH_LENKEN = 25;
        const float LEHN_WEITE = .38f, LEHN_KIPPEN = 8, LEHN_ABSTAND = .25f;
        const float STUFE = .35f;

        public Camera kamera;
        public Bewaffnung waffen;
        public Schrittklang schritte;
        /// false = Menü oder Ende: keine Eingabe, keine Bewegung
        public bool aktiv;
        /// Ersetzt Tastatur und Maus (Testspieler, Bilder)
        public Func<float, SpielerEingabe> ersatz;
        /// Nimmt weniger Schaden (nur für Prüfungen)
        public float schadenFaktor = 1;
        /// 0…1 zitternde Hände (Gewissen): Der Blick wandert langsam um bis zu ein halbes Grad
        [NonSerialized] public float zittern;

        public event Action<Treffer> Getroffen;
        public event Action Gefallen;

        // ---------- ISpieler ----------
        public Transform Koerper => transform;
        public Vector3 Auge => transform.position + Vector3.up * AugenHoehe + transform.right * lehnWeite;
        public Vector3 Tempo => tempo;
        public bool Geduckt => hockt;
        public float Leben { get; private set; }
        public float MaxLeben { get; private set; }
        public Seite Seite => Seite.Spieler;
        public bool Lebt => Leben > 0;
        public void Heile(float menge) { if (Lebt) Leben = Mathf.Min(MaxLeben, Leben + menge); }
        public void Munition(float anteil) { if (waffen) waffen.Munition(anteil); }
        public void Wackle(float staerke) => wackeln = Mathf.Min(1, Mathf.Max(wackeln, staerke));

        public float Ausdauer { get; private set; } = 1;
        public bool Rennt { get; private set; }
        public bool AmBoden { get; private set; } = true;
        public bool Rutscht => rutschZeit > 0;
        public bool Steigt => steigZeit > 0;
        public float Yaw => yaw;
        public float Neigung => neig;
        public SpielerEingabe Eingabe { get; private set; }

        static SpielerWerte W => KampfDaten.SpielerW;
        float AugenHoehe => Mathf.Lerp(AUGE_STEHT, AUGE_HOCKT, hocke01);

        readonly Eingabeleser leser = new();
        CharacterController ctrl;
        CapsuleCollider trefferRumpf;
        SphereCollider trefferKopf;
        Vector3 vorher, tempo, wandNormale;
        float yaw, neig, rest, hocke01, hocke01Vorher, lehnen, lehnWeite, lehnVorher, sprungPuffer, kantenZeit, letzterSchaden = -99, uhr;
        float rutschZeit, rutschSperre, rutschTempo, rutschYaw, rutschBlick, rutsch01, hoechster, absprung;
        float steigZeit, steigDauer, steigHoch, nick, nickTempo, einsacken, wackeln, gang, gangStaerke, gangVorher, stufenVersatz, todZeit, kippen;
        Vector3 steigVon, steigNach, letzterStand;
        bool hockt, sprungGehalten = true, sprungNeu, wand;

        void Awake()
        {
            Lage.spieler = this;
            ctrl = GetComponent<CharacterController>();
            ctrl.height = HOCH;
            ctrl.radius = RADIUS;
            ctrl.center = new Vector3(0, HOCH / 2 + .02f, 0);
            ctrl.stepOffset = STUFE;
            ctrl.slopeLimit = 48;
            ctrl.skinWidth = .03f;
            ctrl.minMoveDistance = 0; // sonst bleibt man bei sehr hoher Bildrate stehen
            gameObject.layer = Ebene.KOERPER;
            // Die Laufkapsel stößt nur an die Welt und an andere Kapseln, nicht an Trefferzonen und lose Teile
            foreach (int e in new[] { Ebene.TREFFER, Ebene.LOSE, Ebene.WAFFE }) Physics.IgnoreLayerCollision(Ebene.KOERPER, e, true);
            Trefferkoerper();
            MaxLeben = Leben = W.hp;
            yaw = transform.eulerAngles.y;
            vorher = letzterStand = transform.position;
            hoechster = absprung = vorher.y;
        }

        /// Kugeln suchen die Ebene TREFFER, die Laufkapsel liegt auf KOERPER: eigener Trefferkörper, der beim Hocken schrumpft
        void Trefferkoerper()
        {
            var o = new GameObject("Trefferkörper") { layer = Ebene.TREFFER };
            o.transform.SetParent(transform, false);
            trefferRumpf = o.AddComponent<CapsuleCollider>();
            trefferRumpf.radius = .27f;
            trefferKopf = o.AddComponent<SphereCollider>();
            trefferKopf.radius = .15f;
            var z = o.AddComponent<Trefferzone>();
            z.zone = Zone.Rumpf; // ein Kopfschuss auf den Spieler zählt einfach, sonst endet jedes Gefecht zufällig
            z.besitzer = this;
            StelleTrefferkoerper();
        }
        void StelleTrefferkoerper()
        {
            float auge = AugenHoehe, schulter = auge - .2f;
            trefferRumpf.height = schulter;
            trefferRumpf.center = new Vector3(lehnWeite * .5f, schulter / 2, 0);
            trefferKopf.center = new Vector3(lehnWeite, auge, 0);
        }

        /// Volles Leben nach den gerade gültigen Reglern (Einsatzbeginn)
        public void Frisch() { MaxLeben = Leben = W.hp; Ausdauer = 1; todZeit = 0; }

        /// An einen Ort stellen, ohne dass das Bild dazwischen wischt
        public void Stelle(Vector3 ort, float blick)
        {
            ctrl.enabled = false;
            transform.position = ort + Vector3.up * .03f;
            ctrl.enabled = true;
            yaw = blick;
            neig = 0;
            tempo = Vector3.zero;
            rutschZeit = steigZeit = rest = 0;
            vorher = transform.position;
            letzterStand = ort;
            hoechster = absprung = vorher.y;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            leser.Leere();
            Zeige(0);
        }
        public void Schaue(float y, float n) { yaw = y; neig = Mathf.Clamp(n, -86, 86); }

        // ---------- Je Bild ----------
        void Update()
        {
            float dt = Time.deltaTime;
            // Pause: Kein Tastendruck darf danach noch gelten, auch nicht das A, das „Weiter“ gedrückt hat
            if (dt <= 0) { Eingabe = default; sprungGehalten = true; return; }
            uhr += dt;
            if (!Lebt) { Sterben(dt); return; }
            float zoom = kamera ? kamera.fieldOfView / Mathf.Max(1, Einstellungen.sichtfeld) : 1;
            var e = !aktiv ? default : ersatz != null ? ersatz(dt) : leser.Lies(zoom, waffen && waffen.Zielen01 > .3f, dt);
            Eingabe = e;
            var stoss = waffen ? waffen.Rueckstoss() : default;
            yaw += e.blick.x + stoss.x;
            neig = Mathf.Clamp(neig - e.blick.y - stoss.y, -86, 86);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (e.springen && !sprungGehalten) sprungNeu = true;
            sprungGehalten = e.springen || !aktiv;
            if (aktiv)
            {
                rest += dt;
                for (int i = 0; rest >= DT && i < 12 && Lebt; i++) { rest -= DT; Schritt(e); }
                rest = Mathf.Min(rest, DT);
                Erhole(dt);
                if (waffen) waffen.Zeige(e.waffe, tempo, AmBoden, Rennt || Steigt, hockt, dt);
            }
            Zeige(dt);
        }

        void Erhole(float dt)
        {
            if (Leben < MaxLeben && uhr - letzterSchaden > W.regenDelay) Leben = Mathf.Min(MaxLeben, Leben + W.regen * KampfDaten.Stufe.regen * dt);
        }

        // ---------- Ein Schritt (1/60 s) ----------
        void Schritt(in SpielerEingabe e)
        {
            vorher = transform.position;
            hocke01Vorher = hocke01;
            lehnVorher = lehnWeite;
            gangVorher = gang;
            if (Steigt) { Steige(); Haltung(e); return; }

            float mob = waffen ? waffen.Mobilitaet : 1, ziel01 = waffen ? waffen.Zielen01 : 0;
            var vorn = transform.forward;
            var rechts = transform.right;
            var flach = new Vector2(tempo.x, tempo.z);

            // Rutschen beginnt mit Hocken im Sprint
            rutschSperre -= DT;
            if (e.hocken && Rennt && AmBoden && !Rutscht && rutschSperre <= 0 && flach.magnitude >= 5)
            {
                rutschZeit = RUTSCH_ZEIT;
                rutschTempo = W.speed * W.sprint * 1.2f * mob;
                rutschYaw = Mathf.Atan2(tempo.x, tempo.z) * Mathf.Rad2Deg;
                rutschBlick = yaw;
                if (schritte) schritte.Rutsche();
            }
            bool rutscht = Rutscht;
            Hocke(rutscht || e.hocken);

            // Zielen und Schießen gehen vor: Wer bei gehaltenem Umschalt zielt oder feuert, hört sofort auf zu sprinten
            bool darf = !rutscht && e.sprinten && e.laufen.y > .3f && !hockt && !e.waffe.zielen && !e.waffe.feuer;
            Rennt = darf && (Ausdauer > .05f && AmBoden && ziel01 < .3f || Rennt && Ausdauer > 0);
            if (W.stamina > 0) Ausdauer = Mathf.Clamp01(Ausdauer + (Rennt ? -DT / W.stamina : DT / (W.stamina * 1.5f)));

            if (rutscht)
            {   // Richtung liegt fest, der Blick lenkt nur wenig, die Reibung bremst
                float r = (rutschYaw + Mathf.Clamp(Mathf.DeltaAngle(rutschBlick, yaw), -RUTSCH_LENKEN, RUTSCH_LENKEN)) * Mathf.Deg2Rad;
                rutschTempo = Mathf.Max(0, rutschTempo - RUTSCH_REIBUNG * DT);
                tempo.x = Mathf.Sin(r) * rutschTempo;
                tempo.z = Mathf.Cos(r) * rutschTempo;
            }
            else
            {
                float v = W.speed * (Rennt ? W.sprint : 1) * (hockt ? W.crouch : 1) * Mathf.Lerp(1, .55f, ziel01) * mob;
                if (e.laufen.y < -.1f) v *= .85f; // rückwärts etwas langsamer
                var soll = (rechts * e.laufen.x + vorn * e.laufen.y) * v;
                // Lief der letzte Schritt gegen eine Wand: nur noch an ihr entlang wollen, sonst hängt man dort fest
                if (AmBoden && wand && Vector3.Dot(soll, wandNormale) < 0) soll = Vector3.ProjectOnPlane(soll, wandNormale);
                var weg = new Vector2(soll.x - tempo.x, soll.z - tempo.z);
                // Gewicht: anlaufen dauert, bremsen geht schneller, der Übergang in den Sprint am längsten
                bool schneller = soll.sqrMagnitude > flach.sqrMagnitude;
                float beschl = !AmBoden ? 7 : e.laufen.sqrMagnitude < .003f ? 34 : Rennt && schneller ? 15 : 40;
                weg = Vector2.ClampMagnitude(weg, beschl * DT);
                tempo.x += weg.x;
                tempo.z += weg.y;
            }
            Springe(e, rutscht);
            if (Steigt) { Haltung(e); return; }
            Bewege(rutscht);
            Schritte(rutscht);
            Haltung(e);
        }

        void Springe(in SpielerEingabe e, bool rutscht)
        {
            if (sprungNeu)
            {
                sprungNeu = false;
                // Vor niedriger Deckung heißt Springen: drübersteigen
                if (e.laufen.y > .1f && FindeKante(transform.position.y)) { BeginneSteigen(); return; }
                sprungPuffer = .12f;
            }
            else sprungPuffer -= DT;
            if (sprungPuffer > 0 && (AmBoden || kantenZeit > 0))
            {
                if (hockt && !Platz()) return;
                tempo.y = W.jump;
                AmBoden = false;
                sprungPuffer = kantenZeit = 0;
                if (rutscht) { rutschZeit = 0; rutschSperre = RUTSCH_SPERRE; } // der Sprung nimmt das Tempo mit
                Hocke(false);
                if (schritte) schritte.Absprung();
            }
            tempo.y -= W.gravity * DT;
            // Im Sprung vorwärts gegen eine Kante, Sprungtaste gehalten: hochziehen
            if (!AmBoden && e.springen && e.laufen.y > .3f && tempo.y < 2.5f && wand && FindeKante(absprung)) BeginneSteigen();
        }

        void Bewege(bool rutscht)
        {
            bool warUnten = AmBoden;
            float fall = tempo.y;
            wand = false;
            var soll = tempo * DT;
            var anfang = transform.position;
            var f = ctrl.Move(soll);
            AmBoden = (f & CollisionFlags.Below) != 0;
            // Bordstein oder Schutt hinunter: am Boden bleiben statt kurz zu fallen
            if (!AmBoden && warUnten && tempo.y <= 0 && Physics.SphereCast(transform.position + Vector3.up * (RADIUS + .05f), RADIUS * .9f, Vector3.down, out _, STUFE + .08f, Ebene.WELT, QueryTriggerInteraction.Ignore))
            {
                ctrl.Move(Vector3.down * STUFE);
                AmBoden = ctrl.isGrounded;
            }
            var weg = transform.position - anfang;
            if ((f & CollisionFlags.Sides) != 0) { tempo.x = weg.x / DT; tempo.z = weg.z / DT; }
            if ((f & CollisionFlags.Above) != 0) tempo.y = Mathf.Min(tempo.y, 0);
            if (AmBoden && tempo.y < 0) tempo.y = -2;
            // Stufen: Die Kamera gleitet, statt zu springen
            if (warUnten && AmBoden && Mathf.Abs(weg.y) > .04f) stufenVersatz = Mathf.Clamp(stufenVersatz - weg.y, -.4f, .4f);
            if (AmBoden && !warUnten && fall < -3.5f) Lande(fall);
            if (AmBoden)
            {
                kantenZeit = .1f;
                float tief = hoechster - transform.position.y;
                if (!warUnten && tief > 1.1f) nickTempo -= Mathf.Min(4, .6f + (tief - 1.1f) * 1.4f);
                hoechster = absprung = transform.position.y;
                letzterStand = transform.position;
            }
            else
            {
                kantenZeit -= DT;
                hoechster = Mathf.Max(hoechster, transform.position.y);
            }
            if (rutscht && Rutscht)
            {   // Wand, Abgrund oder Zeit beenden das Rutschen
                rutschZeit -= DT;
                rutschTempo = Mathf.Min(rutschTempo, new Vector2(tempo.x, tempo.z).magnitude);
                if (rutschZeit <= 0 || kantenZeit <= 0 || rutschTempo < 2.5f)
                {
                    rutschZeit = 0;
                    rutschSperre = RUTSCH_SPERRE;
                    if (Eingabe.sprinten) leser.SteheAuf(); // wer weiterrennt, bleibt nicht in der Hocke hängen
                }
            }
            if (transform.position.y < -30) Stelle(letzterStand, yaw); // aus der Welt gefallen: zurück auf den letzten festen Stand
        }

        void OnControllerColliderHit(ControllerColliderHit h)
        {
            var n = new Vector3(h.normal.x, 0, h.normal.z);
            if (n.magnitude < .95f || h.moveDirection.y < -.9f) return; // Schrägen und der Boden zählen nicht
            wand = true;
            wandNormale = n.normalized;
        }

        void Lande(float fall)
        {
            einsacken = Mathf.Min(.2f, -fall * .016f);
            Wackle(Mathf.Min(.25f, -fall * .015f));
            if (schritte) schritte.Lande(Mathf.Min(1, -fall / 10), Boden());
            if (fall < -13) Treffe(new Treffer { schaden = (-fall - 13) * 7, ort = transform.position, richtung = Vector3.up, von = Seite.Neutral, waffe = "sturz" });
        }

        void Schritte(bool rutscht)
        {
            float v = new Vector2(tempo.x, tempo.z).magnitude;
            if (AmBoden && v > .5f && !rutscht)
            {
                int alt = Mathf.FloorToInt(gang / Mathf.PI);
                gang += DT * v * (Rennt ? 1.55f : 1.9f);
                if (Mathf.FloorToInt(gang / Mathf.PI) != alt && schritte)
                {
                    float laut = hockt ? .3f : Rennt ? 1 : .6f;
                    schritte.Tritt(Boden(), laut, alt % 2 == 0 ? .15f : -.15f);
                    // Rennen hört man, normales Gehen nur ganz nah
                    if (!hockt) Lage.Laut(transform.position, Rennt ? 9 : 4, Seite.Spieler);
                }
            }
            gangStaerke = Mathf.Lerp(gangStaerke, AmBoden && !rutscht ? Mathf.Min(1, v / 5) : 0, 1 - Mathf.Exp(-DT * 8));
        }
        /// Was liegt unter den Füßen? (für Schrittklang)
        Collider Boden() => Physics.Raycast(transform.position + Vector3.up * .4f, Vector3.down, out var h, 1.2f, Ebene.WELT, QueryTriggerInteraction.Ignore) ? h.collider : null;

        /// Lehnen, Hocke, Nachnicken: Zustände, die das Bild formen
        void Haltung(in SpielerEingabe e)
        {
            hocke01 = Mathf.Lerp(hocke01, hockt ? 1 : 0, 1 - Mathf.Exp(-DT * 11));
            bool zielt = waffen ? waffen.Zielen01 > .3f : e.waffe.zielen;
            float soll = Rennt || Rutscht || Steigt || !zielt ? 0 : e.lehnen;
            lehnen = Mathf.Lerp(lehnen, soll, 1 - Mathf.Exp(-DT * 10));
            if (soll == 0 && Mathf.Abs(lehnen) < .002f) lehnen = 0;
            lehnWeite = lehnen * LEHN_WEITE;
            if (lehnWeite != 0)
            {   // Vor einer Wand bleibt das Auge auf Abstand, sonst schaut man durch sie hindurch
                float s = Mathf.Sign(lehnWeite);
                var auge = transform.position + Vector3.up * AugenHoehe;
                if (Physics.Raycast(auge, transform.right * s, out var h, Mathf.Abs(lehnWeite) + LEHN_ABSTAND, Ebene.WELT, QueryTriggerInteraction.Ignore))
                    lehnWeite = s * Mathf.Max(0, h.distance - LEHN_ABSTAND);
            }
            nickTempo += (-180 * nick - 22 * nickTempo) * DT; // gedämpfte Feder
            nick += nickTempo * DT;
            rutsch01 = Mathf.Lerp(rutsch01, Rutscht ? 1 : 0, 1 - Mathf.Exp(-DT * 10));
            StelleTrefferkoerper();
        }

        // ---------- Hocken ----------
        void Hocke(bool an)
        {
            if (an == hockt || !an && !Platz()) return;
            hockt = an;
            ctrl.height = an ? TIEF : HOCH;
            ctrl.center = new Vector3(0, ctrl.height / 2 + .02f, 0);
        }
        /// Kann man hier aufstehen?
        bool Platz() => Frei(transform.position);
        static bool Frei(Vector3 fuss) =>
            !Physics.CheckCapsule(fuss + Vector3.up * (RADIUS + .12f), fuss + Vector3.up * (HOCH - RADIUS), RADIUS - .04f, Ebene.WELT, QueryTriggerInteraction.Ignore);

        // ---------- Übersteigen ----------
        /// Kante vor dem Spieler, 0,45 bis 1,35 m hoch? Ist dahinter gleich wieder Boden, geht es drüber, sonst hinauf
        bool FindeKante(float von)
        {
            var p = transform.position;
            var vorn = transform.forward;
            RaycastHit w = default;
            bool da = false;
            foreach (float h in new[] { .35f, .7f })
                if (Physics.Raycast(new Vector3(p.x, von + h, p.z) - vorn * .1f, vorn, out w, 1.05f, Ebene.WELT, QueryTriggerInteraction.Ignore)) { da = true; break; }
            if (!da || Vector3.Dot(w.normal, -vorn) < .5f) return false;
            var an = w.point + vorn * .22f;
            if (!Oberkante(an, von, out float oben) || oben - von < .45f || oben - von > 1.4f) return false;
            // Ist oben Luft für den Körper beim Drübersteigen?
            if (Physics.CheckSphere(new Vector3(an.x, oben + RADIUS + .25f, an.z), RADIUS, Ebene.WELT, QueryTriggerInteraction.Ignore)) return false;
            // Über den unsichtbaren Rand der Karte (Ebene 2) klettert keiner, auch nicht über ein Auto, das mitten darin steht
            const int RAND = 1 << 2;
            var brust = Vector3.up * 1.1f;
            if (Physics.Linecast(p + brust, an + vorn * RADIUS + brust, RAND, QueryTriggerInteraction.Ignore)) return false;
            steigVon = p;
            steigHoch = oben;
            for (float d = .55f; d <= 1.9f; d += .15f)
            {
                var q = w.point + vorn * (d + RADIUS);
                // Steht hinter der Deckung eine höhere Wand, geht es nicht durch sie hindurch
                float luft = oben + RADIUS + .25f;
                if (Physics.Linecast(new Vector3(an.x, luft, an.z), new Vector3(q.x, luft, q.z), Ebene.WELT | RAND, QueryTriggerInteraction.Ignore)) break;
                float hier = Oberkante(q, von, out float y) ? y : von;
                if (Mathf.Abs(hier - von) > .3f || !Frei(new Vector3(q.x, hier, q.z))) continue;
                steigNach = new Vector3(q.x, hier + .03f, q.z);
                steigDauer = .42f + d * .1f;
                return true;
            }
            var auf = w.point + vorn * (RADIUS + .05f);
            if (!Frei(new Vector3(auf.x, oben, auf.z))) return false;
            steigNach = new Vector3(auf.x, oben + .03f, auf.z);
            steigDauer = .45f;
            return true;
        }
        static bool Oberkante(Vector3 an, float von, out float y)
        {
            bool da = Physics.Raycast(new Vector3(an.x, von + 1.5f, an.z), Vector3.down, out var h, 1.9f, Ebene.WELT, QueryTriggerInteraction.Ignore);
            y = da ? h.point.y : 0;
            return da;
        }
        void BeginneSteigen()
        {
            steigZeit = steigDauer;
            rutschZeit = sprungPuffer = 0;
            tempo = Vector3.zero;
            Rennt = false;
            Hocke(false);
            ctrl.enabled = false; // feste Bahn, die Kapsel streift die Kante nicht
            if (schritte) schritte.Absprung();
        }
        void Steige()
        {
            steigZeit = Mathf.Max(0, steigZeit - DT);
            float t = 1 - steigZeit / steigDauer, hin = Weich(Mathf.Clamp01((t - .12f) / .88f));
            var p = Vector3.Lerp(steigVon, steigNach, hin);
            float rauf = Weich(Mathf.Clamp01(t / .45f)), runter = Weich(Mathf.Clamp01((t - .6f) / .4f));
            p.y = Mathf.Lerp(Mathf.Lerp(steigVon.y, steigHoch + .04f, rauf), steigNach.y, runter);
            transform.position = p;
            gangStaerke = Mathf.Lerp(gangStaerke, 0, 1 - Mathf.Exp(-DT * 8));
            if (steigZeit > 0) return;
            ctrl.enabled = true;
            var v = steigNach - steigVon;
            v.y = 0;
            tempo = v.normalized * W.speed * .7f; // Schwung mitnehmen
            tempo.y = -2;
            AmBoden = true;
            hoechster = absprung = p.y;
            einsacken = .07f;
            if (schritte) schritte.Lande(.35f, Boden());
        }
        static float Weich(float t) => t * t * (3 - 2 * t);

        // ---------- Schaden ----------
        public float Treffe(in Treffer t)
        {
            if (!Lebt || !aktiv || t.schaden <= 0) return 0;
            float menge = t.schaden * schadenFaktor;
            Leben = Mathf.Max(0, Leben - menge);
            letzterSchaden = uhr;
            Wackle(Mathf.Min(.5f, menge / 45));
            Getroffen?.Invoke(t);
            if (Leben <= 0)
            {
                todZeit = 0;
                kippen = UnityEngine.Random.value < .5f ? -1 : 1;
                if (Steigt) { steigZeit = 0; ctrl.enabled = true; }
                Gefallen?.Invoke();
            }
            return menge;
        }
        void Sterben(float dt)
        {
            todZeit += dt;
            Eingabe = default;
            if (!AmBoden && ctrl.enabled) AmBoden = (ctrl.Move(Vector3.down * 5 * dt) & CollisionFlags.Below) != 0;
            vorher = transform.position;
            Zeige(dt);
        }

        // ---------- Bild ----------
        void Zeige(float dt)
        {
            if (!kamera || Bildkamera) return;
            float t = Mathf.Clamp01(rest / DT), k = Einstellungen.kopfbewegung;
            stufenVersatz = Mathf.Lerp(stufenVersatz, 0, 1 - Mathf.Exp(-dt * 12));
            einsacken = Mathf.Lerp(einsacken, 0, 1 - Mathf.Exp(-dt * 7));
            wackeln = Mathf.Max(0, wackeln - dt * 1.8f);
            var fuss = Vector3.Lerp(vorher, transform.position, t);
            float hoehe = Mathf.Lerp(AUGE_STEHT, AUGE_HOCKT, Mathf.Lerp(hocke01Vorher, hocke01, t));
            float g = Mathf.Lerp(gangVorher, gang, t), ziel01 = waffen ? waffen.Zielen01 : 0;
            float auf = gangStaerke * k * Mathf.Lerp(1, .25f, ziel01) * (Rennt ? 1.5f : 1);
            var dreh = Quaternion.Euler(0, yaw, 0);
            float seite = Mathf.Lerp(lehnVorher, lehnWeite, t) + Mathf.Sin(g) * .011f * auf;
            float runter = Mathf.Abs(Mathf.Sin(g)) * .02f * auf + einsacken - nick - stufenVersatz;
            float w = wackeln * wackeln, z = Time.time;
            var beben = new Vector3(Mathf.PerlinNoise(z * 21, 3) - .5f, Mathf.PerlinNoise(7, z * 23) - .5f, Mathf.PerlinNoise(z * 19, 11) - .5f) * (w * 9);
            if (zittern > 0 && Lebt)
            {   // langsames Schwanken und darüber ein feines, schnelles Zittern
                float s = zittern * zittern * (3 - 2 * zittern);
                beben.x += ((Mathf.PerlinNoise(z * 1.7f, 31) - .5f) * .9f + (Mathf.PerlinNoise(z * 9.5f, 37) - .5f) * .28f) * s;
                beben.y += ((Mathf.PerlinNoise(41, z * 1.5f) - .5f) * .9f + (Mathf.PerlinNoise(43, z * 10.5f) - .5f) * .28f) * s;
            }
            float schraeg = -Vector3.Dot(tempo, dreh * Vector3.right) * .12f * k * (1 - ziel01);
            float rollen = -lehnen * LEHN_KIPPEN + schraeg + Mathf.Sin(g) * .25f * auf + rutsch01 * 2.5f + (Steigt ? Mathf.Sin(steigZeit / steigDauer * Mathf.PI) * 3 : 0);
            if (!Lebt)
            {   // umfallen: Der Blick kippt zur Seite und sinkt auf den Asphalt
                float f = Weich(Mathf.Clamp01(todZeit / .9f));
                hoehe = Mathf.Lerp(hoehe, .28f, f * f);
                rollen += kippen * 62 * f;
            }
            kamera.transform.SetPositionAndRotation(
                fuss + Vector3.up * (hoehe - runter) + dreh * Vector3.right * seite,
                Quaternion.Euler(neig + beben.x, yaw + beben.y, rollen + beben.z));
            float basis = Einstellungen.sichtfeld + rutsch01 * 6;
            kamera.fieldOfView = waffen ? waffen.Sichtfeld(basis) : basis;
        }
        /// true = Kamera gehört gerade dem Menü oder dem Fotografen
        public bool Bildkamera { get; set; }
    }
}
