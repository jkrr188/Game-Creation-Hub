using System.Collections.Generic;
using Kampf;
using UnityEngine;

namespace Figur
{
    /// Körper eines Gegners in Unity: überträgt die Haltung auf die Knochen, trägt Waffe, Schild und Trefferzonen, fällt als Ragdoll.
    /// Die Vorlage baut FigurenBau (Editor); alle Verweise sind dort schon gesetzt.
    public class Mensch : Koerper
    {
        public Masse masse;
        public Transform[] knochen;
        public Transform waffe, schild, muendung, glanz, augen;
        public SkinnedMeshRenderer[] stufen;
        public LODGroup lod;
        /// Körper der Trefferzonen; nach dem Tod sind sie die Ragdoll
        public Rigidbody[] teile;
        public Knochenrolle[] rollen;
        public Collider schildKasten;

        public override Transform Muendung => muendung ? muendung : augen;
        public override Transform Kopf => augen;
        public override Transform Brust => knochen != null && knochen.Length > (int)K.Brust && knochen[(int)K.Brust] ? knochen[(int)K.Brust] : transform;
        public bool Lebt { get; private set; } = true;

        const float SCHRITT = 1 / 30f;
        Haltung h;
        Vector3 tempo, wucht;
        Vector3? ziel;
        float hocke, lehnen, blind, blitz, offen, offenDt, todZeit, still;
        bool ruht, sauber, ergeben;
        MaterialPropertyBlock block;
        Transform auge;
        readonly List<Mesh> gebacken = new();
        readonly List<Rigidbody> lose = new();
        /// Waffe und Schild, die ein Kniender fallen ließ: liegen frei in der Welt, damit sie sich nicht mit ihm drehen
        readonly List<GameObject> abgelegt = new();
        /// Trefferkörper der Figur selbst. Was andere später an die Brust hängen, gehört nicht dazu und bleibt beim Aufräumen heil
        Collider[] eigene = System.Array.Empty<Collider>();
        Trefferzone[] eigeneZonen = System.Array.Empty<Trefferzone>();
        static readonly int LEUCHTEN = Shader.PropertyToID("_EmissiveColor");

        // ---------- Ebenen: Trefferzonen sind nur für Strahlen da, Ragdolls schubsen niemanden ----------
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Ebenen()
        {
            for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(Ebene.TREFFER, i, true);
            Physics.IgnoreLayerCollision(Ebene.LOSE, Ebene.KOERPER, true);
        }

        Haltung H
        {
            get
            {
                if (h != null) return h;
                h = new Haltung(masse) { eigen = Random.value * 7, schildDa = schild, infiziert = typ == "infiziert", zivil = typ != "infiziert" && masse.art == Waffenart.Keine };
                h.boden = Boden;
                return h;
            }
        }

        /// Boden unter dem Fuß, nur beim Aufsetzen gefragt: Bordsteine und Stufen stimmen, Schutt über 45 cm zählt nicht
        float Boden(Vector3 p)
        {
            float y = transform.position.y;
            var von = new Vector3(p.x, y + .55f, p.z);
            return Physics.Raycast(von, Vector3.down, out var t, 1.1f, Ebene.WELT, QueryTriggerInteraction.Ignore) && t.point.y < y + .45f ? t.point.y : y;
        }

        void OnEnable()
        {
            if (glanz) glanz.gameObject.SetActive(false);
            still = Random.value * SCHRITT;
            if (Application.isPlaying && KampfDaten.Menschen != null) Brustkorb(); // beim Aufstellen, nicht erst im Augenblick des Todes: das hakt
        }

        /// Gelenke merken sich beim Einschalten die Haltung: darum vorher zurück in die Ruhelage
        void OnDisable()
        {
            if (!Lebt || knochen == null) return;
            for (int i = 0; i < knochen.Length; i++) if (knochen[i]) knochen[i].SetLocalPositionAndRotation(masse.ab[i], Quaternion.identity);
            h = null;
        }

        void OnDestroy()
        {
            foreach (var m in gebacken) Destroy(m);
            foreach (var o in abgelegt) if (o) Destroy(o);
        }

