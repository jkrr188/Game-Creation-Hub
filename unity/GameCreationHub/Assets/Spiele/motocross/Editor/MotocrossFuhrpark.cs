using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Mx;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// Setzt das Motorrad mit allen Bikes und Tuning-Teilen zusammen (Baugruppen und Stoffe: MotocrossBike.cs), dazu Rauch, Ständer, die geparkte Reihe und die Probefahrt.
/// Umgeschaltet wird im Spiel von Laufzeit/Fuhrpark.cs
public static class MotocrossFuhrpark
{
    /// Darunter verschwindet es (Anteil der Bildhöhe). Ab wie vielen Metern die Stufen wechseln, steht in Laufzeit/Fuhrpark.cs
    const float WEG = .0008f;
    /// Zusätzliche Stufen in den Netzen der nahen Fassung. Das Cockpit bleibt immer fein
    const int STUFEN = 4;
    const string SCHATTENSTOFF = "bikeschatten";
    /// Geparkte Bikes wechseln schon hier auf die mittlere Stufe (Meter): Am Start des Parks stehen fünf nebeneinander
    const float GEPARKT_MITTEL = 5;

    /// fahrer: Helm und Kleidung färbt jetzt Laufzeit/Kleidung.cs
    public static void Baue(Motorrad r)
    {
        MotocrossBike.Material();
        Stoffe.Glatt(SCHATTENSTOFF, "#202020", 0);
        var park = r.gameObject.AddComponent<Fuhrpark>();
        park.ids = Bikes.Alle.Select(b => b.id).ToArray();
        var stuecke = new List<Fuhrpark.Stueck>();
        var faerben = new List<Fuhrpark.Faerbe>();
        var tausche = new List<Fuhrpark.Tausch>();
        var stufen = new[] { new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
        var schatten = new[] { new List<Renderer>(), new List<Renderer>() };
        var regeln = MotocrossBike.Tausche().ToArray();
        var teile = new List<Bikeleben.Teil>();
        var ketten = new List<Bikeleben.Kette>();
        var takte = new List<List<Mesh>>();
        foreach (var g in MotocrossBike.Gruppen())
        {
            var (eltern, null_) = Ort(r, g.wo);
            Fein(g);
            if (g.takt > 0) { takte[^1].Add(MotocrossBau.Lege(g.netz)); continue; } // weitere Takte liegen nur bereit, sie folgen im Modell gleich auf den ersten
            string erstes = g.bikes.Length > 0 ? g.bikes[0] : Bikes.Standard.id;
            var o = MotocrossBau.Ding($"{g.wo} {g.name}", eltern, MotocrossBau.Lege(g.netz), g.stoffe.Select(s => MotocrossBike.Name(s, erstes)).ToArray(), -null_);
            if (g.regung is { } was) teile.Add(Beweglich(g, was, o, eltern, null_));
            if (g.takt == 0) { takte.Add(new() { g.netz }); ketten.Add(new() { f = o.GetComponent<MeshFilter>(), r = o.GetComponent<MeshRenderer>(), zaehne = g.zaehne }); }
            var x = o.GetComponent<MeshRenderer>();
            stufen[g.stufe].Add(x);
            x.shadowCastingMode = ShadowCastingMode.Off;
            if (g.stufe > 0) schatten[g.stufe - 1].Add(Schattennetz(o.transform, g.netz));
            if (g.bikes.Length > 0 || g.arten.Length > 0) stuecke.Add(new Fuhrpark.Stueck { o = o, bikes = g.bikes, steck = g.steck, arten = g.arten });
            bool eigen = g.stoffe.Any(MotocrossBike.Eigen);
            var andere = regeln.Where(t => g.stoffe.Contains(t.von)).ToArray();
            if (eigen || andere.Length > 0)
                faerben.Add(new Fuhrpark.Faerbe { r = x, je = Bikes.Alle.Select(b => new Fuhrpark.Stoffsatz { m = g.stoffe.Select(s => Stoffe.Hol(MotocrossBike.Name(s, b.id))).ToArray() }).ToArray() });
            foreach (var t in andere) tausche.Add(new Fuhrpark.Tausch { r = x, platz = Array.IndexOf(g.stoffe, t.von), steck = t.steck, art = t.art, m = Stoffe.Hol(MotocrossBike.Name(t.nach, erstes)) });
        }
        // Rauch am Ende des Auspuffs, wie viel davon kommt sagt Laufzeit/Fuhrpark.cs. Das Elektrobike hat keinen
        MotocrossBau.Teilchen("qualm", new Color(.70f, .75f, .84f, .20f), (Texture2D)Stoffe.Hol("staub").GetTexture("_BaseColorMap"));
        var q = MotocrossBau.Leer("Qualm", r.koerper, new(.145f, .850f, -.79f));
        q.localRotation = Quaternion.LookRotation(new Vector3(.04f, .48f, -1));
        park.qualm = Qualm(q.gameObject);
        MotocrossDreck.Weich(park.qualm);
        stuecke.Add(new Fuhrpark.Stueck { o = q.gameObject, bikes = Bikes.Alle.Where(b => b.motor != MotorArt.Elektro).Select(b => b.id).ToArray(), arten = new string[0] });

        park.stuecke = stuecke.ToArray();
        park.faerben = faerben.ToArray();
        park.tausche = tausche.ToArray();
        park.staender = Staender(r.transform);
        if (r.TryGetComponent<Rivalenstoffe>(out var gegner)) MotocrossBike.Gegner(gegner);
        MotocrossSchlamm.Baue(r, park);
        for (int i = 0; i < ketten.Count; i++)
        {
            foreach (var m in takte[i].Skip(1)) MotocrossSchlamm.Faerbe(r.transform, ketten[i].r, m);
            ketten[i].takte = takte[i].ToArray();
        }
        var leben = r.gameObject.AddComponent<Bikeleben>();
        (leben.teile, leben.ketten) = (teile.ToArray(), ketten.ToArray());
        r.leben = leben;
        var gruppe = r.gameObject.AddComponent<LODGroup>();
        // Nah wirft die mittlere Fassung den Schatten, ab der mittleren Stufe die ferne
        gruppe.SetLODs(new[]
        {
            new LOD(.6f, stufen[0].Concat(schatten[0]).ToArray()),
            new LOD(.1f, stufen[1].Concat(schatten[1]).ToArray()),
            new LOD(WEG, stufen[2].Concat(schatten[1]).ToArray()),
        });
        gruppe.RecalculateBounds();
        Fuhrpark.Stufen(gruppe, false);
        park.Setze(Bikes.Standard.id);
        Debug.Log($"BIKES {stufen[0].Count} nahe, {stufen[1].Count} mittlere und {stufen[2].Count} ferne Baugruppen, " + string.Join(", ", Bikes.Alle.Select(b => { park.Setze(b.id); return $"{b.name} {string.Join("/", stufen.Select(Dreiecke))} Dreiecke"; })));
        park.Setze(Bikes.Standard.id);
    }
    /// Wirft nur Schatten: dieselbe Form ohne Bildkoordinaten und mit einem einzigen Stoff, also ein Aufruf statt bis zu vierzehn. Hängt am Bauteil und geht mit ihm an und aus.
    /// Die mittlere Fassung liegt zu 90 % unter 5 mm neben der nahen, ein Bildpunkt der feinsten Schattenkarte ist gut 1 cm groß
    static Renderer Schattennetz(Transform teil, Mesh form)
    {
        var ort = new List<Vector3>();
        var platz = new Dictionary<Vector3, int>();
        int Ecke(Vector3 p)
        {
            if (!platz.TryGetValue(p, out int i)) { platz[p] = i = ort.Count; ort.Add(p); }
            return i;
        }
        var neu = form.vertices.Select(Ecke).ToArray();
        var alt = form.triangles; // alle Stoffe hintereinander
        var d = new List<int>(alt.Length);
        for (int i = 0; i < alt.Length; i += 3)
        {
            int a = neu[alt[i]], b = neu[alt[i + 1]], c = neu[alt[i + 2]];
            if (a != b && b != c && c != a) d.AddRange(new[] { a, b, c });
        }
        var m = new Mesh { name = form.name + " Schatten" };
        if (ort.Count > 65000) m.indexFormat = IndexFormat.UInt32;
        m.SetVertices(ort);
        m.SetTriangles(d, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        var x = MotocrossBau.Ding(Fuhrpark.SCHATTEN, teil, MotocrossBau.Lege(m), new[] { SCHATTENSTOFF }).GetComponent<MeshRenderer>();
        x.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        return x;
    }
    static long Dreiecke(List<Renderer> l) => l.Where(x => x.gameObject.activeSelf).Sum(x => { var m = x.GetComponent<MeshFilter>().sharedMesh; return Enumerable.Range(0, m.subMeshCount).Sum(i => (long)m.GetIndexCount(i)) / 3; });

    /// Eigener Knoten am Drehpunkt, das Netz hängt darunter. Die Feder wird in ihrer Achse gestaucht, deshalb zeigt ihr Knoten dorthin
    static Bikeleben.Teil Beweglich(MotocrossBike.Gruppe g, Bikeleben.Regung was, GameObject o, Transform eltern, Vector3 null_)
    {
        var t = MotocrossBau.Leer(was.ToString(), eltern, g.ort - null_);
        if (was == Bikeleben.Regung.Feder) t.localRotation = Quaternion.FromToRotation(Vector3.up, g.achse);
        o.transform.SetParent(t, true);
        return new() { was = was, t = t, r = o.GetComponent<MeshRenderer>(), ort = g.ort, achse = g.achse };
    }

    /// Bewegliches Teil und sein Nullpunkt im Raum des Motorrads (Laufzeit/Motorrad.cs)
    static (Transform, Vector3) Ort(Motorrad r, string wo) => wo switch
    {
        "lenkung" => (r.lenkung, Motorrad.STEUER),
        "gabel" => (r.gabel, Motorrad.STEUER),
        "vorderrad" => (r.vorderrad, Motorrad.VORN),
        "schwinge" => (r.schwinge, Motorrad.SCHWINGE),
        "hinterrad" => (r.hinterrad, Motorrad.HINTEN),
        _ => (r.koerper, Vector3.zero),
    };
    static void Fein(MotocrossBike.Gruppe g)
    {
        if (g.stufe == 0 && g.wo != "lenkung")
            try { MeshLodUtility.GenerateMeshLods(g.netz, STUFEN); } catch (Exception e) { Debug.LogWarning("BIKES LOD: " + e.Message); }
        g.netz.RecalculateUVDistributionMetrics();
    }
    static Vector3 V(float x, float y, float z) => new(x, y, z);

    /// Montageständer für die Garage und die geparkten Bikes
    static GameObject Staender(Transform e)
    {
        var N = new Netz(); N.Kasten("schwarzmetall", V(0, .338f, .02f), V(.24f, .018f, .34f), .005f); N.Kasten("gummi", V(0, .352f, .02f), V(.22f, .012f, .32f), .004f); foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) { N.Rohr("alu", V(x * .10f, .335f, .02f + z * .15f), V(x * .19f, .012f, .02f + z * .21f), .015f, -1, 12, true); N.Rohr("gummi", V(x * .185f, .03f, .02f + z * .207f), V(x * .192f, 0, .02f + z * .212f), .024f, -1, 12, true); }
        foreach (int s in new[] { -1, 1 }) { N.Rohr("alu", V(s * .165f, .10f, -.17f), V(s * .165f, .10f, .21f), .011f, -1, 10); N.Rohr("alu", V(-.165f, .10f, .02f + s * .19f), V(.165f, .10f, .02f + s * .19f), .011f, -1, 10); } var m = N.AlsMesh("Bike Ständer", out var mats); m.RecalculateUVDistributionMetrics(); var o = MotocrossBau.Ding("Ständer", e, MotocrossBau.Lege(m), mats); o.SetActive(false); return o;
    }
    static ParticleSystem Qualm(GameObject o)
    {
        var p = o.AddComponent<ParticleSystem>(); var h = p.main; h.maxParticles = 48; h.simulationSpace = ParticleSystemSimulationSpace.World; h.startSpeed = new ParticleSystem.MinMaxCurve(.8f, 1.8f); h.startLifetime = new ParticleSystem.MinMaxCurve(.5f, 1.1f); h.startSize = new ParticleSystem.MinMaxCurve(.14f, .26f); h.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2); h.gravityModifier = -.03f; h.loop = true; h.playOnAwake = true;
        var e = p.emission; e.rateOverTime = 5; e.enabled = false; var f = p.shape; f.enabled = true; f.shapeType = ParticleSystemShapeType.Cone; f.angle = 9; f.radius = .01f; var g = p.sizeOverLifetime; g.enabled = true; g.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .3f), new Keyframe(.3f, 1), new Keyframe(1, 2.4f)));
        var c = p.colorOverLifetime; c.enabled = true; var v = new Gradient(); v.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(.0f, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(0, 1) }); c.color = v; var r = o.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Stoffe.Hol("qualm"); r.shadowCastingMode = ShadowCastingMode.Off; return p;
    }

    // ---------- Geparkte Bikes am Start des Freeride-Parks ----------
    static readonly List<(string name, Vector3 ort, Quaternion dreh)> reihe = new();
    public static void Reihe(Transform w, Strecke T, Motorrad vorlage)
    {
        reihe.Clear(); var e = MotocrossBau.Leer("Geparkte Bikes", w); for (int i = 0; i < Bikes.Alle.Length; i++)
        {
            var b = Bikes.Alle[i]; var p = T.Ort(T.Start - 13.5f + i * 2.1f, -T.W - 4.2f, out float yaw); float gier = yaw * Mathf.Rad2Deg + 32; /* links vor dem Startbogen, Motor und Auspuff zur Strecke */ var vorn = Quaternion.Euler(0, gier, 0) * Vector3.forward; var quer = Quaternion.Euler(0, gier, 0) * Vector3.right; float H(Vector3 q) => T.Sicht(q.x, q.z);
            float nick = Mathf.Atan2(H(p + vorn * .74f) - H(p - vorn * .74f), 1.48f) * Mathf.Rad2Deg; p.y = Mathf.Max(H(p), (H(p + vorn * .74f) + H(p - vorn * .74f)) / 2);
            var o = Object.Instantiate(vorlage.gameObject, e); o.name = b.name; o.transform.SetPositionAndRotation(p, Quaternion.Euler(-nick, gier, 0)); var f = o.GetComponent<Fuhrpark>(); f.Setze(b.id); f.Aufbocken(true); Object.DestroyImmediate(o.GetComponentInChildren<Fahrer>(true).gameObject); if (f.qualm) Object.DestroyImmediate(f.qualm.gameObject); var weg = f.stuecke.Where(t => t.o && !t.o.activeSelf).Select(t => t.o).ToArray(); Object.DestroyImmediate(f); foreach (var x in weg) Object.DestroyImmediate(x); Aufraeumen(o.GetComponent<LODGroup>()); Fuhrpark.Stufen(o.GetComponent<LODGroup>(), false, 1, GEPARKT_MITTEL);
            Object.DestroyImmediate(o.GetComponent<Rivalenstoffe>()); Object.DestroyImmediate(o.GetComponent<Schlamm>()); Object.DestroyImmediate(o.GetComponent<Motorrad>()); Object.DestroyImmediate(o.GetComponent<Bikeleben>()); o.AddComponent<Geparkt>(); reihe.Add((b.name, p, Quaternion.Euler(0, gier, 0)));
        }
    }
    /// Weggenommene Teile hinterlassen Lücken in den Stufen
    static void Aufraeumen(LODGroup g)
    {
        if (!g) return;
        g.SetLODs(g.GetLODs().Select(l => new LOD(l.screenRelativeTransitionHeight, l.renderers.Where(x => x).ToArray())).ToArray());
        g.RecalculateBounds();
    }
    /// einzeln = jedes Bike noch einmal nah, sonst nur die ganze Reihe
    public static void Fotos(Action<string, Vector3, Vector3, float> P, bool einzeln)
    {
        if (reihe.Count == 0) return; var m = reihe[2]; var ab = m.dreh * Quaternion.Euler(0, -32, 0); P("Fünf Bikes", m.ort + ab * V(6.4f, 1.55f, .3f), m.ort + ab * V(0, .62f, 0), 58);
        if (einzeln) foreach (var (n, p, d) in reihe) P(n, p + d * V(2.15f, .95f, .75f), p + d * V(0, .62f, -.02f), 46);
    }

    // ---------- Probefahrt ----------
    /// Jedes Bike fährt die Strecke im Kopf ab: Kommt es über alle Sprünge, und wie verschieden sind die Zeiten? Ergebnis in Library/Hub/bikes-probe-<strecke>.txt
    public static void Probe(Strecke T, Bewuchs plan)
    {
        var baeume = plan.Hindernisse().ToList(); var zeilen = new string[Bikes.Alle.Length]; Parallel.For(0, zeilen.Length, nr => // jede Fahrt hat ihr eigenes Fahrwerk, Strecke und Bäume werden nur gelesen
        {
            var bike = Bikes.Alle[nr];
            MotorradWerte W() { var w = new MotorradWerte(); if (!bike.Standard) bike.Fuelle(new MotorradWerte(), w); return w; }
            var a = new Fahrwerk(T, W()); float zeit = 0, weg = 0, t50 = 0, t100 = 0, x0 = a.x, z0 = a.z; while (zeit < 7) { a.Schritt(new Steuer { gas = 1 }); zeit += Fahrwerk.DT; if (t50 == 0 && a.tempo > 50 / 3.6f) t50 = zeit; if (t100 == 0 && a.tempo > 100 / 3.6f) t100 = zeit; if (zeit <= 3) weg = new Vector2(a.x - x0, a.z - z0).magnitude; }
            var kopf = FormattableString.Invariant($"{bike.name}: 0-50 {t50:0.00} s, 0-100 {t100:0.00} s, nach 3 s {weg:0} m"); var arten = new[] { ("ruhig", 0f), ("Vollgas", .95f) }; var s = new string[arten.Length];
            Parallel.For(0, arten.Length, k =>
            {
                var (art, gas) = arten[k];
                var f = new Fahrwerk(T, W()) { baeume = baeume }; var bot = new Bot(f) { vollgas = gas }; float von = f.prog, uhr = 0; while (uhr < 300 && f.prog - von < T.L) { f.Schritt(bot.Denk()); uhr += Fahrwerk.DT; }
                s[k] = FormattableString.Invariant($"{art} {uhr:0.0} s, {f.stuerze} Stürze {string.Join(" ", f.sturzOrte.Select(q => $"{q.warum}@{q.s:0}"))}, zu kurz/weit {f.spruenge.Count(q => q.daneben < 0)}/{f.spruenge.Count(q => q.daneben > 0)}");
            });
            zeilen[nr] = kopf + " · " + string.Join(" · ", s);
        });
        foreach (var z in zeilen) Debug.Log("BIKES " + T.id + " " + z); Directory.CreateDirectory("Library/Hub"); File.WriteAllLines($"Library/Hub/bikes-probe-{T.id}.txt", zeilen);
    }
}
