using UnityEngine;

namespace Kampf
{
    /// Ein Gegner in der Szene: verbindet den Kopf (Hirn) mit Körper, Trefferzonen und dem Schwarzen Brett.
    /// Gerechnet wird in Regie, hier steht nur, was Unity davon sieht
    public class Polizist : Gegner
    {
        public Hirn hirn;
        /// Werte der Gegnerwaffe; der Schaden folgt dem Regler in gegner.json
        [System.NonSerialized] public WaffenWerte waffe;
        CapsuleCollider kapsel;
        bool hatSchild;
        public override bool Lebt => hirn != null && hirn.lebt;
        public override Leidstand Leidstand => hirn == null ? Leidstand.Tot : hirn.leid;
        public float TotSeit { get; private set; } = -1;
        /// Seit wann er liegt oder kniet (−1 = kämpft oder tot)
        public float WehrlosSeit { get; private set; } = -1;
        /// So rufen ihn seine Kameraden
        public string Rufname { get => hirn?.rufname; set { if (hirn != null) hirn.rufname = value; } }
        /// Treffer.waffe, wenn er seinen Wunden erliegt: kein Schuss, kein Kopftreffer, aber von = wer ihn angeschossen hat
        public const string VERBLUTET = "verbluten";
        Leidstand gemeldet;
        Treffer letzter;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Anmelden() => Stelle = Aufstellen;

        static Gegner Aufstellen(Aufstellung a)
        {
            var regie = Regie.Hol();
            if (KampfDaten.Typen == null || !KampfDaten.Typen.TryGetValue(a.typ ?? "soldat", out var typ)) { typ = new GegnerTyp { id = a.typ ?? "soldat", name = "Soldat" }; Debug.LogWarning("KI: Typ fehlt in gegner.json: " + a.typ); }
            var k = Figuren.Stelle(typ.id, regie.AufBoden(a.ort), a.yaw);
            if (k) Stil.Schalter.Melde(k.gameObject);
            if (!k) return null;
            var p = k.gameObject.AddComponent<Polizist>();
            p.Beginne(regie, k, typ, a);
            return p;
        }

        void Beginne(Regie regie, Koerper k, GegnerTyp t, in Aufstellung a)
        {
            koerper = k;
            typ = t.id;
            tag2 = a.tag;
            name = $"{t.name} {a.tag}";
            waffe = Waffe(t.id);
            hirn = regie.Fuehrung.Stelle(t, transform.position, a.yaw, a);
            foreach (var z in GetComponentsInChildren<Trefferzone>(true)) z.besitzer = this;
            // Laufkapsel: hält den Spieler auf, Kugeln gehen hindurch (die treffen die Trefferzonen)
            var o = new GameObject("Laufkapsel") { layer = Ebene.KOERPER };
            o.transform.SetParent(transform, false);
            var starr = o.AddComponent<Rigidbody>();
            starr.isKinematic = true;
            kapsel = o.AddComponent<CapsuleCollider>();
            kapsel.radius = .3f;
            Hoch(1.75f);
            regie.Melde(this);
            Lage.gegner.Add(this);
        }
        void Hoch(float h) { if (Mathf.Abs(kapsel.height - h) < .02f) return; kapsel.height = h; kapsel.center = new Vector3(0, h / 2, 0); }

        static WaffenWerte Waffe(string typ)
        {
            string id = typ switch { "schwer" => "mg", "sturm" => "mp", "schild" => "pistole", "schuetze" => "scharfschuetze", _ => "gewehr" };
            WaffenWerte v = null;
            KampfDaten.Waffen?.TryGetValue(id, out v);
            // Streuung 0: Ob die Kugel sitzt, entscheidet Taktik.Trefferchance
            return new WaffenWerte
            {
                id = id, kurz = v?.kurz ?? id, name = v?.name ?? id, type = "hitscan", sound = v?.sound ?? id, rpm = v?.rpm ?? 600, range = 200,
                fov = 60, mag = 30, reserve = 999, modes = new[] { "auto" }, kick = new[] { 0f, 0f }, falloff = new[] { 190f, 200f, 1f },
            };
        }