        // ---------- Befehle der KI ----------
        public override void Bewege(Vector3 tempo, Vector3? ziel, float hocke, float lehnen)
        {
            this.tempo = tempo;
            this.ziel = ziel;
            this.hocke = Mathf.Clamp01(hocke);
            this.lehnen = Mathf.Clamp(lehnen, -1, 1);
        }
        public override void Schuss() { if (Lebt) H.Schuss(masse.art == Waffenart.Pistole ? 1.3f : masse.stuetze < -.30f ? 2.2f : .75f); }
        public override void Lade(float sekunden) { if (Lebt) H.Lade(sekunden); }
        public override void Wirf(float sekunden) { if (Lebt) H.Wirf(sekunden); }
        public override void Setze(float blind, float blitz, float offen) { this.blind = Mathf.Clamp01(blind); this.blitz = Mathf.Clamp01(blitz); this.offen = Mathf.Clamp01(offen); }
        public override void Zuck(in Treffer t)
        {
            if (!Lebt) return;
            float staerke = t.explosion ? 1.7f : Mathf.Clamp(.45f + t.schaden / 60f, .5f, 1.5f);
            H.Zuck((int)t.zone, t.richtung.sqrMagnitude > .01f ? t.richtung.normalized : -transform.forward, t.ort, staerke);
        }

        public override void SchildWeg()
        {
            if (!schild) return;
            H.schildDa = false;
            SchildZoneWeg();
            Loese(schild, transform.forward * 1.2f + Vector3.up * .8f - transform.right * .8f, new Vector3(2.5f, .4f, 1.2f));
            schild = null;
        }

        /// Waffe und Schild fallen, danach sinkt er auf die Knie (Haltung.ergeben). Die Trefferzonen bleiben scharf
        public override void Ergib()
        {
            if (!Lebt || ergeben) return;
            ergeben = true;
            blind = blitz = offen = 0;
            if (glanz) glanz.gameObject.SetActive(false);
            glanz = null;
            muendung = null; // liegt gleich am Boden
            SchildZoneWeg();
            // H.schildDa bleibt, wie es war: Von dort aus gehen die Hände nach oben
            // Er stößt die Waffe von sich: Jeder soll sehen, dass er sie nicht mehr hat
            if (waffe) { Ablegen(waffe, transform.forward * 1.3f + Vector3.up * .5f + transform.right * .25f, new Vector3(.8f, 1.4f, -1.2f)); waffe = null; }
            if (schild) { Ablegen(schild, transform.forward * .7f - transform.right * .9f, new Vector3(1.4f, .2f, .6f)); schild = null; }
        }
        void Ablegen(Transform t, Vector3 schwung, Vector3 drall)
        {
            Loese(t, schwung, drall);
            t.SetParent(transform.parent, true);
            abgelegt.Add(t.gameObject);
        }

        void SchildZoneWeg()
        {
            if (!schildKasten) return;
            schildKasten.enabled = false;
            Destroy(schildKasten.gameObject);
            schildKasten = null;
        }

        /// Teil fällt ab: eigener Kasten aus dem Netz, eigene Masse
        void Loese(Transform t, Vector3 schwung, Vector3 drall)
        {
            t.SetParent(transform, true);
            var netz = t.GetComponent<MeshFilter>();
            if (!netz || !netz.sharedMesh) return;
            t.gameObject.layer = Ebene.LOSE;
            // Loses Teil gehört nicht mehr zu den Fernstufen der Figur und zeigt nur noch sein feinstes Netz
            if (lod)
            {
                var l = lod.GetLODs();
                for (int i = 0; i < l.Length; i++) l[i].renderers = System.Array.FindAll(l[i].renderers, r => r && !r.transform.IsChildOf(t));
                lod.SetLODs(l);
            }
            foreach (var fern in t.GetComponentsInChildren<MeshRenderer>(true)) if (fern.transform != t) fern.enabled = false;
            var k = t.gameObject.AddComponent<BoxCollider>();
            var b = netz.sharedMesh.bounds;
            k.center = b.center;
            k.size = Vector3.Max(b.size * .92f, Vector3.one * .03f);
            var r = t.gameObject.AddComponent<Rigidbody>();
            r.mass = t == schild ? 9 : 4;
            r.interpolation = RigidbodyInterpolation.Interpolate;
            r.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            r.AddForce(schwung, ForceMode.VelocityChange);
            r.AddTorque(drall, ForceMode.VelocityChange);
            lose.Add(r);
        }

