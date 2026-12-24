using UnityEngine;

namespace Kampf
{
    /// Ein Infizierter in der Szene: Kopf (Infiziertenhirn), Körper, Trefferzonen und Schwarzes Brett. Gerechnet wird in Hordenregie.
    /// Aufgestellt wird er wie jeder Gegner über Gegner.Stelle; typ beginnt mit „infiziert“ (gegner.json des Spiels).
    /// Was der Körper bekommt: Bewege(tempo, spieler oder null, 0, 0) · Schuss() = greift zu (Schaden nach Horde.GRIFF Sekunden)
    /// · Setze(klettern 0…1, 0, Arme nach vorn 0…1) · Zuck(Treffer) · Stirb(Treffer)
    public class Infizierter : Gegner
    {
        public Infiziertenhirn hirn;
        CapsuleCollider kapsel;
        public override bool Lebt => hirn != null && hirn.lebt;
        public float TotSeit { get; private set; } = -1;
        /// Weit weg reicht jedes zweite Bild für den Körper
        int bild;

        public static bool Einer(string typ) => typ != null && typ.StartsWith("infiziert");

        /// leben > 0 ersetzt den Grundwert aus gegner.json (Wellen werden zäher)
        public static Infizierter Aufstellen(Hordenregie regie, Aufstellung a, float leben = 0)
        {
            if (KampfDaten.Typen == null || !KampfDaten.Typen.TryGetValue(a.typ, out var art)) art = new GegnerTyp { id = a.typ, name = "Infizierter" };
            var h = regie.Horde.Stelle(art, a.ort, a.yaw, a.jagt || a.alarm, leben);
            // Fehlt die Vorlage der Spielart, nimmt er den gewöhnlichen Körper in passender Größe
            bool eigen = Resources.Load<GameObject>("Figuren/" + art.id);
            var k = Figuren.Stelle(eigen ? art.id : "infiziert", h.ort, a.yaw, regie.transform);
            if (!k) { regie.Horde.Entferne(h); return null; }
            if (!eigen && art.gross > 0) k.transform.localScale *= art.gross;
            Stil.Schalter.Melde(k.gameObject);
            var p = k.gameObject.AddComponent<Infizierter>();
            p.Beginne(regie, k, h, a);
            return p;
        }

        void Beginne(Hordenregie regie, Koerper k, Infiziertenhirn h, in Aufstellung a)
        {
            koerper = k;
            hirn = h;
            typ = h.art.id;
            tag2 = a.tag;
            name = $"{h.art.name} {a.tag}";
            bild = Random.Range(0, 2);
            foreach (var z in GetComponentsInChildren<Trefferzone>(true)) z.besitzer = this;
            // Laufkapsel: hält den Spieler auf, Kugeln gehen hindurch (die treffen die Trefferzonen)
            var o = new GameObject("Laufkapsel") { layer = Ebene.KOERPER };
            o.transform.SetParent(transform, false);
            var starr = o.AddComponent<Rigidbody>();
            starr.isKinematic = true;
            kapsel = o.AddComponent<CapsuleCollider>();
            kapsel.radius = .26f; // schmaler als ein Soldat: Durch eine Lücke in der Horde kommt man noch
            kapsel.height = 1.7f;
            kapsel.center = new Vector3(0, .85f, 0);
            regie.Melde(this);
            Lage.gegner.Add(this);
        }

        public override float Treffe(in Treffer t)
        {
            if (!Lebt) return 0;
            float n = Hordenregie.eins.Horde.Treffer(hirn, t.schaden, t.explosion ? Zone.Rumpf : t.zone, t.von == Seite.Spieler, t.richtung);
            var wirklich = t;
            wirklich.schaden = n;
            Lage.Trifft(this, wirklich);
            if (Lebt) { koerper.Zuck(wirklich); return n; }
            TotSeit = Time.time;
            kapsel.enabled = false;
            koerper.Stirb(wirklich);
            Hordenregie.eins.Stirbt(this);
            Lage.Toetet(this, wirklich);
            return n;
        }

        public override void Alarm(Vector3 ort) { if (hirn != null) Hordenregie.eins.Horde.Alarmiere(hirn, ort); }

        /// Je Bild von der Regie: anteil = wie weit zwischen den letzten beiden Schritten
        public void Zeige(float anteil, Vector3 auge)
        {
            if (!Lebt) return;
            var h = hirn;
            var p = Vector3.Lerp(h.vorher, h.ort, anteil);
            float yaw = h.yawVorher + Horde.Wickle(h.yaw - h.yawVorher) * anteil;
            if ((++bild & 1) == 1 && (p - auge).sqrMagnitude > 30 * 30) return;
            transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0));
            bool jagt = h.lage == Infiziertenlage.Jagt;
            koerper.Setze(h.klettern, 0, h.greifen);
            koerper.Bewege(h.tempo, jagt && (p - auge).sqrMagnitude < 144 ? auge - Vector3.up * .25f : null, 0, 0);
        }

        void OnDestroy()
        {
            Lage.gegner.Remove(this);
            if (Hordenregie.eins) Hordenregie.eins.Vergiss(this);
        }
    }
}
