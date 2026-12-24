using Kampf;
using UnityEngine;

namespace Figur
{
    /// Körper eines Infizierten: überträgt InfiziertHaltung auf die Knochen. Weit weg und außerhalb des Bilds rechnet er seltener,
    /// damit 40 gleichzeitig laufen können. Den Tod (Ragdoll, Einfrieren) übernimmt der Mensch am selben Objekt, der bis dahin schläft.
    /// Die Vorlagen baut InfizierteBau: „infiziert“, „infiziert_laeufer“, „infiziert_brocken“.
    ///   Bewege(tempo, ziel, 0, 0) je Bild · Schuss() = zuschlagen (Treffer nach 0,3 s) · Zuck(t) · Stirb(t)
    ///   Setze(klettern 0…1, 0, greifen 0…1); ohne Setze (greifen = -1) greift er von selbst, sobald das Ziel nah ist
    public class InfiziertKoerper : Koerper
    {
        public Masse masse;
        public InfiziertHaltung.Art art;
        public Transform[] knochen;
        public Transform augen;
        public SkinnedMeshRenderer[] stufen;
        /// Kleidungs- und Hautvarianten, eine davon beim Aufstellen gewählt
        public Material[] kleider;
        public Mensch leiche;
        [Range(-1, 1)] public float greifen = -1;
        [Range(0, 1)] public float klettern;

        public override Transform Muendung => augen;
        public override Transform Kopf => augen;
        public bool Lebt { get; private set; } = true;
        /// Liegt oder rappelt sich gerade auf: Die KI soll ihn so lange nicht verschieben
        public bool Liegt => Lebt && h != null && h.Liegt;

        const float NAH = 14, MITTEL = 30, FERN = 55;
        InfiziertHaltung h;
        Vector3 tempo;
        Vector3? ziel;
        float offen, versatz;
        int saat;
        static Transform auge;

        InfiziertHaltung H => h ??= new InfiziertHaltung(masse, art, saat = saat != 0 ? saat : Random.Range(1, 1 << 24)) { boden = Boden };

        void Awake()
        {
            versatz = Random.value;
            Kleide(Random.Range(0, Mathf.Max(1, kleider.Length)));
        }
        public void Kleide(int nummer)
        {
            if (kleider == null || kleider.Length == 0) return;
            foreach (var s in stufen) if (s) s.sharedMaterial = kleider[nummer % kleider.Length];
        }

        /// Gelenke merken sich beim Einschalten die Haltung: darum vorher zurück in die Ruhelage
        void OnDisable()
        {
            if (!Lebt || knochen == null) return;
            for (int i = 0; i < knochen.Length; i++) if (knochen[i]) knochen[i].SetLocalPositionAndRotation(masse.ab[i], Quaternion.identity);
            h = null;
        }

        // Gerechnet wird in Metern der Figur. Ist sie größer aufgestellt, wird die Welt dafür kleiner, sonst rutschen die Füße
        float Mass => Mathf.Max(.05f, transform.lossyScale.y);

        float Boden(Vector3 p)
        {
            float s = Mass, y = transform.position.y;
            var von = new Vector3(p.x * s, y + .55f, p.z * s);
            return (Physics.Raycast(von, Vector3.down, out var t, 1.2f, Ebene.WELT, QueryTriggerInteraction.Ignore) && t.point.y < y + .45f ? t.point.y : y) / s;
        }

        // ---------- Befehle der KI ----------
        public override void Bewege(Vector3 tempo, Vector3? ziel, float hocke, float lehnen) { this.tempo = tempo; this.ziel = ziel; }
        public override void Schuss() { if (Lebt) H.Greif(); }
        public override void Lade(float sekunden) { }
        public override void Wirf(float sekunden) { }
        /// Bei Infizierten: Setze(klettern, –, greifen), so ruft es die Horde auf
        public override void Setze(float blind, float blitz, float offen) { klettern = Mathf.Clamp01(blind); greifen = Mathf.Clamp01(offen); }
        public override void SchildWeg() { }
        public override void Zuck(in Treffer t)
        {
            if (!Lebt) return;
            float staerke = t.explosion ? 1.7f : Mathf.Clamp(.45f + t.schaden / 55f, .5f, 1.6f);
            H.Zuck((int)t.zone, t.richtung.sqrMagnitude > .01f ? t.richtung.normalized : -transform.forward, t.ort / Mass, staerke);
        }
        /// Fällt um und rappelt sich nach „liegen“ Sekunden hoch (zusammen gut 2,5 s dazu)
        public void Stuerze(Vector3 richtung, float liegen = .7f) { if (Lebt) H.Stuerze(richtung.normalized, liegen); }
        /// Beginnt liegend und steht auf: fürs Erscheinen am Strand oder im hohen Gras
        public void Hochrappeln(float liegen = .3f) { if (Lebt) H.Beginne(liegen); }

        public override void Stirb(in Treffer t)
        {
            if (!Lebt) return;
            Lebt = false;
            // liegt er schon, gibt es keinen Schwung mehr aus dem Lauf
            leiche.typ = typ;
            leiche.Bewege(h != null && h.Liegt ? Vector3.zero : tempo, null, 0, 0);
            leiche.enabled = true;
            leiche.Stirb(t);
            enabled = false;
        }

        // ---------- Je Bild ----------
        void LateUpdate()
        {
            if (!Lebt) return;
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            offen += dt;
            if (!auge && Camera.main) auge = Camera.main.transform;
            float weg = auge ? (auge.position - transform.position).sqrMagnitude : 0;
            float takt = weg < NAH * NAH ? 0 : weg < MITTEL * MITTEL ? 1 / 40f : weg < FERN * FERN ? 1 / 20f : 1 / 10f;
            if (weg > 9 && !Sichtbar()) takt = Mathf.Max(takt, 1 / 12f);
            // Versatz: nicht alle Fernen im selben Bild
            if (offen < takt * (.85f + .3f * versatz)) return;
            dt = offen;
            offen = 0;

            var x = H;
            float s = 1 / Mass;
            x.weltOrt = transform.position * s;
            x.weltYaw = transform.eulerAngles.y;
            x.tempo = tempo * s;
            x.ziel = ziel is { } z ? z * s : (Vector3?)null;
            x.klettern = klettern;
            x.greifen = greifen >= 0 ? greifen : ziel is { } q && (q - transform.position).sqrMagnitude < 3.6f * 3.6f ? 1 : 0;
            x.Rechne(dt);
            for (int i = 0; i < Masse.N; i++)
            {
                int e = Masse.ELTERN[i];
                if (e < 0) knochen[0].SetLocalPositionAndRotation(x.ort[0], x.dreh[0]);
                else knochen[i].localRotation = Quaternion.Inverse(x.dreh[e]) * x.dreh[i];
            }
        }
        bool Sichtbar() { foreach (var s in stufen) if (s && s.isVisible) return true; return false; }
    }
}