        // ---------- Je Bild ----------
        void LateUpdate()
        {
            if (ruht) return;
            if (!Lebt) { Liegen(); return; }
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            // Unsichtbar oder weit weg: halbe Bildrate reicht (Trefferzonen bleiben trotzdem nah dran)
            if (!auge && Camera.main) auge = Camera.main.transform;
            bool fern = auge && (auge.position - transform.position).sqrMagnitude > 55 * 55;
            offenDt += dt;
            if ((fern || !Sichtbar()) && offenDt < SCHRITT) return;
            dt = offenDt;
            offenDt = 0;

            var x = H;
            x.weltOrt = transform.position;
            x.weltYaw = transform.eulerAngles.y;
            x.tempo = tempo;
            x.ziel = ziel;
            x.hocke = hocke;
            x.lehnen = lehnen;
            x.blind = blind;
            x.offen = offen;
            x.ergeben = ergeben && tempo.sqrMagnitude < .2f ? 1 : 0; // wer wegläuft, rutscht nicht auf den Knien
            x.Rechne(dt);
            Uebertrage(x);
            Glanz();
        }

        bool Sichtbar() { foreach (var s in stufen) if (s && s.isVisible) return true; return false; }

        void Uebertrage(Haltung x)
        {
            for (int i = 0; i < Masse.N; i++)
            {
                int e = Masse.ELTERN[i];
                // Längen sind fest, darum reicht bei Kindern die Drehung; nur das Becken bekommt auch einen Ort
                if (e < 0) knochen[0].SetLocalPositionAndRotation(x.ort[0], x.dreh[0]);
                else knochen[i].localRotation = Quaternion.Inverse(x.dreh[e]) * x.dreh[i];
            }
            if (waffe) waffe.SetLocalPositionAndRotation(x.waffeOrt, x.waffeDreh);
            if (schild) schild.SetLocalPositionAndRotation(x.schildOrt, x.schildDreh);
        }

        /// Zielfernrohr blitzt, bevor der Scharfschütze schießt
        void Glanz()
        {
            if (!glanz) return;
            bool an = blitz > .02f && auge;
            if (glanz.gameObject.activeSelf != an) glanz.gameObject.SetActive(an);
            if (!an) return;
            var weg = auge.position - glanz.position;
            // nur wer ungefähr ins Glas schaut, sieht den Blitz
            float drin = Mathf.Clamp01(Vector3.Dot(weg.normalized, waffe.forward) * 1.6f - .5f), flackern = .85f + .15f * Mathf.Sin(Time.time * 41);
            float k = blitz * drin * flackern;
            glanz.rotation = Quaternion.LookRotation(-weg, Vector3.up) * Quaternion.Euler(0, 0, Time.time * 25);
            glanz.localScale = Vector3.one * (.10f + .30f * k + Mathf.Min(.5f, weg.magnitude * .010f) * k);
            block ??= new MaterialPropertyBlock();
            block.SetColor(LEUCHTEN, new Color(1, .93f, .82f) * (90000 * k));
            glanz.GetComponent<Renderer>().SetPropertyBlock(block);
        }