        /// Jeder Aufruf ist ein Treffer; Zonenfaktoren (Kopf ×2, Bein ×0,8) rechnet erst diese Stelle
        public override float Treffe(in Treffer t)
        {
            if (!Lebt) return 0;
            bool vomSpieler = t.von != Seite.Gegner, brach = false, hatte = hirn.HatSchild;
            float n;
            if (t.explosion && hirn.HatSchild && Vector3.Dot(-t.richtung, transform.forward) > .3f)
            {   // von vorn fängt der Schild die Hälfte ab
                hirn.Treffer(t.schaden * 1.6f, Zone.Schild, vomSpieler, out brach);
                n = hirn.Treffer(t.schaden * .5f, Zone.Rumpf, vomSpieler, out _);
            }
            else n = hirn.Treffer(t.schaden, t.explosion ? Zone.Rumpf : t.zone, vomSpieler, out brach);
            var wirklich = t;
            wirklich.schaden = n;
            if (brach) koerper.SchildWeg();
            letzter = wirklich;
            Lage.Trifft(this, wirklich);
            if (Lebt)
            {
                koerper.Zuck(wirklich);
                Wechsle(hatte && !brach);
                return n;
            }
            Falle(wirklich);
            return n;
        }
        void Falle(in Treffer t)
        {
            TotSeit = Time.time;
            WehrlosSeit = -1;
            kapsel.enabled = false;
            koerper.Stirb(t);
            if (Leid.an && gemeldet != Leidstand.Tot) { gemeldet = Leidstand.Tot; Leid.Wechselt(this, Leidstand.Tot, t); }
            Lage.Toetet(this, t);
        }
        /// Neuen Zustand an Körper und Zuhörer weitergeben. Verblutet er, kommt der Tod ohne Treffer und wird hier gemeldet
        void Wechsle(bool hatteSchild)
        {
            if (!Leid.an || TotSeit >= 0 || hirn.leid == gemeldet) return;
            if (!hirn.lebt)
            {
                var t = letzter;
                t.schaden = t.wucht = 0;
                t.zone = Zone.Rumpf;
                t.explosion = false;
                t.waffe = VERBLUTET;
                t.ort = transform.position + Vector3.up * .25f;
                t.richtung = t.normale = Vector3.zero;
                Falle(t);
                return;
            }
            gemeldet = hirn.leid;
            if (!Kampffaehig)
            {
                WehrlosSeit = Time.time;
                kapsel.enabled = false; // wer liegt oder kniet, darf keine Tür versperren
                if (hatteSchild && !hirn.HatSchild) koerper.SchildWeg();
            }
            koerper.Zustand(gemeldet, hirn.wunde);
            Leid.Wechselt(this, gemeldet, letzter);
        }

        public override void Alarm(Vector3 ort) => hirn?.Alarmiere(ort, -1);
        /// Zieht sich dorthin zurück und feuert nur noch blind (Kommandanten); null = kämpft wieder
        public void Flieh(Vector3? ort) { if (hirn != null) hirn.flieht = ort; }

        /// Je Bild von Regie: anteil = wie weit zwischen den letzten beiden Schritten
        public void Zeige(float anteil)
        {
            Wechsle(hatSchild);
            if (!Lebt) return;
            var h = hirn;
            hatSchild = h.HatSchild;
            var p = Vector3.Lerp(h.vorher, h.ort, anteil) + h.versatz;
            float yaw = h.yawVorher + Taktik.Wickle(h.yaw - h.yawVorher) * anteil;
            transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0));
            if (Kampffaehig) Hoch(h.geduckt ? 1.2f : 1.75f);
            koerper.Setze(h.blind, h.blitz, h.offen);
            koerper.Bewege(h.tempo, h.blickZiel, h.hocke, h.lehnen);
        }

        void OnDestroy()
        {
            Lage.gegner.Remove(this);
            if (Regie.eins) Regie.eins.Vergiss(this);
        }
    }
}