        // ---------- Tod ----------
        public override void Stirb(in Treffer t)
        {
            if (!Lebt) return;
            Lebt = false;
            todZeit = 0;
            still = 0;
            if (glanz) glanz.gameObject.SetActive(false);
            var r = t.richtung.sqrMagnitude > .01f ? t.richtung.normalized : -transform.forward;
            var lauf = Vector3.ClampMagnitude(tempo, 6);
            float stoss = Mathf.Clamp(t.wucht > 0 ? t.wucht : 18, 6, t.explosion ? 260 : 70);
            // Nur wo Gegner Menschen sind (Häuserkampf): Ein Kopftreffer schneidet die Fäden durch, er fällt senkrecht, nichts schleudert ihn weg
            menschlich = KampfDaten.Menschen != null && !t.explosion;
            schlaff = menschlich && t.zone == Zone.Kopf;
            if (schlaff) lauf *= .5f;
            SchildZoneWeg();
            // Die Knochen wurden gerade erst per Transform gesetzt: Physik nachziehen, bevor Kräfte greifen
            Physics.SyncTransforms();
            eigene = knochen[0].GetComponentsInChildren<Collider>(true);
            eigeneZonen = knochen[0].GetComponentsInChildren<Trefferzone>(true);
            foreach (var c in eigene) c.gameObject.layer = Ebene.LOSE;
            Rigidbody nah = null;
            float weg = 1e9f;
            for (int i = 0; i < teile.Length; i++)
            {
                var k = teile[i];
                k.isKinematic = false;
                k.useGravity = true;
                k.interpolation = RigidbodyInterpolation.Interpolate;
                k.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                k.maxAngularVelocity = 14;
                if (menschlich) k.maxDepenetrationVelocity = 1.2f; // wer kniend stirbt, steckt mit den Stiefelspitzen im Boden: nicht herausschnellen
                k.AddForce(lauf * .9f, ForceMode.VelocityChange);
                // Explosion greift am ganzen Körper an, eine Kugel nur an einer Stelle
                if (t.explosion) k.AddForce((r + Vector3.up * .45f) * (stoss * k.mass / 75), ForceMode.Impulse);
                float a = (k.worldCenterOfMass - t.ort).sqrMagnitude;
                if (Passt(rollen[i], t.zone)) a *= .25f;
                if (a < weg) { weg = a; nah = k; }
            }
            if (!t.explosion && nah)
            {
                var ort = Vector3.Distance(t.ort, nah.worldCenterOfMass) < .5f ? t.ort : nah.worldCenterOfMass;
                // Eine Kugel wirft keinen Menschen um: mit Menschen nur ein Rucken, beim Kopftreffer fast nichts
                float ruck = schlaff ? .08f : .5f;
                nah.AddForceAtPosition(r * Mathf.Min(stoss * .6f, nah.mass * 5) * (menschlich ? ruck : 1), ort, ForceMode.Impulse);
                teile[1].AddForce(r * Mathf.Min(stoss * .5f, 40) * (menschlich ? ruck : 1), ForceMode.Impulse);
            }
            if (menschlich && !ergeben) Einknicken(schlaff ? 1 : .55f);
            if (waffe && schlaff) { Loese(waffe, lauf * .7f + Vector3.down * .2f, new Vector3(.5f, .3f, -.6f)); waffe = null; }
            if (waffe) { Loese(waffe, lauf * .7f + r * .8f + transform.right * .5f + Vector3.up * .6f, new Vector3(1.5f, 2.2f, -2.5f)); waffe = null; }
            if (schild) { Loese(schild, lauf * .6f + r * .5f - transform.right * .4f, new Vector3(-1.2f, .3f, .8f)); schild = null; }
        }

        /// Gibt den Knien nach: Ohne das kippt ein stehender Körper um wie ein Brett, statt in sich zusammenzusacken
        void Einknicken(float k)
        {
            for (int i = 0; i < 2; i++)
            {
                var oben = Teil(i == 0 ? K.OberschenkelL : K.OberschenkelR);
                var unten = Teil(i == 0 ? K.UnterschenkelL : K.UnterschenkelR);
                if (oben) oben.AddTorque(oben.transform.right * (-1.7f * k), ForceMode.VelocityChange);
                if (unten) unten.AddTorque(unten.transform.right * (3.2f * k), ForceMode.VelocityChange);
            }
            var becken = Teil(K.Becken);
            if (becken) becken.AddForce(transform.forward * (-.3f * k), ForceMode.VelocityChange); // setzt sich nach hinten in die Knie
        }
        Rigidbody Teil(K k) { foreach (var t in teile) if (t && t.transform == knochen[(int)k]) return t; return null; }

        static bool Passt(Knochenrolle k, Zone z) => z switch
        {
            Zone.Kopf => k == Knochenrolle.Kopf,
            Zone.Arm => k == Knochenrolle.Arm,
            Zone.Bein => k == Knochenrolle.Bein,
            _ => k == Knochenrolle.Rumpf
        };

        void FixedUpdate()
        {
            if (Lebt || ruht) return;
            // Muskeln lassen nach: anfangs zäh, dann schlaff. So sackt er weich zusammen, statt zu klappern
            float zaeh = Mathf.Lerp(9, 1.2f, Mathf.Clamp01(todZeit / .55f)) + (todZeit > 5 ? 4 : 0);
            if (menschlich)
            {   // Kopftreffer: vom ersten Augenblick an schlaff. Rumpf und Glieder: Er wehrt sich noch kurz gegen das Fallen
                zaeh = schlaff ? Mathf.Lerp(.5f, 1.6f, Mathf.Clamp01((todZeit - .8f) / 1.2f)) : Mathf.Lerp(13, 1.6f, Mathf.Clamp01(todZeit / 1.1f));
                if (todZeit > 5) zaeh += 4;
            }
            if (Ringt) zaeh = Mathf.Max(zaeh, 3);
            foreach (var k in teile) if (k && !k.IsSleeping()) k.AddTorque(-k.angularVelocity * zaeh, ForceMode.Acceleration);
            if (Ringt) Regung();
            if (menschlich && todZeit > .7f && todZeit < 9) Umkippen();
        }
        /// Wer auf den Knien hängen bleibt, das Becken oben, kippt langsam zur Seite, statt so zu erstarren
        void Umkippen()
        {
            var becken = Teil(K.Becken);
            if (!becken) return;
            float tief = float.MaxValue;
            foreach (var k in teile) if (k) tief = Mathf.Min(tief, k.worldCenterOfMass.y);
            float hoch = becken.worldCenterOfMass.y - tief;
            if (hoch < .26f) return;
            if (kippSeite == 0) kippSeite = Random.value < .5f ? -1 : 1;
            becken.WakeUp();
            becken.AddForce(transform.right * (kippSeite * Mathf.Lerp(6, 13, (hoch - .26f) / .3f)), ForceMode.Acceleration);
            foreach (var o in new[] { K.OberschenkelL, K.OberschenkelR }) { var b = Teil(o); if (b) b.AddForce(transform.right * (kippSeite * 4), ForceMode.Acceleration); }
        }
        int kippSeite;

        // ---------- Verwundet am Boden (nur mit Menschen) ----------
        bool menschlich, schlaff;
        float ringVon, ringBis = -1;
        bool Ringt => !Lebt && todZeit < ringBis;
        /// 0 = eben gefallen … 1 = am Ende
        float Schwach => Mathf.Clamp01((todZeit - ringVon) / Mathf.Max(1, ringBis - ringVon));

        public override void Ringe(float sekunden)
        {
            if (Lebt || ruht || sekunden <= 0) return;
            ringVon = todZeit;
            ringBis = todZeit + sekunden;
            zugT = 0;
            zugDauer = 1.3f;
            zugTief = 0; // erst liegt er still, dann holt er Luft
            regT = -1;
            naechste = todZeit + Random.Range(2.2f, 3.6f);
            Brustkorb();
        }
        public override void Still() { if (todZeit < ringBis) ringBis = todZeit; regT = -1; }

        // Der Atem bewegt nur die Haut, nicht die Physik: Zwei Hilfsknochen in Brust und Bauch werden etwas dicker. So hebt sich der
        // Brustkorb ruhig und steuerbar, die Ragdoll darunter liegt still und zittert nicht
        Transform rippen, bauch;
        float zugT, zugDauer = 1, zugTief, atem, atemBauch;

        void Brustkorb()
        {
            if (rippen || stufen == null) return;
            rippen = Hilfe(K.Brust);
            bauch = Hilfe(K.Bauch);
        }
        Transform Hilfe(K k)
        {
            var knoten = knochen[(int)k];
            var o = new GameObject("atem" + k).transform;
            o.SetParent(knoten, false);
            foreach (var s in stufen)
            {
                if (!s) continue;
                var l = s.bones;
                for (int i = 0; i < l.Length; i++) if (l[i] == knoten) l[i] = o;
                s.bones = l;
            }
            return o;
        }

        void Atmen(float dt)
        {
            if (!rippen) return;
            float soll = 0;
            if (Ringt)
            {
                float schwach = Schwach;
                if ((zugT += dt / zugDauer) >= 1)
                {   // jeder Zug anders: anfangs kurz und gehetzt, später flach, mit langen Pausen dazwischen
                    zugT = 0;
                    zugDauer = Mathf.Lerp(1.5f, 3.6f, schwach * schwach) * Random.Range(.75f, 1.35f);
                    zugTief = Mathf.Lerp(1, .4f, schwach) * Random.Range(.6f, 1);
                    if (Random.value < .10f + .22f * schwach) { zugTief *= .25f; zugDauer *= 1.3f; } // stockt
                }
                // schnell ein, kurz halten, zittrig aus, Pause
                float aus = Haltung.Weich(.38f, .86f, zugT);
                soll = zugTief * Haltung.Weich(0, .26f, zugT) * (1 - aus) * (1 + .10f * Mathf.Sin(zugT * zugDauer * 38) * aus);
            }
            // Nach dem letzten Zug sinkt die Brust langsam zurück
            atem = Ringt ? soll : Mathf.MoveTowards(atem, 0, dt * .55f);
            atemBauch = Mathf.Lerp(atemBauch, atem, 1 - Mathf.Exp(-7 * dt));
            Blaehe(rippen, atem, new Vector3(.04f, .012f, .105f));
            Blaehe(bauch, atemBauch, new Vector3(.03f, 0, .085f));
        }
        /// Macht einen Hilfsknochen dicker; die Seite am Boden bleibt liegen, die obere hebt sich
        static void Blaehe(Transform t, float zug, Vector3 dicker)
        {
            float liegt = Mathf.Lerp(.17f, -.11f, .5f + .5f * t.parent.forward.y); // Tiefe der aufliegenden Seite: Rücken oder Bauch
            t.localScale = Vector3.one + dicker * zug;
            t.localPosition = new Vector3(0, 0, -liegt * dicker.z * zug);
        }

        /// Ab und zu eine langsame, mühsame Bewegung. Das Glied wird fast gewichtslos und dreht sich gezogen, nie geworfen
        enum Reg { KopfDreh, KopfHeb, Arm, Knie }
        Reg reg, regVorher = Reg.Arm;
        float regT = -1, regDauer, regSeite, naechste;

        void Regung()
        {
            float schwach = Schwach;
            if (regT < 0)
            {
                if (todZeit < naechste || ringBis - todZeit < 3.2f) return; // die letzten Sekunden nur noch Atem
                bool aufRuecken = Brust.forward.y > .2f;
                for (int i = 0; i < 4; i++)
                {
                    float z = Random.value;
                    reg = z < .38f ? Reg.Arm : z < .64f ? Reg.KopfDreh : z < .80f ? Reg.KopfHeb : Reg.Knie;
                    if (!aufRuecken && reg is Reg.Knie or Reg.KopfHeb) reg = Reg.KopfDreh; // auf dem Bauch geht das nicht
                    if (reg != regVorher) break;
                }
                regVorher = reg;
                regSeite = Random.value < .5f ? -1 : 1;
                regDauer = Random.Range(1.9f, 2.9f) * Mathf.Lerp(1, 1.35f, schwach);
                regT = 0;
            }
            regT += Time.fixedDeltaTime / regDauer;
            if (regT >= 1)
            {
                regT = -1;
                naechste = todZeit + Random.Range(2.4f, 4.8f) * Mathf.Lerp(1, 1.9f, schwach);
                return;
            }
            // erst tragen, dann ziehen, zuletzt langsam loslassen
            float mut = Mathf.Lerp(1, .45f, schwach), tragen = Haltung.Weich(0, .22f, regT) * (1 - Haltung.Weich(.58f, 1, regT)) * (1 - .12f * Mathf.PerlinNoise(todZeit * 5, 3));
            float zieht = Mathf.Sin(Mathf.PI * Mathf.Clamp01(regT / .62f)) * mut;
            switch (reg)
            {
                case Reg.KopfDreh:
                    Ziehe(Teil(K.Kopf), Brust.up * (regSeite * .5f * zieht), tragen * .75f, 0, default);
                    break;
                case Reg.KopfHeb:
                    Ziehe(Teil(K.Kopf), Brust.right * (.42f * zieht), tragen, 0, default);
                    break;
                case Reg.Arm:
                {   // Ellbogen beugt sich: Die Hand sucht die Wunde und sinkt zurück. Achse wie in FigurenBau.Gelenk
                    bool l = regSeite < 0;
                    var u = Teil(l ? K.UnterarmL : K.UnterarmR);
                    if (u && u.TryGetComponent<CharacterJoint>(out var j)) Ziehe(u, u.transform.TransformDirection(j.axis).normalized * (.75f * zieht), tragen, 0, default);
                    break;
                }
                default:
                {   // Ein Bein zieht sich ein Stück an, die Ferse schleift
                    bool l = regSeite < 0;
                    Rigidbody o = Teil(l ? K.OberschenkelL : K.OberschenkelR), u = Teil(l ? K.UnterschenkelL : K.UnterschenkelR);
                    if (!o || !u) break;
                    Ziehe(o, o.transform.right * (-.42f * zieht), tragen, u.mass * .5f, u.transform.position);
                    Ziehe(u, u.transform.right * (.8f * zieht), tragen * .35f, 0, default);
                    break;
                }
            }
        }

        /// Drehmoment am Gelenk: trägt den Anteil „tragen“ des Gewichts (samt „last“ am Ende) und führt sanft auf die Drehung „soll“ (rad/s)
        static void Ziehe(Rigidbody k, Vector3 soll, float tragen, float last, Vector3 lastOrt)
        {
            if (!k) return;
            Vector3 gelenk = k.transform.position, hebel = k.worldCenterOfMass - gelenk;
            var dreh = Vector3.Cross(hebel, Vector3.up) * (k.mass * 9.81f);
            if (last > 0) dreh += Vector3.Cross(lastOrt - gelenk, Vector3.up) * (last * 9.81f);
            float traege = k.mass * hebel.sqrMagnitude * 1.33f; // um das Gelenk
            dreh = dreh * tragen + (soll - k.angularVelocity) * (traege * .22f / Time.fixedDeltaTime);
            k.AddTorque(Vector3.ClampMagnitude(dreh, 45), ForceMode.Force);
        }

        void Liegen()
        {
            todZeit += Time.deltaTime;
            Atmen(Time.deltaTime);
            if (sauber || todZeit < 4 || Ringt) return;
            bool schlaeft = true;
            foreach (var k in teile) if (k && !k.IsSleeping()) { schlaeft = false; break; }
            still = schlaeft ? still + Time.deltaTime : 0;
            // Nach dem Ringen erst ausatmen lassen und warten, bis ein halb gehobener Arm unten ist
            if (todZeit > Mathf.Max(20, ringBis + 6) || still > 2 && todZeit > ringBis + 2.5f) Ruhe();
        }

        /// Ganz zur Ruhe: Physik weg, Netz eingefroren. Danach kostet die Figur nur noch das Zeichnen
        void Ruhe()
        {
            ruht = sauber = true;
            var alles = knochen[0];
            foreach (var k in teile) if (k) { k.isKinematic = true; k.interpolation = RigidbodyInterpolation.None; }
            foreach (var j in alles.GetComponentsInChildren<Joint>(true)) Destroy(j);
            // Nur die eigenen: An der Brust kann ein fremder Kasten hängen, den sein Besitzer selbst wegräumt
            foreach (var z in eigeneZonen) if (z) Destroy(z);
            foreach (var c in eigene) if (c) Destroy(c);
            // Gelenke brauchen ihren Rigidbody: der geht erst, wenn sie weg sind
            foreach (var k in teile) if (k) Destroy(k, .1f);
            foreach (var k in lose) if (k) { foreach (var c in k.GetComponents<Collider>()) Destroy(c); Destroy(k); }
            lose.Clear();
            var l = new List<LOD>();
            float[] ab = { .16f, .012f };
            for (int i = 0; i < 2 && i + 1 < stufen.Length; i++)
            {
                var s = stufen[i];
                var m = new Mesh { name = typ + "_liegt" };
                s.BakeMesh(m, true);
                m.RecalculateBounds();
                gebacken.Add(m);
                var o = new GameObject("liegt" + i);
                o.transform.SetParent(s.transform, false);
                o.AddComponent<MeshFilter>().sharedMesh = m;
                var r = o.AddComponent<MeshRenderer>();
                r.sharedMaterials = s.sharedMaterials;
                r.renderingLayerMask = s.renderingLayerMask;
                r.shadowCastingMode = s.shadowCastingMode;
                l.Add(new LOD(ab[i], new Renderer[] { r }));
            }
            foreach (var s in stufen) s.enabled = false;
            if (lod) { lod.SetLODs(l.ToArray()); lod.RecalculateBounds(); }
        }
    }

    public enum Knochenrolle { Rumpf, Kopf, Arm, Bein }
}
